using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;

namespace J365.IntunePSApp.Views
{
    /// <summary>
    /// Names for screen readers. Most buttons show an icon and a text side by side, most fields have their label above them,
    /// and a row of a list is drawn by a template: Windows finds no name in any of them, and the reader says only "button",
    /// "edit" or the name of a class. Here the name comes from what is on the screen: the texts inside the control or the row,
    /// the label above or beside a field, or the tooltip of a button that is only an icon. It is a link to those texts and not
    /// a copy, so it follows their changes and the language.
    /// </summary>
    public static class AccessibleNames
    {
        /// <summary>Marks explanations (style Hint): they are not the label of the field that comes after them.</summary>
        public static readonly DependencyProperty IsHintProperty = DependencyProperty.RegisterAttached("IsHint", typeof(bool), typeof(AccessibleNames), new PropertyMetadata(false));
        public static bool GetIsHint(DependencyObject o) => (bool)o.GetValue(IsHintProperty);
        public static void SetIsHint(DependencyObject o, bool value) => o.SetValue(IsHintProperty, value);

        /// <summary>Marks letters that are a drawing (style Initials): the ones in the place of the icon of an application.</summary>
        public static readonly DependencyProperty IsDrawingProperty = DependencyProperty.RegisterAttached("IsDrawing", typeof(bool), typeof(AccessibleNames), new PropertyMetadata(false));
        public static bool GetIsDrawing(DependencyObject o) => (bool)o.GetValue(IsDrawingProperty);
        public static void SetIsDrawing(DependencyObject o, bool value) => o.SetValue(IsDrawingProperty, value);

        private static bool _enabled;

        /// <summary>For every window of the application, the ones written in code included.</summary>
        internal static void Enable()
        {
            if (_enabled) return;
            _enabled = true;
            // Not Loaded: WPF raises that one only where somebody listens to it. A control gets its size when it is first shown.
            foreach (var type in new[] { typeof(ButtonBase), typeof(TextBoxBase), typeof(PasswordBox), typeof(ComboBox), typeof(ListBoxItem) })
                EventManager.RegisterClassHandler(type, FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler((s, e) => Name((FrameworkElement)s)));
        }

        private static void Name(FrameworkElement c)
        {
            // The parts of a control (the arrows of a scroll bar) are left alone. What a template draws for a row is not one of them.
            if (c.TemplatedParent is not (null or ContentPresenter)) return;
            if (BindingOperations.IsDataBound(c, AutomationProperties.NameProperty) || !string.IsNullOrEmpty(AutomationProperties.GetName(c))) return;
            var row = RowTitle(c);
            bool context = BindingOperations.IsDataBound(c, A11y.ContextProperty);
            var says = new List<Binding>();
            if (c is ContentControl { Content: string caption } && HasWords(caption))
            {
                if (row == null && !context) return;   // WPF reads a text by itself
                says.Add(new Binding(nameof(ContentControl.Content)) { Source = c });
            }
            else says.AddRange(TextsFor(c).Select(TextOf));
            if (says.Count == 0 && c.ToolTip is string) says.Add(new Binding(nameof(FrameworkElement.ToolTip)) { Source = c });
            if (says.Count == 0) return;
            if (context) says.Add(new Binding { Path = new PropertyPath(A11y.ContextProperty), Source = c });
            else if (row != null) says.Add(TextOf(row));
            // The text itself and not LabeledBy, which WPF tells the reader apart from the name (the name stayed empty).
            if (says.Count == 1) { BindingOperations.SetBinding(c, AutomationProperties.NameProperty, says[0]); return; }
            var all = new MultiBinding { Converter = Sentence.Instance };
            foreach (var said in says)
            {
                all.Bindings.Add(said);
                // A text that is in the row and not on the screen is not said.
                all.Bindings.Add(said.Source is TextBlock t ? new Binding(nameof(UIElement.IsVisible)) { Source = t, Mode = BindingMode.OneWay } : new Binding { Source = true });
            }
            BindingOperations.SetBinding(c, AutomationProperties.NameProperty, all);
        }

        /// <summary>The text of a block made of pieces ("New version" + "2.0"): WPF leaves its Text empty.</summary>
        private static readonly DependencyProperty PiecesProperty = DependencyProperty.RegisterAttached("Pieces", typeof(string), typeof(AccessibleNames));

