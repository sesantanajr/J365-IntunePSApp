using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Views
{
    /// <summary>
    /// When an assignment starts and ends, the devices it reaches and what it does with the version before it: the same
    /// fields in the publication of one package and in the batch.
    /// </summary>
    internal sealed class AssignmentFields
    {
        /// <summary>The two times, the clock they are read on, and the update of who installed the earlier version.</summary>
        public StackPanel Times { get; } = new StackPanel();
        /// <summary>The filter that narrows the devices.</summary>
        public StackPanel Devices { get; } = new StackPanel();

        public TextBox AvailableTime { get; } = new TextBox { FontFamily = Ui.Font("MonoFont") };
        public TextBox DeadlineTime { get; } = new TextBox { FontFamily = Ui.Font("MonoFont") };
        public CheckBox UtcTime { get; } = new CheckBox { Style = Ui.Style("Switch"), Margin = new Thickness(0, 8, 0, 0) };
        public CheckBox AutoUpdate { get; } = new CheckBox { Style = Ui.Style("Switch"), Margin = new Thickness(0, 12, 0, 0) };
        public TextBox Filter { get; } = new TextBox { FontFamily = Ui.Font("MonoFont") };
        public ComboBox FilterMode { get; } = new ComboBox();

        /// <summary>A field changed.</summary>
        public event Action Changed;

        private readonly TextBlock _startLabel = Text("Label"), _deadlineLabel = Text("Label"), _filterLabel = Text("Label"), _modeLabel = Text("Label");
        private readonly TextBlock _timesHint = Text("Hint"), _autoUpdateHint = Text("Hint"), _filterHint = Text("Hint");
        private string _intent = "none";
        private bool _superseding;

        public AssignmentFields()
        {
            foreach (string mode in Core.CommandLine.FilterModes) FilterMode.Items.Add(new ComboBoxItem { Tag = mode });
            FilterMode.SelectedIndex = 0;
            Times.Children.Add(Pair(_startLabel, AvailableTime, _deadlineLabel, DeadlineTime));
            foreach (UIElement e in new UIElement[] { _timesHint, UtcTime, AutoUpdate, _autoUpdateHint }) Times.Children.Add(e);
            // One under the other: half of the batch window does not show a whole ID.
            foreach (UIElement e in new UIElement[] { _filterLabel, Filter, _filterHint, _modeLabel, FilterMode }) Devices.Children.Add(e);
            Translate();
            AvailableTime.TextChanged += (s, e) => OnChanged();
            DeadlineTime.TextChanged += (s, e) => OnChanged();
            Filter.TextChanged += (s, e) => OnChanged();
            FilterMode.SelectionChanged += (s, e) => OnChanged();
            foreach (var box in new[] { UtcTime, AutoUpdate }) { box.Checked += (s, e) => OnChanged(); box.Unchecked += (s, e) => OnChanged(); }
        }

        private static TextBlock Text(string style) => new TextBlock { Style = Ui.Style(style), TextWrapping = TextWrapping.Wrap };

        /// <summary>Two fields side by side, each under its label.</summary>
        private static Grid Pair(TextBlock leftLabel, Control left, TextBlock rightLabel, Control right)
        {
            var grid = new Grid();
            foreach (var width in new[] { new GridLength(1, GridUnitType.Star), new GridLength(18), new GridLength(1, GridUnitType.Star) })
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            var a = new StackPanel { Children = { leftLabel, left } };
            var b = new StackPanel { Children = { rightLabel, right } };
            Grid.SetColumn(b, 2);
            grid.Children.Add(a);
            grid.Children.Add(b);
            return grid;
        }

        /// <summary>The texts, in the language of the interface.</summary>
        public void Translate()
        {
            _startLabel.Text = T("Publish_AvailableTime");
            _deadlineLabel.Text = T("Publish_DeadlineTime");
            _filterLabel.Text = T("Publish_Filter");
            _modeLabel.Text = T("Publish_FilterMode");
            _filterHint.Text = T("Publish_FilterHint");
            _autoUpdateHint.Text = T("Publish_AutoUpdateHint");
            UtcTime.Content = T("Publish_UtcTime");
            AutoUpdate.Content = T("Publish_AutoUpdate");
            ((ComboBoxItem)FilterMode.Items[0]).Content = T("Publish_FilterInclude");
            ((ComboBoxItem)FilterMode.Items[1]).Content = T("Publish_FilterExclude");
            Refresh();
        }

        /// <summary>The fields for this kind of assignment: what it cannot have is not offered.</summary>
        public void For(string intent, bool superseding)
        {
            _intent = intent;
            _superseding = superseding;
            Refresh();
        }

        private bool CanAutoUpdate => _intent == "available" && _superseding;

        private void Refresh()
        {
            static Visibility If(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
            Times.Visibility = Devices.Visibility = If(_intent != "none");
            DeadlineTime.IsEnabled = _intent != "available";
            AutoUpdate.Visibility = _autoUpdateHint.Visibility = If(CanAutoUpdate);
            string from = Understood(AvailableTime.Text), deadline = DeadlineTime.IsEnabled ? Understood(DeadlineTime.Text) : null;
            UtcTime.Visibility = If(from != null || deadline != null);
            // A date typed in another order would be another day: what was understood is written out.
            string read = string.Join("  ·  ", new[] { from == null ? null : T("Publish_ReadStart", from), deadline == null ? null : T("Publish_ReadDeadline", deadline) }.Where(t => t != null));
            _timesHint.Text = (read.Length > 0 ? read + (UtcTime.IsChecked == true ? " (UTC)." : " (" + T("Publish_DeviceTime") + ").") : T("Publish_TimesHint"))
                + (_intent == "available" ? " " + T("Publish_TimesAvailable") : _intent == "required" ? " " + T("Publish_TimesRequired") : "");
        }

        private static string Understood(string text) => AssignmentTime.TryParse(text, out var time) ? time.ToString("f", Loc.Instance.Culture) : null;

        private void OnChanged()
        {
            Refresh();
            Changed?.Invoke();
        }

        /// <summary>Fills the fields with these choices.</summary>
        public void Show(IAssignmentDetails o)
        {
            AvailableTime.Text = o.AvailableTime ?? "";
            DeadlineTime.Text = o.DeadlineTime ?? "";
            UtcTime.IsChecked = o.UtcTime;
            Filter.Text = o.FilterId ?? "";
            FilterMode.SelectedIndex = o.FilterMode == "exclude" ? 1 : 0;
            AutoUpdate.IsChecked = o.AutoUpdate;
        }

        /// <summary>What the fields say, without what this kind of assignment cannot have.</summary>
        public void Read(IAssignmentDetails o)
        {
            bool assigned = _intent != "none";
            o.AvailableTime = assigned ? AvailableTime.Text.Trim() : "";
            o.DeadlineTime = assigned && _intent != "available" ? DeadlineTime.Text.Trim() : "";
            o.UtcTime = UtcTime.IsChecked == true;
            o.FilterId = assigned ? Ui.ExtractGroupId(Filter.Text) : "";
            o.FilterMode = (FilterMode.SelectedItem as ComboBoxItem)?.Tag as string ?? "include";
            o.AutoUpdate = CanAutoUpdate && AutoUpdate.IsChecked == true;
        }
    }
}
