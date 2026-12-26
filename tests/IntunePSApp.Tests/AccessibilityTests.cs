using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using J365.IntunePSApp.Views;
using Xunit;

namespace J365.IntunePSApp.Tests
{
    /// <summary>
    /// The one WPF application a process may have, on a thread of its own with a running dispatcher (as in the real one).
    /// The thread is left running until the process ends: Windows can still call the hidden windows of WPF while a thread
    /// that owned them ends, which stops the whole test run.
    /// </summary>
    public sealed class WpfApp
    {
        private readonly Dispatcher _dispatcher;

        public WpfApp()
        {
            var ready = new TaskCompletionSource<Dispatcher>();
            var thread = new Thread(() =>
            {
                try
                {
                    // The constructor of Application queues its startup, which would open the real window: not wanted here.
                    var hooks = Dispatcher.CurrentDispatcher.Hooks;
                    var queued = new List<DispatcherOperation>();
                    void Collect(object sender, DispatcherHookEventArgs e) => queued.Add(e.Operation);
                    hooks.OperationPosted += Collect;
                    var app = new App();
                    hooks.OperationPosted -= Collect;
                    Assert.NotEmpty(queued);
                    foreach (var operation in queued) Assert.True(operation.Abort());
                    app.InitializeComponent();
                    app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                    // No first-run setup and no request to the network when a window loads.
                    typeof(App).GetProperty(nameof(App.Args)).SetValue(null, new[] { "--no-setup", "--no-update" });
                    ready.SetResult(Dispatcher.CurrentDispatcher);
                }
                catch (Exception ex) { ready.SetException(ex); return; }
                Dispatcher.Run();
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            _dispatcher = ready.Task.GetAwaiter().GetResult();
        }

        /// <summary>Runs a test on the thread of the application, in English, and closes the windows it leaves open.</summary>
        public void Run(Action test) => _dispatcher.Invoke(() =>
        {
            string language = Loc.Instance.Language;
            Loc.Instance.SetLanguage(Loc.EnglishCode);
            try { test(); }
            finally
            {
                foreach (Window window in Application.Current.Windows.Cast<Window>().ToList())
                {
                    // The question about unsaved changes is a modal window: with nobody to answer it, the test would never end.
                    if (window is MainWindow) typeof(MainWindow).GetField("_closingWithoutQuestions", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(window, true);
                    window.Close();
                }
                Loc.Instance.SetLanguage(language);
                Pump();
            }
        });

        /// <summary>Lets everything queued so far happen (layout, loading, focus, keys).</summary>
        public static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }

    public class AccessibilityTests : IClassFixture<WpfApp>
    {
        private readonly WpfApp _app;
        public AccessibilityTests(WpfApp app) => _app = app;

        [Fact]
        public void Closed_windows_do_not_receive_language_or_queue_events_from_other_threads()
        {
            _app.Run(() =>
            {
                var main = new MainWindow();
                var app = new CatalogApp { Id = "Test.App", Name = "Test app" };
                app.IsQueued = true;
                Assert.Equal(Visibility.Visible, ((FrameworkElement)main.Catalog.FindName("BatchBar")).Visibility);
                app.IsQueued = false;
                Loc.Instance.SetLanguage(Loc.PortugueseCode);
                Assert.True(((RadioButton)main.FindName("LangPt")).IsChecked);
            });

            Lang.With(Loc.PortugueseCode, () => Assert.Equal(Loc.PortugueseCode, Loc.Instance.Language));
            var other = new CatalogApp { Id = "Other.App", Name = "Other app" };
            other.IsQueued = true;
            other.IsQueued = false;
        }

        [Fact]
        public void A_closed_main_window_no_longer_answers_the_services()
        {
            _app.Run(() => ShowMain());
            // From the thread of the test, as the other tests do: a closed window that still listened would throw here.
            Lang.With(Loc.PortugueseCode, () => Assert.Equal(Loc.PortugueseCode, Loc.Instance.Language));
            foreach (var (type, source, name) in new (Type, object, string)[]
            {
                (typeof(Loc), Loc.Instance, nameof(Loc.LanguageChanged)), (typeof(CatalogService), CatalogService.Instance, nameof(CatalogService.Changed)),
                (typeof(CatalogApp), null, nameof(CatalogApp.QueuedChanged)), (typeof(IntuneConnection), null, nameof(IntuneConnection.Changed)),
                (typeof(UpdateService), null, nameof(UpdateService.Changed)), (typeof(ThemeManager), null, nameof(ThemeManager.Changed))
            })
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic);
                Assert.NotNull(field);
                var listeners = ((Delegate)field.GetValue(source))?.GetInvocationList() ?? Array.Empty<Delegate>();
                Assert.DoesNotContain(listeners, l => l.Target is DependencyObject);
            }
        }

        [Fact]
        public void Home_cards_and_package_filter_expose_localized_automation_names()
        {
            _app.Run(() =>
            {
                var home = new HomeView();
                var packages = new PackagesView();
                var logoStyle = (Style)home.FindResource("LogoLink");
                var focusSetter = Assert.Single(logoStyle.Setters.OfType<Setter>(), setter => setter.Property == Control.FocusVisualStyleProperty);
                Assert.Same(home.FindResource("KeyboardFocusVisual"), focusSetter.Value);
                var main = new MainWindow();
                var busyTitle = (TextBlock)main.FindName("BusyTitle");
                var busyOverlay = (Grid)main.FindName("BusyOverlay");
                busyTitle.Text = "Working";
                Assert.True(busyTitle.Focusable);
                WpfApp.Pump();
                // The layer has a name of its own and is not an extra, silent stop of the Tab key.
                Assert.Equal("Working", Name(busyOverlay));
                Assert.False(busyOverlay.Focusable);
                Assert.Equal("Working", FrameworkElementAutomationPeer.CreatePeerForElement(busyTitle).GetName());
                Assert.Equal(KeyboardNavigationMode.Cycle, KeyboardNavigation.GetTabNavigation(busyOverlay));
                var results = (ListBox)main.Catalog.FindName("Results");
                var available = new CatalogInstaller { Type = "msi" };
                var gone = new CatalogInstaller { Type = "msi", Gone = "404" };
                var catalogApp = new CatalogApp { Id = "Test.App", Name = "Test app", Installers = new List<CatalogInstaller> { available, gone } };
                results.Items.Add(catalogApp);
                results.SelectedItem = catalogApp;
                ((ListBox)main.Catalog.FindName("DInstallers")).SelectedItem = gone;
                var host = new Window { Content = main.Catalog, Width = 900, Height = 700, ShowInTaskbar = false };
                host.Show();
                host.Activate();
                host.UpdateLayout();
                var checkbox = VisualDescendants(results).OfType<CheckBox>().Single();
                Assert.True(checkbox.Focus());
                Assert.Same(checkbox, Keyboard.FocusedElement);
                var source = PresentationSource.FromVisual(checkbox);
                var space = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Space) { RoutedEvent = Keyboard.KeyDownEvent };
                results.RaiseEvent(space);
                Assert.False(space.Handled);
                Assert.False(catalogApp.IsQueued);
                var enter = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent };
                checkbox.RaiseEvent(enter);
                Assert.True(enter.Handled);
                Assert.Single(((Panel)main.FindName("ToastHost")).Children);
                host.Close();
                new Window { Content = home, Width = 1300, Height = 800, ShowInTaskbar = false }.Show();
                WpfApp.Pump();
                var cards = (UniformGrid)home.FindName("Stats");
                Assert.Equal(4, cards.Children.Count);
                var catalogButton = Assert.IsType<Button>(cards.Children[0]);
                Assert.True(catalogButton.Focusable);
                Assert.Equal(AutomationControlType.Button, FrameworkElementAutomationPeer.CreatePeerForElement(catalogButton).GetAutomationControlType());
                Assert.StartsWith(Loc.T("Home_StatApps") + ", " + ((TextBlock)home.FindName("StatApps")).Text, Name(catalogButton));
                var filter = (TextBox)packages.FindName("Filter");
                var peer = FrameworkElementAutomationPeer.CreatePeerForElement(filter);
                Assert.Equal(Loc.T("Packages_FilterHint"), peer.GetName());
                var dialog = new MessageDialog("Important message", MessageKind.Info, "OK", null);
                var body = ((DockPanel)dialog.Content).Children.OfType<TextBox>().Single();
                Assert.True(body.IsTabStop);
                var bodyPeer = FrameworkElementAutomationPeer.CreatePeerForElement(body);
                var value = Assert.IsAssignableFrom<IValueProvider>(bodyPeer.GetPattern(PatternInterface.Value));
                Assert.True(value.IsReadOnly);
                Assert.Equal("Important message", value.Value);
                var action = ActionCatalog.Get("Wait");
                var actionDialog = new ActionEditorWindow(null, action.Type, "", new List<string>());
                foreach (var field in action.Fields)
                {
                    var input = Descendants(actionDialog).OfType<FrameworkElement>()
                        .Single(element => AutomationProperties.GetName(element) == field.Label);
                    Assert.Equal(field.Required, AutomationProperties.GetIsRequiredForForm(input));
                }

                Loc.Instance.SetLanguage(Loc.PortugueseCode);
                Assert.StartsWith(Loc.T("Home_StatApps") + ", " + ((TextBlock)home.FindName("StatApps")).Text, Name(catalogButton));
                Assert.Equal(Loc.T("Packages_FilterHint"), peer.GetName());
            });
        }

