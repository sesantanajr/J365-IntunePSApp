using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace J365.IntunePSApp.Views
{
    /// <summary>
    /// A text without room ends with an ellipsis, and the rest of it (the folder of a package, the ID of the connection) could
    /// not be read anywhere. While the mouse is over one of them, its tooltip is the whole text.
    /// </summary>
    public static class WholeTexts
    {
        private static bool _enabled;

        /// <summary>For every window of the application, the ones written in code included.</summary>
        internal static void Enable()
        {
            if (_enabled) return;
            _enabled = true;
            EventManager.RegisterClassHandler(typeof(TextBlock), UIElement.MouseEnterEvent, new MouseEventHandler((s, e) => Show((TextBlock)s)));
            EventManager.RegisterClassHandler(typeof(TextBlock), UIElement.MouseLeaveEvent, new MouseEventHandler((s, e) => Hide((TextBlock)s)));
        }

        /// <summary>The tooltip made here, told apart from the one an element has of its own.</summary>
        private sealed class Whole : TextBlock { }

        private static void Show(TextBlock t)
        {
            if (t.ToolTip == null && !BindingOperations.IsDataBound(t, FrameworkElement.ToolTipProperty) && IsCut(t))
                t.ToolTip = new Whole { Text = t.Text, TextWrapping = TextWrapping.Wrap, MaxWidth = 560 };
        }

        private static void Hide(TextBlock t)
        {
            if (t.ToolTip is Whole) t.ClearValue(FrameworkElement.ToolTipProperty);
        }

        private static bool IsCut(TextBlock t)
        {
            if (t.TextTrimming == TextTrimming.None || string.IsNullOrWhiteSpace(t.Text)) return false;
            var whole = new TextBlock
            {
                Text = t.Text, TextWrapping = t.TextWrapping, Padding = t.Padding, LineHeight = t.LineHeight,
                FontFamily = t.FontFamily, FontSize = t.FontSize, FontWeight = t.FontWeight, FontStyle = t.FontStyle, FontStretch = t.FontStretch
            };
            whole.Measure(new Size(t.TextWrapping == TextWrapping.NoWrap ? double.PositiveInfinity : t.ActualWidth, double.PositiveInfinity));
            // Sizes are rounded to the dots of the screen: less than one is no difference.
            return whole.DesiredSize.Width > t.ActualWidth + 1 || whole.DesiredSize.Height > t.ActualHeight + 1;
        }
    }
}
