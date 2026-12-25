using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace J365.IntunePSApp.Views
{
    /// <summary>
    /// Names for screen readers. WPF names a button after its content only when that content is plain text: with an icon
    /// beside the text it has no name at all. <see cref="AutoNameProperty"/> (set by the shared styles) builds the name
    /// from the visible texts of the content, without the icons, and from the tooltip when there is only an icon. A name
    /// given in AutomationProperties.Name always wins.
    /// </summary>
    public static class A11y
    {
        public static readonly DependencyProperty AutoNameProperty = DependencyProperty.RegisterAttached("AutoName", typeof(bool), typeof(A11y),
            new PropertyMetadata(false, OnAutoNameChanged));
        public static bool GetAutoName(DependencyObject o) => (bool)o.GetValue(AutoNameProperty);
        public static void SetAutoName(DependencyObject o, bool value) => o.SetValue(AutoNameProperty, value);

        /// <summary>What a button repeated on every row acts on ("Remove: Wait"): without it all the rows sound the same.</summary>
        public static readonly DependencyProperty ContextProperty = DependencyProperty.RegisterAttached("Context", typeof(string), typeof(A11y), new PropertyMetadata(null));
        public static string GetContext(DependencyObject o) => (string)o.GetValue(ContextProperty);
        public static void SetContext(DependencyObject o, string value) => o.SetValue(ContextProperty, value);

        // Follows Content, which changes after loading ("Copied" for a moment, the theme icon).
        private static readonly DependencyProperty WatchedContentProperty = DependencyProperty.RegisterAttached("WatchedContent", typeof(object), typeof(A11y),
            new PropertyMetadata(null, (o, e) => { if (o is FrameworkElement { IsLoaded: true } f) Build(f); }));
        private static readonly DependencyProperty OwnsNameProperty = DependencyProperty.RegisterAttached("OwnsName", typeof(bool), typeof(A11y), new PropertyMetadata(false));

        private static void OnAutoNameChanged(DependencyObject o, DependencyPropertyChangedEventArgs e)
        {
            if (o is not ContentControl control) return;
            control.Loaded -= OnLoaded;
            if (!(bool)e.NewValue) return;
            control.Loaded += OnLoaded;
            BindingOperations.SetBinding(control, WatchedContentProperty, new Binding(nameof(ContentControl.Content)) { Source = control });
            if (control.IsLoaded) Build(control);
        }

        private static void OnLoaded(object sender, RoutedEventArgs e) => Build((FrameworkElement)sender);

        private static void Build(FrameworkElement element)
        {
            bool owns = (bool)element.GetValue(OwnsNameProperty);
            if (!owns && DependencyPropertyHelper.GetValueSource(element, AutomationProperties.NameProperty).BaseValueSource != BaseValueSource.Default) return;
            var name = new MultiBinding { Converter = NameConverter.Instance, Mode = BindingMode.OneWay };
            name.Bindings.Add(new Binding { Path = new PropertyPath(ContextProperty), Source = element });
            name.Bindings.Add(new Binding(nameof(FrameworkElement.ToolTip)) { Source = element });
            name.Bindings.Add(new Binding(nameof(ContentControl.Content)) { Source = element });
            if ((element as ContentControl)?.Content is DependencyObject content)
                foreach (var text in Texts(content))
                {
                    name.Bindings.Add(new Binding(nameof(TextBlock.Text)) { Source = text, Mode = BindingMode.OneWay });
                    name.Bindings.Add(new Binding(nameof(UIElement.IsVisible)) { Source = text, Mode = BindingMode.OneWay });
                }
            element.SetValue(OwnsNameProperty, true);
            BindingOperations.SetBinding(element, AutomationProperties.NameProperty, name);
        }

        private static IEnumerable<TextBlock> Texts(DependencyObject content)
        {
            if (content is TextBlock text) return new[] { text };
            // A control inside the content has a name of its own.
            if (content is Control) return Enumerable.Empty<TextBlock>();
            return LogicalTreeHelper.GetChildren(content).OfType<DependencyObject>().SelectMany(Texts);
        }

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

        private sealed class NameConverter : IMultiValueConverter
        {
            public static readonly NameConverter Instance = new NameConverter();

            public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
            {
                string context = WithoutGlyphs(values[0] as string);
                var texts = new List<string> { values[2] as string };
                for (int i = 3; i + 1 < values.Length; i += 2)
                    if (values[i + 1] is true) texts.Add(values[i] as string);
                string name = Join(texts.ToArray());
                if (name.Length == 0) name = WithoutGlyphs(values[1] as string);
                return context.Length == 0 ? name : name.Length == 0 ? context : name + ": " + context;
            }

            public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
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