        /// <summary>Every page, step and section: whatever the Tab key reaches says what it is, in words.</summary>
        [Theory]
        [InlineData(Loc.EnglishCode)]
        [InlineData(Loc.PortugueseCode)]
        public void Everything_the_keyboard_reaches_has_a_readable_name(string language) => _app.Run(() =>
        {
            Loc.Instance.SetLanguage(language);
            var main = ShowMain();
            var actions = (ItemsControl)main.Editor.FindName("ActionsList");
            Actions(main).Add(new PackageAction { Type = "Wait" });
            var package = new PackageHistoryItem { AppName = "Test app", AppVersion = "1.0", Folder = @"C:\none", LatestVersion = "2.0", Date = DateTime.Now };
            var silent = new List<string>();
            foreach (var page in Radios(main, "NavPanel"))
            {
                page.IsChecked = true;
                WpfApp.Pump();
                if (page.Name == "NavPackages")
                {
                    ((FrameworkElement)main.Packages.FindName("Empty")).Visibility = Visibility.Collapsed;
                    var list = (ListBox)main.Packages.FindName("List");
                    ((FrameworkElement)main.Packages.FindName("FilterBar")).Visibility = list.Visibility = Visibility.Visible;
                    list.ItemsSource = new[] { package };
                }
                if (page.Name == "NavCatalog") ShowSampleApp(main);
                WpfApp.Pump();
                silent.AddRange(Unnamed(main, page.Name));
                var tabs = page.Name switch { "NavEditor" => Radios(main.Editor, "Stepper"), "NavSettings" => Radios(main.Settings, "SectionBar"), _ => new List<RadioButton>() };
                foreach (var tab in tabs)
                {
                    tab.IsChecked = true;
                    WpfApp.Pump();
                    silent.AddRange(Unnamed(main, page.Name + " " + Name(tab)));
                }
            }
            foreach (var dialog in new Window[] { new ConnectWindow(), new ProcessPickerWindow(), new ActionEditorWindow(null, "Wait", "", new List<string>()), new MessageDialog("Text", MessageKind.Info, "OK", "Cancel") })
            {
                dialog.Show();
                WpfApp.Pump();
                silent.AddRange(Unnamed(dialog, dialog.GetType().Name));
            }
            Assert.True(silent.Count == 0, string.Join(Environment.NewLine, silent.Distinct()));
        });

