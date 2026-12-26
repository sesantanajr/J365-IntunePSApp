using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using J365.IntunePSApp.Views;
using Xunit;

namespace J365.IntunePSApp.Tests
{
    /// <summary>
    /// The screens of the application, opened for real: one WPF application on a thread of its own, with the resources of
    /// App.xaml (never App itself, whose start looks at the machine, the other windows and the updates). The thread works
    /// on a desktop of its own that nobody sees: a test takes no focus and draws nothing over what is on the screen.
    /// </summary>
    internal static class Screen
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Lazy<Dispatcher> Thread = new Lazy<Dispatcher>(Start);
        private static readonly List<Exception> Failures = new List<Exception>();
        private static readonly HashSet<Window> Seen = new HashSet<Window>();

        /// <summary>The message boxes a test met, in order.</summary>
        public static List<string> Questions { get; } = new List<string>();

        /// <summary>The button pressed in a message box, by its text; null presses Esc.</summary>
        public static Func<string, string> Answer { get; set; }

        /// <summary>A message box the test opens to look at it: nobody answers it.</summary>
        public static void LeaveOpen(MessageDialog box) => Seen.Add(box);

        /// <summary>Runs a test on the thread of the screens. The settings, the language and the listeners it changed are put back.</summary>
        public static void Run(Func<Task> test, string language = "en")
        {
            var run = Thread.Value.InvokeAsync(async () =>
            {
                Failures.Clear(); Questions.Clear(); Seen.Clear(); Answer = null;
                using (new Surroundings(language)) await test();
                if (Failures.Count > 0) throw new AggregateException("The screen failed while the test ran.", Failures.ToArray());
            }, DispatcherPriority.Normal).Task.Unwrap();
            if (Task.WhenAny(run, Task.Delay(TimeSpan.FromMinutes(2))).GetAwaiter().GetResult() != run)
                throw new TimeoutException("The screen did not finish. Message boxes: " + string.Join(" | ", Questions));
            run.GetAwaiter().GetResult();
        }

        public static void Run(Action test, string language = "en") => Run(() => { test(); return Task.CompletedTask; }, language);

        /// <summary>Lets the screen finish what is pending.</summary>
        public static async Task Idle(int ms = 60)
        {
            await Task.Delay(ms);
            await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        }

        /// <summary>Waits until something is true (at most <paramref name="seconds"/>).</summary>
        public static async Task Until(Func<bool> done, string what, int seconds = 30)
        {
            for (int i = 0; i < seconds * 20; i++) { if (done()) return; await Task.Delay(50); }
            Assert.Fail("Waited too long for: " + what);
        }

        public static void Click(ButtonBase button)
        {
            Assert.True(button.IsEnabled, "The button cannot be pressed.");
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
        }

        /// <summary>The button of a screen that calls a method of its code ("Save_Click").</summary>
        public static void Press(FrameworkElement view, string handler)
            => view.GetType().GetMethod(handler, Any).Invoke(view, new object[] { view, new RoutedEventArgs(ButtonBase.ClickEvent, view) });

