using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Shape = System.Windows.Shapes.Shape;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using J365.IntunePSApp.Views;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp
{
    public partial class MainWindow : Window
    {
        public static MainWindow Current { get; private set; }

        public HomeView Home { get; private set; }
        public CatalogView Catalog { get; private set; }
        public EditorView Editor { get; private set; }
        public PackagesView Packages { get; private set; }
        public SettingsView Settings { get; private set; }

        private readonly List<SetupItem> _setupItems = SetupService.CreateItems();
        private TaskCompletionSource<bool> _setupClosed;
        private bool? _setupResult;          // null while running
        private bool _setupRunning;
        private CancellationTokenSource _busyCts;
        private bool _catalogUpdating;
        private bool _syncingLanguage;
        private bool _statusBusy;
        private bool _modalActive;
        private IInputElement _focusBeforeOverlay;
        private string _pageKey = "home";

        public MainWindow()
        {
            AccessibleNames.Enable();
            WholeTexts.Enable();
            Current = this;
            InitializeComponent();
            Home = new HomeView();
            Catalog = new CatalogView();
            Editor = new EditorView();
            Packages = new PackagesView();
            Settings = new SettingsView();
            AuthorText.Text = AppInfo.Author;
            SetupList.ItemsSource = _setupItems;
            ApplyInitialPlacement();
            SizeChanged += (s, e) => ApplyResponsiveLayout();
            StateChanged += (s, e) => ApplyMaximizedFix();
            Loaded += OnLoaded;
            CatalogService.Instance.Changed += OnCatalogChanged;
            UpdateService.Changed += OnUpdateChanged;
            IntuneConnection.Changed += OnConnectionChanged;
            ThemeManager.Changed += UpdateThemeButton;
            Loc.Instance.LanguageChanged += OnLanguageChanged;
            SearchBox.MouseLeftButtonDown += (s, e) => { GlobalSearch.Focus(); e.Handled = true; };
            SyncLanguageToggles();
            ApplyStaticTexts();
            UpdateSidebarIntune();
            UpdateThemeButton();
            NavHome.IsChecked = true;
        }

        private void OnCatalogChanged() => Dispatcher.Invoke(() => UpdateCatalogStatus());
        private void OnUpdateChanged() => Dispatcher.Invoke(() => { if (PageHost.Content == Home) Home.Refresh(); });
        private void OnConnectionChanged() => Dispatcher.BeginInvoke(new Action(() =>
        {
            UpdateSidebarIntune();
            if (PageHost.Content == Home) Home.Refresh();
        }));

        /// <summary>The services outlive the window: a closed one must not go on answering them.</summary>
        protected override void OnClosed(EventArgs e)
        {
            CatalogService.Instance.Changed -= OnCatalogChanged;
            UpdateService.Changed -= OnUpdateChanged;
            IntuneConnection.Changed -= OnConnectionChanged;
            ThemeManager.Changed -= UpdateThemeButton;
            Loc.Instance.LanguageChanged -= OnLanguageChanged;
            Catalog.Detach();
            Editor.Detach();
            Settings.Detach();
            base.OnClosed(e);
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            ThemeManager.ApplyWindowFrame(this);
        }

        // ------------------------------------------------------------------ sidebar: Intune, theme; global search

        /// <summary>Connection card of the sidebar: account when signed in, otherwise what is missing.</summary>
        private void UpdateSidebarIntune()
        {
            bool signedIn = IntuneConnection.IsSignedIn, configured = IntuneConnection.IsConfigured;
            // A registration deleted in Entra ID, a certificate that cannot be used: Settings explains, the card points there.
            bool problem = configured && (IntuneConnection.Problem.Length > 0 || (IntuneConnection.UsesCertificate && !signedIn));
            // Connected, but Intune refuses: the tenant has no Intune (known for certain), or the last request was refused.
            bool noPlan = !problem && signedIn && IntuneSubscription.Blocks;
            bool refused = !problem && signedIn && !noPlan && IntuneConnection.Refused;
            SidebarIntuneText.Text = problem ? T("Main_IntuneProblem") : noPlan ? T("Main_IntuneNoPlan") : refused ? T("Main_IntuneRefused")
                : signedIn ? IntuneConnection.Account : configured ? T("Main_IntuneReady") : T("Main_IntuneNotConnected");
            AutomationProperties.SetName(BtnSidebarIntune, "Microsoft Intune: " + SidebarIntuneText.Text);
            SidebarIntuneDot.SetResourceReference(Shape.FillProperty, problem ? "Danger" : noPlan || refused ? "Warning" : signedIn ? "Success" : configured ? "Warning" : "SidebarMuted");
        }

        private void SidebarIntune_Click(object sender, RoutedEventArgs e)
        {
            Navigate("settings");
            Settings.ShowIntune();
        }

        private void UpdateThemeButton()
        {
            // The button shows the theme it switches to: a sun in the dark theme, a moon in the light one.
            BtnTheme.Content = ThemeManager.IsDark ? "\uE706" : "\uE708";
            BtnTheme.ToolTip = ThemeManager.IsDark ? T("Main_ThemeToLight") : T("Main_ThemeToDark");
            System.Windows.Automation.AutomationProperties.SetName(BtnTheme, (string)BtnTheme.ToolTip);
        }

        private void Theme_Click(object sender, RoutedEventArgs e) => ThemeManager.Toggle();

        private void GlobalSearch_TextChanged(object sender, TextChangedEventArgs e)
            => GlobalSearchHint.Visibility = string.IsNullOrEmpty(GlobalSearch.Text) ? Visibility.Visible : Visibility.Collapsed;

        private void GlobalSearch_Focus(object sender, KeyboardFocusChangedEventArgs e)
            => SearchBox.SetResourceReference(Border.BorderBrushProperty, GlobalSearch.IsKeyboardFocused ? "Brand" : "Line");

        private void GlobalSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                string query = GlobalSearch.Text.Trim();
                GlobalSearch.Clear();
                SearchInCatalog(query);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                GlobalSearch.Clear();
                // Back to where the search was called from; to the page when that is gone.
                if (!(_focusBeforeSearch is UIElement { IsVisible: true, IsEnabled: true } element and not Window && element.Focus()) && !FocusMainPane()) FocusChecked(NavPanel);
                _focusBeforeSearch = null;
                e.Handled = true;
            }
        }

        private IInputElement _focusBeforeSearch;

        /// <summary>Opens the catalog with the keyboard in its own search box (in its main part while there is no database to search).</summary>
        private void SearchInCatalog(string query)
        {
            Navigate("catalog");
            // A page that was just opened cannot take the focus before it is laid out.
            PageHost.UpdateLayout();
            Catalog.FocusSearch(query);
            if (!Catalog.IsKeyboardFocusWithin) FocusMainPane();
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            // Ctrl+K: search the catalog from any page. A narrow window has no room for the box: the one of the catalog serves.
            if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control && !IsModalOverlayOpen)
            {
                if (SearchBox.Visibility == Visibility.Visible)
                {
                    if (!GlobalSearch.IsKeyboardFocused) _focusBeforeSearch = Keyboard.FocusedElement;
                    GlobalSearch.Focus();
                    GlobalSearch.SelectAll();
                }
                else SearchInCatalog(null);
                e.Handled = true;
                return;
            }
            // Ctrl+1..5 (pages), Alt+1..8 (parts of a page) and the other keys of the radio buttons: see RadioShortcut.
            // F6: from the buttons to the main part of the page and back, as in other Windows applications.
            if (e.Key == Key.F6 && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift && !IsModalOverlayOpen)
            {
                MoveToPane(back: Keyboard.Modifiers == ModifierKeys.Shift);
                e.Handled = true;
                return;
            }
            // The language buttons are hidden while the sidebar shows icons only; their keys still work.
            if (!IsModalOverlayOpen && !LangEn.IsVisible && RadioShortcut.Text(e.Key, Keyboard.Modifiers) is string keys)
            {
                var language = new[] { LangEn, LangPt }.FirstOrDefault(r => RadioShortcut.GetKeys(r) == keys);
                if (language != null) { language.IsChecked = true; e.Handled = true; return; }
            }
            // F5: generates the open package; in My packages, reads the list again.
            if (e.Key == Key.F5 && Keyboard.Modifiers == ModifierKeys.None && !IsModalOverlayOpen && (PageHost.Content == Editor || PageHost.Content == Packages))
            {
                if (PageHost.Content == Editor) Editor.GenerateShortcut();
                else Packages.Refresh();
                e.Handled = true;
                return;
            }
            if ((Keyboard.Modifiers == ModifierKeys.Control || (e.Key == Key.S && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))) && !IsModalOverlayOpen && PageHost.Content == Editor
                && (e.Key == Key.S || e.Key == Key.O || e.Key == Key.N))
            {
                Editor.ProjectShortcut(e.Key);
                e.Handled = true;
                return;
            }
            base.OnPreviewKeyDown(e);
        }

        /// <summary>
        /// F6 goes from the sidebar, the title bar or the steps of a page to its main part, and from there to the sidebar.
        /// Shift+F6 goes the other way: from the main part to the steps (sections, filters) when the page has them.
        /// </summary>
        public void MoveToPane(bool back)
        {
            var tabs = (PageHost.Content as IPagePanes)?.TabsPane;
            bool inTabs = tabs?.IsKeyboardFocusWithin == true;
            bool inMain = !inTabs && PageHost.IsKeyboardFocusWithin;
            if (inMain && back && tabs?.IsVisible == true && FocusChecked(tabs)) return;
            if (inMain || (inTabs && back)) FocusChecked(NavPanel);
            else FocusMainPane();
        }

        private static bool FocusChecked(FrameworkElement area)
            => A11y.VisibleDescendants<RadioButton>(area).FirstOrDefault(r => r.IsChecked == true)?.Focus() == true;

        private bool FocusMainPane() => A11y.FocusFirst((PageHost.Content as IPagePanes)?.MainPane) || A11y.FocusFirst(PageHost);

        private bool IsModalOverlayOpen => BusyOverlay.Visibility == Visibility.Visible || SetupOverlay.Visibility == Visibility.Visible;

        private void UpdateModalState()
        {
            bool open = IsModalOverlayOpen, closed = _modalActive && !open;
            if (open && !_modalActive) _focusBeforeOverlay = Keyboard.FocusedElement;
            _modalActive = open;
            SidebarPanel.IsEnabled = !open;
            ContentRoot.IsEnabled = !open;
            if (open)
            {
                if (SetupOverlay.Visibility == Visibility.Visible) (SetupLangPt.IsChecked == true ? SetupLangPt : SetupLangEn).Focus();
                else if (BusyCancel.IsVisible) BusyCancel.Focus();
                else BusyTitle.Focus();
            }
            else if (closed)
            {
                // Back to where the user was; the page button when there was nothing yet (first run) or it is gone.
                if (!(_focusBeforeOverlay is UIElement { IsVisible: true, IsEnabled: true } element and not Window && element.Focus())) FocusChecked(NavPanel);
                _focusBeforeOverlay = null;
            }
        }

        private void Window_DragOver(object sender, DragEventArgs e)
        {
            if (IsModalOverlayOpen || !e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.None; return; }
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0 && IsSupportedWindowDrop(files[0]))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        }

        private async void Window_Drop(object sender, DragEventArgs e)
        {
            if (IsModalOverlayOpen || Editor?.IsBuilding == true) return;
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return;
            string f = files[0];
            if (!IsSupportedWindowDrop(f)) return;
            e.Handled = true;
            // A folder may have such a name too.
            if (!await Task.Run(() => File.Exists(f)) || IsModalOverlayOpen || Editor?.IsBuilding == true) return;
            await OpenFileAsync(f);
        }

        /// <summary>By the name only: it is asked for every movement of the mouse, and the file may be on a slow server.</summary>
        internal static bool IsSupportedWindowDrop(string file)
            => !string.IsNullOrEmpty(file)
               && (file.EndsWith(".msi", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".json", StringComparison.OrdinalIgnoreCase));

        /// <summary>Opens a file where it belongs: a batch kit in the catalog, a project or an installer in the editor.</summary>
        internal async Task OpenFileAsync(string file)
        {
            if (file.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && await Task.Run(() => PackageBuilder.IsBatchKit(file)))
            {
                Navigate("catalog");
                await Catalog.LoadBatchKitFileAsync(file);
                return;
            }
            Navigate("editor");
            if (file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) await Editor.LoadProjectAsync(file);
            else await Editor.AnalyzeFileAsync(file);
        }

        /// <summary>The start is over: the database is loaded, and nothing of the start is asked any more.</summary>
        internal bool IsReady { get; private set; }

        /// <summary>
        /// The files of later starts of the application (a double click, "Open with"), which only wake this window. While it
        /// works on something, what it works on must not change under it: the file is named and left.
        /// </summary>
        internal async Task OpenRequestedAsync()
        {
            foreach (string file in SingleInstance.Take())
            {
                if (IsModalOverlayOpen || System.Windows.Interop.ComponentDispatcher.IsThreadModal || LongWork.Current != null) Toast(T("Main_OpenLater", Path.GetFileName(file)), "warn");
                else await OpenFileAsync(file);
            }
        }

        /// <summary>
        /// A package that an earlier session did not get to save (a sign-out, a power cut, a failure) is offered again. Left
        /// for later, it is offered at the next start too. From then on the package of this session is kept aside.
        /// </summary>
        /// <param name="project">Only the changes of this project, which is about to be opened; null for those of any package.</param>
        /// <returns>True when a draft was opened.</returns>
        internal async Task<bool> OfferDraftsAsync(string project = null)
        {
            bool opened = false;
            try
            {
                foreach (var draft in (await Task.Run(RecoveryDraft.All)).Where(d => project == null || d.IsOf(project)))
                {
                    string name = $"{draft.Settings.AppName} {draft.Settings.AppVersion}".Trim();
                    if (name.Length == 0) name = T("Draft_Unnamed");
                    string kept = draft.Kept.ToString("g", Loc.Instance.Culture);
                    bool? answer = draft.IsOlderThanProject
                        ? Ui.Choose(T("Draft_QuestionOlder", name, kept, draft.ProjectSaved.Value.ToString("g", Loc.Instance.Culture), Path.GetFileName(draft.Project)), T("Draft_OpenOlder"), T("Draft_Discard"), T("Draft_Later"))
                        : Ui.Choose(T("Draft_Question", name, kept), T("Draft_Open"), T("Draft_Discard"), T("Draft_Later"));
                    if (answer == false) { RecoveryDraft.Remove(draft.File); continue; }
                    if (answer == true) opened = await Editor.OpenDraftAsync(draft);
                    break;
                }
            }
            // A folder that cannot be read, or a draft that cannot be deleted, does not keep the application from starting.
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Warn(T("Log_DraftFailed", ex.Message)); }
            Editor.StartKeepingDrafts();
            return opened;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            UpdateToolsStatus();
            SetStatus(T("Status_LoadingCatalog"), true);
            await CatalogService.Instance.LoadAsync();
            UpdateCatalogStatus();
            SetStatus(null);

            string snap = App.Arg("--snapshot");
            if (!string.IsNullOrEmpty(snap)) { await SnapshotRunner.RunAsync(this, snap); return; }

            if (ConfigStore.LoadProblem is string unread) Toast(T("Main_SettingsNotRead", Path.GetFileName(AppPaths.ConfigFile), unread), "error");
            if (App.HasArg("--installed")) Toast(T("Install_Done"), "ok");
            if (App.Arg("--updated") is string from) Toast(T("Update_Done", AppInfo.Name, AppInfo.Version, from), "ok");
            if (SetupService.NeedsSetup && !App.HasArg("--no-setup")) await ShowSetupAsync(refresh: false);
            else if (!App.HasArg("--no-update")) _ = BackgroundChecksAsync();

            // The project that was double-clicked may be the one whose changes an earlier session did not get to save.
            if (App.FileArg is string file) { if (!await OfferDraftsAsync(file)) await OpenFileAsync(file); }
            else await OfferDraftsAsync();
            IsReady = true;
            await OpenRequestedAsync();
        }

        /// <summary>Quiet housekeeping after start: database, optional tools and new versions. Never interrupts the user.</summary>
        private async Task BackgroundChecksAsync()
        {
            try
            {
                if (CatalogService.Instance.NeedsUpdateCheck(ConfigStore.Current)) await UpdateCatalogAsync(userRequested: false);
                if (!ToolsService.HasIntuneWinAppUtil)
                {
                    await ToolsService.EnsureIntuneWinAppUtilAsync(CancellationToken.None);
                    UpdateToolsStatus();
                }
                await UpdateService.CheckAsync(false, CancellationToken.None);
                // The registration still there and accepting this computer (deleted in Entra ID shows up at once).
                await IntuneConnection.CheckAsync(CancellationToken.None);
                // Logged once for support: a restricted PowerShell explains failures of the local tests and of publishing.
                string mode = await Task.Run(() => PowerShellPolicy.LanguageMode);
                if (PowerShellPolicy.IsRestricted) Log.Warn(T("Log_PowerShellRestricted", mode));
            }
            // With the stack: a failure of these quiet checks is only ever seen in the log.
            catch (Exception ex) { Log.Warn(ex.ToString()); }
            StartUpdateTimer();
        }

        private DispatcherTimer _updateTimer;

        /// <summary>
        /// A window left open for days still hears of new versions and keeps a current database (winget changes the SHA256
        /// of installers whose address stays the same): every few hours the daily checks run again. Each one asks GitHub
        /// only when it is due (20 hours for the version, the days of Settings for the database) or failed last time.
        /// </summary>
        private void StartUpdateTimer()
        {
            if (_updateTimer != null) return;
            _updateTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromHours(4) };
            _updateTimer.Tick += async (s, e) =>
            {
                try
                {
                    if (CatalogService.Instance.NeedsUpdateCheck(ConfigStore.Current)) await UpdateCatalogAsync(userRequested: false);
                    await UpdateService.CheckAsync(false, CancellationToken.None);
                }
                catch (Exception ex) { Log.Warn(ex.ToString()); }
            };
            _updateTimer.Start();
        }

        // ------------------------------------------------------------------ navigation

        public void Navigate(string key)
        {
            var target = key switch { "catalog" => NavCatalog, "editor" => NavEditor, "packages" => NavPackages, "settings" => NavSettings, _ => NavHome };
            if (target.IsChecked == true) ShowPage(key); else target.IsChecked = true;
        }

        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string key) ShowPage(key);
        }

        private void ShowPage(string key)
        {
            if (Home == null) return;
            _pageKey = key;
            UserControl page = key switch { "catalog" => Catalog, "editor" => Editor, "packages" => Packages, "settings" => Settings, _ => Home };
            UpdateCaption();
            // Settings is a form: shown again while it is open (the Intune card of the sidebar, a link of Home), only its
            // information is refreshed. Coming back to it, the fields are read again except those typed and not saved yet.
            if (page == Settings && PageHost.Content == Settings) Settings.RefreshInfo();
            else if (page is IRefreshable r) r.Refresh();
            bool focusLeaves = PageHost.Content != page && PageHost.IsKeyboardFocusWithin;
            PageHost.Content = page;
            // The control that opened this page went away with the previous one: the keyboard goes on in the new page.
            if (focusLeaves)
                Dispatcher.BeginInvoke(new Action(() => { if (PageHost.Content == page && !IsModalOverlayOpen && !A11y.HasUsableFocus) FocusMainPane(); }), DispatcherPriority.Input);
            page.Opacity = 0;
            page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        }

        private void UpdateCaption()
        {
            string title = _pageKey switch
            {
                "catalog" => T("Nav_Catalog"),
                "editor" => T("Nav_Editor"),
                "packages" => T("Nav_Packages"),
                "settings" => T("Nav_Settings"),
                _ => T("Nav_Home")
            };
            CaptionText.Text = $"{title}  ·  {AppInfo.Name}";
        }

        // ------------------------------------------------------------------ language

        /// <summary>Changes the interface language now and remembers it ("auto" follows Windows).</summary>
        public void SetLanguage(string setting)
        {
            ConfigStore.Current.UiLanguage = setting;
            ConfigStore.Save();
            Loc.Instance.SetLanguage(Loc.Resolve(setting));
        }

        private void Lang_Checked(object sender, RoutedEventArgs e)
        {
            if (_syncingLanguage || !(sender is RadioButton rb) || !(rb.Tag is string code)) return;
            if (code != Loc.Instance.Language || ConfigStore.Current.UiLanguage != code) SetLanguage(code);
        }

        private void SyncLanguageToggles()
        {
            _syncingLanguage = true;
            bool pt = Loc.Instance.IsPortuguese;
            LangPt.IsChecked = pt; LangEn.IsChecked = !pt;
            SetupLangPt.IsChecked = pt; SetupLangEn.IsChecked = !pt;
            _syncingLanguage = false;
        }

        private void ApplyStaticTexts()
        {
            VersionText.Text = T("Main_Version", AppInfo.Version);
            if (!_statusBusy) SetLiveText(StatusLeft, T("Common_Ready"));
            UpdateMaximizeButton();
        }

        private void OnLanguageChanged()
        {
            SyncLanguageToggles();
            ApplyStaticTexts();
            UpdateCaption();
            UpdateToolsStatus();
            UpdateCatalogStatus(refreshPage: false);
            UpdateSidebarIntune();
            UpdateThemeButton();
            foreach (var item in _setupItems) item.RefreshTexts();
            if (!_setupRunning) SetupService.Inspect(_setupItems);
            UpdateSetupTexts();
            foreach (var view in new ILocalized[] { Home, Catalog, Editor, Packages, Settings }) view?.OnLanguageChanged();
        }

        // ------------------------------------------------------------------ status, notifications and busy overlay

        /// <summary>Status bar text; null means "Ready".</summary>
        public void SetStatus(string text, bool busy = false)
        {
            _statusBusy = busy && text != null;
            SetLiveText(StatusLeft, text ?? T("Common_Ready"));
            StatusDot.SetResourceReference(Shape.FillProperty, _statusBusy ? "Cyan" : "Success");
        }

        private static void SetLiveText(TextBlock target, string text)
        {
            if (target.Text == text) return;
            target.Text = text;
            Announce(target);
        }

        private static void Announce(TextBlock target)
        {
            if (AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
                FrameworkElementAutomationPeer.CreatePeerForElement(target)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        /// <summary>Progress on the button of the application in the taskbar (0 to 1); null clears it.</summary>
        public void SetTaskbarProgress(double? value)
        {
            TaskbarItemInfo ??= new System.Windows.Shell.TaskbarItemInfo();
            if (value is double v)
            {
                TaskbarItemInfo.ProgressState = System.Windows.Shell.TaskbarItemProgressState.Normal;
                TaskbarItemInfo.ProgressValue = Math.Clamp(v, 0, 1);
            }
            else TaskbarItemInfo.ProgressState = System.Windows.Shell.TaskbarItemProgressState.None;
        }

        public void UpdateToolsStatus()
        {
            string psadt = ToolsService.PsadtVersion is string v ? $"PSAppDeployToolkit {v}" : T("Status_PsadtMissing");
            string iw = ToolsService.HasIntuneWinAppUtil ? "IntuneWinAppUtil ✓" : T("Status_IwauMissing");
            string mode = AppPaths.IsInstalledCopy ? T("Status_Installed") : AppPaths.IsPortable ? T("Status_Portable") : T("Status_UserData");
            StatusRight.Text = $"{psadt}   ·   {iw}   ·   {mode}";
        }

        public void UpdateCatalogStatus(bool refreshPage = true)
        {
            var c = CatalogService.Instance;
            if (c.IsLoaded)
            {
                CatalogCount.Text = T("Main_AppsCount", c.Apps.Count.ToString("N0", Loc.Instance.Culture));
                if (!_catalogUpdating)
                    CatalogDate.Text = c.Generated.HasValue ? T("Main_DataFrom", c.Generated.Value.ToLocalTime().ToString("g", Loc.Instance.Culture)) : "";
            }
            else
            {
                CatalogCount.Text = "—";
                if (!_catalogUpdating) CatalogDate.Text = T("Main_NotDownloaded");
            }
            // Settings is a form: reloading it would throw away what the user typed and did not save yet.
            if (refreshPage && PageHost.Content == Settings) Settings.RefreshInfo();
            else if (refreshPage && PageHost.Content is IRefreshable r && PageHost.Content != Editor) r.Refresh();
        }

        public void Toast(string text, string kind = "info")
        {
            var (soft, strong, glyph) = kind switch
            {
                "ok" => ("SuccessSoft", "Success", "\uE73E"),
                "warn" => ("WarningSoft", "Warning", "\uE7BA"),
                "error" => ("DangerSoft", "Danger", "\uE783"),
                _ => ("BrandSoft", "BrandText", "\uE946")
            };
            var border = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 11, 16, 11),
                Margin = new Thickness(0, 8, 0, 0),
                Cursor = Cursors.Hand,
                ToolTip = T("Main_ToastDismiss")
            };
            border.SetResourceReference(Border.BackgroundProperty, "CardBg");
            border.SetResourceReference(Border.BorderBrushProperty, "Line");
            border.SetResourceReference(EffectProperty, "PopShadow");
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var tile = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(9), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 12, 0) };
            tile.SetResourceReference(Border.BackgroundProperty, soft);
            var icon = new TextBlock { Text = glyph, FontFamily = Ui.Font("IconFont"), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            icon.SetResourceReference(TextBlock.ForegroundProperty, strong);
            tile.Child = icon;
            var message = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
            AutomationProperties.SetLiveSetting(message, kind is "error" or "warn" ? AutomationLiveSetting.Assertive : AutomationLiveSetting.Polite);
            message.SetResourceReference(TextBlock.ForegroundProperty, "Ink");
            Grid.SetColumn(message, 1);
            grid.Children.Add(tile);
            grid.Children.Add(message);
            border.Child = grid;
            ToastHost.Children.Add(border);
            Dispatcher.BeginInvoke(new Action(() => Announce(message)), DispatcherPriority.Loaded);
            border.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(kind == "error" ? 9 : kind == "warn" ? 7 : 5) };
            void Dismiss()
            {
                timer.Stop();
                var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300));
                fade.Completed += (s2, e2) => ToastHost.Children.Remove(border);
                border.BeginAnimation(OpacityProperty, fade);
            }
            timer.Tick += (s, e) => Dismiss();
            border.MouseLeftButtonUp += (s, e) => Dismiss();
            timer.Start();
        }

        public void ClearToasts() => ToastHost.Children.Clear();

        public CancellationToken ShowBusy(string title, string text, bool cancellable = true)
        {
            _busyCts?.Dispose();
            _busyCts = new CancellationTokenSource();
            BusyTitle.Text = title;
            SetLiveText(BusyText, text);
            BusyProgress.IsIndeterminate = true;
            SetBusyPercent(null);
            BusyCancel.Visibility = cancellable ? Visibility.Visible : Visibility.Collapsed;
            BusyOverlay.Visibility = Visibility.Visible;
            UpdateModalState();
            return _busyCts.Token;
        }

        public void BusyProgressReport(long read, long? total)
        {
            var culture = Loc.Instance.Culture;
            string done = (read / 1048576d).ToString("N1", culture);
            if (total.HasValue && total.Value > 0)
            {
                BusyProgress.IsIndeterminate = false;
                BusyProgress.Value = read * 100.0 / total.Value;
                BusyText.Text = T("Busy_Progress", done, (total.Value / 1048576d).ToString("N1", culture));
                SetBusyPercent(BusyProgress.Value);
            }
            else
            {
                BusyText.Text = done + " MB";
                SetBusyPercent(null);
                // The size is not known: said every 10 MB.
                if (read / 10485760 != _busyAnnouncedSize) { _busyAnnouncedSize = read / 10485760; Announce(BusyText); }
            }
        }

        public void HideBusy() { BusyOverlay.Visibility = Visibility.Collapsed; UpdateModalState(); }

        /// <summary>Text under the title of the busy overlay; <paramref name="indeterminate"/> restarts the moving bar.</summary>
        public void BusyStatus(string text, bool indeterminate = true)
        {
            SetLiveText(BusyText, text);
            if (indeterminate)
            {
                BusyProgress.IsIndeterminate = true;
                SetBusyPercent(null);
            }
        }

        public void BusyPercent(int percent)
        {
            BusyProgress.IsIndeterminate = false;
            BusyProgress.Value = Math.Clamp(percent, 0, 100);
            SetBusyPercent(BusyProgress.Value);
        }

        private long _busyMeasuredSince;
        private bool _busyMeasured;
        private int _busyAnnounced;
        private long _busyAnnouncedSize;

        /// <summary>
        /// "47%" beside the bar and the time left at the pace so far, counted from the first measure of the step; null hides
        /// them (a step that does not say how far it is).
        /// </summary>
        private void SetBusyPercent(double? percent)
        {
            if (percent is not double p)
            {
                _busyMeasured = false;
                BusyPercentText.Visibility = BusyEta.Visibility = Visibility.Collapsed;
                return;
            }
            if (!_busyMeasured)
            {
                _busyMeasured = true;
                _busyAnnounced = 0;
                _busyMeasuredSince = System.Diagnostics.Stopwatch.GetTimestamp();
            }
            p = Math.Clamp(p, 0, 100);
            BusyPercentText.Text = Math.Floor(p).ToString("0", Loc.Instance.Culture) + "%";
            BusyPercentText.Visibility = Visibility.Visible;
            // Screen readers hear every tenth percent, not each step of the bar.
            if ((int)p / 10 != _busyAnnounced) { _busyAnnounced = (int)p / 10; Announce(BusyPercentText); }
            var left = Core.BatchItem.Estimate(System.Diagnostics.Stopwatch.GetElapsedTime(_busyMeasuredSince), p);
            BusyEta.Text = left is TimeSpan t ? T("Busy_Eta", Core.BuildProgress.Duration(t)) : "";
            BusyEta.Visibility = left.HasValue ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BusyCancel_Click(object sender, RoutedEventArgs e) => _busyCts?.Cancel();

        // ------------------------------------------------------------------ first run / dependencies

        /// <summary>Shows the setup screen and downloads what is missing. Completes when the user closes the screen.</summary>
        public async Task ShowSetupAsync(bool refresh)
        {
            if (_setupRunning) return;
            _setupClosed = new TaskCompletionSource<bool>();
            SetupOverlay.Visibility = Visibility.Visible;
            UpdateModalState();
            await RunSetupAsync(refresh);
            await _setupClosed.Task;
        }

        private async Task RunSetupAsync(bool refresh)
        {
            _setupRunning = true;
            _setupResult = null;
            UpdateSetupTexts();
            bool ok = false;
            try { ok = await SetupService.RunAsync(_setupItems, refresh, CancellationToken.None); }
            catch (Exception ex) { Log.Warn(ex.Message); }
            _setupRunning = false;
            _setupResult = ok;
            UpdateToolsStatus();
            UpdateCatalogStatus();
            UpdateSetupTexts();
        }

        private void UpdateSetupTexts()
        {
            bool running = _setupResult == null;
            bool allOk = _setupItems.All(i => i.State == SetupState.Ok);
            SetupContinue.IsEnabled = !running;
            SetupContinue.Content = running ? T("Setup_Preparing") : _setupResult == true ? T("Setup_Start") : T("Setup_ContinueAnyway");
            SetupRetry.Visibility = !running && !allOk ? Visibility.Visible : Visibility.Collapsed;
            SetupInstall.Visibility = !running && AppPaths.IsPortable && !AppPaths.IsInstalledCopy && !InstallService.IsInstalled
                && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("J365_INTUNEPSAPP_DATA")) ? Visibility.Visible : Visibility.Collapsed;
            SetLiveText(SetupNote, running ? T("Setup_Working") : allOk ? T("Setup_Done") : _setupResult == true ? T("Setup_DoneWithWarnings") : T("Setup_Failed"));
        }

        public bool IsSetupRunning => _setupRunning;

        private void SetupContinue_Click(object sender, RoutedEventArgs e) => CloseSetup();

        public void CloseSetup()
        {
            SetupOverlay.Visibility = Visibility.Collapsed;
            UpdateModalState();
            _setupClosed?.TrySetResult(true);
            if (PageHost.Content is IRefreshable r) r.Refresh();
            if (!App.HasArg("--no-update"))
            {
                _ = UpdateService.CheckAsync(false, CancellationToken.None);
                StartUpdateTimer();
            }
        }

        private async void SetupRetry_Click(object sender, RoutedEventArgs e)
        {
            if (!_setupRunning) await RunSetupAsync(refresh: false);
        }

        private void SetupInstall_Click(object sender, RoutedEventArgs e) => InstallForUser(desktopShortcut: false);

        /// <summary>
        /// Installs (or updates) the per-user copy and restarts from it. When the installed copy is open it is asked to
        /// close first (it may be building a package); if it stays open it keeps running the old version until closed.
        /// </summary>
        public void InstallForUser(bool desktopShortcut)
        {
            // This copy closes when the installed one starts: a running build and unsaved changes are settled first.
            if (!ConfirmClosing()) return;
            try
            {
                var running = AppUpdater.RunningCopies(InstallService.InstalledExe);
                if (running.Count > 0)
                {
                    if (!Ui.Confirm(T("Install_RunningPrompt", InstallService.InstalledVersion ?? "?"), T("Install_CloseAndUpdate"), T("Common_Cancel"))) return;
                    foreach (var p in running)
                    {
                        try { p.CloseMainWindow(); if (!p.WaitForExit(15000)) Log.Warn(T("Install_StillRunning")); }
                        catch { }
                        finally { p.Dispose(); }
                    }
                }
                ConfigStore.Save();
                string exe = InstallService.Install(desktopShortcut);
                Process.Start(new ProcessStartInfo(exe, "--installed") { UseShellExecute = true });
                CloseApplication();
            }
            catch (Exception ex) { Ui.Error(ex.Message); }
        }

        // ------------------------------------------------------------------ application update

        private bool _updating;

        /// <summary>
        /// Updates the application with it open: finds the latest release, asks, downloads it with progress (it can be
        /// cancelled), checks it and restarts in the new version. Packages, settings, the database and tools are kept.
        /// </summary>
        public async Task UpdateAppAsync()
        {
            if (_updating) return;
            if (Editor != null && Editor.IsBuilding) { Ui.Warn(T("Update_WaitBuild")); return; }
            string target = AppPaths.ExePath;
            if (!AppUpdater.CanUpdateInPlace)
            {
                if (Ui.Confirm(T("Update_ReadOnly", Path.GetDirectoryName(target)), T("Notice_AppUpdateButton"), T("Common_Close"))) OpenUrl(AppInfo.ReleasesUrl);
                return;
            }
            _updating = true;
            try
            {
                var ct = ShowBusy(T("Update_Title"), T("Update_Checking"));
                var release = await AppUpdater.GetLatestAsync(ct);
                ConfigStore.Current.LatestAppVersion = release.Version;
                if (VersionUtil.Compare(release.Version, AppInfo.Version) <= 0) { HideBusy(); Toast(T("Update_UpToDate", AppInfo.Version), "ok"); return; }
                // Read from the files of the release (not the API): the size comes from the download server.
                release.ZipSize = await AppUpdater.ZipSizeAsync(release, ct);
                HideBusy();
                string size = release.ZipSize > 0 ? (release.ZipSize / 1048576d).ToString("N0", Loc.Instance.Culture) + " MB" : "?";
                if (!Ui.Confirm(T("Update_Confirm", AppInfo.Name, AppInfo.Version, release.Version, size), T("Update_Now"), T("Common_Cancel"))) return;
                // The application restarts at the end: unsaved changes are settled now, while the update can still be cancelled.
                if (!ConfirmClosing("Update_WaitBuild")) return;

                ct = ShowBusy(T("Update_DownloadingTitle", release.Version), T("Update_Starting"));
                SetStatus(T("Update_DownloadingTitle", release.Version), true);
                var progress = new Progress<(long, long?)>(p => BusyProgressReport(p.Item1, p.Item2));
                var (newExe, zip) = await AppUpdater.DownloadAsync(release, target, progress, ct);

                ShowBusy(T("Update_Installing", release.Version), T("Update_Restarting"), cancellable: false);
                string previous = AppInfo.Version;
                ConfigStore.Save();
                await Task.Run(() =>
                {
                    AppUpdater.Replace(newExe, target);
                    AppUpdater.RefreshCompanionFiles(zip, Path.GetDirectoryName(target));
                });
                if (AppPaths.IsInstalledCopy) InstallService.SetRegisteredVersion(release.Version);
                Log.Ok(T("Log_Updated", previous, release.Version));
                try { AppUpdater.Restart(target, previous); }
                catch (Exception ex)
                {
                    // The new version is in place; only the restart failed: the user opens it again.
                    HideBusy();
                    Ui.Info(T("Update_RestartManually", release.Version, ex.Message));
                }
                CloseApplication();
            }
            catch (OperationCanceledException)
            {
                HideBusy();
                Toast(T("Update_Cancelled"), "info");
            }
            catch (Exception ex)
            {
                HideBusy();
                Log.Error(T("Log_UpdateFailed", ex.Message));
                if (Ui.Confirm(T("Update_Failed", ex.Message), T("Notice_AppUpdateButton"), T("Common_Close"))) OpenUrl(AppInfo.ReleasesUrl);
            }
            finally
            {
                _updating = false;
                SetStatus(null);
            }
        }

        // ------------------------------------------------------------------ application database

        public async Task UpdateCatalogAsync(bool userRequested, bool force = false)
        {
            if (_catalogUpdating) return;
            _catalogUpdating = true;
            BtnCatalogUpdate.IsEnabled = false;
            CatalogDate.Text = T("Main_Checking");
            SetStatus(T("Status_UpdatingCatalog"), true);
            try
            {
                var progress = new Progress<(long, long?)>(p =>
                {
                    if (p.Item2.HasValue && p.Item2 > 0) CatalogDate.Text = T("Main_Downloading", p.Item1 * 100 / p.Item2.Value);
                });
                bool updated = await CatalogService.Instance.UpdateAsync(ConfigStore.Current.CatalogUrl, progress, CancellationToken.None, force);
                if (userRequested)
                    Toast(updated ? T("Main_CatalogUpdated", CatalogService.Instance.Apps.Count.ToString("N0", Loc.Instance.Culture)) : T("Main_CatalogCurrent"), "ok");
            }
            catch (Exception ex)
            {
                Log.Warn(T("Log_CatalogUpdateFailed", ex.Message));
                if (userRequested || !CatalogService.Instance.IsLoaded)
                    Toast(CatalogService.Instance.IsLoaded ? T("Main_CatalogFailedLocal") : T("Main_CatalogFailedNone"), "warn");
            }
            finally
            {
                _catalogUpdating = false;
                BtnCatalogUpdate.IsEnabled = true;
                UpdateCatalogStatus();
                SetStatus(null);
            }
        }

        private async void CatalogUpdate_Click(object sender, RoutedEventArgs e) => await UpdateCatalogAsync(userRequested: true);

        public static void OpenUrl(string url) => Ui.OpenPath(url);

        private void Blog_Click(object sender, RoutedEventArgs e) => OpenUrl(AppInfo.BlogUrl);
        private void Repo_Click(object sender, RoutedEventArgs e) => OpenUrl(AppInfo.RepoUrl);
        private void Author_Click(object sender, RoutedEventArgs e) => OpenUrl(AppInfo.AuthorLinkedIn);
        private void Psadt_Click(object sender, RoutedEventArgs e) => OpenUrl(AppInfo.PsadtUrl);

        // ------------------------------------------------------------------ window

        private void Min_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void Max_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        private void ApplyMaximizedFix()
        {
            Root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
            UpdateMaximizeButton();
        }

        private void UpdateMaximizeButton()
        {
            bool maximized = WindowState == WindowState.Maximized;
            BtnMax.Content = maximized ? "\uE923" : "\uE922";
            BtnMax.ToolTip = maximized ? T("Main_Restore") : T("Main_Maximize");
            AutomationProperties.SetName(BtnMax, (string)BtnMax.ToolTip);
        }

        private bool _closingWithoutQuestions, _keepDraft;

        /// <summary>The window is about to be closed by something other than the person: no question, and the open package waits for the next start.</summary>
        internal void CloseKeepingDraft()
        {
            Editor?.KeepDraftNow();
            _closingWithoutQuestions = _keepDraft = true;
        }

        /// <summary>
        /// Windows wants to end the session. True: the window may close. False: something runs that would be cut in the
        /// middle; Windows shows what, and the person decides. The open package is on the disk in both cases.
        /// </summary>
        internal bool EndSession()
        {
            if (LongWork.Current is not string work) { CloseKeepingDraft(); return true; }
            Editor?.KeepDraftNow();
            IntPtr window = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (window != IntPtr.Zero && NativeMethods.ShutdownBlockReasonCreate(window, T("Main_SessionWaits", work)))
            {
                void Done()
                {
                    LongWork.Ended -= Done;
                    Dispatcher.BeginInvoke(new Action(() => NativeMethods.ShutdownBlockReasonDestroy(window)));
                }
                LongWork.Ended += Done;
            }
            return false;
        }

        /// <summary>
        /// Before a step that closes the application by itself (update, installation for the user, uninstall of this
        /// copy): a package being built is waited for, and changes to the open package are not lost without a question.
        /// True when the step may go on.
        /// </summary>
        public bool ConfirmClosing(string buildingMessageKey = "Main_WaitBuild")
        {
            if (Editor == null) return true;
            if (Editor.IsBuilding) { Ui.Warn(T(buildingMessageKey)); return false; }
            return ConfirmLosses();
        }

        /// <summary>What closing now would lose, asked one at a time. True when it may be lost, or there is nothing.</summary>
        private bool ConfirmLosses()
        {
            if (App.HasArg("--snapshot")) return true;
            static bool Accepted(string question) => Ui.Confirm(question, T("Main_ExitAnyway"), T("Common_Cancel"), danger: true);
            // The package being generated has its own question; this one is for a publication or a batch.
            return (Editor.IsBuilding || LongWork.Current is not string work || Accepted(T("Main_ConfirmExitWork", work)))
                // Changes to the open package that were neither saved nor generated.
                && (Editor.IsBuilding || !Editor.HasUnsavedChanges || Accepted(T("Main_ConfirmExitUnsaved")))
                && (Settings?.HasUnsavedChanges != true || Accepted(T("Main_ConfirmExitSettings")));
        }

        /// <summary>Closes the application after <see cref="ConfirmClosing"/>: nothing more is asked, the window placement is saved.</summary>
        public void CloseApplication()
        {
            _closingWithoutQuestions = true;
            Application.Current.Shutdown();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            // An update, an installation or an uninstall asked already (ConfirmClosing); at this point it cannot be cancelled.
            if (!_closingWithoutQuestions)
            {
                if (Editor != null && Editor.IsBuilding && !Ui.Confirm(T("Main_ConfirmExitBuilding"), danger: true)) { e.Cancel = true; return; }
                if (Editor != null && !ConfirmLosses()) { e.Cancel = true; return; }
            }
            // Closed by the person: what was not saved was given up. Nobody asked about the changes of a package that was being
            // generated: they wait for the next start.
            if (Editor?.IsBuilding == true) Editor.KeepDraftNow();
            else if (!_keepDraft) Editor?.GiveUpDraft();
            SavePlacement();
            base.OnClosing(e);
        }

        // ------------------------------------------------------------------ size and responsive layout

        /// <summary>Window width (DIPs) under which the sidebar shows icons only.</summary>
        public const double CompactSidebarBelow = 1180;
        /// <summary>Window height (DIPs) under which the database card of the sidebar gives its room to the navigation.</summary>
        public const double ShortSidebarBelow = 760;

        private bool? _compactSidebar;

        /// <summary>
        /// First size of the window: the one of the last session, never larger than the work area of the screen. Where the
        /// default size does not fit (small notebooks, 125-150 % scaling, remote sessions) the window starts maximized.
        /// </summary>
        private void ApplyInitialPlacement()
        {
            if (App.HasArg("--snapshot"))
            {
                // Capture mode: "--snapshot-size 1024x640" renders the pages at that window size (responsive checks).
                var m = System.Text.RegularExpressions.Regex.Match(App.Arg("--snapshot-size") ?? "", @"^(\d{3,4})x(\d{3,4})$");
                if (m.Success) { Width = Math.Max(MinWidth, int.Parse(m.Groups[1].Value)); Height = Math.Max(MinHeight, int.Parse(m.Groups[2].Value)); }
                return;
            }
            var area = SystemParameters.WorkArea;
            var c = ConfigStore.Current;
            MinWidth = Math.Min(MinWidth, area.Width);
            MinHeight = Math.Min(MinHeight, area.Height);
            if (c.WindowWidth >= MinWidth && c.WindowHeight >= MinHeight) { Width = c.WindowWidth; Height = c.WindowHeight; }
            bool fits = Width <= area.Width - 16 && Height <= area.Height - 16;
            if (!fits)
            {
                Width = Math.Max(MinWidth, Math.Min(Width, area.Width - 16));
                Height = Math.Max(MinHeight, Math.Min(Height, area.Height - 16));
            }
            if (c.WindowMaximized || !fits) WindowState = WindowState.Maximized;
        }

        private void SavePlacement()
        {
            if (App.HasArg("--snapshot")) return;
            var c = ConfigStore.Current;
            c.WindowMaximized = WindowState == WindowState.Maximized;
            var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
            if (!bounds.IsEmpty && bounds.Width >= MinWidth && bounds.Height >= MinHeight)
            {
                c.WindowWidth = Math.Round(bounds.Width);
                c.WindowHeight = Math.Round(bounds.Height);
            }
            ConfigStore.Save();
        }

        /// <summary>
        /// Narrow window: the sidebar keeps only its icons (64 px instead of 256). Short window: the database card is hidden.
        /// Everything hidden here is also available on the Home and Settings pages.
        /// </summary>
        private void ApplyResponsiveLayout()
        {
            if (ActualWidth <= 0) return;
            bool compact = ActualWidth < CompactSidebarBelow;
            if (_compactSidebar != compact)
            {
                _compactSidebar = compact;
                var hidden = compact ? Visibility.Collapsed : Visibility.Visible;
                SidebarColumn.Width = new GridLength(compact ? 64 : 256);
                SidebarPanel.Margin = compact ? new Thickness(10, 14, 10, 14) : new Thickness(16, 14, 16, 14);
                BrandPanel.Margin = compact ? new Thickness(0, 0, 0, 18) : new Thickness(4, 0, 0, 22);
                BrandIcon.Width = BrandIcon.Height = 44;
                BrandIcon.Margin = compact ? new Thickness(0) : new Thickness(0, 0, 12, 0);
                BrandText.Visibility = MenuLabel.Visibility = SidebarFooter.Visibility = hidden;
                foreach (var item in NavPanel.Children.OfType<RadioButton>())
                {
                    if (!(item.Content is StackPanel sp) || sp.Children.Count != 2 || !(sp.Children[0] is TextBlock icon) || !(sp.Children[1] is TextBlock label)) continue;
                    icon.Margin = compact ? new Thickness(0) : new Thickness(0, 0, 14, 0);
                    label.Visibility = hidden;
                    // The label becomes the tooltip (bound, so it follows the interface language).
                    if (compact) item.SetBinding(ToolTipProperty, new System.Windows.Data.Binding(nameof(TextBlock.Text)) { Source = label });
                    else System.Windows.Data.BindingOperations.ClearBinding(item, ToolTipProperty);
                }
            }
            DatabaseCard.Visibility = ActualHeight < ShortSidebarBelow ? Visibility.Collapsed : Visibility.Visible;
            // The global search needs room next to the page title and the window buttons.
            SearchBox.Visibility = ActualWidth - SidebarColumn.Width.Value < 760 ? Visibility.Collapsed : Visibility.Visible;
        }

        public static BitmapImage LoadBitmap(string path, int decodeWidth = 0)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                if (decodeWidth > 0) bi.DecodePixelWidth = decodeWidth;
                bi.UriSource = new Uri(path);
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch { return null; }
        }
    }

    /// <summary>Pages that reload their data when shown.</summary>
    public interface IRefreshable
    {
        void Refresh();
    }

    /// <summary>Pages with texts built in code: called after the interface language changes.</summary>
    public interface ILocalized
    {
        void OnLanguageChanged();
    }
}