        private static Binding TextOf(TextBlock t)
        {
            var runs = PiecesOf(t);
            if (runs.Count == 0) return new Binding(nameof(TextBlock.Text)) { Source = t, Mode = BindingMode.OneWay };
            var pieces = new MultiBinding { StringFormat = string.Concat(runs.Select((r, i) => "{" + i + "}")) };
            foreach (var run in runs) pieces.Bindings.Add(new Binding(nameof(Run.Text)) { Source = run, Mode = BindingMode.OneWay });
            BindingOperations.SetBinding(t, PiecesProperty, pieces);
            return new Binding { Path = new PropertyPath(PiecesProperty), Source = t, Mode = BindingMode.OneWay };
        }

        private static List<Run> PiecesOf(TextBlock t) => t.Text.Length > 0 ? new List<Run>() : LogicalTreeHelper.GetChildren(t).OfType<Run>().ToList();

        private static bool HasWords(TextBlock t) => HasWords(t.Text) || PiecesOf(t).Any(r => HasWords(r.Text));

        /// <summary>Puts together the texts of a row or of a card: "Contoso App, 1.0, New version 2.0".</summary>
        private sealed class Sentence : IMultiValueConverter
        {
            public static readonly Sentence Instance = new Sentence();

            public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
                => string.Join(", ", values.Chunk(2).Where(v => v[0] is string text && HasWords(text) && v[1] is true).Select(v => ((string)v[0]).Trim()));

            public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
        }

        /// <summary>False for the drawings of the icon font, which are characters without a meaning.</summary>
        private static bool HasWords(string text) => text.Any(char.IsLetterOrDigit);

        private static List<TextBlock> TextsFor(FrameworkElement c)
        {
            if (c is not (ButtonBase or ListBoxItem)) return LabelOf(c) is TextBlock label ? new List<TextBlock> { label } : new List<TextBlock>();
            var texts = Texts(c is ListBoxItem ? VisualTreeHelper.GetChildrenCount(c) > 0 ? VisualTreeHelper.GetChild(c, 0) : null : ((ButtonBase)c).Content as DependencyObject).ToList();
            // An explanation inside a button is its name only when there is nothing else in it.
            if (c is ButtonBase && texts.Any(t => !GetIsHint(t) && HasWords(t))) texts.RemoveAll(GetIsHint);
            return texts;
        }

        /// <summary>The texts inside an element that are not drawings, in their order. Those of the controls in it are said by them, unless they are asked for (all of them but one).</summary>
        private static IEnumerable<TextBlock> Texts(DependencyObject element, FrameworkElement allButOf = null)
        {
            if (element is TextBlock t)
            {
                if (!GetIsDrawing(t) && (t.Text.Length == 0 || t.Text.Any(c => c is < '\uE000' or > '\uF8FF'))) yield return t;
                yield break;
            }
            if (element is not Visual || element is Control && (allButOf == null || element == allButOf)) yield break;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
                foreach (var text in Texts(VisualTreeHelper.GetChild(element, i), allButOf)) yield return text;
        }

        /// <summary>
        /// The title of the row a button is in, when the list does not read its rows (an ItemsControl): "Move up" is not enough
        /// with one of them in every row. Nothing in a ListBox, whose row the reader says before what is in it.
        /// </summary>
        private static TextBlock RowTitle(FrameworkElement c)
        {
            if (c is not ButtonBase || c.TemplatedParent is not ContentPresenter { TemplatedParent: null } row || VisualTreeHelper.GetChildrenCount(row) == 0) return null;
            var drawn = VisualTreeHelper.GetChild(row, 0);
            // The title may be in another button, when the row opens with a click anywhere.
            return Texts(drawn).FirstOrDefault(HasWords) ?? Texts(drawn, allButOf: c).FirstOrDefault(HasWords);
        }

        /// <summary>The label of a field: the text before it in its panel or in one of the panels around it, or the one drawn over it while it is empty.</summary>
        private static TextBlock LabelOf(FrameworkElement field)
        {
            var at = field;
            for (int level = 0; level < 4 && at.Parent is FrameworkElement parent; level++, at = parent)
            {
                if (parent is not Panel panel) continue;
                int index = panel.Children.IndexOf(at);
                for (int i = index - 1; i >= 0; i--)
                {
                    // Another field before a label is found: the label there belongs to it.
                    if (panel.Children[i] is TextBoxBase or PasswordBox or ComboBox) break;
                    if (Texts(panel.Children[i]).FirstOrDefault(t => !GetIsHint(t) && HasWords(t)) is TextBlock label) return label;
                }
                for (int i = index + 1; i < panel.Children.Count; i++)
                    if (panel.Children[i] is TextBlock { IsHitTestVisible: false } over && HasWords(over)) return over;
            }
            return null;
        }
    }
}
