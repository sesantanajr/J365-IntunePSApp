using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;
using J365.IntunePSApp.Core;
using Microsoft.Win32;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Views
{
    /// <summary>Creates a styled AvalonEdit PowerShell editor matching the active J365 light or dark theme.</summary>
    internal static class CodeEditors
    {
        public static TextEditor CreatePowerShellEditor(string text, bool isReadOnly, double minHeight = 200)
        {
            var ed = new TextEditor
            {
                Text = text ?? "",
                IsReadOnly = isReadOnly,
                FontFamily = Ui.Font("MonoFont"),
                FontSize = 12.5,
                ShowLineNumbers = true,
                WordWrap = false,
                MinHeight = minHeight,
                Padding = new Thickness(8),
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            ed.SetResourceReference(Control.BackgroundProperty, "Surface");
            ed.SetResourceReference(Control.ForegroundProperty, "Ink");
            ed.SetResourceReference(Control.BorderBrushProperty, "Line");
            ed.BorderThickness = new Thickness(1);
            try { ed.SyntaxHighlighting = HighlightingManager.Instance.GetDefinition("PowerShell"); } catch { }
            return ed;
        }
    }

    /// <summary>Converts a portable folder, standalone .exe, or .zip archive into an enterprise .msi via bundled WiX Toolset 3.14.</summary>
    public sealed class MsiWrapperDialog : DialogWindow
    {
        private readonly TextBox _source, _name, _publisher, _version, _mainExe;
        private readonly ComboBox _arch;
        private readonly CheckBox _startMenu, _desktop;
        private readonly TextBlock _upgradePreview, _status;
        private readonly Button _buildBtn;

        public string GeneratedMsiPath { get; private set; }

        public MsiWrapperDialog()
        {
            Title = T("MsiWrap_Title");
            Width = 640;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;

            var root = new StackPanel { Margin = new Thickness(24, 20, 24, 18) };
            root.Children.Add(new TextBlock { Text = T("MsiWrap_Title"), Style = S("H2") });
            root.Children.Add(new TextBlock { Text = T("MsiWrap_Subtitle"), Style = S("MutedText"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 12) });

            root.Children.Add(Label(T("MsiWrap_Source")));
            var srcGrid = new Grid();
            srcGrid.ColumnDefinitions.Add(new ColumnDefinition());
            srcGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            srcGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _source = new TextBox();
            srcGrid.Children.Add(_source);
            var pickFile = MakeButton(T("MsiWrap_PickFile"), "SecondaryButton", (s, e) => PickFile());
            Grid.SetColumn(pickFile, 1);
            srcGrid.Children.Add(pickFile);
            var pickFolder = MakeButton(T("MsiWrap_PickFolder"), "SecondaryButton", (s, e) => PickFolder());
            Grid.SetColumn(pickFolder, 2);
            srcGrid.Children.Add(pickFolder);
            root.Children.Add(srcGrid);

            var row1 = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            row1.ColumnDefinitions.Add(new ColumnDefinition());
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            row1.ColumnDefinitions.Add(new ColumnDefinition());
            var left1 = new StackPanel();
            left1.Children.Add(Label(T("Ed_AppName")));
            _name = new TextBox();
            left1.Children.Add(_name);
            var right1 = new StackPanel();
            right1.Children.Add(Label(T("Ed_Vendor")));
            _publisher = new TextBox { Text = string.IsNullOrWhiteSpace(ConfigStore.Current.CompanyName) ? AppInfo.Brand : ConfigStore.Current.CompanyName };
            right1.Children.Add(_publisher);
            Grid.SetColumn(right1, 2);
            row1.Children.Add(left1);
            row1.Children.Add(right1);
            root.Children.Add(row1);

            var row2 = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            row2.ColumnDefinitions.Add(new ColumnDefinition());
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            row2.ColumnDefinitions.Add(new ColumnDefinition());
            var left2 = new StackPanel();
            left2.Children.Add(Label(T("Ed_Version")));
            _version = new TextBox { Text = "1.0.0" };
            left2.Children.Add(_version);
            var right2 = new StackPanel();
            right2.Children.Add(Label(T("Ed_Arch")));
            _arch = new ComboBox();
            _arch.Items.Add(new ComboBoxItem { Tag = "x64", Content = T("Opt_ArchX64") });
            _arch.Items.Add(new ComboBoxItem { Tag = "x86", Content = T("Opt_ArchX86") });
            _arch.SelectedIndex = 0;
            right2.Children.Add(_arch);
            Grid.SetColumn(right2, 2);
            row2.Children.Add(left2);
            row2.Children.Add(right2);
            root.Children.Add(row2);

            root.Children.Add(Label(T("MsiWrap_MainExe")));
            _mainExe = new TextBox();
            root.Children.Add(_mainExe);
            root.Children.Add(Hint(T("MsiWrap_MainExeHint")));

            _startMenu = new CheckBox { Style = S("Switch"), Content = T("MsiWrap_StartMenu"), IsChecked = true, Margin = new Thickness(0, 14, 0, 0) };
            _desktop = new CheckBox { Style = S("Switch"), Content = T("MsiWrap_Desktop"), IsChecked = false, Margin = new Thickness(0, 6, 0, 0) };
            root.Children.Add(_startMenu);
            root.Children.Add(_desktop);

            _upgradePreview = new TextBlock { Style = S("Hint"), FontFamily = Ui.Font("MonoFont"), Margin = new Thickness(0, 12, 0, 0) };
            root.Children.Add(_upgradePreview);
            _status = new TextBlock { Style = S("Hint"), Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            root.Children.Add(_status);

            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            bar.Children.Add(Cancel(MakeButton(T("Common_Cancel"), "SecondaryButton", (s, e) => DialogResult = false)));
            _buildBtn = MakeButton(T("MsiWrap_Build"), "PrimaryButton", async (s, e) => await BuildAsync());
            bar.Children.Add(_buildBtn);
            root.Children.Add(bar);

            _name.TextChanged += (s, e) => UpdateUpgradeCode();
            _publisher.TextChanged += (s, e) => UpdateUpgradeCode();
            UpdateUpgradeCode();
            if (!MsiWrapperBuilder.IsWixAvailable)
            {
                _status.Text = T("MsiWrap_WixMissing");
                _status.Visibility = Visibility.Visible;
            }
            Content = root;
        }

        private void PickFile()
        {
            var dlg = new OpenFileDialog { Filter = "Portable (*.exe;*.zip;*.7z)|*.exe;*.zip;*.7z|All (*.*)|*.*" };
            if (dlg.ShowDialog(this) != true) return;
            _source.Text = dlg.FileName;
            if (string.IsNullOrWhiteSpace(_name.Text)) _name.Text = Names.CleanAppName(Path.GetFileNameWithoutExtension(dlg.FileName));
            if (dlg.FileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) _mainExe.Text = Path.GetFileName(dlg.FileName);
        }

        private void PickFolder()
        {
            var dlg = new OpenFolderDialog { Title = T("MsiWrap_PickFolder") };
            if (dlg.ShowDialog(this) != true) return;
            _source.Text = dlg.FolderName;
            if (string.IsNullOrWhiteSpace(_name.Text)) _name.Text = Names.CleanAppName(Path.GetFileName(dlg.FolderName.TrimEnd('\\')));
            var exe = Directory.GetFiles(dlg.FolderName, "*.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (exe != null) _mainExe.Text = Path.GetRelativePath(dlg.FolderName, exe);
        }

        private void UpdateUpgradeCode()
        {
            var guid = MsiWrapperBuilder.DeterministicUpgradeCode(_publisher.Text, _name.Text);
            _upgradePreview.Text = $"UpgradeCode: {{{guid.ToString("D").ToUpperInvariant()}}}  |  MSI Version: {MsiWrapperBuilder.NormalizeMsiVersion(_version.Text)}";
        }

        private async Task BuildAsync()
        {
            if (string.IsNullOrWhiteSpace(_source.Text) || string.IsNullOrWhiteSpace(_name.Text))
            {
                Ui.Warn(T("MsiWrap_Required"));
                return;
            }
            _buildBtn.IsEnabled = false;
            _status.Text = T("MsiWrap_Building");
            _status.Visibility = Visibility.Visible;
            try
            {
                var opt = new MsiWrapperBuilder.WrapperOptions
                {
                    SourcePath = _source.Text.Trim().Trim('"'),
                    AppName = _name.Text.Trim(),
                    Publisher = _publisher.Text.Trim(),
                    Version = _version.Text.Trim(),
                    MainExeRelativePath = _mainExe.Text.Trim(),
                    CreateStartMenuShortcut = _startMenu.IsChecked == true,
                    CreateDesktopShortcut = _desktop.IsChecked == true,
                    Is64Bit = Ui.TagOf(_arch) != "x86"
                };
                GeneratedMsiPath = await MsiWrapperBuilder.BuildAsync(opt, CancellationToken.None);
                DialogResult = true;
            }
            catch (Exception ex)
            {
                _status.Text = ex.Message;
                Ui.Error(ex.Message);
            }
            finally { _buildBtn.IsEnabled = true; }
        }
    }

    /// <summary>Browse and export the 20 bundled Microsoft Intune Endpoint Analytics Proactive Remediation packs.</summary>
    public sealed class RemediationsDialog : DialogWindow
    {
        private readonly ListBox _list;
        private readonly TextBlock _title, _desc, _meta;
        private readonly TextEditor _detectEd, _remediateEd;
        private readonly List<RemediationsService.RemediationItem> _items;
        private RemediationsService.RemediationItem _selected;

        public RemediationsDialog()
        {
            Title = T("Rem_Title");
            Width = 1040;
            Height = 700;
            MinWidth = 860;
            MinHeight = 560;
            _items = RemediationsService.LoadRemediations();

            var root = new Grid { Margin = new Thickness(20) };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            root.ColumnDefinitions.Add(new ColumnDefinition());
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var left = new DockPanel();
            var search = new TextBox { Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(search, Dock.Top);
            left.Children.Add(search);
            _list = new ListBox { ItemContainerStyle = S("AppListItem"), BorderThickness = new Thickness(0), Background = Brushes.Transparent };
            foreach (var item in _items)
            {
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = item.DisplayName, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                var cat = new TextBlock { Text = item.Category, FontSize = 11.5 };
                cat.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                sp.Children.Add(cat);
                _list.Items.Add(new ListBoxItem { Content = sp, Tag = item });
            }
            search.TextChanged += (s, e) =>
            {
                string q = (search.Text ?? "").Trim();
                foreach (ListBoxItem li in _list.Items)
                {
                    var it = (RemediationsService.RemediationItem)li.Tag;
                    li.Visibility = q.Length == 0 || it.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || it.Category.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || it.DisplayDescription.Contains(q, StringComparison.OrdinalIgnoreCase)
                        ? Visibility.Visible : Visibility.Collapsed;
                }
            };
            _list.SelectionChanged += (s, e) => { if (_list.SelectedItem is ListBoxItem li) ShowItem((RemediationsService.RemediationItem)li.Tag); };
            left.Children.Add(_list);
            root.Children.Add(left);

            var right = new DockPanel();
            Grid.SetColumn(right, 2);
            var head = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            _title = new TextBlock { Style = S("H2"), TextWrapping = TextWrapping.Wrap };
            _desc = new TextBlock { Style = S("MutedText"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) };
            _meta = new TextBlock { Style = S("Hint") };
            head.Children.Add(_title);
            head.Children.Add(_desc);
            head.Children.Add(_meta);
            DockPanel.SetDock(head, Dock.Top);
            right.Children.Add(head);

            var tabs = new TabControl();
            _detectEd = CodeEditors.CreatePowerShellEditor("", true, 320);
            _remediateEd = CodeEditors.CreatePowerShellEditor("", true, 320);
            tabs.Items.Add(new TabItem { Header = "Detect.ps1", Content = _detectEd });
            tabs.Items.Add(new TabItem { Header = "Remediate.ps1", Content = _remediateEd });
            right.Children.Add(tabs);
            root.Children.Add(right);

            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            Grid.SetRow(bar, 1);
            Grid.SetColumnSpan(bar, 3);
            bar.Children.Add(MakeButton(T("Rem_ExportSelected"), "SecondaryButton", (s, e) => ExportSelected()));
            bar.Children.Add(MakeButton(T("Rem_ExportAll"), "SecondaryButton", (s, e) => ExportAll()));
            bar.Children.Add(Cancel(MakeButton(T("Common_Close"), "PrimaryButton", (s, e) => Close())));
            root.Children.Add(bar);

            Content = root;
            if (_list.Items.Count > 0) _list.SelectedIndex = 0;
        }

        private void ShowItem(RemediationsService.RemediationItem item)
        {
            _selected = item;
            _title.Text = item.DisplayName;
            _desc.Text = item.DisplayDescription;
            _meta.Text = $"{item.Category}  ·  Run as: {item.RunAs}  ·  64-bit PowerShell: {(item.RunIn64Bit ? "Yes" : "No")}";
            _detectEd.Text = File.Exists(item.DetectPath) ? File.ReadAllText(item.DetectPath) : "";
            _remediateEd.Text = File.Exists(item.RemediatePath) ? File.ReadAllText(item.RemediatePath) : "";
        }

        private void ExportSelected()
        {
            if (_selected == null) return;
            var dlg = new OpenFolderDialog { Title = T("Rem_ExportSelected") };
            if (dlg.ShowDialog(this) != true) return;
            string outDir = RemediationsService.ExportRemediation(_selected, dlg.FolderName);
            Ui.Info(T("Rem_Exported", outDir));
            Ui.OpenPath(outDir);
        }

        private void ExportAll()
        {
            if (_items.Count == 0) return;
            var dlg = new OpenFolderDialog { Title = T("Rem_ExportAll") };
            if (dlg.ShowDialog(this) != true) return;
            foreach (var it in _items) RemediationsService.ExportRemediation(it, dlg.FolderName);
            Ui.Info(T("Rem_ExportedAll", _items.Count, dlg.FolderName));
            Ui.OpenPath(dlg.FolderName);
        }
    }

    /// <summary>Browse and load one of the 5 bundled Enterprise Starter Kits into Batch Packaging.</summary>
    public sealed class StarterKitsDialog : DialogWindow
    {
        public RemediationsService.StarterKitInfo SelectedKit { get; private set; }

        public StarterKitsDialog()
        {
            Title = T("Kit_Title");
            Width = 660;
            Height = 520;
            var kits = RemediationsService.LoadStarterKits();

            var dock = new DockPanel { Margin = new Thickness(22) };
            var head = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            head.Children.Add(new TextBlock { Text = T("Kit_Title"), Style = S("H2") });
            head.Children.Add(new TextBlock { Text = T("Kit_Subtitle"), Style = S("MutedText"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);

            var list = new ListBox { ItemContainerStyle = S("AppListItem"), BorderThickness = new Thickness(0), Background = Brushes.Transparent };
            foreach (var kit in kits)
            {
                var sp = new StackPanel { Margin = new Thickness(4) };
                sp.Children.Add(new TextBlock { Text = $"{kit.Name}  ({kit.AppCount} apps)", FontWeight = FontWeights.SemiBold });
                var d = new TextBlock { Text = kit.Description, TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Margin = new Thickness(0, 2, 0, 0) };
                d.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                sp.Children.Add(d);
                var apps = new TextBlock { Text = string.Join(" · ", kit.Manifest.Apps ?? new List<string>()), FontSize = 11.5, FontFamily = Ui.Font("MonoFont"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
                apps.SetResourceReference(TextBlock.ForegroundProperty, "Faint");
                sp.Children.Add(apps);
                list.Items.Add(new ListBoxItem { Content = sp, Tag = kit });
            }

            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            DockPanel.SetDock(bar, Dock.Bottom);
            bar.Children.Add(Cancel(MakeButton(T("Common_Cancel"), "SecondaryButton", (s, e) => DialogResult = false)));
            bar.Children.Add(MakeButton(T("Kit_LoadBatch"), "PrimaryButton", (s, e) =>
            {
                if (list.SelectedItem is ListBoxItem li) { SelectedKit = (RemediationsService.StarterKitInfo)li.Tag; DialogResult = true; }
            }));
            dock.Children.Add(bar);
            dock.Children.Add(list);
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            Content = dock;
        }
    }

    /// <summary>Defender Shield &amp; Windows Trust Center Diagnostics dialog.</summary>
    public sealed class TrustDiagnosticsDialog : DialogWindow
    {
        public TrustDiagnosticsDialog()
        {
            Title = T("Trust_Title");
            Width = 760;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            var r = SecurityAuditor.DiagnoseEnvironment();

            var root = new StackPanel { Margin = new Thickness(24, 20, 24, 18) };
            root.Children.Add(new TextBlock { Text = T("Trust_Title"), Style = S("H2") });
            root.Children.Add(new TextBlock { Text = T("Trust_Subtitle"), Style = S("MutedText"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 14) });

            void Row(string label, string val, bool ok = true)
            {
                var g = new Grid { Margin = new Thickness(0, 4, 0, 4) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold });
                var v = new TextBlock { Text = val, TextWrapping = TextWrapping.Wrap, FontFamily = Ui.Font("MonoFont"), FontSize = 12 };
                v.SetResourceReference(TextBlock.ForegroundProperty, ok ? "Ink2" : "Warning");
                Grid.SetColumn(v, 1);
                g.Children.Add(v);
                root.Children.Add(g);
            }

            Row(T("Trust_AppSig"), r.AppBinarySigned ? $"{T("Common_Yes")} ({r.AppSigner})" : T("Trust_UnsignedLocal"), r.AppBinarySigned);
            Row(T("Trust_Mode"), r.IsMsixPackaged ? "Microsoft Store (MSIX)" : r.IsPortable ? "Portable" : "Installed (Per-User)");
            Row("PowerShell LanguageMode", r.PowerShellLanguageMode, r.PowerShellLanguageMode == "FullLanguage");
            Row(T("Trust_BundledEngines"),
                $"PS 7.7: {(r.HasBundledPwsh ? "OK" : "—")} | PSScriptAnalyzer: {(r.HasBundledScriptAnalyzer ? "OK" : "—")} | Pester: {(r.HasBundledPester ? "OK" : "—")} | WiX 3.14: {(r.HasBundledWix ? "OK" : "—")} | 7-Zip: {(r.HasBundled7Zip ? "OK" : "—")} | lessmsi: {(r.HasBundledLessMsi ? "OK" : "—")}");
            Row(T("Trust_OfflineCatalog"), r.HasBundledOfflineCatalog ? T("Common_Yes") : T("Common_No"));
            Row(T("Trust_SigningCerts"), r.AvailableCodeSigningCerts.ToString());

            root.Children.Add(Label(T("Trust_DefenderExclLabel")));
            var excl = new TextBox { Text = r.DefenderExclusionCommand, IsReadOnly = true, FontFamily = Ui.Font("MonoFont"), FontSize = 12 };
            root.Children.Add(excl);
            root.Children.Add(Hint(T("Trust_DefenderExclHint")));

            var bar = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            bar.Children.Add(MakeButton(T("Trust_CopyExcl"), "SecondaryButton", (s, e) => { Ui.CopyText(r.DefenderExclusionCommand); Ui.FlashButtonText((Button)s, T("Common_Copied")); }));
            bar.Children.Add(MakeButton(T("Trust_ReportFp"), "SecondaryButton", (s, e) => MainWindow.OpenUrl(r.FalsePositiveUrl)));
            bar.Children.Add(Cancel(MakeButton(T("Common_Close"), "PrimaryButton", (s, e) => Close())));
            root.Children.Add(bar);
            Content = root;
        }
    }
}
