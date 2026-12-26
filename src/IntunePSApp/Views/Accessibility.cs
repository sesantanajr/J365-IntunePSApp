using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace J365.IntunePSApp.Views
{
    /// <summary>What the keyboard and the screen readers need besides the names, which AccessibleNames gives.</summary>
    public static class A11y
    {
        /// <summary>What a repeated button acts on ("Delete, Contoso App 1.0"), where AccessibleNames cannot tell: it says it after the name.</summary>
        public static readonly DependencyProperty ContextProperty = DependencyProperty.RegisterAttached("Context", typeof(string), typeof(A11y), new PropertyMetadata(null));
        public static string GetContext(DependencyObject o) => (string)o.GetValue(ContextProperty);
        public static void SetContext(DependencyObject o, string value) => o.SetValue(ContextProperty, value);

        /// <summary>The text without the glyphs of the icon font (private use area), which a screen reader cannot read.</summary>
        public static string WithoutGlyphs(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var clean = new StringBuilder(text.Length);
            foreach (char c in text)
                if (char.GetUnicodeCategory(c) != UnicodeCategory.PrivateUse) clean.Append(c);
            return clean.ToString().Trim();
        }

        /// <summary>Texts read one after the other, with a pause between them.</summary>
        public static string Join(params string[] parts)
        {
            var all = new StringBuilder();
            foreach (string part in parts)
            {
                string text = WithoutGlyphs(part);
                if (text.Length == 0) continue;
                if (all.Length > 0) all.Append(char.IsPunctuation(all[^1]) && all[^1] != ')' ? " " : ", ");
                all.Append(text);
            }
            return all.ToString();
        }

        /// <summary>Focuses the first control inside a part of a page. False when nothing there can take the focus.</summary>
        public static bool FocusFirst(FrameworkElement area)
        {
            if (area == null || !area.IsVisible || !area.IsEnabled) return false;
            if (area.Focusable && area.Focus()) return true;
            return area.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)) && area.IsKeyboardFocusWithin;
        }

        /// <summary>True while a control of the window has the keyboard (not the window itself, and not one that is gone).</summary>
        public static bool HasUsableFocus => Keyboard.FocusedElement is UIElement { IsVisible: true, IsEnabled: true } and not Window;

        public static IEnumerable<T> VisibleDescendants<T>(DependencyObject parent) where T : UIElement
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is UIElement { IsVisible: false }) continue;
                if (child is T match) yield return match;
                foreach (var inner in VisibleDescendants<T>(child)) yield return inner;
            }
        }
    }

    /// <summary>
    /// Keyboard shortcut of a radio button ("Alt+1"), in every window: the button takes the focus, so a screen reader says
    /// it, and is chosen. Only a button that is visible and enabled answers, so pages can use the same keys.
    /// ShortcutRadioButton tells screen readers the keys.
    /// </summary>
    public static class RadioShortcut
    {
        public static readonly DependencyProperty KeysProperty = DependencyProperty.RegisterAttached("Keys", typeof(string), typeof(RadioShortcut));
        public static string GetKeys(DependencyObject o) => (string)o.GetValue(KeysProperty);
        public static void SetKeys(DependencyObject o, string value) => o.SetValue(KeysProperty, value);

        static RadioShortcut() => EventManager.RegisterClassHandler(typeof(Window), Keyboard.PreviewKeyDownEvent, new KeyEventHandler(OnPreviewKeyDown));

        private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            // With Alt held, WPF reports Key.System and the real key in SystemKey.
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (!e.Handled && Activate((Window)sender, key, Keyboard.Modifiers)) e.Handled = true;
        }

        /// <summary>Chooses the radio button of the window with these keys. False when no visible one has them.</summary>
        public static bool Activate(Window window, Key key, ModifierKeys modifiers)
        {
            if (Text(key, modifiers) is not string keys) return false;
            var radio = A11y.VisibleDescendants<RadioButton>(window).FirstOrDefault(r => r.IsEnabled && GetKeys(r) == keys);
            if (radio == null) return false;
            // Checked first: a screen reader reads the button the moment it takes the focus, and would say "not checked".
            radio.IsChecked = true;
            radio.Focus();
            return true;
        }

        /// <summary>The keys as they are written in the XAML ("Ctrl+Shift+1"); null for keys no radio button uses.</summary>
        internal static string Text(Key key, ModifierKeys modifiers)
        {
            // The digits of the numeric pad are left alone: Alt with them types characters.
            string name = key is >= Key.D1 and <= Key.D9 ? ((char)('1' + (key - Key.D1))).ToString() : key is >= Key.A and <= Key.Z ? key.ToString() : null;
            string prefix = modifiers switch
            {
                ModifierKeys.Alt => "Alt+",
                ModifierKeys.Control => "Ctrl+",
                ModifierKeys.Control | ModifierKeys.Shift => "Ctrl+Shift+",
                _ => null
            };
            return name == null || prefix == null ? null : prefix + name;
        }
    }

    /// <summary>
    /// A radio button that tells screen readers its RadioShortcut keys, as its access key: JAWS does not say AcceleratorKey,
    /// and with both others could say the keys twice. It needs a peer of its own because the one of WPF answers nothing
    /// when AutomationProperties.AccessKey is set (UIElementAutomationPeer.GetAccessKeyCore).
    /// </summary>
    public class ShortcutRadioButton : RadioButton
    {
        /// <summary>A derived control does not get the style of the theme for RadioButton by itself; one given in the XAML still wins.</summary>
        public ShortcutRadioButton() => SetResourceReference(StyleProperty, typeof(RadioButton));

        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private sealed class Peer : RadioButtonAutomationPeer
        {
            public Peer(ShortcutRadioButton owner) : base(owner) { }
            protected override string GetAccessKeyCore() => RadioShortcut.GetKeys(Owner) is { Length: > 0 } keys ? keys : base.GetAccessKeyCore();
        }
    }

    /// <summary>A text box that tells screen readers the keys that lead to it, for the same reason as ShortcutRadioButton. The window implements them.</summary>
    public class ShortcutTextBox : TextBox
    {
        public string ShortcutKeys { get; set; }

        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private sealed class Peer : TextBoxAutomationPeer
        {
            public Peer(ShortcutTextBox owner) : base(owner) { }
            protected override string GetAccessKeyCore() => ((ShortcutTextBox)Owner).ShortcutKeys is { Length: > 0 } keys ? keys : base.GetAccessKeyCore();
        }
    }

    /// <summary>A Grid that screen readers see as a named dialog (a plain Grid does not exist for them, whatever its name).</summary>
    public class DialogGrid : Grid
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private sealed class Peer : FrameworkElementAutomationPeer
        {
            public Peer(DialogGrid owner) : base(owner) { }
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
            protected override string GetClassNameCore() => nameof(DialogGrid);
            protected override bool IsDialogCore() => true;
        }
    }

    /// <summary>The parts of a page F6 moves between.</summary>
    public interface IPagePanes
    {
        /// <summary>Where the work of the page starts: its first control takes the focus.</summary>
        FrameworkElement MainPane { get; }
        /// <summary>The radio buttons that choose what the page shows (steps, sections, filters); null when it has none.</summary>
        FrameworkElement TabsPane { get; }
    }
}