        public static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Any).GetValue(target);
        /// <summary>The package as the editor would generate it now, and what it says of the numbers that were typed.</summary>
        public static PackageSettings Collect(EditorView editor) => (PackageSettings)typeof(EditorView).GetMethod("Collect", Any).Invoke(editor, null);
        public static List<string> InputErrors(EditorView editor) => ((IEnumerable<string>)typeof(EditorView).GetMethod("NumericInputErrors", Any).Invoke(editor, null)).ToList();

        /// <summary>Chooses an item of a list by its code ("required|AllDevices"), as a click on it does.</summary>
        public static void Choose(ComboBox combo, string tag) => combo.SelectedItem = combo.Items.OfType<ComboBoxItem>().First(i => (string)i.Tag == tag);

        /// <summary>Opens a dialog that answers with its result, goes through the steps and returns the answer.</summary>
        public static bool? ShowDialog(Window dialog, Func<Task> steps)
        {
            Exception failure = null;
            _ = dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () =>
            {
                try { await steps(); }
                catch (Exception ex) { failure = ex; }
                finally { if (dialog.IsVisible) dialog.Close(); }
            }));
            bool? answer = dialog.ShowDialog();
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            return answer;
        }

        /// <summary>Signed in to a tenant, as after a sign-in in the browser.</summary>
        public static void SignIn(string account = "admin@contoso.com")
        {
            const string tenant = "11111111-2222-3333-4444-555555555555", client = "66666666-7777-8888-9999-000000000000";
            ConfigStore.Current.IntuneTenantId = tenant;
            ConfigStore.Current.IntuneClientId = client;
            var type = typeof(IntuneConnection).GetNestedType("Saved", BindingFlags.NonPublic);
            var saved = Activator.CreateInstance(type);
            foreach (var (name, value) in new[] { ("TenantId", tenant), ("ClientId", client), ("Account", account), ("Token", "made-up") }) type.GetProperty(name).SetValue(saved, value);
            typeof(IntuneConnection).GetField("_saved", Any).SetValue(null, saved);
            typeof(IntuneConnection).GetField("_current", Any).SetValue(null, null);
            typeof(IntuneConnection).GetField("_loaded", Any).SetValue(null, true);
            Assert.True(IntuneConnection.IsSignedIn && !IntuneConnection.NeedsSetup);
        }

        /// <summary>The notices on screen.</summary>
        public static IReadOnlyList<string> Toasts(MainWindow main)
            => main.ToastHost.Children.OfType<Border>().Select(b => All<TextBlock>(b).Last().Text).ToList();

        /// <summary>Every element of a kind under another one.</summary>
        public static IEnumerable<T> All<T>(DependencyObject root) where T : DependencyObject
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                if (child is T t) yield return t;
                foreach (var deeper in All<T>(child)) yield return deeper;
            }
        }

        // ------------------------------------------------------------------ the thread

        private static Dispatcher Start()
        {
            var ready = new TaskCompletionSource<Dispatcher>();
            var thread = new Thread(() =>
            {
                try
                {
                    // Before any window of the thread; without a desktop of its own the tests still run, on the visible one.
                    IntPtr desktop = CreateDesktopW("j365-tests-" + Guid.NewGuid().ToString("N").Substring(0, 8), IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
                    if (desktop != IntPtr.Zero) SetThreadDesktop(desktop);
                    // The pictures and dictionaries of the application are looked for in its assembly, not in the one of the test run.
                    typeof(Application).GetField("_resourceAssembly", Any).SetValue(null, typeof(App).Assembly);
                    typeof(System.Windows.Navigation.BaseUriHelper).GetProperty("ResourceAssembly", Any).SetValue(null, typeof(App).Assembly);
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    foreach (var source in new[]
                    {
                        "pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.Light.xaml",
                        "pack://application:,,,/J365.IntunePSApp;component/Themes/Light.xaml",
                        "pack://application:,,,/J365.IntunePSApp;component/Styles.xaml"
                    }) app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(source) });
                    app.Resources["PackageIcon"] = new PackageIconConverter();
                    app.DispatcherUnhandledException += (s, e) => { Failures.Add(e.Exception); e.Handled = true; };
                    ThemeManager.Initialize("Light");
                    new DispatcherTimer(TimeSpan.FromMilliseconds(20), DispatcherPriority.Send, (s, e) => AnswerQuestions(), Dispatcher.CurrentDispatcher).Start();
                    ready.SetResult(Dispatcher.CurrentDispatcher);
                    Dispatcher.Run();
                }
                catch (Exception ex) { ready.TrySetException(ex); }
            }) { IsBackground = true, Name = "Screens" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return ready.Task.GetAwaiter().GetResult();
        }

        private static void AnswerQuestions()
        {
            foreach (var box in Application.Current.Windows.OfType<MessageDialog>().ToList())
            {
                if (!box.IsVisible || !Seen.Add(box)) continue;
                string text = All<TextBox>(box).First().Text;
                Questions.Add(text);
                string choice = Answer?.Invoke(text);
                box.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (choice == null)
                    {
                        box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(box), 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                        return;
                    }
                    var button = All<Button>(box).FirstOrDefault(b => b.Content as string == choice);
                    if (button != null) { Click(button); return; }
                    Failures.Add(new InvalidOperationException($"No button \"{choice}\" in: {text} [{string.Join(" | ", All<Button>(box).Select(b => b.Content))}]"));
                    box.Close();
                }));
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetThreadDesktop(IntPtr desktop);

        /// <summary>What a test may change and the next ones must find as it was.</summary>
        private sealed class Surroundings : IDisposable
        {
            private readonly byte[] _config = File.Exists(AppPaths.ConfigFile) ? File.ReadAllBytes(AppPaths.ConfigFile) : null;
            private readonly object _current = typeof(ConfigStore).GetField("_current", Any).GetValue(null);
            private readonly string _language = Loc.Instance.Language;
            private readonly string[] _args = App.Args;
            private readonly List<Action> _listeners = new List<Action>();

            public Surroundings(string language)
            {
                foreach (var (target, type, name) in new (object, Type, string)[]
                {
                    (Loc.Instance, typeof(Loc), nameof(Loc.LanguageChanged)), (null, typeof(ThemeManager), nameof(ThemeManager.Changed)),
                    (null, typeof(IntuneConnection), nameof(IntuneConnection.Changed)), (CatalogService.Instance, typeof(CatalogService), nameof(CatalogService.Changed)),
                    (null, typeof(UpdateService), nameof(UpdateService.Changed)), (null, typeof(CatalogApp), nameof(CatalogApp.QueuedChanged)), (null, typeof(Log), nameof(Log.Entry))
                })
                {
                    var field = type.GetField(name, Any);
                    var before = field.GetValue(target);
                    _listeners.Add(() => field.SetValue(target, before));
                }
                foreach (string name in new[] { "_saved", "_current", "_loaded", "_refusedKey", "_problem" })
                {
                    var field = typeof(IntuneConnection).GetField(name, Any);
                    var before = field.GetValue(null);
                    _listeners.Add(() => field.SetValue(null, before));
                }
                SettingsFrom(null);
                typeof(App).GetProperty(nameof(App.Args)).SetValue(null, new[] { "--no-setup", "--no-update" });
                Loc.Instance.SetLanguage(language);
            }

            private void SettingsFrom(byte[] file)
            {
                if (File.Exists(AppPaths.ConfigFile)) { File.SetAttributes(AppPaths.ConfigFile, FileAttributes.Normal); File.Delete(AppPaths.ConfigFile); }
                if (file != null) File.WriteAllBytes(AppPaths.ConfigFile, file);
                typeof(ConfigStore).GetField("_current", Any).SetValue(null, null);
            }

            public void Dispose()
            {
                foreach (var w in Application.Current.Windows.OfType<Window>().ToList())
                {
                    if (w is MainWindow) typeof(MainWindow).GetField("_closingWithoutQuestions", Any).SetValue(w, true);
                    try { w.Close(); } catch (InvalidOperationException) { }
                }
                foreach (var restore in _listeners) restore();
                Loc.Instance.SetLanguage(_language);
                typeof(App).GetProperty(nameof(App.Args)).SetValue(null, _args);
                SettingsFrom(_config);
                typeof(ConfigStore).GetField("_current", Any).SetValue(null, _current);
            }
        }
    }

    /// <summary>Small setup programs with the version information of an application (compiled once, with Windows PowerShell).</summary>
    internal static class SampleInstallers
    {
        private static readonly Lazy<string> Folder = new Lazy<string>(Build);

        public static string Contoso1 => Path.Combine(Folder.Value, "ContosoApp-1.0.0.exe");
        public static string Contoso2 => Path.Combine(Folder.Value, "ContosoApp-2.0.0.exe");
        public static string Fabrikam => Path.Combine(Folder.Value, "FabrikamTool-3.0.0.exe");

        private static string Build()
        {
            string dir = Directory.CreateDirectory(Path.Combine(TestSetup.DataDir, "sample-installers")).FullName;
            Ps.Run(@"
$n = 0
foreach ($i in @(@('ContosoApp-1.0.0.exe','Contoso App','Contoso Ltd','1.0.0.0'), @('ContosoApp-2.0.0.exe','Contoso App','Contoso Ltd','2.0.0.0'), @('FabrikamTool-3.0.0.exe','Fabrikam Tool','Fabrikam Inc','3.0.0.0'))) {
    $n++
    $code = 'using System.Reflection; [assembly: AssemblyProduct(""' + $i[1] + '"")] [assembly: AssemblyTitle(""' + $i[1] + ' Setup"")] [assembly: AssemblyCompany(""' + $i[2] + '"")] [assembly: AssemblyVersion(""' + $i[3] + '"")] [assembly: AssemblyFileVersion(""' + $i[3] + '"")] public class S' + $n + ' { public static void Main() { } }'
    Add-Type -TypeDefinition $code -OutputAssembly (Join-Path '" + dir + @"' $i[0]) -OutputType ConsoleApplication
}");
            return dir;
        }
    }
}
