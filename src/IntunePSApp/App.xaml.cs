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

        public static string Arg(string name)
        {
            int i = Array.FindIndex(Args, a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
            return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : null;
        }

        public static bool HasArg(string name) => Args.Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>Command-line switches that run without opening the main window.</summary>
        private static readonly string[] CliSwitches = { "--help", "-h", "/?", "--version", "--build", "--analyze", "--setup", "--update-catalog", "--sandbox", "--install", "--uninstall", "--update", "--batch", "--audit", "--catalog-search" };

        protected override void OnStartup(StartupEventArgs e)
        {
            Args = e.Args ?? Array.Empty<string>();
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

            if (CliSwitches.Any(HasArg))
            {
                // Keep the application alive while dialogs of --install/--uninstall are open.
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                int code = RunCli();
                Shutdown(code);
                return;
            }

            // One window per data folder: two windows would each keep their own copy of the settings, and the last one
            // closed would overwrite what the other saved (the Intune connection, for example). A second start brings the
            // open window to the front. After an update or an installation the new copy waits for the previous one to close.
            if (!HasArg("--snapshot") && !SingleInstance.Claim(waitForPrevious: HasArg("--updated") || HasArg("--installed")))
            {
                Log.Info(T("Log_AlreadyOpen"));
                SingleInstance.ActivateOther();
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
            if (MainWindow == null || !MainWindow.IsLoaded || _recentErrors.Count > 3) Shutdown(1);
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

        private int RunCli()
        {
            NativeMethods.AttachConsole(-1);
            try
            {
                if (HasArg("--help") || HasArg("-h") || HasArg("/?")) { Console.WriteLine(); Console.WriteLine(T("Cli_Help", AppInfo.Name, AppInfo.Version)); return 0; }
                if (HasArg("--version")) { Console.WriteLine(AppInfo.Version); return 0; }
                if (HasArg("--install")) return CliInstall();
                if (HasArg("--uninstall")) return CliUninstall();
                if (HasArg("--sandbox")) return CliSandbox();
                if (HasArg("--audit")) return CliAudit();
                // Network/build work runs off the UI thread: awaiting on the dispatcher while blocking it would deadlock.
                return Task.Run(RunCliWork).GetAwaiter().GetResult();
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
        /// --batch id1,id2,... [--mode Silent|Notify] [--company "Name"] [--out folder] [--native]: packages several
        /// applications of the database with the same settings. The modes of versions before 3.0 (Auto, WhenNeeded,
        /// Interactive) are accepted as Notify, so a script written for them keeps working.
        /// Exit code 0 when every package was generated, 1 otherwise (each line says why).
        /// </summary>
        private static int CliBatch()
        {
            string rawArg = (Arg("--batch") ?? "").Trim();
            BatchManifest manifest = null;
            string[] ids;
            string kitCandidate = rawArg.StartsWith("@", StringComparison.Ordinal) ? rawArg.Substring(1).Trim() : rawArg;
            if (!string.IsNullOrEmpty(kitCandidate) && kitCandidate.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && File.Exists(kitCandidate))
            {
                manifest = BatchPackager.LoadManifest(kitCandidate);
                ids = manifest.Apps.ToArray();
            }
            else
            {
                ids = rawArg.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            }
            if (ids.Length == 0 || !CatalogService.Instance.IsLoaded) { Console.WriteLine(T("Cli_BatchUsage")); return 2; }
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
            var o = BatchOptions.FromConfig(ConfigStore.Current);
            if (manifest != null)
            {
                if (!string.IsNullOrWhiteSpace(manifest.CompanyName)) o.CompanyName = manifest.CompanyName;
                if (!string.IsNullOrWhiteSpace(manifest.Owner)) o.Owner = manifest.Owner;
                if (DeployModes.IsKnown(manifest.DeployMode)) o.DeployMode = DeployModes.Normalize(manifest.DeployMode);
                if (ExistingVersions.Normalize(manifest.ExistingVersions) is string mev) o.ExistingVersions = mev;
                if (PerUserCopies.Normalize(manifest.PerUserCopies) is string mpu) o.PerUserCopies = mpu;
                o.ForceReinstall = manifest.ForceReinstall;
                o.SignScripts = manifest.SignScripts;
                if (manifest.Publish) o.Publish = true;
                if (!string.IsNullOrWhiteSpace(manifest.IfExists)) o.IfExists = manifest.IfExists;
                if (!string.IsNullOrWhiteSpace(manifest.SupersedenceType)) o.SupersedenceType = manifest.SupersedenceType;
                if (!string.IsNullOrWhiteSpace(manifest.AssignIntent)) o.AssignIntent = manifest.AssignIntent;
                if (!string.IsNullOrWhiteSpace(manifest.AssignTo)) o.AssignTo = manifest.AssignTo;
                if (!string.IsNullOrWhiteSpace(manifest.GroupId)) o.GroupId = manifest.GroupId;
                if (!string.IsNullOrWhiteSpace(manifest.ExcludeGroupId)) o.ExcludeGroupId = manifest.ExcludeGroupId;
            }
            if (Arg("--company") is string company) o.CompanyName = company;
            if (Arg("--mode") is string mode)
            {
                // An unknown mode is refused instead of becoming a package that shows windows nobody asked for.
                if (!DeployModes.IsKnown(mode) && BatchOptions.Choice(mode, "Auto", "WhenNeeded", "Interactive") == null) { Console.WriteLine(T("Cli_BatchUsage")); return 2; }
                o.DeployMode = DeployModes.Normalize(mode);
            }
            // The toasts of Intune follow the mode since 3.0: a script that still chooses them is told, not silently ignored.
            if (HasArg("--notifications")) { Console.WriteLine(T("Cli_NotificationsRemoved")); return 2; }
            // --existing RemoveAll: every package removes any version already installed (older, the same or newer) and installs again.
            if (Arg("--existing") is string existing && (o.ExistingVersions = ExistingVersions.Normalize(existing)) == null) { Console.WriteLine(T("Cli_BatchUsage")); return 2; }
            // --reinstall: also where the application is already installed (by an earlier package too), once per device.
            // --peruser: the copies installed for one user (Ignore, ActiveUser, AllUsers).
            if (Arg("--peruser") is string perUser && (o.PerUserCopies = PerUserCopies.Normalize(perUser)) == null) { Console.WriteLine(T("Cli_BatchUsage")); return 2; }
            if (HasArg("--reinstall")) o.ForceReinstall = true;
            if (Arg("--out") is string output) o.OutputRoot = output;
            o.NativePackager = HasArg("--native");
            // --publish: each package goes to Intune with the connection of this computer (the certificate connects without
            // anyone; a user connection needs a session opened in the application before).
            // A kit that publishes keeps doing so; --publish adds the publication to any batch.
            if (HasArg("--publish")) o.Publish = true;
            // Any case ("supersede"); an unknown choice is refused instead of becoming an update.
            if (Arg("--if-exists") is string ifExists && (o.IfExists = BatchOptions.Choice(ifExists, "Update", "Supersede", "CreateNew", "Fail")) == null) { Console.WriteLine(T("Cli_BatchUsage")); return 2; }
            if (Arg("--supersedence") is string supersedence && (o.SupersedenceType = BatchOptions.Choice(supersedence, "Update", "Replace")) == null) { Console.WriteLine(T("Cli_BatchUsage")); return 2; }
            if (Arg("--assign") is string assign) o.AssignIntent = assign;
            if (Arg("--assign-to") is string assignTo) o.AssignTo = assignTo;
            if (Arg("--group") is string group) o.GroupId = group;
            if (o.Publish)
            {
                if (IntuneConnection.NeedsSetup || !IntuneConnection.IsSignedIn) { Console.WriteLine(T("Batch_PublishNotConnected")); return 2; }
                if (IntuneSubscription.Blocks) { Console.WriteLine(T("Ed_PublishCalloutNoPlan", IntuneConnection.Account, IntuneConnection.TenantLabel)); return 2; }
                if (IntunePublisher.Check(o.PublishOptions(IntuneConnection.UsesCertificate)) is string problem) { Console.WriteLine(T(problem)); return 2; }
            }
            var items = BatchPackager.Plan(apps, ConfigStore.Current);
            BatchPackager.RunAsync(items, o, CancellationToken.None).GetAwaiter().GetResult();
            Console.WriteLine();
            foreach (var i in items) Console.WriteLine($"  {i.StateLabel,-18} {i.Title}  {i.Message}  {i.PackageFolder}".TrimEnd());
            return items.All(i => i.Succeeded) ? 0 : 1;
        }

        private static int RunCliWork()
        {
            Log.Entry += en => Console.WriteLine($"[{en.TimeLabel}] {en.Text}");
            try
            {
                CatalogService.Instance.LoadAsync().GetAwaiter().GetResult();

                if (HasArg("--setup"))
                {
                    var items = SetupService.CreateItems();
                    bool ok = SetupService.RunAsync(items, refresh: false, CancellationToken.None).GetAwaiter().GetResult();
                    foreach (var i in items) Console.WriteLine($"  {i.StateLabel,-10} {i.Title}  {i.Detail}");
                    return ok ? 0 : 1;
                }
                if (HasArg("--update")) return CliUpdate();
                if (HasArg("--update-catalog"))
                {
                    CatalogService.Instance.UpdateAsync(ConfigStore.Current.CatalogUrl, null, CancellationToken.None, force: HasArg("--force")).GetAwaiter().GetResult();
                    Console.WriteLine(T("Log_CatalogUpdated", CatalogService.Instance.Apps.Count));
                    return 0;
                }

                if (HasArg("--batch")) return CliBatch();
                if (HasArg("--catalog-search"))
                {
                    string q = Arg("--catalog-search") ?? "";
                    var hits = CatalogService.Instance.Search(q, supportedOnly: false, max: 25).Select(a => new { a.Id, a.Name, a.Publisher, a.Version, a.HasCuration }).ToList();
                    WriteCliOutput(System.Text.Json.JsonSerializer.Serialize(hits, Json.Options));
                    return 0;
                }
                if (HasArg("--analyze")) return CliAnalyze();

                string input = Arg("--build");
                if (string.IsNullOrWhiteSpace(input) || !File.Exists(input)) { Console.WriteLine(T("Cli_BuildUsage")); return 2; }
                PackageSettings s;
                if (input.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) s = PackageBuilder.LoadProject(input);
                else
                {
                    s = ConfigStore.Current.NewPackage();
                    if (Arg("--existing") is string buildExisting)
                    {
                        if (ExistingVersions.Normalize(buildExisting) is not string normEx) { Console.WriteLine(T("Cli_BuildUsage")); return 2; }
                        ExistingVersions.Set(s, normEx);
                    }
                    var info = InstallerAnalyzer.Analyze(input);
                    InstallerAnalyzer.ApplyTo(s, info);
                    foreach (var n in info.Notes) Console.WriteLine("  - " + n);
                }
                if (Arg("--company") is string buildCompany) s.CompanyName = buildCompany;
                if (Arg("--mode") is string buildMode)
                {
                    if (!DeployModes.IsKnown(buildMode) && BatchOptions.Choice(buildMode, "Auto", "WhenNeeded", "Interactive") == null) { Console.WriteLine(T("Cli_BuildUsage")); return 2; }
                    s.DeployMode = DeployModes.Normalize(buildMode);
                }
                if (input.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && Arg("--existing") is string projExisting)
                {
                    if (ExistingVersions.Normalize(projExisting) is not string normProjEx) { Console.WriteLine(T("Cli_BuildUsage")); return 2; }
                    ExistingVersions.Set(s, normProjEx);
                }
                if (Arg("--peruser") is string buildPerUser)
                {
                    if (PerUserCopies.Normalize(buildPerUser) is not string normPerUser) { Console.WriteLine(T("Cli_BuildUsage")); return 2; }
                    s.PerUserCopies = normPerUser;
                }
                if (HasArg("--reinstall"))
                {
                    s.ForceReinstall = true;
                    if (string.IsNullOrWhiteSpace(s.ReinstallRound)) s.ReinstallRound = ScriptGenerator.NewReinstallRound();
                }
                var outDir = Arg("--out");
                if (!string.IsNullOrWhiteSpace(outDir)) s.OutputRoot = outDir;
                var r = PackageBuilder.BuildAsync(s, HasArg("--native"), CancellationToken.None).GetAwaiter().GetResult();
                Console.WriteLine();
                Console.WriteLine(T("Cli_Result", r.PackageFolder, r.IntuneWinFile, r.DetectionScript, r.InstallCommand, r.UninstallCommand));
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine(T("Cli_Error", ex.Message));
                return 1;
            }
        }

        private static int CliAnalyze()
        {
            string target = Arg("--analyze");
            if (string.IsNullOrWhiteSpace(target) || !File.Exists(target))
            {
                Console.WriteLine("Usage: --analyze <installer.msi|installer.exe> [--out <file>]");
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
