using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Views
{
    /// <summary>
    /// Packages several applications of the database with the same settings (company, silent or with notification)
    /// and, when asked, publishes each package to Intune with the same assignment: a deploy of several
    /// applications at once. Each one is downloaded, checked, analysed and built as the editor does; the list shows how
    /// far each got, and a skipped one opens in the editor. The same window updates packages already made
    /// (<see cref="PackageUpdater"/>): there each one keeps its own settings, and only the publication is chosen.
    /// </summary>
    public partial class BatchWindow : DialogWindow, ILocalized
    {
        private readonly ObservableCollection<BatchItem> _items;
        private CancellationTokenSource _cts;
        private bool _running, _closeWhenDone;
        /// <summary>
        /// Between the click on Start and the batch itself: the sign-in in the browser (up to 5 minutes) and the
        /// confirmation. A second click then would start a second batch over the same items.
        /// </summary>
        private bool _preparing, _closed;
        private CancellationTokenSource _signInCts;
        /// <summary>The choices of the last run that decide what is left out (see <see cref="Pending"/>); null before it.</summary>
        private string _ranWith;
        /// <summary>Every application comes from the Microsoft Store: nothing to build, the window publishes them.</summary>
        private readonly bool _storeOnly;
        /// <summary>The items are new versions of packages already made.</summary>
        private readonly bool _updating;
        /// <summary>
        /// The choices the window started with (the company defaults and the loaded kit). Those with no control here are kept,
        /// so the run and a saved kit keep them.
        /// </summary>
        private readonly BatchOptions _start;
        private readonly AssignmentFields _fields = new AssignmentFields();

        /// <summary>Applications whose package was generated (and published, when asked): the catalog takes them out of its selection.</summary>
        public IReadOnlyList<CatalogApp> Built => _items.Where(i => i.Succeeded).Select(i => i.App).ToList();

        /// <summary>A skipped or failed application the user chose to finish in the editor (the window closed for it).</summary>
        public BatchItem OpenInEditor { get; private set; }

        public BatchWindow(IEnumerable<CatalogApp> apps, BatchManifest preset = null) : this(BatchPackager.Plan(apps, ConfigStore.Current), preset, updating: false) { }

        /// <summary>The new versions of these packages (those that have one).</summary>
        public BatchWindow(IEnumerable<PackageHistoryItem> packages) : this(PackageUpdater.Plan(packages, ConfigStore.Current), null, updating: true) { }

        internal BatchWindow(IEnumerable<BatchItem> items, BatchManifest preset, bool updating)
        {
            InitializeComponent();
            var cfg = ConfigStore.Current;
            _items = new ObservableCollection<BatchItem>(items);
            Items.ItemsSource = _items;
            _storeOnly = _items.Count > 0 && _items.All(i => i.App?.IsStore == true);
            _updating = updating;
            SharedPanel.Visibility = BtnSaveKit.Visibility = updating ? Visibility.Collapsed : Visibility.Visible;
            KeptPanel.Visibility = updating ? Visibility.Visible : Visibility.Collapsed;

            var o = _start = BatchOptions.FromConfig(cfg);
            o.Apply(preset);
            TxtCompany.Text = o.CompanyName;
            TxtOwner.Text = o.Owner ?? "";
            Ui.BindGroupPresets(TxtGroup);
            SelectTag(CmbMode, o.DeployMode);
            SelectTag(CmbExisting, o.ExistingVersions ?? Core.ExistingVersions.Of(cfg));
            ChkReinstall.IsChecked = o.ForceReinstall;
            ChkUpdateOnly.IsChecked = o.UpdateOnly;
            SelectTag(CmbIfExists, o.IfExists);
            // The publication of the kit: an assignment that is not in the list (uninstall ones) joins it, never becomes another.
            string assign = o.AssignIntent == "none" ? "none|AllUsers" : o.AssignIntent + "|" + o.AssignTo;
            if (!CmbAssign.Items.OfType<ComboBoxItem>().Any(i => (string)i.Tag == assign))
                CmbAssign.Items.Add(new ComboBoxItem { Tag = assign, Content = PublishTexts.AssignmentLabel(new PublishOptions { AssignIntent = o.AssignIntent, AssignTo = o.AssignTo }).TrimEnd(':', ' ') });
            SelectTag(CmbAssign, assign);
            TxtGroup.Text = o.GroupId;
            DetailsPanel.Children.Add(_fields.Times);
            DetailsPanel.Children.Add(_fields.Devices);
            _fields.Show(o);
            _fields.Changed += UpdateButtons;
            CmbIfExists.SelectionChanged += (s, e) => { UpdateDetails(); UpdateButtons(); };
            if (o.Publish) ChkPublish.IsChecked = true;
            if (_storeOnly)
            {
                ChkPublish.IsChecked = true;
                ChkPublish.IsEnabled = false;
            }

            Closing += OnClosing;
            Loc.Instance.LanguageChanged += OnLanguageChanged;
            IntuneConnection.Changed += OnConnectionChanged;
            Closed += (s, e) =>
            {
                _closed = true;
                _signInCts?.Cancel();
                Loc.Instance.LanguageChanged -= OnLanguageChanged;
                IntuneConnection.Changed -= OnConnectionChanged;
            };
            OnLanguageChanged();
        }

        private void OnConnectionChanged() => Dispatcher.BeginInvoke(new Action(UpdatePublish));

        public void OnLanguageChanged()
        {
            _fields.Translate();
            SettingsView.RefreshSelection(CmbExisting, CmbMode, CmbIfExists, CmbAssign, _fields.FilterMode);
            Title = T(_updating ? "PkgUpdate_Title" : "Batch_Title");
            Intro.Text = T(_updating ? "PkgUpdate_Intro" : "Batch_Intro");
            PublishHint.Text = T(_updating ? "PkgUpdate_PublishHint" : "Batch_PublishHint");
            UpdateHeading();
            foreach (var i in _items) i.Changed();
            UpdateHints();
            UpdatePublish();
            UpdateButtons();
        }

        private void UpdateHeading() => Heading.Text = Loc.Count(_updating ? "PkgUpdate_Heading" : _storeOnly ? "Batch_HeadingStore" : "Batch_Heading", _items.Count);

        private static void SelectTag(ComboBox c, string tag)
        {
            foreach (ComboBoxItem it in c.Items) if (string.Equals(it.Tag as string ?? "", tag ?? "", StringComparison.OrdinalIgnoreCase)) { c.SelectedItem = it; return; }
            c.SelectedIndex = 0;
        }

        private static string TagOf(ComboBox c) => (c.SelectedItem as ComboBoxItem)?.Tag as string ?? "";

        private void Existing_Changed(object sender, SelectionChangedEventArgs e) { if (IsLoaded) { UpdateExistingHint(); UpdateButtons(); } }

        private void Reinstall_Click(object sender, RoutedEventArgs e) => UpdateExistingHint();

        /// <summary>What every package does with the copies already installed, and the applications the database protects.</summary>
        private void UpdateExistingHint()
        {
            if (ExistingHint == null) return;
            string choice = TagOf(CmbExisting);
            ExistingHint.Text = choice switch
            {
                Core.ExistingVersions.RemoveAll => T("Batch_ExistingHintRemoveAll"),
                Core.ExistingVersions.KeepNewer => T("Batch_ExistingHintKeepNewer"),
                _ => T("Ed_ExistingFlowOff")
            } + (ConfigStore.Current.InstallIfRemovalFails ? " " + T("Batch_ExistingFailOver") : choice != Core.ExistingVersions.InstallOver ? " " + T("Batch_ExistingFailStops") : "");
            if (ReinstallHint != null) ReinstallHint.Text = T(ChkReinstall.IsChecked == true ? "Batch_ReinstallOn" : "Batch_ReinstallHint");
        }

        /// <summary>An application of the Store left out for this choice may be tried again without it.</summary>
        private void UpdateOnly_Click(object sender, RoutedEventArgs e) => UpdateButtons();

        private void Mode_Changed(object sender, SelectionChangedEventArgs e) { if (IsLoaded) UpdateHints(); }

        private void Publish_Changed(object sender, RoutedEventArgs e) { UpdatePublish(); UpdateButtons(); }

        private void Assign_Changed(object sender, SelectionChangedEventArgs e) { if (IsLoaded) { UpdatePublish(); UpdateButtons(); } }

        private void UpdateHints()
        {
            if (ModeHint == null) return;
            var probe = new PackageSettings { DeployMode = TagOf(CmbMode) };
            ModeHint.Text = T(ScriptGenerator.IsSilent(probe) ? "Ed_ModeHintSilent" : "Ed_ModeHintNotify")
                + " " + T("Ed_NotifyEffective", EditorView.NotifyLabel(PackageBuilder.IntuneNotifications(probe)));
            var cfg = ConfigStore.Current;
            DefaultsHint.Text = T("Batch_DefaultsHint", string.IsNullOrWhiteSpace(cfg.AccentColor) ? "—" : cfg.AccentColor, cfg.DialogStyle, cfg.OutputFolder)
                + (_start.MaxInstallMinutes > 0 ? " " + T("Batch_KitTime", _start.MaxInstallMinutes) : "")
                + (_start.MinimumFreeDiskMB > 0 ? " " + T("Batch_KitDisk", _start.MinimumFreeDiskMB) : "");
            ListTitle.Text = T("Batch_ListTitle", _items.Count);
            UpdateExistingHint();
        }

        /// <summary>The publication: the connection it will use, or what to do first; the group only for a group assignment.</summary>
        private void UpdatePublish()
        {
            if (PublishPanel == null) return;
            bool publish = ChkPublish.IsChecked == true;
            PublishPanel.Visibility = publish ? Visibility.Visible : Visibility.Collapsed;
            GroupPanel.Visibility = publish && TagOf(CmbAssign).EndsWith("|Group", StringComparison.Ordinal) ? Visibility.Visible : Visibility.Collapsed;
            UpdateDetails();
            bool ready = IntuneConnection.IsSignedIn && !IntuneConnection.NeedsSetup;
            PublishConnection.Text = !ready ? T("Batch_PublishNotConnected")
                : IntuneSubscription.Blocks ? T("Ed_PublishCalloutNoPlan", IntuneConnection.Account, IntuneConnection.TenantLabel)
                : T("Batch_PublishConnection", IntuneConnection.Account, IntuneConnection.TenantLabel);
            // Applications of the Store are only published: without the publication they would be skipped.
            int store = _items.Count(i => i.App?.IsStore == true);
            if (!publish && store > 0) PublishConnection.Text = T("Batch_StoreNeedsPublishHint", store) + " " + PublishConnection.Text;
            PublishConnection.SetResourceReference(TextBlock.ForegroundProperty, ready && !IntuneSubscription.Blocks && (publish || store == 0) ? "Muted" : "Warning");
        }

        /// <summary>The fields of the assignment follow its kind and what is done with an app that already exists.</summary>
        private void UpdateDetails() => _fields.For(TagOf(CmbAssign).Split('|')[0], TagOf(CmbIfExists) == "Supersede");

        private static string Deciding(BatchOptions o)
            => $"{o.Publish}|{o.IfExists}|{o.ExistingVersions}|{o.UpdateOnly}|{o.AssignIntent == "uninstall"}|{o.AvailableTime.Length > 0}";

        /// <summary>
        /// The applications a run would try now. One that was left out is tried again only after a choice that may change the
        /// answer: the publication, for an application of the Store, or what is done with the installed versions.
        /// </summary>
        private List<BatchItem> Pending()
        {
            bool changed = _ranWith != null && _ranWith != Deciding(Options());
            return _items.Where(i => !i.Succeeded && (i.State != BatchState.Skipped || changed)).ToList();
        }

        private void UpdateButtons()
        {
            int pending = Pending().Count(i => i.Installer != null);
            bool publish = ChkPublish.IsChecked == true;
            BtnStart.Content = _running ? T("Batch_Running")
                : _items.Any(i => i.IsFinished) && pending > 0 ? Loc.Count("Batch_Retry", pending)
                : _storeOnly ? Loc.Count("Batch_StartStore", pending)
                : Loc.Count((_updating ? "PkgUpdate_Start" : "Batch_Start") + (publish ? "Publish" : ""), pending);
            BtnStart.IsEnabled = !_running && !_preparing && pending > 0;
            BtnClose.Content = _running ? T("Common_Cancel") : T("Common_Close");
            // The options were read with the click on Start: until the batch ends, what the window shows is what runs.
            SettingsCard.IsEnabled = !_running && !_preparing;
            BtnSaveKit.IsEnabled = !_running && !_preparing && _items.Count > 0;
            BtnOpenFolder.Visibility = _items.Any(i => i.Built) && !_running ? Visibility.Visible : Visibility.Collapsed;
            BtnReport.Visibility = BtnExportCsv.Visibility = _items.Any(i => i.IsFinished) && !_running ? Visibility.Visible : Visibility.Collapsed;
            if (!_items.Any(i => i.IsFinished))
            {
                Summary.Text = Loc.Count("Batch_SummaryReady", _items.Count(i => i.Installer != null));
                return;
            }
            int built = _items.Count(i => i.Built), warn = _items.Count(i => i.State == BatchState.Warning);
            int skipped = _items.Count(i => i.State == BatchState.Skipped), failed = _items.Count(i => i.State is BatchState.Failed or BatchState.Cancelled or BatchState.PublishFailed);
            int published = _items.Count(i => i.State == BatchState.Published);
            Summary.Text = T("Batch_Summary", built, _items.Count, warn, skipped, failed) + (published > 0 ? "  ·  " + T("Batch_SummaryPublished", published) : "");
        }

        private BatchOptions Options()
        {
            var assign = TagOf(CmbAssign).Split('|');
            var o = _start.Copy();
            o.CompanyName = TxtCompany.Text.Trim();
            o.Owner = TxtOwner.Text.Trim();
            o.DeployMode = DeployModes.Normalize(TagOf(CmbMode));
            o.ExistingVersions = Core.ExistingVersions.Normalize(TagOf(CmbExisting));
            o.ForceReinstall = ChkReinstall.IsChecked == true;
            o.UpdateOnly = ChkUpdateOnly.IsChecked == true;
            o.Publish = ChkPublish.IsChecked == true;
            o.IfExists = TagOf(CmbIfExists);
            o.AssignIntent = assign[0];
            o.AssignTo = assign[1];
            o.GroupId = Ui.ExtractGroupId(TxtGroup.Text);
            UpdateDetails();
            _fields.Read(o);
            return o;
        }

        /// <summary>
        /// Before a batch that publishes: the connection (set up, signed in), a tenant that has Intune, a PowerShell that
        /// may run the script, a valid group, and an explicit yes with the tenant and the assignment spelled out.
        /// </summary>
        private async Task<bool> ReadyToPublishAsync(BatchOptions o)
        {
            if (IntuneConnection.NeedsSetup && !ConnectWindow.Run(this)) return false;
            if (!IntuneConnection.IsSignedIn)
            {
                // Closing the window stops the wait for the browser.
                _signInCts = new CancellationTokenSource();
                try { await IntuneConnectUi.SignInAsync(null, _signInCts.Token); }
                catch (OperationCanceledException) { return false; }
                catch (Exception ex) { if (!_closed) Ui.Error(T("Auth_Failed", ex.Message)); return false; }
                finally { _signInCts.Dispose(); _signInCts = null; }
                if (_closed) return false;
            }
            UpdatePublish();
            if (!IntuneConnection.IsSignedIn || IntuneConnection.NeedsSetup) { Ui.Warn(T("Batch_PublishNotConnected")); return false; }
            if (IntuneSubscription.Blocks) { Ui.Warn(T("Ed_PublishCalloutNoPlan", IntuneConnection.Account, IntuneConnection.TenantLabel)); return false; }
            if (await Task.Run(() => PowerShellPolicy.IsRestricted)) { Ui.Warn(T("Err_PowerShellRestricted")); return false; }
            var publication = o.PublishOptions(IntuneConnection.UsesCertificate);
            if (IntunePublisher.Check(publication) is string problem) { Ui.Warn(T(problem)); return false; }
            int count = Pending().Count(i => i.Installer != null);
            string ifExists = (CmbIfExists.SelectedItem as ComboBoxItem)?.Content as string ?? "";
            // What the kit chose and the window does not show is said here: the excluded group and an earlier app uninstalled first.
            if (o.IfExists == "Supersede" && o.SupersedenceType == "Replace") ifExists += "\n" + T("Publish_SupersedeReplace");
            return Ui.Confirm(T("Batch_ConfirmPublish", count, IntuneConnection.TenantLabel, PublishTexts.AssignmentLabel(publication), ifExists), T("Batch_PublishNow"), T("Common_Cancel"),
                danger: o.AssignIntent is "required" or "uninstall");
        }

        private async void Start_Click(object sender, RoutedEventArgs e)
        {
            if (_running || _preparing) return;
            var o = Options();

            if (MainWindow.Current?.Editor?.IsBuilding == true) { Ui.Warn(T("Ed_BusyBuilding")); return; }
            if (o.Publish)
            {
                _preparing = true;
                UpdateButtons();
                bool ready;
                try { ready = await ReadyToPublishAsync(o); }
                finally
                {
                    _preparing = false;
                    if (!_closed) UpdateButtons();
                }
                // Closed while signing in or confirming: nothing starts without the window.
                if (!ready || _closed) return;
                if (o.AssignIntent != "none" && o.AssignTo == "Group" && IntunePublisher.IsGuid(o.GroupId))
                    IntunePublisher.RememberGroup(o.GroupId);
            }
            if (ChkSaveDefaults.IsChecked == true && !_updating)
            {
                var cfg = ConfigStore.Current;
                cfg.CompanyName = o.CompanyName;
                cfg.DeployMode = o.DeployMode;
                Core.ExistingVersions.Set(cfg, o.ExistingVersions);
                ConfigStore.Save();
            }
            var pending = Pending();
            _ranWith = Deciding(o);
            _running = true;
            _cts = new CancellationTokenSource();
            UpdateButtons();
            UpdateHints();
            var main = MainWindow.Current;
            main?.SetStatus(Loc.Count("Batch_Status", pending.Count), true);
            foreach (var i in _items) i.PropertyChanged += Item_PropertyChanged;
            try
            {
                await BatchPackager.RunAsync(pending, o, _cts.Token);
            }
            catch (Exception ex)
            {
                Log.Error(ex.Message);
                Ui.Error(ex.Message);
            }
            finally
            {
                foreach (var i in _items) i.PropertyChanged -= Item_PropertyChanged;
                _running = false;
                _cts.Dispose();
                _cts = null;
                main?.SetStatus(null);
                main?.SetTaskbarProgress(null);
                UpdateButtons();
                UpdateHints();
                UpdatePublish();
            }
            int done = _items.Count(i => i.Succeeded);
            main?.Toast(T("Batch_Toast", done, _items.Count), done == _items.Count ? "ok" : "warn");
            if (_closeWhenDone) Close();
        }

        /// <summary>The bar of the taskbar and the summary follow the whole batch.</summary>
        private void Item_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(BatchItem.Percent) && e.PropertyName != nameof(BatchItem.State)) return;
            if (sender is BatchItem current && current.IsRunning) Items.ScrollIntoView(current);
            bool publish = ChkPublish.IsChecked == true;
            double done = _items.Sum(i =>
            {
                if (i.State == BatchState.Waiting) return 0;
                if (!publish) return i.IsFinished ? 100 : i.State == BatchState.Building ? 50 + i.Percent / 2d : i.IsRunning ? i.Percent / 2d : 0;
                if (i.State is BatchState.Published or BatchState.PublishFailed or BatchState.Skipped or BatchState.Failed or BatchState.Cancelled) return 100;
                if (i.State == BatchState.Publishing) return 70 + i.Percent * 0.3;
                if (i.State is BatchState.Done or BatchState.Warning) return 70;
                if (i.State == BatchState.Building) return 35 + i.Percent * 0.35;
                return i.Percent * 0.35;
            });
            MainWindow.Current?.SetTaskbarProgress(_items.Count == 0 ? 0 : done / (_items.Count * 100d));
            UpdateButtons();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            if (_running) { _cts?.Cancel(); return; }
            Close();
        }

        private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_running) return;
            // The package being built is removed by the builder when cancelled, a publication stops at a safe point; the
            // window closes once everything stopped.
            e.Cancel = true;
            if (Ui.Confirm(T("Batch_ConfirmCancel"), T("Batch_CancelBatch"), T("Common_No"), danger: true))
            {
                _closeWhenDone = true;
                _cts?.Cancel();
            }
        }

        private void OpenInEditor_Click(object sender, RoutedEventArgs e)
        {
            if (_running || _preparing || (sender as FrameworkElement)?.Tag is not BatchItem item || !item.CanOpenInEditor) return;
            OpenInEditor = item;
            Close();
        }

        private void CopyReport_Click(object sender, RoutedEventArgs e)
        {
            Ui.CopyText(BatchPackager.Report(_items));
            Ui.FlashButtonText(BtnReport, T("Common_Copied"));
        }

        private void ExportCsv_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "CSV (*.csv)|*.csv",
                FileName = $"j365-batch-report-{DateTime.Now:yyyyMMdd-HHmm}.csv"
            };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                System.IO.File.WriteAllText(dlg.FileName, BatchPackager.CsvReport(_items, TextFiles.ListSeparator), new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                Ui.FlashButtonText(BtnExportCsv, T("Common_Saved"));
            }
            catch (Exception ex) { Ui.Error(ex.Message); }
        }

        private void SaveKit_Click(object sender, RoutedEventArgs e)
        {
            if (_items.Count == 0) return;
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = T("Filter_BatchKit") + "|*.j365batch.json",
                FileName = $"kit-{DateTime.Now:yyyyMMdd}.j365batch.json"
            };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                BatchPackager.SaveManifest(dlg.FileName, _items, Options(), System.IO.Path.GetFileNameWithoutExtension(dlg.FileName));
                Ui.FlashButtonText(BtnSaveKit, T("Common_Saved"));
            }
            catch (Exception ex) { Ui.Error(ex.Message); }
        }

        private void RemoveItem_Click(object sender, RoutedEventArgs e)
        {
            if (_running || _preparing || (sender as FrameworkElement)?.Tag is not BatchItem item || item.State != BatchState.Waiting) return;
            // Leaving an update does not take the application out of what was ticked in the catalog.
            if (item.App != null && !_updating) item.App.IsQueued = false;
            _items.Remove(item);
            UpdateHeading();
            UpdateHints();
            UpdateButtons();
            if (_items.Count == 0) Close();
        }

        private void OpenPackages_Click(object sender, RoutedEventArgs e)
        {
            var folder = _items.Where(i => i.Built && !string.IsNullOrEmpty(i.PackageFolder)).Select(i => System.IO.Path.GetDirectoryName(i.PackageFolder)).FirstOrDefault();
            Ui.OpenPath(folder ?? ConfigStore.Current.OutputFolder);
        }

        /// <summary>Capture mode: sample items in every state, nothing is downloaded or built.</summary>
        internal void ShowSampleStates()
        {
            var states = new[] { BatchState.Published, BatchState.Done, BatchState.Warning, BatchState.Publishing, BatchState.Building, BatchState.Skipped, BatchState.Waiting };
            for (int k = 0; k < _items.Count; k++)
            {
                var state = states[k % states.Length];
                _items[k].Update(state, state switch
                {
                    BatchState.Published => T("Ed_PublishCreated", _items[k].App?.Name, "contoso.onmicrosoft.com"),
                    BatchState.Done => T("Batch_Built", (_items[k].App?.Name ?? "app") + ".intunewin"),
                    BatchState.Warning => _updating ? T("PkgUpdate_OtherSwitches", "/S /AllUsers", "/S") : T("Batch_GuessedName", (_items[k].App?.Name ?? "App") + "*"),
                    BatchState.Publishing => PublishTexts.StepText("Uploading 48.2 MB to Intune..."),
                    BatchState.Building => T("Log_CreatingIntuneWin"),
                    BatchState.Skipped => _updating ? T("PkgUpdate_OtherFormat", "MSI", "EXE") : T("Batch_NoSilentArgs"),
                    _ => ""
                }, state is BatchState.Publishing ? 62 : state is BatchState.Building ? 35 : 0);
                if (state == BatchState.Building) _items[k].SampleRemaining(TimeSpan.FromSeconds(48));
                // A sample that got past its build has a package, as a real one would: the summary counts it as generated.
                if (state is BatchState.Published or BatchState.Done or BatchState.Warning or BatchState.Publishing)
                {
                    var app = _items[k].App;
                    _items[k].Result = new BuildResult { PackageFolder = System.IO.Path.Combine(ConfigStore.Current.OutputFolder ?? "", Names.Safe($"{app?.Name}_{app?.Version}")) };
                }
            }
            ChkPublish.IsChecked = true;
            UpdateButtons();
        }

        /// <summary>Capture mode: the publication of the batch with a deadline and a filter.</summary>
        internal void ShowSampleAssignment()
        {
            ShowSampleStates();
            SelectTag(CmbIfExists, "Supersede");
            SelectTag(CmbAssign, "required|AllDevices");
            _fields.Show(new BatchOptions { AvailableTime = "2027-03-15 08:00", DeadlineTime = "2027-03-20 22:00", FilterId = "7c1f0e52-6a3b-4d8e-9b27-5e4c3a2d1f60" });
            UpdatePublish();
            ((ScrollViewer)SettingsCard.Parent).ScrollToEnd();
        }
    }
}
