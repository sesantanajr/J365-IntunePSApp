using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace J365.IntunePSApp.Views
{
    /// <summary>
    /// Names for screen readers. Most buttons show an icon and a text side by side, and most fields have their label above
    /// them: Windows finds no name in either, and the reader says only "button" or "edit". Here the name comes from what is
    /// on the screen: the text inside the control, the label above or beside it, or the tooltip of a button that is only an
    /// icon. It is a link to that text and not a copy, so it follows its changes and the language.
    /// </summary>
    public static class AccessibleNames
    {
        /// <summary>Marks explanations (style Hint): they are not the label of the field that comes after them.</summary>
        public static readonly DependencyProperty IsHintProperty = DependencyProperty.RegisterAttached("IsHint", typeof(bool), typeof(AccessibleNames), new PropertyMetadata(false));
        public static bool GetIsHint(DependencyObject o) => (bool)o.GetValue(IsHintProperty);
        public static void SetIsHint(DependencyObject o, bool value) => o.SetValue(IsHintProperty, value);

        private static bool _enabled;

        /// <summary>For every window of the application, the ones written in code included.</summary>
        internal static void Enable()
        {
            if (_enabled) return;
            _enabled = true;
            // Not Loaded: WPF raises that one only where somebody listens to it. A control gets its size when it is first shown.
            foreach (var type in new[] { typeof(ButtonBase), typeof(TextBoxBase), typeof(PasswordBox), typeof(ComboBox) })
                EventManager.RegisterClassHandler(type, FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler((s, e) => Name((FrameworkElement)s)));
        }

        private static void Name(FrameworkElement c)
        {
            if (c.TemplatedParent != null || BindingOperations.IsDataBound(c, AutomationProperties.NameProperty) || !string.IsNullOrEmpty(AutomationProperties.GetName(c))) return;
            if (c is ButtonBase { Content: string caption } && HasWords(caption)) return;   // WPF reads a text by itself
            var text = c is ButtonBase b ? TextIn(b.Content) : LabelOf(c);
            // The text itself and not LabeledBy, which WPF tells the reader apart from the name (the name stayed empty).
            if (text != null) BindingOperations.SetBinding(c, AutomationProperties.NameProperty, new Binding(nameof(TextBlock.Text)) { Source = text });
            else if (c.ToolTip is string) BindingOperations.SetBinding(c, AutomationProperties.NameProperty, new Binding(nameof(FrameworkElement.ToolTip)) { Source = c });
        }

        /// <summary>False for the drawings of the icon font, which are characters without a meaning.</summary>
        private static bool HasWords(string text) => text.Any(char.IsLetterOrDigit);

        /// <summary>The first text of an element that is not a drawing.</summary>
        private static TextBlock TextIn(object element, bool hints = true)
        {
            if (element is TextBlock t) return (hints || !GetIsHint(t)) && HasWords(t.Text) ? t : null;
            if (element is not (Panel or Decorator)) return null;
            foreach (object child in LogicalTreeHelper.GetChildren((DependencyObject)element))
                if (TextIn(child, hints) is TextBlock found) return found;
            return null;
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
                    if (TextIn(panel.Children[i], hints: false) is TextBlock label) return label;
                }
                for (int i = index + 1; i < panel.Children.Count; i++)
                    if (panel.Children[i] is TextBlock { IsHitTestVisible: false } over && TextIn(over) != null) return over;
            }
            return null;
        }
    }
}
