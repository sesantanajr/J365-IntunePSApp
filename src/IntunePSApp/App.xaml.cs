using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using J365.IntunePSApp.Views;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp
{
    public partial class App : Application
    {
        public static string[] Args { get; private set; } = Array.Empty<string>();

        public static string Arg(string name) => CommandLine.Value(Args, name);

        public static bool HasArg(string name) => CommandLine.Has(Args, name);

        /// <summary>The file the application was started with (a double click, a file dropped on its icon), or null.</summary>
        internal static string FileArg => Args.FirstOrDefault(a => !a.StartsWith('-') && File.Exists(a)) is string file ? Path.GetFullPath(file) : null;

        protected override void OnStartup(StartupEventArgs e)
        {
            Args = CommandLine.Normalize(e.Args);
            // First, so a failure while the settings, the language or the theme load is logged too (with its stack).
            DispatcherUnhandledException += OnUiException;
            AppDomain.CurrentDomain.UnhandledException += (s, ex) => Log.Error(T("Log_Unhandled", ex.ExceptionObject));
            TaskScheduler.UnobservedTaskException += (s, ex) => { Log.Error(T("Log_TaskError", ex.Exception.GetBaseException())); ex.SetObserved(); };

            Loc.Instance.SetLanguage(Loc.Resolve(Arg("--lang") ?? ConfigStore.Current.UiLanguage));
            ThemeManager.Initialize(Arg("--theme"));

            base.OnStartup(e);
            AppPaths.CleanTemp();
            Log.Prune();
            // After an update: the previous executable (….old) goes, and "Installed apps" shows the running version.
            _ = AppUpdater.CleanupAsync();
            InstallService.RefreshRegistration();

            // A command runs without opening the main window; so does a mistyped one, which only says what is wrong.
            string command = CommandLine.Command(Args);
            if (command != null || CommandLine.Problem(Args) != null)
            {
                // Keep the application alive while dialogs of --install/--uninstall are open.
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                int code = RunCli(command?.ToLowerInvariant());
                Shutdown(code);
                return;
            }

            // One window per data folder: two windows would each keep their own copy of the settings, and the last one
            // closed would overwrite what the other saved (the Intune connection, for example). A second start brings the
            // open window to the front. After an update or an installation the new copy waits for the previous one to close.
            if (!HasArg("--snapshot") && !SingleInstance.Claim(waitForPrevious: HasArg("--updated") || HasArg("--installed")))
            {
                Log.Info(T("Log_AlreadyOpen"));
                SingleInstance.ActivateOther(FileArg);
                Shutdown(0);
                return;
            }
            Log.Info(T("Log_Started", AppInfo.Name, AppInfo.Version, AppPaths.Data));
            Log.Info(T("Log_Environment", InstallMode(), OsVersion(), System.Globalization.CultureInfo.CurrentUICulture.Name, ProxyFor(AppInfo.RepoUrl)));
            var w = new MainWindow();
            MainWindow = w;
            if (HasArg("--snapshot"))
            {
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                w.Left = -32000; w.Top = 0;
                w.ShowActivated = false;
                w.ShowInTaskbar = false;
            }
            w.Show();
        }

        /// <summary>
        /// Windows signs out, restarts or shuts down. The open package is put aside for the next start; while something runs
        /// that would be cut in the middle, Windows shows what it is and the person decides.
        /// </summary>
        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            base.OnSessionEnding(e);
            if (MainWindow is MainWindow w && !w.EndSession()) e.Cancel = true;
        }

        private bool _showingError;
        private readonly Queue<DateTime> _recentErrors = new Queue<DateTime>();

        private void OnUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Log.Error(T("Log_UiError", e.Exception));
            e.Handled = true;
            if (HasArg("--snapshot"))
            {
                try { if (Arg("--snapshot") is string dir && Directory.Exists(dir)) File.WriteAllText(Path.Combine(dir, "error.txt"), e.Exception.ToString()); } catch { }
                Shutdown(1);
                return;
            }
            // An error that comes back while its message is open (layout, binding, rendering) is logged, not shown again:
            // one dialog per occurrence would pile up until the process ends.
            if (_showingError) return;
            var now = DateTime.UtcNow;
            _recentErrors.Enqueue(now);
            while (_recentErrors.Count > 0 && now - _recentErrors.Peek() > TimeSpan.FromMinutes(1)) _recentErrors.Dequeue();
            _showingError = true;
            try { Ui.Warn(T("Err_Unexpected", e.Exception.GetBaseException().Message, AppPaths.Logs)); }
            catch { }
            finally { _showingError = false; }
            // The window never opened (or the same failure repeats): ending is better than an invisible process.
            if (MainWindow == null || !MainWindow.IsLoaded || _recentErrors.Count > 3)
            {
                (MainWindow as MainWindow)?.CloseKeepingDraft();
                Shutdown(1);
            }
        }

        /// <summary>How this copy runs, for the log: installed for the user, portable, or with a data folder of its own.</summary>
        private static string InstallMode()
            => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("J365_INTUNEPSAPP_DATA")) ? T("Env_DataVariable")
               : AppPaths.IsInstalledCopy ? T("Env_Installed") : AppPaths.IsPortable ? T("Env_Portable") : T("Env_ReadOnly");

        /// <summary>"10.0.26200.9974": the build and its update revision, as winver shows it.</summary>
        private static string OsVersion()
        {
            var v = Environment.OSVersion.Version;
            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                if (key?.GetValue("UBR") is int ubr) return $"{v.Major}.{v.Minor}.{v.Build}.{ubr}";
            }
            catch { }
            return v.ToString();
        }

        /// <summary>The proxy the requests to GitHub go through ("direct" without one): most network failures come from it.</summary>
        private static string ProxyFor(string url)
        {
            try
            {
                var target = new Uri(url);
                var proxy = System.Net.Http.HttpClient.DefaultProxy?.GetProxy(target);
                return proxy == null || proxy == target ? T("Env_Direct") : proxy.GetLeftPart(UriPartial.Authority);
            }
            catch { return "?"; }
        }

        // ------------------------------------------------------------------ command line

        private int RunCli(string command)
        {
            NativeMethods.AttachConsole(-1);
            try
            {
                if (CommandLine.Problem(Args) is string problem)
                {
                    Log.Error(problem);
                    Console.WriteLine(problem);
                    // From a shortcut with a mistyped option there is no console to read it in: the person who opened it is told.
                    if (command == null && Environment.UserInteractive && Console.OpenStandardOutput() == Stream.Null) Ui.Warn(problem);
                    return 2;
                }
                switch (command)
                {
                    case "--help": case "-h": case "/?": Console.WriteLine(); Console.WriteLine(T("Cli_Help", AppInfo.Name, AppInfo.Version)); return 0;
                    case "--version": Console.WriteLine(AppInfo.Version); return 0;
                    case "--install": return CliInstall();
                    case "--uninstall": return CliUninstall();
                    case "--sandbox": return CliSandbox();
                    case "--audit": return CliAudit();
                    // Network/build work runs off the UI thread: awaiting on the dispatcher while blocking it would deadlock.
                    default: return Task.Run(() => RunCliWork(command)).GetAwaiter().GetResult();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(T("Cli_Error", ex.Message));
                return 1;
            }
        }

        /// <summary>
        /// --audit &lt;script.ps1|folder&gt;: the script check of the editor (rules J365-SEC001 to 007) over a script or every .ps1
        /// of a folder, as JSON. Exit code 1 when a rule of severity Error matched (pipelines can stop on it).
        /// </summary>
        private static int CliAudit()
        {
            string target = Arg("--audit");
            if (string.IsNullOrWhiteSpace(target) || (!File.Exists(target) && !Directory.Exists(target)))
            {
                Console.WriteLine("Usage: --audit <script.ps1|folder> [--user] [--out <file>]");
                return 2;
            }
            string behavior = HasArg("--user") ? "User" : "System";
            // In a package folder the module of PSAppDeployToolkit (signed by its publisher) is not ours to check.
            var files = Directory.Exists(target)
                ? Directory.GetFiles(target, "*.ps1", SearchOption.AllDirectories)
                    .Where(f => !Path.GetRelativePath(target, f).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains("PSAppDeployToolkit", StringComparer.OrdinalIgnoreCase)).ToArray()
                : new[] { target };
            bool errors = false;
            var report = new List<object>();
            foreach (var f in files.OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var r = SecurityAuditor.AuditScriptFile(f, behavior);
                errors |= r.HasErrors;
                report.Add(new
                {
                    file = f,
                    findings = r.Findings.Select(x => new { rule = x.RuleId, severity = x.Severity.ToString(), line = x.Line, message = x.Message })
                });
            }
            WriteCliOutput(System.Text.Json.JsonSerializer.Serialize(report, Json.Options));
            return errors ? 1 : 0;
        }

        private static void WriteCliOutput(string text)
        {
            Console.WriteLine(text);
            if (Arg("--out") is string outFile && !string.IsNullOrWhiteSpace(outFile))
                File.WriteAllText(outFile, text, TextFiles.Utf8NoBom);
        }

        private static int CliInstall()
        {
            bool quiet = HasArg("--quiet");
            try
            {
                string exe = InstallService.Install(HasArg("--desktop-shortcut"));
                Console.WriteLine(T("Log_Installed", AppPaths.InstallDir));
                if (!quiet) Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine(T("Cli_Error", ex.Message));
                if (!quiet) Ui.Error(ex.Message);
                return 1;
            }
        }

        private static int CliUninstall()
        {
            bool quiet = HasArg("--quiet");
            bool purge = HasArg("--purge");
            if (!quiet)
            {
                if (!Ui.Confirm(T("Install_ConfirmUninstall"), T("Install_Uninstall"), danger: true)) return 1602;
                if (!purge) purge = Ui.Confirm(T("Install_ConfirmPurge"), T("Install_PurgeYes"), T("Install_PurgeNo"));
            }
            InstallService.Uninstall(purge);
            Console.WriteLine(T("Install_Uninstalled"));
            // The installed copy must exit right away so its own folder can be removed: no dialog in that case.
            if (!quiet && !AppPaths.IsInstalledCopy) Ui.Info(T("Install_Uninstalled"));
            return 0;
        }

        /// <summary>
        /// --sandbox &lt;package folder|project.json&gt;: opens Windows Sandbox with the test of a generated package.
        /// Exit codes: 0 started, 2 wrong usage, 3 Windows Sandbox not available, 4 a sandbox is already open.
        /// </summary>
        private static int CliSandbox()
        {
            string target = Arg("--sandbox");
            if (!string.IsNullOrWhiteSpace(target) && File.Exists(target)) target = Path.GetDirectoryName(Path.GetFullPath(target));
            if (string.IsNullOrWhiteSpace(target) || !Directory.Exists(target) || !SandboxService.CanTest(Path.GetFullPath(target)))
            {
                Console.WriteLine(T("Cli_SandboxUsage"));
                return 2;
            }
            target = Path.GetFullPath(target).TrimEnd('\\');
            switch (SandboxService.State)
            {
                case SandboxState.NotSupported: Console.WriteLine(T("Cli_SandboxUnsupported")); return 3;
                case SandboxState.NotEnabled: Console.WriteLine(T("Cli_SandboxNotEnabled", SandboxService.FeatureName)); return 3;
                case SandboxState.Running: Console.WriteLine(T("Cli_SandboxRunning")); return 4;
            }
            SandboxService.Launch(SandboxService.Prepare(target));
            Console.WriteLine(T("Cli_SandboxStarted", SandboxService.ResultFile(target)));
            return 0;
        }

        /// <summary>
        /// --update [--check]: updates this executable to the latest release (the next start runs the new version).
        /// Exit codes: 0 updated or already current, 1 failed, 10 (--check) a newer version is available.
        /// </summary>
        private static int CliUpdate()
        {
            var r = AppUpdater.GetLatestAsync(CancellationToken.None).GetAwaiter().GetResult();
            if (VersionUtil.Compare(r.Version, AppInfo.Version) <= 0) { Console.WriteLine(T("Update_UpToDate", AppInfo.Version)); return 0; }
            if (HasArg("--check")) { Console.WriteLine(T("Cli_UpdateAvailable", r.Version, AppInfo.Version)); return 10; }
            if (!AppUpdater.CanUpdateInPlace) { Console.WriteLine(T("Update_ReadOnly", Path.GetDirectoryName(AppPaths.ExePath))); return 1; }
            int lastTenth = -1;
            var progress = new Progress<(long, long?)>(p =>
            {
                if (p.Item2 is not long total || total <= 0) return;
                int tenth = (int)(p.Item1 * 10 / total);
                if (tenth != lastTenth) { lastTenth = tenth; Console.WriteLine($"  {tenth * 10}%"); }
            });
            Console.WriteLine(T("Update_Downloading", r.Version));
            var (newExe, zip) = AppUpdater.DownloadAsync(r, AppPaths.ExePath, progress, CancellationToken.None).GetAwaiter().GetResult();
            AppUpdater.Replace(newExe, AppPaths.ExePath);
            AppUpdater.RefreshCompanionFiles(zip, Path.GetDirectoryName(AppPaths.ExePath));
            if (AppPaths.IsInstalledCopy) InstallService.SetRegisteredVersion(r.Version);
            Console.WriteLine(T("Cli_Updated", AppInfo.Version, r.Version));
            return 0;
        }

        /// <summary>
        /// --batch id1,id2,...|@kit.j365batch.json: packages several applications of the database with the same settings, and
        /// publishes them with --publish (the certificate of this computer connects without anyone; a user connection needs a
        /// session opened in the application before). The options are read by <see cref="CommandLine.Apply(BatchOptions, string[])"/>.
        /// Exit code 0 when every package was generated (and is in Intune as asked, with --publish), 1 otherwise (each line says
        /// why), 2 for a call that is not right.
        /// </summary>
        private static int CliBatch()
        {
            string rawArg = (Arg("--batch") ?? "").Trim();
            BatchManifest manifest = null;
            string[] ids;
            string kitCandidate = rawArg.StartsWith("@", StringComparison.Ordinal) ? rawArg.Substring(1).Trim() : rawArg;
            if (!string.IsNullOrEmpty(kitCandidate) && kitCandidate.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && File.Exists(kitCandidate))
            {
                try { manifest = BatchPackager.LoadManifest(kitCandidate); }
                catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException or IOException or UnauthorizedAccessException) { Console.WriteLine(ex.Message); return 2; }
                ids = manifest.Apps.ToArray();
            }
            else
            {
                ids = rawArg.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            }
            if (ids.Length == 0) { Console.WriteLine(T("Cli_BatchUsage")); return 2; }
            var o = BatchOptions.FromConfig(ConfigStore.Current);
            o.Apply(manifest);
            if (CommandLine.Apply(o, Args) is string wrong) { Console.WriteLine(wrong); return 2; }
            if (!CatalogService.Instance.IsLoaded) { Console.WriteLine(T("Cli_NoCatalog")); return 1; }
            var apps = new List<CatalogApp>();
            foreach (var id in ids)
            {
                // An id of the database, or a product id of the Microsoft Store (9PM860492SZD), published as a Store app.
                var app = CatalogService.Instance.ById(id);
                if (app == null && StoreCatalog.IsStoreId(id))
                {
                    try { app = StoreCatalog.FindAsync(id, ConfigStore.Current.PreferredLocale, CancellationToken.None).GetAwaiter().GetResult(); }
                    catch (Exception ex) { Console.WriteLine(ex.Message); return 2; }
                }
                if (app == null) { Console.WriteLine(T("Cli_BatchUnknown", id)); return 2; }
                apps.Add(app);
            }
            return CliRunBatch(BatchPackager.Plan(apps, ConfigStore.Current), o);
        }

        /// <summary>
        /// --update-packages all|id1,id2,...: generates the new version of the packages of the output folder (or of --out)
        /// that have one in the database, each from its own project, and publishes them with --publish, together with those an
        /// earlier run generated and could not publish. --check only lists them, as JSON. Exit code 0 when nothing was left to
        /// do, 10 when --check found something, 1 when a package was skipped, failed or is not in Intune as asked (its line says
        /// why), 2 for a call that is not right.
        /// </summary>
        private static int CliUpdatePackages()
        {
            var ids = (Arg("--update-packages") ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (ids.Length == 0) { Console.WriteLine(T("Cli_UpdatePackagesUsage")); return 2; }
            var o = BatchOptions.FromConfig(ConfigStore.Current);
            if (CommandLine.Apply(o, Args) is string wrong) { Console.WriteLine(wrong); return 2; }
            if (!CatalogService.Instance.IsLoaded) { Console.WriteLine(T("Cli_NoCatalog")); return 1; }
            string folder = o.OutputRoot.Length > 0 ? Path.GetFullPath(o.OutputRoot) : ConfigStore.Current.OutputFolder;
            var packages = PackageUpdater.Select(PackageBuilder.History(folder), ids, out var unknown);
            if (unknown.Count > 0) { Console.WriteLine(T("Cli_NoPackageOf", string.Join(", ", unknown), folder)); return 2; }
            if (HasArg("--check"))
            {
                Console.WriteLine(PackageUpdater.List(packages, o.Publish));
                return PackageUpdater.Due(packages, o.Publish).Count > 0 ? 10 : 0;
            }
            var items = PackageUpdater.Plan(packages, ConfigStore.Current);
            if (o.Publish) items.AddRange(PackageUpdater.Pending(packages));
            if (items.Count == 0) { Console.WriteLine(T("Cli_PackagesCurrent")); return 0; }
            return CliRunBatch(items, o);
        }

        /// <summary>Runs a batch in the console, with the publication checked before anything is downloaded, and says how each application ended.</summary>
        private static int CliRunBatch(List<BatchItem> items, BatchOptions o)
        {
            if (o.Publish)
            {
                if (IntuneConnection.NeedsSetup || !IntuneConnection.IsSignedIn) { Console.WriteLine(T("Batch_PublishNotConnected")); return 2; }
                if (IntuneSubscription.Blocks) { Console.WriteLine(T("Ed_PublishCalloutNoPlan", IntuneConnection.Account, IntuneConnection.TenantLabel)); return 2; }
                if (IntunePublisher.Check(o.PublishOptions(IntuneConnection.UsesCertificate)) is string problem) { Console.WriteLine(T(problem)); return 2; }
            }
            BatchPackager.RunAsync(items, o, CancellationToken.None).GetAwaiter().GetResult();
            Console.WriteLine();
            foreach (var i in items) Console.WriteLine(CommandLine.Plain($"  {i.StateLabel,-18} {i.Title}  {i.Message}  {i.PackageFolder}".TrimEnd()));
            return BatchPackager.ExitCode(items, o.Publish);
        }

        private static int RunCliWork(string command)
        {
            // The output of these is JSON: what the application says while it works goes to the error output.
            var log = command is "--analyze" or "--catalog-search" or "--status" || (command == "--update-packages" && HasArg("--check")) ? Console.Error : Console.Out;
            Log.Entry += en => log.WriteLine(CommandLine.Plain($"[{en.TimeLabel}] {en.Text}"));
            try
            {
                _ = ConfigStore.Current;
                if (ConfigStore.LoadProblem is string unread)
                {
                    bool stops = CommandLine.UseSettings.Contains(command);
                    log.WriteLine(T(stops ? "Cli_SettingsNotRead" : "Main_SettingsNotRead", AppPaths.ConfigFile, unread));
                    if (stops) return 2;
                }
                CatalogService.Instance.LoadAsync().GetAwaiter().GetResult();

                if (command == "--setup")
                {
                    var items = SetupService.CreateItems();
                    bool ok = SetupService.RunAsync(items, refresh: false, CancellationToken.None).GetAwaiter().GetResult();
                    foreach (var i in items) Console.WriteLine($"  {i.StateLabel,-10} {i.Title}  {i.Detail}");
                    return ok ? 0 : 1;
                }
                if (command == "--update") return CliUpdate();
                if (command == "--update-catalog")
                {
                    CatalogService.Instance.UpdateAsync(ConfigStore.Current.CatalogUrl, null, CancellationToken.None, force: HasArg("--force")).GetAwaiter().GetResult();
                    Console.WriteLine(T("Log_CatalogUpdated", CatalogService.Instance.Apps.Count));
                    return 0;
                }

                if (command == "--batch") return CliBatch();
                if (command == "--update-packages") return CliUpdatePackages();
                if (command == "--catalog-search")
                {
                    string q = Arg("--catalog-search") ?? "";
                    if (!CatalogService.Instance.IsLoaded) { Console.WriteLine(T("Cli_NoCatalog")); return 1; }
                    var hits = CatalogService.Instance.Search(q, supportedOnly: false, max: 25).Select(a => new { a.Id, a.Name, a.Publisher, a.Version, a.HasCuration }).ToList();
                    WriteCliOutput(System.Text.Json.JsonSerializer.Serialize(hits, Json.Options));
                    return 0;
                }
                if (command == "--analyze") return CliAnalyze();
                if (command == "--status") return CliStatus();
                return CliBuild();
            }
            catch (Exception ex)
            {
                Console.WriteLine(T("Cli_Error", ex.Message));
                return 1;
            }
        }

        /// <summary>--build &lt;project.json|installer&gt;: one package, with the choices of the command line over those of the project or of the company defaults.</summary>
        private static int CliBuild()
        {
            string input = Arg("--build");
            if (string.IsNullOrWhiteSpace(input) || !File.Exists(input)) { Console.WriteLine(T("Cli_BuildUsage")); return 2; }
            var o = new BatchOptions();
            if (CommandLine.ApplyPackage(o, Args) is string wrong) { Console.WriteLine(wrong); return 2; }
            PackageSettings s;
            bool project = input.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
            if (project) s = PackageBuilder.LoadProject(input);
            else
            {
                s = ConfigStore.Current.NewPackage();
                // Where the company default would stand: the database speaks after it, as in the editor and in a batch.
                ExistingVersions.Set(s, Arg("--existing"));
                var info = InstallerAnalyzer.Analyze(input);
                InstallerAnalyzer.ApplyTo(s, info);
                foreach (var n in info.Notes) Console.WriteLine("  - " + n);
            }
            if (Arg("--company") is string buildCompany) s.CompanyName = buildCompany;
            if (Arg("--mode") is string buildMode) s.DeployMode = DeployModes.Normalize(buildMode);
            if (project) ExistingVersions.Set(s, Arg("--existing"));
            if (PerUserCopies.Normalize(Arg("--peruser")) is string buildPerUser) s.PerUserCopies = buildPerUser;
            if (HasArg("--reinstall"))
            {
                s.ForceReinstall = true;
                if (string.IsNullOrWhiteSpace(s.ReinstallRound)) s.ReinstallRound = ScriptGenerator.NewReinstallRound();
            }
            BatchPackager.ApplyRequirements(s, o);
            var outDir = Arg("--out");
            if (!string.IsNullOrWhiteSpace(outDir)) s.OutputRoot = outDir;
            var r = PackageBuilder.BuildAsync(s, HasArg("--native"), CancellationToken.None).GetAwaiter().GetResult();
            Console.WriteLine();
            Console.WriteLine(T("Cli_Result", r.PackageFolder, r.IntuneWinFile, r.DetectionScript, r.InstallCommand, r.UninstallCommand));
            if (r.RequirementScript != null) Console.WriteLine(T("Cli_ResultRequirement", r.RequirementScript));
            return 0;
        }

        /// <summary>
        /// --status &lt;package folder|project.json|app id&gt;: what Intune says about a published app, as JSON: its assignments,
        /// supersedence, how many devices have it and where it failed. Read with the connection of this computer.
        /// Exit codes: 0 read, 1 could not be read, 2 wrong usage, never published or not connected.
        /// </summary>
        private static int CliStatus()
        {
            string target = Arg("--status");
            if (string.IsNullOrWhiteSpace(target)) { Console.WriteLine(T("Cli_StatusUsage")); return 2; }
            if (IntuneAppStatus.AppIdOf(target) is not string id) { Console.WriteLine(T("Cli_StatusNotPublished", target)); return 2; }
            if (IntuneConnection.NeedsSetup || !IntuneConnection.IsSignedIn) { Console.WriteLine(T("Batch_PublishNotConnected")); return 2; }
            var status = IntuneAppStatus.GetAsync(id, CancellationToken.None).GetAwaiter().GetResult();
            WriteCliOutput(System.Text.Json.JsonSerializer.Serialize(IntuneAppStatus.Report(status), Json.Options));
            return 0;
        }

        private static int CliAnalyze()
        {
            string target = Arg("--analyze");
            if (string.IsNullOrWhiteSpace(target) || !File.Exists(target))
            {
                Console.WriteLine(T("Cli_AnalyzeUsage"));
                return 2;
            }
            var info = InstallerAnalyzer.Analyze(target);
            var s = ConfigStore.Current.NewPackage();
            InstallerAnalyzer.ApplyTo(s, info);
            var check = PackageBuilder.Validate(s);
            var cmds = ScriptGenerator.Commands(s);
            var report = new
            {
                file = info.FileName,
                path = info.Path,
                sizeMB = info.SizeMB,
                sha256 = info.Sha256,
                type = info.Type,
                technology = info.Technology,
                technologyConfidence = info.TechnologyConfidence,
                technologyEvidence = info.Evidence,
                engineVersion = info.EngineVersion,
                architecture = info.AppArch,
                signedBy = info.Signer,
                appName = info.AppName,
                appVendor = info.AppVendor,
                appVersion = info.AppVersion,
                productCode = info.ProductCode,
                upgradeCode = info.UpgradeCode,
                msiMajorUpgrade = info.MsiMajorUpgrade,
                companionFiles = info.Companions,
                launchConditions = info.LaunchConditions,
                catalogMatch = info.CatalogMatch,
                catalogId = info.CatalogId,
                catalogVersion = info.CatalogVersion,
                installBehavior = s.InstallBehavior,
                installArgs = s.InstallArgs,
                installCommand = cmds.Install,
                uninstallCommand = cmds.Uninstall,
                uninstallPattern = s.UninstallPattern,
                uninstallExeArgs = s.UninstallExeArgs,
                perUserCopies = PerUserCopies.Of(s),
                removesUpgradeFamily = ScriptGenerator.RemovalFamily(s) != null,
                detectsUpgradeFamily = ScriptGenerator.DetectsFamily(s),
                setupLog = ScriptGenerator.NativeSetup(s, s.InstallArgs).LogArgument != null,
                processesToClose = s.ProcessesToClose,
                detectionMethod = s.DetectionMethod,
                detectionNamePattern = s.DetectionNamePattern,
                detectionFilePath = s.DetectionFilePath,
                detectionVersion = s.DetectionVersion,
                packageMark = ScriptGenerator.MarkDisplayPath(s),
                notes = info.Notes,
                warnings = check.Warnings,
                errors = check.Errors
            };
            WriteCliOutput(System.Text.Json.JsonSerializer.Serialize(report, Json.Options));
            return check.IsValid ? 0 : 1;
        }
    }
}