        [Fact]
        public void Row_buttons_say_what_they_act_on_and_the_keyboard_follows_the_row() => _app.Run(() =>
        {
            var main = ShowMain();
            main.Navigate("editor");
            main.Editor.GoStep(3);
            var actions = Actions(main);
            actions.Clear();
            var first = new PackageAction { Type = "Wait" };
            var second = new PackageAction { Type = ActionCatalog.All.First(a => a.Type != "Wait").Type };
            actions.Add(first);
            actions.Add(second);
            WpfApp.Pump();
            Button At(int row, int button) => A11y.VisibleDescendants<Button>(((ItemsControl)main.Editor.FindName("ActionsList")).ItemContainerGenerator.ContainerFromIndex(row)).ElementAt(button);
            Assert.Equal(Loc.T("Ed_MoveDown") + ": " + first.TypeLabel, Name(At(0, 1)));

            void Press(Button button) { Assert.True(button.Focus()); button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button)); WpfApp.Pump(); }
            Press(At(0, 1));
            Assert.Same(first, actions[1]);
            Assert.Same(At(1, 1), Keyboard.FocusedElement);
            Press(At(1, 3));
            Assert.Same(At(0, 3), Keyboard.FocusedElement);
            Press(At(0, 3));
            Assert.True(((FrameworkElement)main.Editor.FindName("QuickActions")).IsKeyboardFocusWithin);
        });

        /// <summary>The real path of a key: a Windows message, WPF, the window.</summary>
        [Fact]
        public void Shortcuts_choose_and_focus_the_radio_buttons() => _app.Run(() =>
        {
            var main = ShowMain();
            // What a screen reader is told when the button takes the focus: it has to be checked by then, not a moment later.
            var early = new List<string>();
            main.AddHandler(Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((o, e) =>
            {
                if (e.NewFocus is RadioButton { IsChecked: not true } radio) early.Add(Name(radio));
            }), true);
            var pages = Radios(main, "NavPanel");
            for (int i = 0; i < pages.Count; i++)
            {
                SendKey(main, Key.D1 + i, ModifierKeys.Control);
                Assert.True(pages[i].IsChecked);
                Assert.Same(pages[i], Keyboard.FocusedElement);
            }
            var sections = Radios(main.Settings, "SectionBar");
            Assert.Equal(7, sections.Count);
            for (int i = sections.Count - 1; i >= 0; i--)
            {
                SendKey(main, Key.D1 + i, ModifierKeys.Alt);
                Assert.True(sections[i].IsChecked);
                Assert.Same(sections[i], Keyboard.FocusedElement);
            }
            SendKey(main, Key.D3, ModifierKeys.Control);
            var steps = Radios(main.Editor, "Stepper");
            Assert.Equal(8, steps.Count);
            for (int i = steps.Count - 1; i >= 0; i--)
            {
                SendKey(main, Key.D1 + i, ModifierKeys.Alt);
                Assert.True(steps[i].IsChecked);
                Assert.Same(steps[i], Keyboard.FocusedElement);
            }
            SendKey(main, Key.D6, ModifierKeys.Alt);
            SendKey(main, Key.D3, ModifierKeys.Control | ModifierKeys.Shift);
            Assert.True(((RadioButton)main.Editor.FindName("RbDetFile")).IsChecked);
            Assert.Empty(early);

            SendKey(main, Key.P, ModifierKeys.Control | ModifierKeys.Shift);
            Assert.True(Loc.Instance.IsPortuguese);
            // The sidebar shows icons only: the language buttons are hidden, their keys are not.
            main.Width = 1000;
            WpfApp.Pump();
            Assert.False(((RadioButton)main.FindName("LangEn")).IsVisible);
            SendKey(main, Key.E, ModifierKeys.Control | ModifierKeys.Shift);
            Assert.False(Loc.Instance.IsPortuguese);

            // Nothing behind the layer of a running task answers.
            main.ShowBusy("Working", "");
            WpfApp.Pump();
            SendKey(main, Key.D1, ModifierKeys.Control);
            SendKey(main, Key.F6, ModifierKeys.None);
            Assert.Same(main.Editor, ((ContentControl)main.FindName("PageHost")).Content);
            Assert.Same(main.FindName("BusyCancel"), Keyboard.FocusedElement);
            main.HideBusy();
        });

        /// <summary>Two visible radio buttons with the same keys would make one of them unreachable.</summary>
        [Fact]
        public void Every_radio_button_has_keys_of_its_own() => _app.Run(() =>
        {
            var main = ShowMain();
            void Check(Window window, string where)
            {
                WpfApp.Pump();
                var radios = A11y.VisibleDescendants<RadioButton>(window).ToList();
                Assert.All(radios, r => Assert.False(string.IsNullOrEmpty(UIElementAutomationPeer.CreatePeerForElement(r).GetAccessKey()), where + ": " + Name(r)));
                Assert.Equal(radios.Count, radios.Select(RadioShortcut.GetKeys).Distinct().Count());
                // They look like the other radio buttons: without a style the text is black, also in the dark theme.
                Assert.All(radios, r => Assert.True(r.Style != null, where + ": " + Name(r)));
            }
            foreach (var page in Radios(main, "NavPanel"))
            {
                page.IsChecked = true;
                Check(main, page.Name);
                var tabs = page.Name switch { "NavEditor" => Radios(main.Editor, "Stepper"), "NavSettings" => Radios(main.Settings, "SectionBar"), _ => new List<RadioButton>() };
                foreach (var tab in tabs) { tab.IsChecked = true; Check(main, page.Name + " " + Name(tab)); }
            }
            var connect = new ConnectWindow();
            connect.Show();
            Check(connect, "Connect");
        });

        [Fact]
        public void F6_moves_between_the_buttons_and_the_main_part_of_every_page() => _app.Run(() =>
        {
            var main = ShowMain();
            var host = (ContentControl)main.FindName("PageHost");
            var pages = Radios(main, "NavPanel");
            for (int i = 0; i < pages.Count; i++)
            {
                SendKey(main, Key.D1 + i, ModifierKeys.Control);
                SendKey(main, Key.F6, ModifierKeys.None);
                Assert.True(host.IsKeyboardFocusWithin, pages[i].Name);
                Assert.True(((IPagePanes)host.Content).MainPane.IsKeyboardFocusWithin, pages[i].Name);
                SendKey(main, Key.F6, ModifierKeys.None);
                Assert.Same(pages[i], Keyboard.FocusedElement);
            }
            // From the steps of the editor to the step, back to the steps with Shift, and on to the sidebar.
            SendKey(main, Key.D3, ModifierKeys.Control);
            for (int step = 0; step < 8; step++)
            {
                SendKey(main, Key.D1 + step, ModifierKeys.Alt);
                SendKey(main, Key.F6, ModifierKeys.None);
                Assert.True(((FrameworkElement)main.Editor.FindName("Step" + step)).IsKeyboardFocusWithin, "Step " + (step + 1));
                SendKey(main, Key.F6, ModifierKeys.Shift);
                Assert.Same(Radios(main.Editor, "Stepper")[step], Keyboard.FocusedElement);
            }
            SendKey(main, Key.F6, ModifierKeys.Shift);
            Assert.Same(pages[2], Keyboard.FocusedElement);
        });

        [Fact]
        public void Ctrl_K_leads_to_the_catalog_search_and_Escape_back() => _app.Run(() =>
        {
            var main = ShowMain();
            var search = (TextBox)main.FindName("GlobalSearch");
            Assert.Equal("Ctrl+K", UIElementAutomationPeer.CreatePeerForElement(search).GetAccessKey());
            SendKey(main, Key.D5, ModifierKeys.Control);
            SendKey(main, Key.K, ModifierKeys.Control);
            Assert.Same(search, Keyboard.FocusedElement);
            SendKey(main, Key.K, ModifierKeys.Control);
            SendKey(main, Key.Escape, ModifierKeys.None);
            Assert.Same(main.FindName("NavSettings"), Keyboard.FocusedElement);

            // Enter: the catalog, with the keyboard in it, whether there is a database to search or not.
            SendKey(main, Key.K, ModifierKeys.Control);
            search.Text = "zip";
            SendKey(main, Key.Enter, ModifierKeys.None);
            Assert.Same(main.Catalog, ((ContentControl)main.FindName("PageHost")).Content);
            Assert.True(main.Catalog.IsKeyboardFocusWithin);
            Assert.Equal("zip", ((TextBox)main.Catalog.FindName("Search")).Text);

            // No room for the box in the title bar: the search of the catalog itself.
            ShowSampleApp(main);
            SendKey(main, Key.D1, ModifierKeys.Control);
            ((UIElement)main.FindName("SearchBox")).Visibility = Visibility.Collapsed;
            SendKey(main, Key.K, ModifierKeys.Control);
            Assert.Same(main.Catalog.FindName("Search"), Keyboard.FocusedElement);
        });

        [Fact]
        public void The_keyboard_is_never_left_nowhere() => _app.Run(() =>
        {
            var main = ShowMain();
            var host = (ContentControl)main.FindName("PageHost");
            // A card of Home opens another page and goes away with Home.
            Assert.True(((UniformGrid)main.Home.FindName("Stats")).Children[1].Focus());
            main.Navigate("packages");
            WpfApp.Pump();
            Assert.True(host.IsKeyboardFocusWithin);

            // A task gives the keyboard back to where it was, or to the page button when that is gone.
            var filter = (UIElement)main.Settings.FindName("SecTools");
            main.Navigate("settings");
            WpfApp.Pump();
            Assert.True(filter.Focus());
            main.ShowBusy("Working", "", cancellable: false);
            Assert.Same(main.FindName("BusyTitle"), Keyboard.FocusedElement);
            main.HideBusy();
            Assert.Same(filter, Keyboard.FocusedElement);
            main.ShowBusy("Working", "");
            main.Navigate("home");
            main.HideBusy();
            WpfApp.Pump();
            Assert.Same(main.FindName("NavHome"), Keyboard.FocusedElement);
        });

        [Fact]
        public void Rows_of_the_lists_are_read_as_their_content() => _app.Run(() =>
        {
            var app = SampleApp();
            Assert.Equal("Test app, Contoso, 1.2, MSI", app.ToString());
            Assert.StartsWith("MSI, x64, ", app.Installers[0].ToString());
            Assert.StartsWith("Test app 1.0, ", new PackageHistoryItem { AppName = "Test app", AppVersion = "1.0" }.ToString());
            var main = ShowMain();
            main.Navigate("catalog");
            var results = ShowSampleApp(main);
            var row = (ListBoxItem)results.ItemContainerGenerator.ContainerFromIndex(0);
            Assert.Equal(app.ToString(), Name(row));
        });

        private static MainWindow ShowMain()
        {
            var main = new MainWindow { WindowState = WindowState.Normal, WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0, Width = 1360, Height = 880, ShowInTaskbar = false };
            main.Show();
            main.Activate();
            WpfApp.Pump();
            return main;
        }

        private static CatalogApp SampleApp() => new CatalogApp
        {
            Id = "Test.App", Name = "Test app", Publisher = "Contoso", Version = "1.2",
            Installers = new List<CatalogInstaller> { new CatalogInstaller { Type = "msi", Arch = "x64", Url = "https://example.com/a.msi" } }
        };

        private static ListBox ShowSampleApp(MainWindow main)
        {
            ((FrameworkElement)main.Catalog.FindName("EmptyState")).Visibility = Visibility.Collapsed;
            ((FrameworkElement)main.Catalog.FindName("Main")).Visibility = Visibility.Visible;
            var results = (ListBox)main.Catalog.FindName("Results");
            results.ItemsSource = new[] { SampleApp() };
            results.SelectedIndex = 0;
            WpfApp.Pump();
            return results;
        }

        private static System.Collections.ObjectModel.ObservableCollection<PackageAction> Actions(MainWindow main)
            => (System.Collections.ObjectModel.ObservableCollection<PackageAction>)((ItemsControl)main.Editor.FindName("ActionsList")).ItemsSource;

        private static List<RadioButton> Radios(FrameworkElement owner, string panel) => ((Panel)owner.FindName(panel)).Children.OfType<RadioButton>().ToList();

        private static string Name(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element).GetName();

        private static IEnumerable<string> Unnamed(Window window, string where)
        {
            int rows = 0;
            foreach (var control in A11y.VisibleDescendants<Control>(window))
            {
                // The rows of a list are all made the same way: the first ones answer for a long list (every running process).
                if (control is ListBoxItem && ++rows > 20) continue;
                if (!control.Focusable || control is Window || control is not (ListBoxItem or ButtonBase) && !control.IsTabStop) continue;
                // Parts of another control (the arrow of a list, a scroll bar): that control is the one that is read.
                if (control.TemplatedParent is Control and not Window) continue;
                string name = Name(control) ?? "";
                if (A11y.WithoutGlyphs(name).Length == 0 || name != A11y.WithoutGlyphs(name) || name.Contains("J365.IntunePSApp.") || name.Contains("System.Windows."))
                    yield return $"{where}: {control.GetType().Name} '{control.Name}' is read as '{name}'";
            }
        }

        private static void SendKey(Window window, Key key, ModifierKeys modifiers)
        {
            const int WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;
            bool alt = modifiers.HasFlag(ModifierKeys.Alt);
            int code = KeyInterop.VirtualKeyFromKey(key);
            uint scan = MapVirtualKey((uint)code, 0) << 16 | 1 | (alt ? 1u << 29 : 0);
            // The state of the modifier keys as this thread sees it; the keyboard of the computer is not touched.
            var state = new byte[256];
            if (alt) state[0x12] = state[0xA4] = 0x80;
            if (modifiers.HasFlag(ModifierKeys.Control)) state[0x11] = state[0xA2] = 0x80;
            if (modifiers.HasFlag(ModifierKeys.Shift)) state[0x10] = state[0xA0] = 0x80;
            var handle = new WindowInteropHelper(window).Handle;
            // Another window of the computer may have come to the front meanwhile; WPF drops the focus then.
            if (!window.IsActive) { window.Activate(); WpfApp.Pump(); }
            SetKeyboardState(state);
            try
            {
                var message = new MSG { hwnd = handle, message = alt ? WM_SYSKEYDOWN : WM_KEYDOWN, wParam = (IntPtr)code, lParam = (IntPtr)(int)scan };
                ComponentDispatcher.RaiseThreadMessage(ref message);
                WpfApp.Pump();
                message.message = alt ? WM_SYSKEYUP : WM_KEYUP;
                message.lParam = (IntPtr)(int)(scan | 0xC0000000);
                ComponentDispatcher.RaiseThreadMessage(ref message);
            }
            finally { SetKeyboardState(new byte[256]); }
            WpfApp.Pump();
        }

        [DllImport("user32.dll")] private static extern bool SetKeyboardState(byte[] state);
        [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint type);

        private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
            {
                yield return child;
                foreach (var descendant in Descendants(child)) yield return descendant;
            }
        }

        private static IEnumerable<DependencyObject> VisualDescendants(DependencyObject parent)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                yield return child;
                foreach (var descendant in VisualDescendants(child)) yield return descendant;
            }
        }
    }
}
