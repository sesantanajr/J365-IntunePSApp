using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using J365.IntunePSApp.Core;
using Microsoft.VisualBasic.FileIO;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Views
{
    public partial class PackagesView : UserControl, IRefreshable, ILocalized, IPagePanes
    {
        public FrameworkElement MainPane => Empty.IsVisible ? Empty : Filter;
        public FrameworkElement TabsPane => null;

        private List<PackageHistoryItem> _all = new List<PackageHistoryItem>();

        private CancellationTokenSource _refreshCts;
        public PackagesView()
        {
            InitializeComponent();
            Unloaded += (s, e) => _refreshCts?.Cancel();
        }

        public void Refresh() => _ = RefreshAsync();

        public async Task RefreshAsync()
        {
            _refreshCts?.Cancel();
            var source = new CancellationTokenSource();
            _refreshCts = source;
            string root = ConfigStore.Current.OutputFolder;
            Subtitle.Text = T("Packages_Loading");
            RefreshError.Visibility = Visibility.Collapsed;
            try
            {
                var items = await Task.Run(() => PackageBuilder.History(root, source.Token), source.Token);
                if (source.IsCancellationRequested || _refreshCts != source) return;
                _all = items;
                ApplyFilter();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (_refreshCts != source || source.IsCancellationRequested) return;
                RefreshErrorText.Text = T("Packages_LoadFailed", ex.Message);
                RefreshError.Visibility = Visibility.Visible;
                // What was read before is out of reach too, and "no package created yet" would be wrong.
                _all = new List<PackageHistoryItem>();
                List.Visibility = Empty.Visibility = NoResults.Visibility = FilterBar.Visibility = BtnUpdateAll.Visibility = Visibility.Collapsed;
                Subtitle.Text = root;
            }
            finally { if (_refreshCts == source) _refreshCts = null; source.Dispose(); }
        }

        public void OnLanguageChanged() => Refresh();

        private void ApplyFilter()
        {
            string q = (Filter.Text ?? "").Trim();
            IEnumerable<PackageHistoryItem> items = _all;
            if (q.Length > 0)
                items = items.Where(i => (i.Title ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) || (i.Vendor ?? "").Contains(q, StringComparison.OrdinalIgnoreCase));
            if (OnlyOutdated.IsChecked == true) items = items.Where(i => i.HasUpdate);
            items = Sort.SelectedIndex == 1 ? items.OrderBy(i => i.AppName, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(i => i.Date)
                : Sort.SelectedIndex == 2 ? items.OrderByDescending(i => i.HasUpdate).ThenBy(i => i.AppName, StringComparer.CurrentCultureIgnoreCase)
                : items.OrderByDescending(i => i.Date);
            var list = items.ToList();
            // The rows are made again: a keyboard that was on one of them stays in the list (after deleting a package, for example).
            int focused = List.IsKeyboardFocusWithin && System.Windows.Input.Keyboard.FocusedElement is DependencyObject on
                && ItemsControl.ContainerFromElement(List, on) is DependencyObject row ? List.ItemContainerGenerator.IndexFromContainer(row) : -1;
            List.ItemsSource = list;
            if (focused >= 0)
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (List.HasItems) List.ScrollIntoView(List.Items[Math.Min(focused, List.Items.Count - 1)]);
                    List.UpdateLayout();
                    if (!List.HasItems || List.ItemContainerGenerator.ContainerFromIndex(Math.Min(focused, List.Items.Count - 1)) is not ListBoxItem item || !item.Focus()) A11y.FocusFirst(MainPane);
                }), System.Windows.Threading.DispatcherPriority.Input);
            bool none = _all.Count == 0;
            Empty.Visibility = none ? Visibility.Visible : Visibility.Collapsed;
            List.Visibility = list.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            NoResults.Visibility = !none && list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            FilterBar.Visibility = none ? Visibility.Collapsed : Visibility.Visible;
            // The packages the list shows: a search narrows what is updated.
            int shown = list.Count(i => i.HasUpdate);
            BtnUpdateAll.Visibility = shown > 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateAllText.Text = T("Packages_UpdateAll", shown);
            int outdated = _all.Count(i => i.HasUpdate);
            Subtitle.Text = T("Packages_Subtitle", _all.Count, ConfigStore.Current.OutputFolder) + (outdated > 0 ? T("Packages_SubtitleOutdated", outdated) : "");
        }

        private void Filter_TextChanged(object sender, TextChangedEventArgs e)
        {
            FilterHint.Visibility = string.IsNullOrEmpty(Filter.Text) ? Visibility.Visible : Visibility.Collapsed;
            if (IsLoaded) ApplyFilter();
        }

        private void OnlyOutdated_Changed(object sender, RoutedEventArgs e)
        {
            if (IsLoaded) ApplyFilter();
        }

        private void Sort_Changed(object sender, SelectionChangedEventArgs e) { if (IsLoaded) ApplyFilter(); }
        private void ClearFilter_Click(object sender, RoutedEventArgs e) { Filter.Clear(); OnlyOutdated.IsChecked = false; ApplyFilter(); }

        private void Refresh_Click(object sender, RoutedEventArgs e) => Refresh();
        private void Catalog_Click(object sender, RoutedEventArgs e) => MainWindow.Current.Navigate("catalog");

        private void OpenOutput_Click(object sender, RoutedEventArgs e) => Ui.OpenPath(ConfigStore.Current.OutputFolder, create: true);

        private static PackageHistoryItem Item(object sender) => (sender as FrameworkElement)?.Tag as PackageHistoryItem;

        private async void Reopen_Click(object sender, RoutedEventArgs e)
        {
            var i = Item(sender);
            if (i != null) await MainWindow.Current.Editor.LoadProjectAsync(i.ProjectFile);
        }

        private async void Update_Click(object sender, RoutedEventArgs e)
        {
            var i = Item(sender);
            if (i != null) await MainWindow.Current.Editor.UpdateProjectAsync(i.ProjectFile);
        }

        /// <summary>The new version of every package of the list that has one, each from its own project.</summary>
        private async void UpdateAll_Click(object sender, RoutedEventArgs e)
        {
            var outdated = List.Items.OfType<PackageHistoryItem>().Where(i => i.HasUpdate).ToList();
            if (outdated.Count == 0) return;
            var main = MainWindow.Current;
            if (main.Editor?.IsBuilding == true) { main.Toast(T("Ed_BusyBuilding"), "warn"); return; }
            var w = new BatchWindow(outdated);
            Ui.SetOwner(w);
            w.ShowDialog();
            Refresh();
            main.Home?.Refresh();
            // One that needs a decision: the editor opens its project with the new installer, already downloaded.
            if (w.OpenInEditor?.Earlier is PackageHistoryItem open)
            {
                main.Navigate("editor");
                await main.Editor.UpdateProjectAsync(open.ProjectFile);
            }
        }

        /// <summary>A package published to Intune: how its installation goes on the devices.</summary>
        private void Status_Click(object sender, RoutedEventArgs e)
        {
            var i = Item(sender);
            if (i?.IsPublished == true) AppStatusWindow.Open(Window.GetWindow(this), i.Publication, i.Title);
        }

        private async void Publish_Click(object sender, RoutedEventArgs e)
        {
            var i = Item(sender);
            if (i == null || !i.CanPublish) return;
            var owner = Window.GetWindow(this);
            if (IntuneConnection.NeedsSetup && !ConnectWindow.Run(owner)) return;
            string intune = Path.Combine(i.Folder, PackageLayout.IntuneDir);
            string script;
            try { script = IntunePublisher.Prepare(intune); }
            catch (Exception ex) { Ui.Error(ex.Message); return; }

            string displayName = null, appVersion = i.AppVersion, notes = null;
            try
            {
                var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(intune, PackageLayout.MetadataFile)));
                displayName = node?["displayName"]?.GetValue<string>();
                appVersion = node?["appVersion"]?.GetValue<string>() ?? i.AppVersion;
                notes = node?["notes"]?.GetValue<string>();
            }
            catch { }

            var dialog = new PublishDialog(script, i.Title, displayName, i.AppName, appVersion, ScriptGenerator.MarkNoteIn(notes)) { Owner = owner };
            if (dialog.ShowDialog() != true) return;

            var main = MainWindow.Current;
            if (dialog.InAppOptions != null)
            {
                TokenSet session;
                try { session = await IntuneConnection.RenewAsync(CancellationToken.None); }
                catch (Exception ex) { Ui.Error(T("Auth_Failed", ex.Message)); return; }
                bool cert = IntuneConnection.UsesCertificate;
                if (session == null || (!cert && string.IsNullOrEmpty(session.RefreshToken))) { Ui.Warn(T("Auth_ErrNotSignedIn")); return; }
                if (cert) dialog.InAppOptions.CertificateThumbprint = IntuneConnection.CertificateThumbprint;
                if (await Task.Run(() => PowerShellPolicy.IsRestricted)) { Ui.Warn(T("Err_PowerShellRestricted")); return; }

                string title = T("Publish_InAppTitle", i.Title);
                var ct = main.ShowBusy(title, T("Publish_StepSignIn"));
                main.SetStatus(title, true);
                PublishResult result = null;
                try
                {
                    result = await IntunePublisher.RunInAppAsync(intune, dialog.InAppOptions, cert ? null : session.RefreshToken, line =>
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            var pct = System.Text.RegularExpressions.Regex.Match(line, @"^\s*(\d{1,3})\s*%\s*$");
                            if (pct.Success) { main.BusyPercent(int.Parse(pct.Groups[1].Value)); return; }
                            string t = line.Trim();
                            if (t.StartsWith("OK", StringComparison.Ordinal)) return;
                            if (t.StartsWith("> ", StringComparison.Ordinal)) { main.BusyStatus(PublishTexts.StepText(t.Substring(2)), indeterminate: !t.StartsWith("> Uploading", StringComparison.Ordinal)); return; }
                            main.BusyStatus(t, indeterminate: false);
                        }));
                    }, ct);
                }
                catch (Exception ex) { main.HideBusy(); main.SetStatus(null); Ui.Error(ex.Message); return; }
                finally { main.HideBusy(); main.SetStatus(null); }

                PublishTexts.NoteAnswer(result);
                var (text, kind) = PublishTexts.Outcome(result, ct.IsCancellationRequested);
                main.Toast(text, kind);
                await RefreshAsync();
                main.Home?.Refresh();
                return;
            }
            if (dialog.Started != null)
            {
                main.Toast(T("Ed_PublishStarted"), "info");
                using (var proc = dialog.Started) { try { await proc.WaitForExitAsync(); } catch { } }
                await RefreshAsync();
                main.Home?.Refresh();
            }
        }

        private async void Instructions_Click(object sender, RoutedEventArgs e)
        {
            var i = Item(sender);
            if (i == null) return;
            if (await Task.Run(() => File.Exists(i.SummaryHtml))) MainWindow.OpenUrl(i.SummaryHtml);
            else MainWindow.Current.Toast(T("Packages_NoInstructions"), "warn");
        }

        private void Folder_Click(object sender, RoutedEventArgs e)
        {
            var i = Item(sender);
            if (i != null) Ui.RevealFile(i.IntuneWin, i.Folder);
        }

        private bool _deleting;

        private async void Delete_Click(object sender, RoutedEventArgs e)
        {
            var i = Item(sender);
            if (i == null || _deleting) return;
            _deleting = true;
            try { await DeleteAsync(i); }
            finally { _deleting = false; }
        }

        private async Task DeleteAsync(PackageHistoryItem i)
        {
            if (!await Task.Run(() => Directory.Exists(i.Folder))) return;
            // Recycle Bin, not a permanent delete: the package can be restored. Where Windows has none (a share, a removable
            // drive), the question says that there is no way back.
            bool bin = Ui.GoesToRecycleBin(i.Folder);
            if (!Ui.Confirm(T(bin ? "Packages_ConfirmDelete" : "Packages_ConfirmDeleteForever", i.Title, i.Folder), T(bin ? "Packages_Delete" : "Packages_DeleteForever"), T("Common_Cancel"), danger: true)) return;
            var main = MainWindow.Current;
            string status = T(bin ? "Packages_Deleting" : "Packages_DeletingForever", i.Title);
            List.IsEnabled = false;
            main.SetStatus(status, true);
            try
            {
                // Stopped halfway, it would leave a part of the package: closing the window meanwhile asks first.
                using var work = LongWork.Begin(status);
                // The Windows shell does it (on a thread of the kind it needs), and takes a while with a package of several GB:
                // the window goes on answering.
                await Ui.OnShellThread(() => FileSystem.DeleteDirectory(i.Folder, UIOption.OnlyErrorDialogs, bin ? RecycleOption.SendToRecycleBin : RecycleOption.DeletePermanently));
                main.Toast(T(bin ? "Packages_Deleted" : "Packages_DeletedForever", i.Title), "ok");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Ui.Error(ex.Message); }
            finally { main.SetStatus(null); List.IsEnabled = true; }
            await RefreshAsync();
        }
    }
}
