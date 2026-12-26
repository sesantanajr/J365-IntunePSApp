using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using J365.IntunePSApp.Core;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Views
{
    public enum MessageKind { Info, Warning, Error, Question }

    /// <summary>Message boxes in the application's own style and language (the Windows ones follow the OS language).</summary>
    public static class Ui
    {
        private static Window Owner
        {
            get
            {
                var w = Application.Current?.MainWindow;
                return w != null && w.IsLoaded && w.IsVisible && w.Left > -10000 ? w : null;
            }
        }

        public static void Info(string text) => Show(text, MessageKind.Info);
        public static void Warn(string text) => Show(text, MessageKind.Warning);
        public static void Error(string text) => Show(text, MessageKind.Error);

        /// <summary>Yes/No question. Returns true when the primary button was chosen.</summary>
        public static bool Confirm(string text, string yes = null, string no = null, bool danger = false)
            => Show(text, danger ? MessageKind.Warning : MessageKind.Question, yes ?? T("Common_Yes"), no ?? T("Common_No"), danger);

        /// <summary>
        /// A question with two ways forward and a way back: true for the primary button, false for the other, null when the
        /// person gives up (Cancel, Esc or the X).
        /// </summary>
        public static bool? Choose(string text, string primary, string secondary, string cancel = null)
        {
            var d = new MessageDialog(text, MessageKind.Question, primary, secondary, cancel: cancel ?? T("Common_Cancel"));
            SetOwner(d);
            d.ShowDialog();
            return d.Choice;
        }

        private static bool Show(string text, MessageKind kind, string primary = null, string secondary = null, bool danger = false)
        {
            var d = new MessageDialog(text, kind, primary ?? T("Common_Ok"), secondary, danger);
            SetOwner(d);
            return d.ShowDialog() == true;
        }

        /// <summary>Runs something of the Windows shell on a thread of its own, of the kind the shell needs, without stopping the window.</summary>
        public static Task OnShellThread(Action action)
        {
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try { action(); done.SetResult(); }
                catch (Exception ex) { done.SetException(ex); }
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return done.Task;
        }

        /// <summary>The accent colours offered next to a colour field: small round buttons.</summary>
        internal static void FillSwatches(Panel panel, double size, Action<string> choose)
        {
            panel.Children.Clear();
            foreach (var (hex, key) in EditorView.AccentPalette)
            {
                var swatch = new Button
                {
                    Style = Style("BareButton"), Margin = new Thickness(0, 0, 6, 0), ToolTip = $"{T(key)} ({hex})",
                    Content = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = Hex(hex) }
                };
                swatch.Click += (s, e) => choose(hex);
                panel.Children.Add(swatch);
            }
        }

        /// <summary>A path of another computer: a share by its name, or a drive letter connected to one.</summary>
        internal static bool IsRemote(string path)
        {
            if (path.StartsWith(@"\\", StringComparison.Ordinal)) return true;
            if (path.Length < 2 || path[1] != ':') return false;
            try { return new DriveInfo(path.Substring(0, 2)).DriveType == DriveType.Network; }
            catch (ArgumentException) { return false; }
        }

        /// <summary>
        /// A folder of a disk of this computer goes to the Recycle Bin. Windows has none on the network nor on a removable
        /// drive: there it deletes for good, without a word.
        /// </summary>
        internal static bool GoesToRecycleBin(string folder)
        {
            string root = Path.GetPathRoot(Path.GetFullPath(folder));
            // Not a drive letter: a share, by its name.
            if (root.Length < 2 || root[1] != ':') return false;
            try { return new DriveInfo(root).DriveType == DriveType.Fixed; }
            catch (ArgumentException) { return false; }
        }

        public static void SelectTag(ComboBox c, string tag)
        {
            if (c == null) return;
            foreach (ComboBoxItem it in c.Items)
                if (string.Equals(it.Tag as string ?? "", tag ?? "", StringComparison.OrdinalIgnoreCase)) { c.SelectedItem = it; return; }
            if (c.Items.Count > 0) c.SelectedIndex = 0;
        }

        public static string TagOf(ComboBox c) => (c?.SelectedItem as ComboBoxItem)?.Tag as string ?? "";

        public static void RefreshSelection(params ComboBox[] combos)
        {
            foreach (var c in combos)
            {
                if (c == null || c.SelectedIndex < 0) continue;
                int i = c.SelectedIndex;
                c.SelectedIndex = -1;
                c.SelectedIndex = i;
            }
        }

        public static void FlashButtonText(Button button, string feedback)
        {
            if (button == null) return;
            object original = button.Content;
            button.Content = "✓  " + feedback;
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
            timer.Tick += (s, e) => { timer.Stop(); button.Content = original; };
            timer.Start();
        }

        public static void BindGroupPresets(ComboBox combo)
        {
            if (combo == null) return;
            string current = combo.Text;
            combo.Items.Clear();
            foreach (var p in ConfigStore.Current.SavedGroups ?? new List<EntraGroupPreset>())
                if (!string.IsNullOrWhiteSpace(p.Id))
                    combo.Items.Add(new ComboBoxItem { Tag = p.Id, Content = p.Display });
            combo.Text = current ?? "";
        }

        public static string ExtractGroupId(string raw)
        {
            string s = (raw ?? "").Trim();
            if (Guid.TryParse(s, out var direct) && direct != Guid.Empty) return direct.ToString("D");
            int open = s.LastIndexOf('('), close = s.LastIndexOf(')');
            if (open >= 0 && close > open + 1)
            {
                string inside = s.Substring(open + 1, close - open - 1).Trim();
                if (Guid.TryParse(inside, out var parsed) && parsed != Guid.Empty) return parsed.ToString("D");
            }
            // The address of the page in the portal: the only GUID in it.
            var inAddress = Regex.Matches(s, "[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}").Select(m => m.Value.ToLowerInvariant()).Distinct().ToList();
            return s.Contains("://", StringComparison.Ordinal) && inAddress.Count == 1 ? inAddress[0] : s;
        }

        public static void SetOwner(Window dialog)
        {
            var owner = Owner;
            if (owner != null && owner != dialog) dialog.Owner = owner;
            else { dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen; dialog.ShowInTaskbar = true; }
        }

        public static Brush Brush(string key) => (Brush)Application.Current.FindResource(key);
        public static Brush Hex(string color) => (Brush)new BrushConverter().ConvertFromString(color);
        public static FontFamily Font(string key) => (FontFamily)Application.Current.FindResource(key);
        public static Style Style(string key) => (Style)Application.Current.FindResource(key);

        public static void CopyText(string text)
        {
            try { Clipboard.SetText(text ?? ""); } catch { }
        }

        /// <summary>Opens a page, a file or a folder. Aside, as the next one: a server that does not answer would stop the window for about 20 seconds.</summary>
        /// <param name="create">A folder that is made when it is not there yet.</param>
        public static void OpenPath(string path, bool create = false) => _ = OnShellThread(() => Open(path, create));

        /// <summary>Opens Explorer with the file selected, or on the folder when there is no such file.</summary>
        public static void RevealFile(string file, string folder = null) => _ = OnShellThread(() =>
        {
            if (!File.Exists(file)) { Open(folder, false); return; }
            try { Process.Start("explorer.exe", $"/select,\"{file}\""); } catch { }
        });

        private static void Open(string path, bool create)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (create) try { Directory.CreateDirectory(path); } catch { }
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { }
        }
    }

    /// <summary>Shows only the file or folder name of a full path (the full path stays available for tooltips).</summary>
    public sealed class PathNameConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
            => value is string s ? Path.GetFileName(s.TrimEnd('\\')) : value;

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>
    /// Path of an image file -> image, read into memory at once: the file is not kept open, so the package folder it
    /// belongs to can still be renamed or deleted. A missing file gives no image.
    /// </summary>
    public sealed class PackageIconConverter : System.Windows.Data.IValueConverter
    {
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string Path, long Ticks), ImageSource> Cache = new();

        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value is not string path || string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            long ticks = 0;
            try { ticks = File.GetLastWriteTimeUtc(path).Ticks; } catch { }
            if (Cache.Count > 256) Cache.Clear();
            return Cache.GetOrAdd((path, ticks), k => MainWindow.LoadBitmap(k.Path, 96));
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>Common look of the dialog windows (application theme and fonts).</summary>
    public class DialogWindow : Window
    {
        public DialogWindow()
        {
            AccessibleNames.Enable();
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            // Title bar drawn in the application theme (light or dark), with the close button of the theme.
            Style = Ui.Style("DialogWindowStyle");
            CommandBindings.Add(new System.Windows.Input.CommandBinding(SystemCommands.CloseWindowCommand, (s, e) => SystemCommands.CloseWindow(this)));
            FontFamily = Ui.Font("UiFont");
            FontSize = 13.5;
            UseLayoutRounding = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.CanResize;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            try { Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/J365.IntunePSApp;component/Assets/app.ico")); } catch { }
            // Dialogs designed for large screens never grow past the work area of a small one (notebooks at 125-150 % scaling).
            var area = SystemParameters.WorkArea;
            MaxWidth = Math.Max(360, area.Width - 32);
            MaxHeight = Math.Max(280, area.Height - 32);
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            ThemeManager.ApplyWindowFrame(this);
            if (MinWidth > MaxWidth) MinWidth = MaxWidth;
            if (MinHeight > MaxHeight) MinHeight = MaxHeight;
        }

        protected Style S(string key) => Ui.Style(key);

        private Button _escapeButton;

        /// <summary>
        /// The button Esc presses (Cancel, Close): every dialog closes with Esc, as Windows dialogs do. The button's own
        /// click runs (it may cancel work first), instead of IsCancel, which would also set DialogResult a second time.
        /// </summary>
        protected Button Cancel(Button button)
        {
            if (_escapeButton == null)
            {
                PreviewKeyDown += (s, e) =>
                {
                    if (e.Key != System.Windows.Input.Key.Escape || _escapeButton == null || !_escapeButton.IsEnabled || !_escapeButton.IsVisible) return;
                    // Esc in an open list closes the list, not the dialog.
                    if (System.Windows.Input.Keyboard.FocusedElement is ComboBox combo && combo.IsDropDownOpen) return;
                    e.Handled = true;
                    _escapeButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, _escapeButton));
                };
            }
            _escapeButton = button;
            return button;
        }

        protected Button MakeButton(string text, string style, RoutedEventHandler click, double left = 8)
        {
            var b = new Button { Content = text, Style = S(style), Margin = new Thickness(left, 0, 0, 0), MinWidth = 96 };
            b.Click += click;
            return b;
        }

        protected TextBlock Label(string text) => new TextBlock { Text = text, Style = S("Label") };
        protected TextBlock Hint(string text) => new TextBlock { Text = text, Style = S("Hint") };
    }

    public class MessageDialog : DialogWindow
    {
        /// <summary>The button pressed: true for the primary one, false for the secondary one, null for none of them.</summary>
        public bool? Choice { get; private set; }

        public MessageDialog(string text, MessageKind kind, string primary, string secondary, bool danger = false, string cancel = null)
        {
            Title = AppInfo.Name;
            Width = cancel == null ? 500 : 600;
            SizeToContent = SizeToContent.Height;
            MaxHeight = Math.Min(680, MaxHeight);
            ResizeMode = ResizeMode.NoResize;

            var (glyph, color, soft) = kind switch
            {
                MessageKind.Warning => ("", danger ? "Danger" : "Warning", danger ? "DangerSoft" : "WarningSoft"),
                MessageKind.Error => ("", "Danger", "DangerSoft"),
                MessageKind.Question => ("", "BrandText", "BrandSoft"),
                _ => ("", "BrandText", "BrandSoft")
            };

            var root = new DockPanel { Margin = new Thickness(24, 22, 24, 20) };
            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
            DockPanel.SetDock(bar, Dock.Bottom);
            if (cancel != null) bar.Children.Add(MakeButton(cancel, "SecondaryButton", (s, e) => DialogResult = false));
            if (!string.IsNullOrEmpty(secondary)) bar.Children.Add(MakeButton(secondary, "SecondaryButton", (s, e) => { Choice = false; DialogResult = false; }));
            var ok = MakeButton(primary, danger ? "DangerButton" : "PrimaryButton", (s, e) => { Choice = true; DialogResult = true; });
            ok.IsDefault = !danger;
            bar.Children.Add(ok);
            root.Children.Add(bar);

            var icon = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(14), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 16, 0) };
            icon.SetResourceReference(Border.BackgroundProperty, soft);
            var iconGlyph = new TextBlock { Text = glyph, FontFamily = Ui.Font("IconFont"), FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            iconGlyph.SetResourceReference(TextBlock.ForegroundProperty, color);
            icon.Child = iconGlyph;
            DockPanel.SetDock(icon, Dock.Left);
            root.Children.Add(icon);

            var body = new TextBox
            {
                Text = text ?? "", IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0), MinHeight = 44,
                VerticalContentAlignment = VerticalAlignment.Center, FocusVisualStyle = S("KeyboardFocusVisual")
            };
            body.SetResourceReference(Control.ForegroundProperty, "Ink");
            System.Windows.Automation.AutomationProperties.SetName(body, Title);
            root.Children.Add(body);
            Content = root;
            PreviewKeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape) DialogResult = false; };
        }
    }

    /// <summary>Read-only viewer: a PowerShell script (highlighted, with the script check) or plain text such as a log.</summary>
    public class TextViewerWindow : DialogWindow
    {
        public TextViewerWindow(string title, string text, bool powerShell = true, string installBehavior = "System")
        {
            Title = title;
            Width = 1040; Height = 740;
            var dock = new DockPanel { Margin = new Thickness(18) };
            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            DockPanel.SetDock(bar, Dock.Bottom);
            if (powerShell) bar.Children.Add(MakeButton(T("Audit_Button"), "SecondaryButton", (s, e) => ScriptCheck.Show(text, installBehavior)));
            bar.Children.Add(MakeButton(T("Dlg_CopyAll"), "SecondaryButton", (s, e) => { Ui.CopyText(text); Ui.FlashButtonText((Button)s, T("Common_Copied")); }));
            bar.Children.Add(Cancel(MakeButton(T("Common_Close"), "PrimaryButton", (s, e) => Close())));
            FrameworkElement view;
            if (powerShell) view = CodeEditors.CreatePowerShellEditor(text, isReadOnly: true, minHeight: 400);
            else
            {
                view = new TextBox
                {
                    Text = text, IsReadOnly = true, FontFamily = Ui.Font("MonoFont"), FontSize = 12.5,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    TextWrapping = TextWrapping.NoWrap, AcceptsReturn = true, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(10)
                };
            }
            dock.Children.Add(bar);
            dock.Children.Add(view);
            Content = dock;
        }
    }

    /// <summary>Runs the script check over PowerShell text and tells the result.</summary>
    internal static class ScriptCheck
    {
        public static void Show(string code, string installBehavior = "System")
        {
            var report = SecurityAuditor.AuditScriptText(code, installBehavior);
            if (report.Findings.Count == 0) Ui.Info(T("Audit_Clean"));
            else Ui.Warn(T("Audit_Findings", report.Describe()));
        }
    }

    public class ProcessPickerWindow : DialogWindow
    {
        private readonly ListBox _list;
        public List<string> Selected { get; } = new List<string>();

        public ProcessPickerWindow()
        {
            Title = T("Proc_Title");
            Width = 600; Height = 640;
            var dock = new DockPanel { Margin = new Thickness(20) };
            var head = new StackPanel();
            DockPanel.SetDock(head, Dock.Top);
            head.Children.Add(new TextBlock { Text = T("Proc_Heading"), Style = S("H2") });
            head.Children.Add(new TextBlock { Text = T("Proc_Hint"), Style = S("MutedText"), Margin = new Thickness(0, 4, 0, 12) });
            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            DockPanel.SetDock(bar, Dock.Bottom);
            bar.Children.Add(Cancel(MakeButton(T("Common_Cancel"), "SecondaryButton", (s, e) => { DialogResult = false; })));
            bar.Children.Add(MakeButton(T("Proc_AddSelected"), "PrimaryButton", (s, e) =>
            {
                Selected.AddRange(_list.SelectedItems.Cast<ListBoxItem>().Select(i => (string)i.Tag));
                DialogResult = true;
            }));
            _list = new ListBox { SelectionMode = SelectionMode.Multiple };
            System.Windows.Automation.AutomationProperties.SetName(_list, T("Proc_Title"));
            var procs = Process.GetProcesses()
                .Select(p => { string t = ""; try { t = p.MainWindowTitle; } catch { } return (Name: p.ProcessName, Title: t); })
                .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => (Name: g.Key, Title: g.Select(x => x.Title).FirstOrDefault(t => !string.IsNullOrEmpty(t)) ?? ""))
                .OrderBy(p => string.IsNullOrEmpty(p.Title) ? 1 : 0).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase);
            foreach (var p in procs)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(new TextBlock { Text = p.Name, FontWeight = FontWeights.SemiBold, Width = 200 });
                sp.Children.Add(new TextBlock { Text = p.Title, Foreground = Ui.Brush("Muted"), TextTrimming = TextTrimming.CharacterEllipsis, Width = 300 });
                var item = new ListBoxItem { Content = sp, Tag = p.Name };
                System.Windows.Automation.AutomationProperties.SetName(item, A11y.Join(p.Name, p.Title));
                _list.Items.Add(item);
            }
            dock.Children.Add(head);
            dock.Children.Add(bar);
            dock.Children.Add(_list);
            Content = dock;
        }
    }

    /// <summary>Adds or edits a ready-made action (no scripting).</summary>
    public class ActionEditorWindow : DialogWindow
    {
        /// <summary>Fields whose value is the name of an extra file of the package.</summary>
        private static readonly HashSet<string> PackageFileFields = new HashSet<string> { "InstallDependency.Source", "CopyFile.Source", "CopyToUserProfiles.Source", "ImportRegFile.Source", "ExtractArchive.Source", "InstallCertificate.Source", "InstallFont.Source" };

        private readonly ListBox _types;
        private readonly StackPanel _form;
        private readonly ComboBox _phase;
        private readonly CheckBox _continue;
        private readonly Dictionary<string, FrameworkElement> _inputs = new Dictionary<string, FrameworkElement>();
        private readonly string _appName;
        private readonly List<string> _extraFiles;
        private ActionDef _def;

        public PackageAction Result { get; private set; }

        /// <summary>System or User: how the package installs, for the script check of a "PowerShell script" action.</summary>
        public string InstallBehavior { get; set; } = "System";

        public ActionEditorWindow(PackageAction existing, string type, string appName, List<string> extraFileNames)
        {
            _appName = appName;
            _extraFiles = extraFileNames ?? new List<string>();
            Title = existing == null ? T("ActionDlg_TitleAdd") : T("ActionDlg_TitleEdit");
            Width = 960; Height = 660; MinWidth = 840; MinHeight = 540;

            var root = new Grid { Margin = new Thickness(20) };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(310) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            root.ColumnDefinitions.Add(new ColumnDefinition());
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var left = new DockPanel();
            var searchHost = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            var searchBox = new TextBox { Padding = new Thickness(34, 7, 10, 7), VerticalContentAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(searchBox, T("ActionDlg_SearchHint"));
            var searchIcon = new TextBlock { Text = "\uE721", Style = S("Icon"), FontSize = 13, Margin = new Thickness(11, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false };
            searchIcon.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            var searchHint = new TextBlock { Text = T("ActionDlg_SearchHint"), Margin = new Thickness(36, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, TextTrimming = TextTrimming.CharacterEllipsis };
            searchHint.SetResourceReference(TextBlock.ForegroundProperty, "Faint");
            searchHost.Children.Add(searchBox);
            searchHost.Children.Add(searchIcon);
            searchHost.Children.Add(searchHint);
            DockPanel.SetDock(searchHost, Dock.Top);
            left.Children.Add(searchHost);

            _types = new ListBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, ItemContainerStyle = S("AppListItem") };
            ScrollViewer.SetHorizontalScrollBarVisibility(_types, ScrollBarVisibility.Disabled);
            System.Windows.Automation.AutomationProperties.SetName(_types, T("ActionDlg_SearchHint"));
            foreach (var d in ActionCatalog.All)
            {
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                var ico = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(8) };
                ico.SetResourceReference(Border.BackgroundProperty, "BrandSoft");
                var glyph = new TextBlock { Text = d.Glyph, FontFamily = Ui.Font("IconFont"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                glyph.SetResourceReference(TextBlock.ForegroundProperty, "Brand");
                ico.Child = glyph;
                var txt = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };
                txt.Children.Add(new TextBlock { Text = d.Label, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                var cat = new TextBlock { Text = d.CategoryLabel, FontSize = 11.5 };
                cat.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                txt.Children.Add(cat);
                Grid.SetColumn(txt, 1);
                g.Children.Add(ico);
                g.Children.Add(txt);
                var typeItem = new ListBoxItem { Content = g, Tag = d };
                System.Windows.Automation.AutomationProperties.SetName(typeItem, d.Label);
                _types.Items.Add(typeItem);
            }
            searchBox.TextChanged += (s, e) =>
            {
                string q = (searchBox.Text ?? "").Trim();
                searchHint.Visibility = q.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                foreach (ListBoxItem li in _types.Items)
                {
                    var d = (ActionDef)li.Tag;
                    bool match = q.Length == 0
                        || d.Label.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || d.Description.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || d.CategoryLabel.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || d.Type.Contains(q, StringComparison.OrdinalIgnoreCase);
                    li.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                }
            };
            _types.SelectionChanged += (s, e) => { if (_types.SelectedItem is ListBoxItem li) BuildForm((ActionDef)li.Tag, null); };
            left.Children.Add(_types);
            root.Children.Add(left);

            var card = new Border { Style = S("Card") };
            Grid.SetColumn(card, 2);
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var right = new StackPanel();
            _form = new StackPanel();
            right.Children.Add(_form);
            right.Children.Add(Label(T("ActionDlg_When")));
            _phase = new ComboBox();
            System.Windows.Automation.AutomationProperties.SetName(_phase, T("ActionDlg_When"));
            foreach (var p in ActionCatalog.Phases) _phase.Items.Add(new ComboBoxItem { Content = ActionCatalog.PhaseLabel(p), Tag = p });
            right.Children.Add(_phase);
            _continue = new CheckBox { Style = S("Switch"), Content = T("ActionDlg_Continue"), IsChecked = true, Margin = new Thickness(0, 16, 0, 0) };
            right.Children.Add(_continue);
            scroll.Content = right;
            card.Child = scroll;
            root.Children.Add(card);

            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            Grid.SetRow(bar, 1); Grid.SetColumnSpan(bar, 3);
            bar.Children.Add(Cancel(MakeButton(T("Common_Cancel"), "SecondaryButton", (s, e) => DialogResult = false)));
            bar.Children.Add(MakeButton(existing == null ? T("Common_Add") : T("Common_Save"), "PrimaryButton", (s, e) => Save()));
            root.Children.Add(bar);
            Content = root;

            string initial = existing?.Type ?? type ?? ActionCatalog.All[0].Type;
            foreach (ListBoxItem li in _types.Items)
                if (((ActionDef)li.Tag).Type == initial) { _types.SelectedItem = li; li.BringIntoView(); break; }
            if (existing != null) BuildForm(ActionCatalog.Get(existing.Type), existing);
        }

        private void BuildForm(ActionDef def, PackageAction values)
        {
            _def = def;
            _form.Children.Clear();
            _inputs.Clear();
            if (def == null) return;
            _form.Children.Add(new TextBlock { Text = def.Label, Style = S("H2") });
            _form.Children.Add(new TextBlock { Text = def.Description, Style = S("MutedText"), Margin = new Thickness(0, 4, 0, 4) });
            foreach (var f in def.Fields)
            {
                string val = values?.P(f.Key);
                if (string.IsNullOrEmpty(val)) val = DefaultFor(def, f);
                bool packageFile = PackageFileFields.Contains(def.Type + "." + f.Key);
                FrameworkElement input;
                switch (f.Kind)
                {
                    case "bool":
                        input = new CheckBox { Style = S("Switch"), Content = f.Label, IsChecked = string.Equals(val, "true", StringComparison.OrdinalIgnoreCase), Margin = new Thickness(0, 16, 0, 0) };
                        _form.Children.Add(input);
                        break;
                    case "choice":
                        _form.Children.Add(Label(f.Label));
                        var cb = new ComboBox();
                        foreach (var o in f.Options) cb.Items.Add(new ComboBoxItem { Content = f.OptionLabel(o), Tag = o });
                        cb.SelectedItem = cb.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == val) ?? cb.Items[0];
                        input = cb;
                        _form.Children.Add(cb);
                        break;
                    default:
                        _form.Children.Add(Label(f.Label + (f.Required ? " *" : "")));
                        if (packageFile && _extraFiles.Count > 0)
                        {
                            // Pick one of the extra files, or type a sub-path / wildcard.
                            var pick = new ComboBox { IsEditable = true, Text = val ?? "" };
                            foreach (var name in _extraFiles) pick.Items.Add(name);
                            pick.Text = val ?? "";
                            input = pick;
                            _form.Children.Add(pick);
                            break;
                        }
                        if (f.Kind == "code")
                        {
                            var ed = CodeEditors.CreatePowerShellEditor(val ?? "", isReadOnly: false, minHeight: 200);
                            ed.Height = 220;
                            input = ed;
                            _form.Children.Add(ed);
                            var auditBtn = MakeButton(T("Audit_Button"), "GhostButton", (s, e) => ScriptCheck.Show(ed.Text, InstallBehavior), 0);
                            auditBtn.HorizontalAlignment = HorizontalAlignment.Left;
                            auditBtn.Margin = new Thickness(-8, 4, 0, 0);
                            _form.Children.Add(auditBtn);
                            break;
                        }
                        var tb = new TextBox { Text = val ?? "" };
                        if (f.Kind == "multiline")
                        {
                            tb.AcceptsReturn = true;
                            tb.MinHeight = 80;
                            tb.TextWrapping = TextWrapping.Wrap;
                            tb.VerticalContentAlignment = VerticalAlignment.Top;
                            tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                            tb.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
                        }
                        input = tb;
                        _form.Children.Add(tb);
                        break;
                }
                System.Windows.Automation.AutomationProperties.SetName(input, f.Label);
                System.Windows.Automation.AutomationProperties.SetIsRequiredForForm(input, f.Required);
                if (!string.IsNullOrEmpty(f.Hint)) System.Windows.Automation.AutomationProperties.SetHelpText(input, f.Hint);
                if (!string.IsNullOrEmpty(f.Hint)) _form.Children.Add(Hint(f.Hint));
                if (packageFile && _extraFiles.Count == 0) _form.Children.Add(Hint(T("ActionDlg_NoExtraFiles")));
                _inputs[f.Key] = input;
            }
            string phase = values?.Phase ?? def.DefaultPhase;
            foreach (ComboBoxItem it in _phase.Items) if ((string)it.Tag == phase) _phase.SelectedItem = it;
            if (_phase.SelectedItem == null) _phase.SelectedIndex = 1;
            _continue.IsChecked = values?.ContinueOnError ?? def.Type != "InstallDependency";
        }

        private string DefaultFor(ActionDef def, ActionField f)
        {
            if (f.Key == "Name" && (def.Type == "RemoveDesktopShortcut" || def.Type == "RemoveStartMenuShortcut") && !string.IsNullOrEmpty(_appName)) return _appName + "*";
            if (f.Key == "Source" && PackageFileFields.Contains(def.Type + ".Source") && _extraFiles.Count == 1) return _extraFiles[0];
            return f.Default ?? "";
        }

        private void Save()
        {
            if (_def == null) return;
            var a = new PackageAction
            {
                Type = _def.Type,
                Phase = (_phase.SelectedItem as ComboBoxItem)?.Tag as string ?? _def.DefaultPhase,
                ContinueOnError = _continue.IsChecked == true
            };
            foreach (var kv in _inputs)
            {
                a.Params[kv.Key] = kv.Value switch
                {
                    CheckBox c => c.IsChecked == true ? "true" : "false",
                    ComboBox c when c.IsEditable => (c.Text ?? "").Trim(),
                    ComboBox c => (c.SelectedItem as ComboBoxItem)?.Tag as string ?? "",
                    ICSharpCode.AvalonEdit.TextEditor ed => ed.Text,
                    TextBox t => t.Text,
                    _ => ""
                };
            }
            var errs = ActionCatalog.Validate(a);
            if (errs.Count > 0) { Ui.Warn(string.Join("\n", errs)); return; }
            Result = a;
            DialogResult = true;
        }
    }

    /// <summary>
    /// Publishing to Intune. Connected to the tenant (Settings > Microsoft Intune), the package is published inside the
    /// application with its progress, without a PowerShell window or a new sign-in. Not connected yet, the same dialog
    /// signs in or sets the connection up automatically. Running the script in its own window stays available.
    /// </summary>
    public class PublishDialog : DialogWindow
    {
        private readonly ComboBox _group, _ifExists, _assign, _supersedeMode;
        private readonly TextBox _groupName, _command, _excludeGroup;
        private readonly CheckBox _doForeground, _enforceSig;
        private readonly AssignmentFields _fields = new AssignmentFields();
        private readonly StackPanel _choices, _groupPanel, _connection, _advanced, _matches, _supersedePanel;
        private readonly TextBlock _status, _existsNote;
        private readonly Button _publish, _toggleAdvanced;
        private readonly string _script, _displayName, _appName, _appVersion;
        private CancellationTokenSource _cts;
        private bool _busy;
        /// <summary>Intune refused the lookup of this dialog: the publication would stop at its first request too.</summary>
        private Exception _refusal;

        /// <summary>The PowerShell window of the publication, when "Run in a PowerShell window" was chosen.</summary>
        public Process Started { get; private set; }

        /// <summary>The options of a publication inside the application (the session is open).</summary>
        public PublishOptions InAppOptions { get; private set; }

        /// <summary>The package mark line of the notes of this package (null for a package made before 3.0.6).</summary>
        private readonly string _markNote;
        /// <summary>The lookup found an app of the same product (same package mark).</summary>
        private bool _sameProductFound;

        public PublishDialog(string publishScript, string appTitle, string displayName, string appName, string appVersion = null, string markNote = null)
        {
            _markNote = markNote;
            _script = publishScript;
            _displayName = string.IsNullOrWhiteSpace(displayName) ? appTitle : displayName;
            _appName = string.IsNullOrWhiteSpace(appName) ? _displayName : appName;
            _appVersion = (appVersion ?? "").Trim();
            Title = T("Publish_Title");
            Width = 720;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;

            var root = new StackPanel { Margin = new Thickness(24, 20, 24, 12) };
            root.Children.Add(new TextBlock { Text = T("Publish_Heading", appTitle), Style = S("H2"), TextWrapping = TextWrapping.Wrap });
            root.Children.Add(new TextBlock { Text = T("Publish_IntroInApp"), Style = S("MutedText"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 2) });

            _connection = new StackPanel();
            root.Children.Add(_connection);
            _status = new TextBlock { Style = S("Hint"), Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap };
            root.Children.Add(_status);

            _choices = new StackPanel();
            root.Children.Add(_choices);
            _choices.Children.Add(Label(T("Publish_IfExists")));
            _ifExists = new ComboBox();
            System.Windows.Automation.AutomationProperties.SetName(_ifExists, T("Publish_IfExists"));
            foreach (var (tag, key) in new[] { ("Ask", "Publish_ExistsAsk"), ("Update", "Publish_ExistsUpdate"), ("Supersede", "Publish_ExistsSupersede"), ("CreateNew", "Publish_ExistsNew"), ("Fail", "Publish_ExistsFail") })
                _ifExists.Items.Add(new ComboBoxItem { Tag = tag, Content = T(key) });
            _ifExists.SelectedIndex = 0;
            _choices.Children.Add(_ifExists);
            _existsNote = new TextBlock { Style = S("Hint"), Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
            _existsNote.SetResourceReference(TextBlock.ForegroundProperty, "Warning");
            _choices.Children.Add(_existsNote);
            _matches = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0) };
            _choices.Children.Add(_matches);

            // A new app that supersedes the earlier version: how Intune treats that version on the devices.
            _supersedePanel = new StackPanel { Visibility = Visibility.Collapsed };
            _supersedePanel.Children.Add(Label(T("Publish_SupersedeMode")));
            _supersedeMode = new ComboBox();
            System.Windows.Automation.AutomationProperties.SetName(_supersedeMode, T("Publish_SupersedeMode"));
            _supersedeMode.Items.Add(new ComboBoxItem { Tag = "Update", Content = T("Publish_SupersedeUpdate") });
            _supersedeMode.Items.Add(new ComboBoxItem { Tag = "Replace", Content = T("Publish_SupersedeReplace") });
            _supersedeMode.SelectedIndex = 0;
            _supersedePanel.Children.Add(_supersedeMode);
            _supersedePanel.Children.Add(new TextBlock { Text = T("Publish_SupersedeHint"), Style = S("Hint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
            _choices.Children.Add(_supersedePanel);

            _choices.Children.Add(Label(T("Publish_Assign")));
            _assign = new ComboBox();
            System.Windows.Automation.AutomationProperties.SetName(_assign, T("Publish_Assign"));
            foreach (var (tag, key) in new[]
            {
                ("none|AllUsers", "Publish_AssignNone"), ("available|Group", "Publish_AssignAvailableGroup"), ("available|AllUsers", "Publish_AssignAvailableAll"),
                ("required|Group", "Publish_AssignRequiredGroup"), ("required|AllUsers", "Publish_AssignRequiredUsers"), ("required|AllDevices", "Publish_AssignRequiredDevices"),
                ("uninstall|Group", "Publish_AssignUninstallGroup"), ("uninstall|AllDevices", "Publish_AssignUninstallDevices")
            })
                _assign.Items.Add(new ComboBoxItem { Tag = tag, Content = T(key) });
            _assign.SelectedIndex = 0;
            _choices.Children.Add(_assign);
            _choices.Children.Add(Hint(T("Publish_AssignHint")));
            _groupPanel = new StackPanel { Visibility = Visibility.Collapsed };
            var groupGrid = new Grid();
            groupGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            groupGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            groupGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            var grpLeft = new StackPanel();
            grpLeft.Children.Add(Label(T("Publish_Group")));
            _group = new ComboBox { IsEditable = true, FontFamily = Ui.Font("MonoFont") };
            System.Windows.Automation.AutomationProperties.SetName(_group, T("Publish_Group"));
            Ui.BindGroupPresets(_group);
            grpLeft.Children.Add(_group);
            var grpRight = new StackPanel();
            grpRight.Children.Add(Label(T("Publish_GroupName")));
            _groupName = new TextBox();
            System.Windows.Automation.AutomationProperties.SetName(_groupName, T("Publish_GroupName"));
            grpRight.Children.Add(_groupName);
            Grid.SetColumn(grpRight, 2);
            groupGrid.Children.Add(grpLeft);
            groupGrid.Children.Add(grpRight);
            _groupPanel.Children.Add(groupGrid);
            _groupPanel.Children.Add(Hint(T("Publish_GroupNameHint")));
            _choices.Children.Add(_groupPanel);
            _choices.Children.Add(_fields.Times);

            // Advanced: the script in its own PowerShell window, or its command to copy (automation), with the connection of
            // this computer.
            _toggleAdvanced = MakeButton(T("Publish_ShowAdvanced"), "GhostButton", (s, e) => ToggleAdvanced(), 0);
            _toggleAdvanced.HorizontalAlignment = HorizontalAlignment.Left;
            _toggleAdvanced.Margin = new Thickness(-8, 14, 0, 0);
            _choices.Children.Add(_toggleAdvanced);
            _advanced = new StackPanel { Visibility = Visibility.Collapsed };
            _advanced.Children.Add(Label(T("Publish_ExcludeGroup")));
            _excludeGroup = new TextBox { FontFamily = Ui.Font("MonoFont") };
            System.Windows.Automation.AutomationProperties.SetName(_excludeGroup, T("Publish_ExcludeGroup"));
            _advanced.Children.Add(_excludeGroup);
            _advanced.Children.Add(Hint(T("Publish_ExcludeGroupHint")));
            _advanced.Children.Add(_fields.Devices);
            _doForeground = new CheckBox { Style = S("Switch"), Content = T("Publish_DoForeground"), Margin = new Thickness(0, 12, 0, 0) };
            _enforceSig = new CheckBox { Style = S("Switch"), Content = T("Publish_EnforceSig"), Margin = new Thickness(0, 6, 0, 0) };
            _advanced.Children.Add(_doForeground);
            // Intune can check the signature of the detection script only when it is signed (Settings > Components).
            if (PackageSigner.DetectionScriptSigned(Path.GetDirectoryName(publishScript)))
            {
                _advanced.Children.Add(_enforceSig);
                _advanced.Children.Add(Hint(T("Publish_EnforceSigHint")));
            }
            _advanced.Children.Add(Label(T("Publish_Command")));
            _command = new TextBox { IsReadOnly = true, FontFamily = Ui.Font("MonoFont"), FontSize = 12, TextWrapping = TextWrapping.Wrap, MinHeight = 58, VerticalContentAlignment = VerticalAlignment.Top };
            System.Windows.Automation.AutomationProperties.SetName(_command, T("Publish_Command"));
            _advanced.Children.Add(_command);
            var advancedBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            advancedBar.Children.Add(MakeButton(T("Publish_RunWindow"), "SecondaryButton", (s, e) => RunInWindow(), 0));
            advancedBar.Children.Add(MakeButton(T("Publish_CopyCommand"), "SecondaryButton", (s, e) => { if (Check() is PublishOptions o) { Ui.CopyText(IntunePublisher.CommandLine(_script, o)); Ui.FlashButtonText((Button)s, T("Common_Copied")); } }));
            _advanced.Children.Add(advancedBar);
            _choices.Children.Add(_advanced);

            // Sticky footer outside ScrollViewer: buttons stay visible even when related apps or advanced options expand.
            var footer = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(24, 14, 24, 18) };
            footer.SetResourceReference(Border.BorderBrushProperty, "Line");
            var bar = new DockPanel { LastChildFill = false };
            var guide = MakeButton(T("Publish_Guide"), "GhostButton", (s, e) => Ui.OpenPath(AppInfo.PublishDocsUrl), 0);
            DockPanel.SetDock(guide, Dock.Left);
            bar.Children.Add(guide);
            var validate = MakeButton(T("Publish_Validate"), "GhostButton", async (s, e) => await ValidatePackageAsync((Button)s), 4);
            DockPanel.SetDock(validate, Dock.Left);
            bar.Children.Add(validate);
            _publish = MakeButton(T("Publish_PublishNow"), "PrimaryButton", async (s, e) => await PublishAsync());
            DockPanel.SetDock(_publish, Dock.Right);
            bar.Children.Add(_publish);
            var cancel = Cancel(MakeButton(T("Common_Cancel"), "SecondaryButton", (s, e) => { _cts?.Cancel(); DialogResult = false; }));
            DockPanel.SetDock(cancel, Dock.Right);
            bar.Children.Add(cancel);
            footer.Child = bar;
            DockPanel.SetDock(footer, Dock.Bottom);

            var shell = new DockPanel();
            shell.Children.Add(footer);
            shell.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root });
            Content = shell;

            _group.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) => UpdateCommand()));
            _group.SelectionChanged += (s, e) =>
            {
                if (_group.SelectedItem is ComboBoxItem ci && ci.Tag is string id)
                {
                    var preset = (ConfigStore.Current.SavedGroups ?? new List<EntraGroupPreset>()).FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
                    if (preset != null && !string.IsNullOrWhiteSpace(preset.Name)) _groupName.Text = preset.Name;
                }
                UpdateCommand();
            };
            _ifExists.SelectionChanged += (s, e) => { ForgetMatches(); UpdateCommand(); };
            _assign.SelectionChanged += (s, e) => UpdateCommand();
            _supersedeMode.SelectionChanged += (s, e) => UpdateCommand();
            _excludeGroup.TextChanged += (s, e) => UpdateCommand();
            _fields.Changed += UpdateCommand;
            _doForeground.Checked += (s, e) => UpdateCommand();
            _doForeground.Unchecked += (s, e) => UpdateCommand();
            _enforceSig.Checked += (s, e) => UpdateCommand();
            _enforceSig.Unchecked += (s, e) => UpdateCommand();
            Closed += (s, e) => { _cts?.Cancel(); _cts?.Dispose(); _cts = null; };
            UpdateCommand();
            RenderConnection();
        }

        private static string TagOf(ComboBox combo) => (combo.SelectedItem as ComboBoxItem)?.Tag as string ?? "";

        private void ToggleAdvanced()
        {
            bool show = _advanced.Visibility != Visibility.Visible;
            _advanced.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            _toggleAdvanced.Content = show ? T("Publish_HideAdvanced") : T("Publish_ShowAdvanced");
        }

        /// <summary>The connection card: signed in, registration known but no session, or nothing configured.</summary>
        private void RenderConnection()
        {
            _connection.Children.Clear();
            bool signedIn = IntuneConnection.IsSignedIn;
            var box = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 12, 14, 12),
                Margin = new Thickness(0, 14, 0, 0)
            };
            box.SetResourceReference(Border.BackgroundProperty, signedIn ? "SuccessSoft" : "BrandSoft");
            var dock = new DockPanel();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            DockPanel.SetDock(buttons, Dock.Right);
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var icon = new TextBlock { Text = signedIn ? "" : "", Style = S("Icon"), FontSize = 18, Margin = new Thickness(0, 2, 12, 0), VerticalAlignment = VerticalAlignment.Top };
            icon.SetResourceReference(TextBlock.ForegroundProperty, signedIn ? "Success" : "Brand");
            DockPanel.SetDock(icon, Dock.Left);
            if (IntuneConnection.IsConfigured && IntuneConnection.NeedsSetup)
            {
                // The registration is gone or disabled, or the certificate cannot be used: the way out is a new connection.
                string problem = IntuneConnection.Problem;
                var broken = problem.Length == 0 ? AppCertificate.Describe(IntuneConnection.CertificateThumbprint) : null;
                text.Children.Add(new TextBlock { Text = problem.Length > 0 ? T("Settings_IntuneProblemTitle") : T("Publish_CertBroken"), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                text.Children.Add(new TextBlock
                {
                    Text = problem.Length > 0 ? problem
                        : broken != null && broken.Expired ? T("Settings_IntuneCertExpired", broken.NotAfter.ToString("d", J365.IntunePSApp.Localization.Loc.Instance.Culture)) : T("Auth_ErrCertMissing"),
                    Style = S("MutedText"), TextWrapping = TextWrapping.Wrap
                });
                buttons.Children.Add(MakeButton(T("Settings_IntuneReconnect"), "PrimaryButton", async (s, e) => await ConnectAsync(true), 0));
            }
            else if (signedIn && IntuneConnection.UsesCertificate)
            {
                // The application publishes with the certificate of this computer: nothing to sign in.
                var cert = AppCertificate.Describe(IntuneConnection.CertificateThumbprint);
                text.Children.Add(new TextBlock { Text = T("Publish_ConnectedCert"), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                text.Children.Add(new TextBlock { Text = T("Publish_ConnectedCertHint", IntuneConnection.TenantLabel, cert == null ? "?" : cert.NotAfter.ToString("d", J365.IntunePSApp.Localization.Loc.Instance.Culture)), Style = S("MutedText"), TextWrapping = TextWrapping.Wrap });
                buttons.Children.Add(MakeButton(T("Publish_ChangeConnection"), "SecondaryButton", async (s, e) => await ConnectAsync(true), 0));
            }
            else if (signedIn)
            {
                text.Children.Add(new TextBlock { Text = T("Publish_ConnectedAs", IntuneConnection.Account), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                text.Children.Add(new TextBlock { Text = T("Publish_ConnectedHint", IntuneConnection.SessionTenant.Length > 0 ? IntuneConnection.SessionTenant : IntuneConnection.TenantId), Style = S("MutedText"), TextWrapping = TextWrapping.Wrap });
                // A user connection depends on the role of the account (PIM): the certificate does not.
                text.Children.Add(new TextBlock { Text = T("Publish_DelegatedHint"), Style = S("Hint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
                var useCert = MakeButton(T("Publish_UseCert"), "LinkButton", async (s, e) => await ConnectAsync(true), 0);
                useCert.HorizontalAlignment = HorizontalAlignment.Left;
                useCert.Margin = new Thickness(0, 2, 0, 0);
                text.Children.Add(useCert);
                buttons.Children.Add(MakeButton(T("Publish_SwitchAccount"), "SecondaryButton", async (s, e) => await ConnectAsync(false), 0));
            }
            else if (IntuneConnection.IsConfigured)
            {
                text.Children.Add(new TextBlock { Text = T("Publish_NotSignedIn"), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                text.Children.Add(new TextBlock { Text = T("Publish_NotSignedInHint"), Style = S("MutedText"), TextWrapping = TextWrapping.Wrap });
                buttons.Children.Add(MakeButton(T("Publish_SignIn"), "SecondaryButton", async (s, e) => await ConnectAsync(false), 0));
            }
            else
            {
                text.Children.Add(new TextBlock { Text = T("Publish_NotConnected"), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                text.Children.Add(new TextBlock { Text = T("Publish_NotConnectedHint", IntuneConnection.RegistrationName), Style = S("MutedText"), TextWrapping = TextWrapping.Wrap });
                buttons.Children.Add(MakeButton(T("Publish_SetupAuto"), "PrimaryButton", async (s, e) => await ConnectAsync(true), 0));
            }
            dock.Children.Add(icon);
            dock.Children.Add(buttons);
            dock.Children.Add(text);
            box.Child = dock;
            _connection.Children.Add(box);
            // Connected, but Intune refuses: the tenant has no Intune (known for certain), or the lookup was refused. The
            // publication would stop at its first request: why, and what to do, before anything is sent.
            if (signedIn && !IntuneConnection.NeedsSetup && (IntuneSubscription.Blocks || _refusal != null)) _connection.Children.Add(RefusalBox());
            _publish.Content = signedIn && !IntuneConnection.NeedsSetup ? T("Publish_PublishNow") : T("Publish_SignInAndPublish");
        }

        private Border RefusalBox()
        {
            bool noPlan = IntuneSubscription.Blocks;
            var panel = new StackPanel();
            panel.Children.Add(new TextBlock { Text = noPlan ? T("Publish_NoPlanTitle") : T("Publish_RefusedTitle"), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            string why = noPlan ? IntuneDiagnosis.Causes(null, IntuneConnection.UsesCertificate)[0] : IntuneConnectUi.RefusalText(_refusal);
            // What the answer rests on: the plan of Intune found in the tenant and its status.
            if (noPlan && IntuneSubscription.FoundLine is { Length: > 0 } found) why += Environment.NewLine + found;
            panel.Children.Add(new TextBlock { Text = why, Style = S("MutedText"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
            var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            if (noPlan) actions.Children.Add(MakeButton(T(IntuneSubscription.FixLabelKey), "SecondaryButton", (s, e) => MainWindow.OpenUrl(IntuneSubscription.FixUrl), 0));
            actions.Children.Add(MakeButton(noPlan ? T("Settings_IntuneCheckPlanAgain") : T("Settings_IntuneCheckPlan"), "SecondaryButton", async (s, e) => await CheckPlanAsync(), noPlan ? 8 : 0));
            if (actions.Children.Count > 0) panel.Children.Add(actions);
            var refusalBorder = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 12, 14, 12), Margin = new Thickness(0, 8, 0, 0), Child = panel };
            refusalBorder.SetResourceReference(Border.BackgroundProperty, "WarningSoft");
            return refusalBorder;
        }

        /// <summary>"Check the subscription" from the dialog: an administrator signs in in the browser, the result is shown here.</summary>
        private async Task CheckPlanAsync()
        {
            if (_busy) return;
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            SetBusy(true, T("Settings_IntuneCheckingPlan"));
            try { await IntuneConnectUi.CheckPlanAsync(_cts.Token); }
            finally
            {
                SetBusy(false);
                if (IsLoaded) RenderConnection();
            }
        }

        private void SetBusy(bool busy, string status = null)
        {
            _busy = busy;
            _publish.IsEnabled = !busy;
            _connection.IsEnabled = !busy;
            // The options were read when Publish was pressed: a choice changed now would not be the one published.
            _choices.IsEnabled = !busy;
            _status.Text = status ?? "";
            _status.Visibility = string.IsNullOrEmpty(status) ? Visibility.Collapsed : Visibility.Visible;
        }

        private async Task ConnectAsync(bool setup)
        {
            if (_busy) return;
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            // A refusal belongs to the connection that met it: another account, the certificate or a new connection is
            // asked again by the next lookup. So do the apps found: an app of one tenant is not in another.
            _refusal = null;
            ForgetMatches();
            SetBusy(true, setup ? null : T("Publish_SigningIn"));
            try
            {
                // The connection window shows its own steps, over this dialog.
                if (setup) ConnectWindow.Run(this);
                else await IntuneConnectUi.SignInAsync(null, _cts.Token);
            }
            finally
            {
                SetBusy(false);
                if (IsLoaded)
                {
                    RenderConnection();
                    UpdateCommand();
                }
            }
        }

        private PublishOptions Options()
        {
            var assign = TagOf(_assign).Split('|');
            var o = new PublishOptions
            {
                // The connection of this computer: the command copied or run in a window uses it too.
                TenantId = IntuneConnection.TenantId,
                ClientId = IntuneConnection.ClientId,
                IfExists = TagOf(_ifExists),
                SupersedenceType = TagOf(_supersedeMode) == "Replace" ? "Replace" : "Update",
                AssignIntent = assign[0],
                AssignTo = assign.Length > 1 ? assign[1] : "AllUsers",
                GroupId = Ui.ExtractGroupId(_group.Text),
                ExcludeGroupId = Ui.ExtractGroupId(_excludeGroup?.Text),
                DeliveryOptimizationPriority = _doForeground?.IsChecked == true ? "foreground" : "notConfigured",
                EnforceSignatureCheck = _enforceSig?.IsChecked == true,
                // The command copied or run in a window connects the same way as the application.
                CertificateThumbprint = IntuneConnection.UsesCertificate ? IntuneConnection.CertificateThumbprint : ""
            };
            _fields.For(o.AssignIntent, Superseding);
            _fields.Read(o);
            return o;
        }

        private void RememberSelectedGroup(PublishOptions o)
        {
            if (o != null && o.AssignIntent != "none" && o.AssignTo == "Group" && IntunePublisher.IsGuid(o.GroupId))
                IntunePublisher.RememberGroup(o.GroupId, _groupName?.Text);
        }

        /// <summary>The app chosen in the list of apps with this name ("new", "supersede:id" or the id to update), or null.</summary>
        private string ChosenMatch() => _matches.Visibility == Visibility.Visible
            ? _matches.Children.OfType<RadioButton>().FirstOrDefault(r => r.IsChecked == true)?.Tag as string : null;

        private bool Superseding => TagOf(_ifExists) == "Supersede" || (ChosenMatch()?.StartsWith("supersede:", StringComparison.Ordinal) ?? false);

        private void UpdateCommand()
        {
            var o = Options();
            _supersedePanel.Visibility = Superseding ? Visibility.Visible : Visibility.Collapsed;
            _groupPanel.Visibility = o.AssignIntent != "none" && o.AssignTo == "Group" ? Visibility.Visible : Visibility.Collapsed;
            if (string.IsNullOrWhiteSpace(o.TenantId)) o.TenantId = "<tenant>";
            if (string.IsNullOrWhiteSpace(o.ClientId)) o.ClientId = "<client-id>";
            if (string.IsNullOrWhiteSpace(o.GroupId)) o.GroupId = "<group-id>";
            _command.Text = IntunePublisher.CommandLine(_script, o);
        }

        /// <summary>The options when they are valid; otherwise a message and null.</summary>
        private PublishOptions Check()
        {
            var o = Options();
            string problem = IntunePublisher.Check(o);
            if (problem != null)
            {
                Ui.Warn(problem is "Publish_InvalidTenant" or "Publish_InvalidClient" ? T("Publish_SetupFirst") : T(problem));
                return null;
            }
            return o;
        }

        private async Task ValidatePackageAsync(Button button)
        {
            button.IsEnabled = false;
            try
            {
                if (await Task.Run(() => PowerShellPolicy.IsRestricted)) { Ui.Warn(T("Err_PowerShellRestricted")); return; }
                var result = await Task.Run(() => IntunePublisher.Validate(_script));
                new TextViewerWindow(T("Publish_ValidateTitle"), result.Output, powerShell: false) { Owner = this, Width = 760, Height = 460 }.ShowDialog();
            }
            catch (Exception ex) { Ui.Error(ex.Message); }
            finally { button.IsEnabled = true; }
        }

        /// <summary>The list of apps goes away: the next click asks Intune again.</summary>
        private void ForgetMatches()
        {
            _existsNote.Visibility = Visibility.Collapsed;
            _matches.Visibility = Visibility.Collapsed;
            _matches.Children.Clear();
            _newer.Clear();
            _sameProductFound = false;
        }

        /// <summary>The apps found whose version is newer than the one of this package: updating one of them goes back.</summary>
        private readonly Dictionary<string, (string Name, string Version)> _newer = new Dictionary<string, (string, string)>();

        /// <summary>
        /// The apps of the tenant named like this one: update one of them (a new version keeps its assignments), create a new
        /// app that supersedes the newest earlier version (a gradual rollout), or create another app.
        /// </summary>
        /// <param name="architecture">The devices this package is for, as its metadata says it (empty: unknown).</param>
        /// <param name="account">system or user: who it is installed for.</param>
        private void ShowMatches(List<RelatedApp> found, string architecture, string account)
        {
            ForgetMatches();
            var others = found.Where(f => !f.IsFor(architecture, account)).ToList();
            var same = found.Except(others).ToList();
            _sameProductFound = same.Any(f => f.SameMark);
            _existsNote.Text = T("Publish_RelatedFound", _appName, found.Count) + (found.Any(f => f.SameMark && !string.Equals(f.Name, _displayName, StringComparison.OrdinalIgnoreCase)) ? " " + T("Publish_SameProductNote") : "")
                + (others.Count > 0 ? " " + T("Publish_OtherTargetNote") : "");
            _existsNote.Visibility = Visibility.Visible;
            RadioButton Choice(string tag, string text, bool chosen)
            {
                var radio = new ShortcutRadioButton { GroupName = "intuneApp", Tag = tag, Margin = new Thickness(0, 4, 0, 0), IsChecked = chosen, Content = text };
                radio.Checked += (s, e) => UpdateCommand();
                if (_matches.Children.Count < 9) RadioShortcut.SetKeys(radio, "Alt+" + (_matches.Children.Count + 1));
                return radio;
            }
            // Only an app with exactly this name is chosen for the user (the list starts with it); otherwise "create a new
            // app" is, so a click never replaces the content of an app with another name.
            bool preselected = false;
            foreach (var app in same.Take(8))
            {
                var (id, name, version, sameMark) = (app.Id, app.Name, app.Version, app.SameMark);
                bool exact = string.Equals(name, _displayName, StringComparison.OrdinalIgnoreCase);
                // Since 2.5 the name in Intune carries no version: "the same version" is told by the version itself.
                int order = _appVersion.Length > 0 && version.Length > 0 ? VersionUtil.Compare(version, _appVersion) : -1;
                if (order > 0) _newer[id] = (name, version);
                string label = order > 0 ? T("Publish_UpdateNewer", name, version)
                    : sameMark && !exact ? T("Publish_UpdateSameProduct", name, string.IsNullOrEmpty(version) ? "?" : version)
                    : order == 0 ? T("Publish_UpdateSame", name) : T("Publish_UpdateOlder", name, string.IsNullOrEmpty(version) ? "?" : version);
                _matches.Children.Add(Choice(id, label, exact && !preselected));
                preselected |= exact;
            }
            // The newest earlier version can also be superseded by a new app: Intune then moves the devices that have it to
            // this version group by group, as the new app is assigned, and the earlier app stays for a rollback.
            var earlier = same.Where(f => _appVersion.Length == 0 || f.Version.Length == 0 || VersionUtil.Compare(f.Version, _appVersion) < 0)
                .OrderByDescending(f => f.Version, Comparer<string>.Create(VersionUtil.Compare)).FirstOrDefault();
            if (earlier != null)
                _matches.Children.Add(Choice("supersede:" + earlier.Id, T("Publish_SupersedeOlder", PublishTexts.AppLabel(earlier.Name, earlier.Version)), false));
            foreach (var app in others.Take(4))
                _matches.Children.Add(Choice(app.Id, T("Publish_UpdateOtherTarget", app.Name, string.IsNullOrEmpty(app.Version) ? "?" : app.Version, app.Target), false));
            _matches.Children.Add(Choice("new", T("Publish_CreateNewApp", _displayName), !preselected));
            _matches.Visibility = Visibility.Visible;
            UpdateCommand();
        }

        /// <summary>Capture mode: the list as it shows after the lookup, with the supersedence chosen (nothing is asked to Intune).</summary>
        public void ShowSampleMatches(List<RelatedApp> found)
        {
            ShowMatches(found, "", "");
            if (_matches.Children.OfType<RadioButton>().FirstOrDefault(r => (r.Tag as string)?.StartsWith("supersede:", StringComparison.Ordinal) == true) is RadioButton supersede)
                supersede.IsChecked = true;
        }

        /// <summary>Capture mode: an assignment with its times, its filter and the advanced options (nothing is asked to Intune).</summary>
        public void ShowSampleAssignment()
        {
            _assign.SelectedItem = _assign.Items.OfType<ComboBoxItem>().First(i => (string)i.Tag == "available|AllUsers");
            _fields.Show(new PublishOptions { AvailableTime = "2027-03-15 08:00", FilterId = "7c1f0e52-6a3b-4d8e-9b27-5e4c3a2d1f60", FilterMode = "exclude", AutoUpdate = true });
            if (_advanced.Visibility != Visibility.Visible) ToggleAdvanced();
            UpdateLayout();
            var scroller = ((DockPanel)Content).Children.OfType<ScrollViewer>().First();
            scroller.ScrollToVerticalOffset(_assign.TranslatePoint(default, (UIElement)scroller.Content).Y - 40);
        }

        /// <summary>Publishes inside the application: signs in when needed and settles what to do with an app of the same name.</summary>
        private async Task PublishAsync()
        {
            if (_busy) return;
            if (!IntuneConnection.IsSignedIn || IntuneConnection.NeedsSetup)
            {
                // Not connected, the registration gone, or a certificate that cannot be used: the connection window. A user
                // connection without a session signs in again.
                await ConnectAsync(IntuneConnection.NeedsSetup);
                if (!IntuneConnection.IsSignedIn || IntuneConnection.NeedsSetup) return;
            }
            var o = Check();
            if (o == null) return;
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            if (o.IfExists == "Ask" && _matches.Visibility == Visibility.Visible)
            {
                // Second click: the app chosen in the list (a previous version to update or to supersede, or a new app).
                var chosen = ChosenMatch();
                if (chosen == null) return;
                if (chosen == "new")
                {
                    // A second app of the same product: both would install it on the same devices, compete for Windows Installer
                    // and satisfy each other's detection. Said plainly before anything is created.
                    if (_sameProductFound && !Ui.Confirm(T("Publish_DuplicateProduct"), T("Publish_CreateAnyway"), T("Common_Cancel"), danger: true)) return;
                    o.IfExists = "CreateNew";
                }
                else if (chosen.StartsWith("supersede:", StringComparison.Ordinal)) { o.IfExists = "Supersede"; o.AppId = chosen.Substring("supersede:".Length); }
                else
                {
                    if (_newer.TryGetValue(chosen, out var newer)
                        && !Ui.Confirm(T("Publish_ConfirmOlder", newer.Name, newer.Version, _appVersion), T("Publish_GoBack", _appVersion), T("Common_Cancel"), danger: true)) return;
                    o.IfExists = "Update";
                    o.AppId = chosen;
                }
            }
            else if (o.IfExists == "Ask")
            {
                SetBusy(true, T("Publish_LookingForApp"));
                try
                {
                    var found = await IntuneConnection.FindRelatedAppsAsync(_appName, _cts.Token, _markNote);
                    var package = await Task.Run(() => PackageLayout.ReadMetadata(Path.GetDirectoryName(_script)));
                    SetBusy(false);
                    _refusal = null;
                    RenderConnection();
                    if (found.Count > 0)
                    {
                        // The user decides here, before anything is sent.
                        ShowMatches(found, package?["architecture"]?.ToString(), package?["installExperience"]?.ToString());
                        return;
                    }
                    o.IfExists = "Fail";   // nothing with this name: create (and stop if one appears meanwhile)
                }
                catch (OperationCanceledException) { SetBusy(false); return; }
                catch (Exception ex)
                {
                    SetBusy(false);
                    // A refusal of Intune would stop the publication as well: the dialog says why and what to do, and
                    // nothing is started. Any other failure of the lookup only means that the user says what to do with
                    // an app of the same name.
                    if (IntuneDiagnosis.IsRefusal(ex)) _refusal = ex;
                    else if (ex is AuthException) Ui.Error(T("Auth_Failed", ex.Message));
                    else Ui.Warn(T("Publish_LookupFailed", ex.Message));
                    RenderConnection();
                    return;
                }
            }
            if (!ConfirmBroad(o)) return;
            RememberSelectedGroup(o);
            InAppOptions = o;
            DialogResult = true;
        }

        /// <summary>An assignment to the whole tenant (no group) that installs or uninstalls by itself is confirmed first.</summary>
        private static bool ConfirmBroad(PublishOptions o)
        {
            if (o.AssignTo == "Group" || o.AssignIntent is not ("required" or "uninstall")) return true;
            return Ui.Confirm(T(o.AssignIntent == "uninstall" ? "Publish_ConfirmUninstallBroad" : "Publish_ConfirmBroad"), danger: true);
        }

        /// <summary>The publication in its own PowerShell window (it signs in by itself).</summary>
        private void RunInWindow()
        {
            var o = Check();
            if (o == null) return;
            if (!ConfirmBroad(o)) return;
            RememberSelectedGroup(o);
            try
            {
                Started = IntunePublisher.Launch(_script, o);
                DialogResult = true;
            }
            catch (Exception ex) { Ui.Error(ex.Message); }
        }
    }
}
