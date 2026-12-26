using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using J365.IntunePSApp.Localization;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// What every package of a batch shares (the company, whether the installation is silent or notifies the user, the
    /// publication). The rest of each package comes from the company defaults of Settings and from what the installer
    /// and the database say.
    /// </summary>
    public class BatchOptions : IAssignmentDetails
    {
        public string CompanyName { get; set; } = "";
        /// <summary>Silent or Notify (<see cref="DeployModes"/>).</summary>
        public string DeployMode { get; set; } = DeployModes.Notify;
        /// <summary>Owner shown in Intune. Empty: the company.</summary>
        public string Owner { get; set; } = "";
        /// <summary>Use the built-in .intunewin packager instead of IntuneWinAppUtil.</summary>
        public bool NativePackager { get; set; }
        /// <summary>Folder of the packages. Empty: the folder of Settings.</summary>
        public string OutputRoot { get; set; } = "";

        // Publication (the connection of this computer, as the editor publishes)
        /// <summary>Publishes each package to Intune as soon as it is generated.</summary>
        public bool Publish { get; set; }
        /// <summary>
        /// An app with the same name in Intune: Update (a new version of it; created when there is none), Supersede (a new app
        /// that supersedes it), CreateNew or Fail.
        /// </summary>
        public string IfExists { get; set; } = "Update";
        /// <summary>With Supersede: Update or Replace (see <see cref="Core.PublishOptions.SupersedenceType"/>).</summary>
        public string SupersedenceType { get; set; } = "Update";
        /// <summary>none | available | required | uninstall (only for apps the publication creates; an updated app keeps its assignments).</summary>
        public string AssignIntent { get; set; } = "none";
        /// <summary>AllUsers | AllDevices | Group</summary>
        public string AssignTo { get; set; } = "AllUsers";
        public string GroupId { get; set; } = "";
        public string ExcludeGroupId { get; set; } = "";
        // A kit keeps the filter and the update, not the times: it is used again and again.
        public string AvailableTime { get; set; } = "";
        public string DeadlineTime { get; set; } = "";
        public bool UtcTime { get; set; }
        public string FilterId { get; set; } = "";
        public string FilterMode { get; set; } = "include";
        public bool AutoUpdate { get; set; }
        public bool SignScripts { get; set; }
        /// <summary>
        /// What every package does with the copies already installed (<see cref="Core.ExistingVersions"/>): RemoveAll removes
        /// any version, the same and newer ones included, and installs again; null keeps the company default.
        /// </summary>
        public string ExistingVersions { get; set; }
        /// <summary>What every package does with the copies installed for one user (<see cref="Core.PerUserCopies"/>); null keeps the default.</summary>
        public string PerUserCopies { get; set; }
        /// <summary>Every package reinstalls also where its application is already installed, by an earlier package too.</summary>
        public bool ForceReinstall { get; set; }
        /// <summary>The round of that reinstall, one for the whole batch (set when it starts).</summary>
        public string ReinstallRound { get; set; } = "";
        /// <summary>Every package only updates: devices without the application are left alone (<see cref="PackageSettings.UpdateOnly"/>).</summary>
        public bool UpdateOnly { get; set; }
        /// <summary>Minutes of <see cref="PackageSettings.MaxInstallMinutes"/> for every package; 0 keeps what each one has.</summary>
        public int MaxInstallMinutes { get; set; }
        /// <summary>MB of <see cref="PackageSettings.MinimumFreeDiskMB"/> for every package; 0 keeps what each one has.</summary>
        public int MinimumFreeDiskMB { get; set; }

        public static BatchOptions FromConfig(AppConfig c) => new BatchOptions
        {
            CompanyName = c?.CompanyName ?? "",
            DeployMode = DeployModes.Normalize(c?.DeployMode),
        };

        public BatchOptions Copy() => (BatchOptions)MemberwiseClone();

        /// <summary>The choices of a kit over these. What the kit does not say stays; its values were checked when it was loaded.</summary>
        public void Apply(BatchManifest kit)
        {
            if (kit == null) return;
            if (!string.IsNullOrWhiteSpace(kit.CompanyName)) CompanyName = kit.CompanyName;
            if (!string.IsNullOrWhiteSpace(kit.Owner)) Owner = kit.Owner;
            if (!string.IsNullOrWhiteSpace(kit.DeployMode)) DeployMode = DeployModes.Normalize(kit.DeployMode);
            if (Core.ExistingVersions.Normalize(kit.ExistingVersions) is string existing) ExistingVersions = existing;
            if (Core.PerUserCopies.Normalize(kit.PerUserCopies) is string perUser) PerUserCopies = perUser;
            ForceReinstall = kit.ForceReinstall;
            SignScripts = kit.SignScripts;
            if (kit.Publish) Publish = true;
            if (Choice(kit.IfExists, CommandLine.ExistingApps) is string ifExists) IfExists = ifExists;
            if (Choice(kit.SupersedenceType, CommandLine.SupersedenceTypes) is string supersedence) SupersedenceType = supersedence;
            if (Choice(kit.AssignIntent, CommandLine.Intents) is string intent) AssignIntent = intent;
            if (!string.IsNullOrWhiteSpace(kit.GroupId)) GroupId = kit.GroupId.Trim();
            // A kit written by hand with a group and no target means the group.
            if (Choice(kit.AssignTo, CommandLine.Targets) is string target) AssignTo = target;
            else if (GroupId.Length > 0) AssignTo = "Group";
            if (!string.IsNullOrWhiteSpace(kit.ExcludeGroupId)) ExcludeGroupId = kit.ExcludeGroupId.Trim();
            if (!string.IsNullOrWhiteSpace(kit.FilterId)) FilterId = kit.FilterId.Trim();
            if (Choice(kit.FilterMode, CommandLine.FilterModes) is string filterMode) FilterMode = filterMode;
            if (kit.AutoUpdate) AutoUpdate = true;
            UpdateOnly = kit.UpdateOnly;
            if (kit.MaxInstallMinutes > 0) MaxInstallMinutes = kit.MaxInstallMinutes;
            if (kit.MinimumFreeDiskMB > 0) MinimumFreeDiskMB = kit.MinimumFreeDiskMB;
        }

        /// <summary>
        /// A choice typed on the command line in any case ("supersede", "createnew") as the name the publication knows; null
        /// when it is none of them.
        /// </summary>
        public static string Choice(string value, params string[] choices)
            => choices.FirstOrDefault(c => string.Equals(c, (value ?? "").Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>The options of the publication of one package with the connection of this computer.</summary>
        public PublishOptions PublishOptions(bool certificate) => new PublishOptions
        {
            TenantId = IntuneConnection.TenantId,
            ClientId = IntuneConnection.ClientId,
            IfExists = Choice(IfExists, "CreateNew", "Fail", "Supersede") ?? "Update",
            SupersedenceType = Choice(SupersedenceType, "Replace") ?? "Update",
            // What is not known goes as it is, for IntunePublisher.Check to refuse.
            AssignIntent = Choice(AssignIntent, CommandLine.Intents) ?? AssignIntent ?? "",
            AssignTo = Choice(AssignTo, CommandLine.Targets) ?? AssignTo ?? "",
            GroupId = (GroupId ?? "").Trim(),
            ExcludeGroupId = (ExcludeGroupId ?? "").Trim(),
            AvailableTime = AvailableTime ?? "",
            DeadlineTime = DeadlineTime ?? "",
            UtcTime = UtcTime,
            FilterId = (FilterId ?? "").Trim(),
            FilterMode = FilterMode ?? "",
            AutoUpdate = AutoUpdate,
            CertificateThumbprint = certificate ? IntuneConnection.CertificateThumbprint : ""
        };
    }

    public enum BatchState { Waiting, Downloading, Analyzing, Building, Done, Warning, Skipped, Failed, Cancelled, Publishing, Published, PublishFailed }

    /// <summary>One application of a batch: the installer chosen for it and how far its package got.</summary>
    public class BatchItem : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        /// <param name="built">The package itself, already generated: only its publication is missing.</param>
        public BatchItem(CatalogApp app, CatalogInstaller installer, PackageHistoryItem earlier = null, BuildResult built = null)
        {
            App = app;
            Installer = installer;
            Earlier = earlier;
            Result = built;
            OnlyPublishes = built != null;
        }

        public CatalogApp App { get; }
        public CatalogInstaller Installer { get; }
        /// <summary>
        /// The package this one updates (<see cref="PackageUpdater"/>), or this very package when it <see cref="OnlyPublishes"/>;
        /// null for a package made from the choices of the batch.
        /// </summary>
        public PackageHistoryItem Earlier { get; }
        public List<string> Warnings { get; } = new List<string>();

        public BatchState State { get; private set; } = BatchState.Waiting;
        public string Message { get; private set; } = "";
        public double Percent { get; private set; }
        /// <summary>The percentage measures the running step (download, build, upload); false while analysing or signing in.</summary>
        public bool HasPercent { get; private set; }
        /// <summary>Time left of the running step at its pace so far; null while it is too early to tell.</summary>
        public TimeSpan? Remaining { get; private set; }
        /// <summary>"47%" beside the bar while the running step is measured.</summary>
        public string PercentText => IsRunning && HasPercent ? Math.Floor(Percent).ToString("0", Loc.Instance.Culture) + "%" : "";
        /// <summary>The step under the bar, with the time left when there is an estimate.</summary>
        public string MessageLine => IsRunning && HasPercent && Remaining is TimeSpan left && Message.Length > 0
            ? T("Batch_ItemEta", Message.TrimEnd('.', '\u2026', ' '), BuildProgress.Duration(left)) : Message;
        private long _measuredSince;
        /// <summary>The package generated for this application (null until it is built).</summary>
        public BuildResult Result { get; internal set; }
        /// <summary>The package was generated by an earlier run: this one only publishes it.</summary>
        public bool OnlyPublishes { get; }
        /// <summary>Folder of the package generated for this application.</summary>
        public string PackageFolder => Result?.PackageFolder;
        /// <summary>The installer downloaded for this application: a skipped one can be opened in the editor without a new download.</summary>
        public string InstallerFile { get; internal set; }
        /// <summary>The outcome of the publication, when the batch published.</summary>
        public PublishResult Publication { get; internal set; }

        /// <summary>The name of the application, as the package being updated writes it.</summary>
        public string Name => Earlier?.AppName ?? App?.Name;
        public string Title => (Earlier == null ? $"{Name} {App?.Version}" : OnlyPublishes ? $"{Name} {Earlier.PackagedVersion}" : $"{Name} {Earlier.PackagedVersion} \u2192 {App?.Version}").Trim();
        public string Initials => App?.Initials ?? "?";
        /// <summary>The row of the list for screen readers.</summary>
        public override string ToString() => string.Join(", ", new[] { Title, StateLabel, MessageLine }.Where(s => !string.IsNullOrWhiteSpace(s)));
        public string AvatarColor => App?.AvatarColor ?? "#0A5CA8";
        public string InstallerLabel => Installer?.IsStore == true ? T("Batch_StoreInstaller")
            : Installer == null && App?.LinksGone == true ? T("Batch_LinkGone")
            : Installer == null || !Installer.IsSupported ? T("Batch_NoInstaller")
            : $"{Installer.TypeLabel}  ·  {Installer.ArchLabel}  ·  {Installer.ScopeLabel}";
        public string StateLabel => T("Batch_State_" + State);
        public bool IsFinished => State is BatchState.Done or BatchState.Warning or BatchState.Skipped or BatchState.Failed or BatchState.Cancelled
            or BatchState.Published or BatchState.PublishFailed;
        public bool IsRunning => State is BatchState.Downloading or BatchState.Analyzing or BatchState.Building or BatchState.Publishing;
        /// <summary>The package was generated (and published, when the batch publishes).</summary>
        public bool Succeeded => State is BatchState.Done or BatchState.Warning or BatchState.Published;
        /// <summary>A package exists for this application, whatever happened to its publication.</summary>
        public bool Built => Result != null;
        /// <summary>A package that was skipped or failed can be finished by hand in the editor, with the installer already here.</summary>
        public bool CanOpenInEditor => State is BatchState.Skipped or BatchState.Failed && !string.IsNullOrEmpty(InstallerFile) && File.Exists(InstallerFile);
        /// <summary>Theme key of the color of the state (the row follows a change of theme).</summary>
        public string StateColor => State switch
        {
            BatchState.Done or BatchState.Published => "Success",
            BatchState.Warning or BatchState.Skipped => "Warning",
            BatchState.Failed or BatchState.PublishFailed => "Danger",
            BatchState.Cancelled or BatchState.Waiting => "Muted",
            _ => "Brand"
        };

        /// <param name="measured">False when the step has no percentage of its own (analysing, signing in): the number beside the bar goes away.</param>
        internal void Update(BatchState state, string message, double percent, bool measured = true)
        {
            // The time left is counted from the start of the step, or from its first measure.
            bool restart = state != State || (measured && !HasPercent);
            State = state;
            Message = message ?? "";
            Percent = Math.Clamp(percent, 0, 100);
            HasPercent = measured && IsRunning;
            if (restart) _measuredSince = Stopwatch.GetTimestamp();
            Remaining = HasPercent ? Estimate(Stopwatch.GetElapsedTime(_measuredSince), Percent) : null;
            Changed();
        }

        /// <summary>The text of the current step changes; the state, the bar and its percentage stay.</summary>
        internal void Say(string message) => Update(State, message, Percent, HasPercent);

        /// <summary>A new step of a publication: until it says its own percentage (the upload), the bar has no number.</summary>
        internal void Step(string message) => Update(State, message, Percent, false);

        /// <summary>Capture mode: the time left a running step shows once it has a pace.</summary>
        internal void SampleRemaining(TimeSpan left)
        {
            Remaining = left;
            Changed();
        }

        /// <summary>Time left at the pace so far: <paramref name="percent"/> took <paramref name="elapsed"/>. Null while it is too early to tell.</summary>
        internal static TimeSpan? Estimate(TimeSpan elapsed, double percent) =>
            percent >= 3 && percent < 100 && elapsed.TotalSeconds >= 2 ? TimeSpan.FromSeconds(elapsed.TotalSeconds * (100 - percent) / percent) : null;

        internal void Finish(BatchState state, string message) => Update(state, message, state is BatchState.Done or BatchState.Warning or BatchState.Published ? 100 : Percent);

        /// <summary>Back to the start (the batch runs again, for example after a cancel).</summary>
        internal void Reset()
        {
            Warnings.Clear();
            if (!OnlyPublishes) Result = null;
            Publication = null;
            Update(BatchState.Waiting, "", 0);
        }

        /// <summary>Texts follow a change of language.</summary>
        public void Changed()
        {
            foreach (var p in new[] { nameof(State), nameof(Message), nameof(Percent), nameof(HasPercent), nameof(Remaining), nameof(PercentText), nameof(MessageLine), nameof(StateLabel), nameof(StateColor), nameof(IsFinished), nameof(IsRunning),
                nameof(Succeeded), nameof(Built), nameof(CanOpenInEditor), nameof(InstallerLabel) })
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
        }
    }

    /// <summary>
    /// Packages several applications of the database one after the other with the same settings: each installer is
    /// downloaded from its official link and checked by its hash, analysed, completed with the knowledge of the database,
    /// built as in the editor and, when asked, published to Intune. A package that would need a decision (an .exe without
    /// known silent switches, a name that also matches other applications) is skipped with the reason, never guessed.
    /// </summary>
    public static class BatchPackager
    {
        /// <summary>
        /// What a command ends with: 0 only when everything that was asked for was done, each package generated and, with the
        /// publication, in Intune with its supersedence and its assignment. Otherwise 1.
        /// </summary>
        public static int ExitCode(IEnumerable<BatchItem> items, bool publish)
            => items.All(i => publish ? i.Publication is { IsPublished: true, IsPartial: false } : i.Succeeded) ? 0 : 1;

        /// <summary>The items of a batch: each application with the installer the editor would choose for it.</summary>
        public static List<BatchItem> Plan(IEnumerable<CatalogApp> apps, AppConfig cfg)
            => (apps ?? Enumerable.Empty<CatalogApp>()).Where(a => a != null)
                .GroupBy(a => a.Id, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                .Select(a => new BatchItem(a, a.IsStore
                    ? a.Installers?.FirstOrDefault(i => i.IsStore) ?? new CatalogInstaller { Type = StoreCatalog.InstallerType }
                    : CatalogService.PickInstaller(a, cfg?.PreferredArch, cfg?.PreferredLocale)))
                .ToList();

        /// <summary>The settings of one package: company defaults, then the installer and the database, then the batch.</summary>
        public static PackageSettings Settings(InstallerInfo info, AppConfig cfg, BatchOptions o)
        {
            var s = (cfg ?? new AppConfig()).NewPackage();
            // The choice of the batch stands where the company default would: the database speaks after it (shared
            // components are never removed), exactly as for a package made in the editor.
            if (o?.ExistingVersions is string choice) Core.ExistingVersions.Set(s, choice);
            if (Core.PerUserCopies.Normalize(o?.PerUserCopies) is string perUser) s.PerUserCopies = perUser;
            InstallerAnalyzer.ApplyTo(s, info);
            ApplyOptions(s, o);
            return s;
        }

        /// <summary>The shared choices of the batch over the settings of a package.</summary>
        public static void ApplyOptions(PackageSettings s, BatchOptions o)
        {
            if (s == null || o == null) return;
            s.CompanyName = (o.CompanyName ?? "").Trim();
            s.DeployMode = DeployModes.Normalize(o.DeployMode);
            if (!string.IsNullOrWhiteSpace(o.Owner)) s.Owner = o.Owner.Trim();
            if (!string.IsNullOrWhiteSpace(o.OutputRoot)) s.OutputRoot = o.OutputRoot.Trim();
            if (o.ForceReinstall)
            {
                s.ForceReinstall = true;
                s.ReinstallRound = string.IsNullOrWhiteSpace(o.ReinstallRound) ? ScriptGenerator.NewReinstallRound() : o.ReinstallRound.Trim();
            }
            if (o.SignScripts) s.SignScripts = true;
            ApplyRequirements(s, o);
        }

        /// <summary>What Intune asks before it installs, where the batch (or the command line) says it; the rest stays as the package has it.</summary>
        public static void ApplyRequirements(PackageSettings s, BatchOptions o)
        {
            if (o.UpdateOnly) s.UpdateOnly = true;
            if (o.MaxInstallMinutes > 0) s.MaxInstallMinutes = o.MaxInstallMinutes;
            if (o.MinimumFreeDiskMB > 0) s.MinimumFreeDiskMB = o.MinimumFreeDiskMB;
        }

        /// <summary>
        /// Why a package must not be built without someone looking at it: the errors the editor would show, an .exe whose
        /// silent switches are unknown (it would wait for clicks on every device), and a program name that also matches
        /// other applications of the database (they would be uninstalled, and they would satisfy the detection; in a package
        /// that only updates, they would pass for the application).
        /// </summary>
        public static List<string> Blockers(PackageSettings s, ValidationResult v, CatalogApp app)
        {
            var list = new List<string>(v?.Errors ?? new List<string>());
            if (s.InstallerType == "EXE" && string.IsNullOrWhiteSpace(s.InstallArgs)) list.Add(T("Batch_NoSilentArgs"));
            if (SharedName(s, app) is string shared) list.Add(shared);
            return list;
        }

        /// <summary>
        /// Why the name of a package reaches too far: the other applications of the database it also matches. Null when there is
        /// none, or when the name comes from the curated data.
        /// </summary>
        internal static string SharedName(PackageSettings s, CatalogApp app)
        {
            bool curatedPattern = !string.IsNullOrWhiteSpace(app?.Extra?.NamePattern);
            if (!(s.RemovePreviousVersions || s.UpdateOnly) || curatedPattern || !CatalogService.Instance.IsLoaded) return null;
            var others = CatalogService.Instance.OthersMatching(s.UninstallPattern, s.CatalogId);
            return others.Count == 0 ? null : T(s.RemovePreviousVersions ? "Batch_OthersMatch" : "Batch_OthersMatchUpdate", s.UninstallPattern, string.Join(", ", others));
        }

        /// <summary>Notes about a package that was built, for the person who publishes it.</summary>
        public static List<string> Notes(PackageSettings s, ValidationResult v, CatalogApp app, CatalogInstaller inst)
        {
            // The editor asks about this one before generating; in a batch the decision is already taken (no switches).
            var notes = (v?.Warnings ?? new List<string>()).Where(w => w != T("Val_Warn_NoSilentArgs")).ToList();
            // The name of the detection was guessed from the database: an .exe whose manifest does not say what it registers.
            bool knowsName = app?.Extra?.NamePattern is { Length: > 0 } || s.InstallerType == "MSI"
                || (inst?.Arp ?? new List<ArpEntry>()).Any(e => !string.IsNullOrWhiteSpace(e.DisplayName));
            if (!knowsName && s.DetectionMethod == "Registry") notes.Add(T("Batch_GuessedName", s.DetectionNamePattern));
            var deps = CatalogService.Instance.DependenciesOf(app, inst);
            if (deps.Count > 0) notes.Add(T("Batch_Dependencies", string.Join(", ", deps.Select(d => d.Title))));
            // Removal against the advice of the database ("remove any version" chosen), or none for a shared component.
            if (app?.Extra?.NeverRemove == true) notes.Add(T("Batch_NeverRemove"));
            else if (s.RemovePreviousVersions && app?.Extra?.RemovePrevious == false)
                notes.Add(T("Batch_RemoveAllOverDatabase", (app.Extra.LocalizedNotes ?? "").Trim()).Trim());
            return notes;
        }

        /// <summary>
        /// Builds (and publishes) the packages one after the other. Called from the thread of the interface, the items
        /// change there; from the command line they change on the thread that does the work.
        /// </summary>
        public static async Task RunAsync(IReadOnlyList<BatchItem> items, BatchOptions o, CancellationToken ct)
        {
            var cfg = ConfigStore.Current;
            using var work = LongWork.Begin(Loc.Count("Batch_Status", items.Count));
            // The lines of a publication arrive on threads of the process; they reach the items where the batch started.
            var context = SynchronizationContext.Current;
            void Post(Action a) { if (context == null) a(); else context.Post(_ => a(), null); }
            Log.Step(T("Log_BatchStart", items.Count));
            if (o?.ForceReinstall == true && string.IsNullOrWhiteSpace(o.ReinstallRound)) o.ReinstallRound = ScriptGenerator.NewReinstallRound();
            Task<string> prefetched = null;
            int prefetchedIndex = -1;

            void StartPrefetch(int fromIndex)
            {
                // Still ahead: an application of the Store in between downloads nothing, the one after it is already on its way.
                if (prefetchedIndex >= fromIndex) return;
                for (int k = fromIndex; k < items.Count; k++)
                {
                    var next = items[k];
                    if (next.Succeeded || next.OnlyPublishes || next.State == BatchState.PublishFailed || next.App?.IsStore == true) continue;
                    if (next.Installer == null || !next.Installer.CanDownload) continue;
                    // Two packages of one application (two names, two architectures of one file): the file on its way serves both.
                    if (k > 0 && items[k - 1].Installer == next.Installer) return;
                    prefetchedIndex = k;
                    prefetched = DownloadAsync(next, ct);
                    return;
                }
                prefetchedIndex = -1;
                prefetched = null;
            }

            for (int idx = 0; idx < items.Count; idx++)
            {
                var item = items[idx];
                if (item.Succeeded) continue;   // a batch run again keeps what it already generated (and published)
                if (ct.IsCancellationRequested)
                {
                    if (!item.IsFinished) item.Finish(BatchState.Cancelled, T("Batch_NotStarted"));
                    continue;
                }
                // Generated before, only the publication is missing: the publication alone is tried again (or, without
                // publication this time, the package is simply kept).
                if (item.Built && (item.OnlyPublishes || item.State == BatchState.PublishFailed))
                {
                    if (o?.Publish == true) await PublishOneAsync(item, o, Post, ct);
                    else item.Finish(item.Warnings.Count > 0 ? BatchState.Warning : BatchState.Done, T("Batch_Built", Path.GetFileName(item.Result.IntuneWinFile)));
                    continue;
                }
                item.Reset();
                var currentPrefetch = prefetchedIndex == idx ? prefetched : null;
                // Prefetch the next installer in the background while this item builds its .intunewin and uploads to Intune.
                StartPrefetch(idx + 1);
                await RunOneAsync(item, cfg, o, Post, currentPrefetch, ct);
            }
            if (prefetched != null) { try { await prefetched; } catch { } }
            Log.Info(T("Log_BatchDone", items.Count(i => i.Built), items.Count));
        }

        /// <summary>
        /// Downloads the installer of an item. The percentage reaches the item once its turn came, also for a download that
        /// started in advance.
        /// </summary>
        private static Task<string> DownloadAsync(BatchItem item, CancellationToken ct)
        {
            var progress = new Progress<(long Done, long? Total)>(p =>
            {
                if (item.State == BatchState.Downloading && p.Total is long total && total > 0) item.Update(BatchState.Downloading, T("Batch_Downloading"), p.Done * 100d / total);
            });
            return Task.Run(() => CatalogService.DownloadInstallerAsync(item.App, item.Installer, progress, ct), ct);
        }

        private static async Task RunOneAsync(BatchItem item, AppConfig cfg, BatchOptions o, Action<Action> post, Task<string> prefetchedDownload, CancellationToken ct)
        {
            if (item.App?.IsStore == true) { await PublishStoreAsync(item, cfg, o, ct); return; }
            if (item.Installer == null && item.App?.LinksGone == true) { item.Finish(BatchState.Skipped, T("Batch_LinkGone")); return; }
            if (item.Installer == null || !item.Installer.IsSupported) { item.Finish(BatchState.Skipped, T("Batch_NoInstaller")); return; }
            try
            {
                item.Update(BatchState.Downloading, T("Batch_Downloading"), 0, measured: false);
                string file = item.InstallerFile = await (prefetchedDownload ?? DownloadAsync(item, ct));

                item.Update(BatchState.Analyzing, T("Batch_Analyzing"), 0, measured: false);
                var info = await Task.Run(() => InstallerAnalyzer.Analyze(file), ct);
                // As in the editor: the row of the database decides scope and architecture, a match by hash stays exact.
                bool byHash = info.CatalogMatch == "hash";
                CatalogService.Apply(info, item.App, item.Installer, "download");
                if (byHash) info.CatalogMatch = "hash";

                var s = item.Earlier != null ? PackageUpdater.Settings(item.Earlier, info, cfg) : Settings(info, cfg, o);
                var v = PackageBuilder.Validate(s);
                var blockers = item.Earlier != null ? PackageUpdater.Blockers(item.Earlier, s, v, info, item.Installer) : Blockers(s, v, item.App);
                if (blockers.Count > 0)
                {
                    Log.Warn(T("Log_BatchSkipped", item.Title, string.Join(" ", blockers)));
                    item.Finish(BatchState.Skipped, string.Join(" ", blockers));
                    return;
                }
                item.Warnings.AddRange(item.Earlier != null ? PackageUpdater.Notes(item, s, v, info) : Notes(s, v, item.App, item.Installer));

                item.Update(BatchState.Building, T("Log_CheckingPsadt"), 0);
                var build = new Progress<BuildProgressInfo>(p => { if (item.State == BatchState.Building) item.Update(BatchState.Building, p.Step, p.Percent); });
                item.Result = await Task.Run(() => PackageBuilder.BuildAsync(s, o?.NativePackager == true, ct, build), ct);
                // Written before the publication: refused, failed or cancelled, the next update still knows which app this is.
                if (item.Earlier != null) IntunePublisher.KeepOrigin(item.Result.IntuneFolder, item.Earlier.Origin, o?.Publish == true);
                if (o?.Publish == true) { await PublishOneAsync(item, o, post, ct); return; }
                if (item.Warnings.Count > 0) item.Finish(BatchState.Warning, string.Join(" ", item.Warnings));
                else item.Finish(BatchState.Done, T("Batch_Built", Path.GetFileName(item.Result.IntuneWinFile)));
            }
            catch (OperationCanceledException)
            {
                item.Finish(BatchState.Cancelled, T("Batch_CancelledItem"));
            }
            catch (HashMismatchException ex)
            {
                // Not the file winget registered: never used. Someone has to look at it (the vendor's page has it).
                Log.Warn(T("Log_BatchSkipped", item.Title, ex.Message));
                item.Finish(BatchState.Skipped, T("Batch_FileChanged"));
            }
            catch (DownloadGoneException ex)
            {
                // Gone since the last check of the database: nothing to retry, the reason is the answer.
                Log.Warn(T("Log_BatchSkipped", item.Title, ex.Message));
                item.Finish(BatchState.Skipped, T("Batch_LinkGone"));
            }
            catch (Exception ex)
            {
                Log.Error(T("Log_BatchFailed", item.Title, ex.Message));
                item.Finish(BatchState.Failed, ex.Message);
            }
        }

        /// <summary>
        /// Publishes the package of an item with the connection of this computer, the way the editor publishes inside the
        /// application: Publish-ToIntune.ps1 without a window, the session handed over in its environment, no question.
        /// </summary>
        private static async Task PublishOneAsync(BatchItem item, BatchOptions o, Action<Action> post, CancellationToken ct)
        {
            item.Update(BatchState.Publishing, T("Publish_StepSignIn"), 0, measured: false);
            string intune = item.Result?.IntuneFolder;
            try
            {
                if (string.IsNullOrEmpty(intune) || !Directory.Exists(intune)) throw new InvalidOperationException(T("Ed_OldPackage"));
                var session = await IntuneConnection.RenewAsync(ct);
                // The certificate connects by itself in the script; a user session hands over its refresh token.
                bool certificate = IntuneConnection.UsesCertificate;
                if (session == null || (!certificate && string.IsNullOrEmpty(session.RefreshToken))) { item.Finish(BatchState.PublishFailed, T("Auth_ErrNotSignedIn")); return; }
                // Published with a domain and connected with an id: the sign-in service says whose domain it is.
                var origin = item.Earlier?.Origin;
                if (origin != null && IntuneConnection.IsHere(origin, session.TenantId) == null) origin.TenantGuid = await EntraAuth.TenantOfAsync(origin.TenantId, ct);
                var po = PackageUpdater.Publication(item.Earlier, o.PublishOptions(certificate), session.TenantId);
                if (po == null)
                {
                    string there = string.IsNullOrWhiteSpace(origin.TenantId) ? "?" : origin.TenantId.Trim();
                    item.Finish(BatchState.Warning, T(IntuneConnection.IsHere(origin, session.TenantId) == false ? "PkgUpdate_OtherTenant" : "PkgUpdate_UnknownTenant", there));
                    return;
                }
                if (IntunePublisher.Check(po) is string problem) { item.Finish(BatchState.PublishFailed, T(problem)); return; }
                var r = await PackageUpdater.PublishAsync(po, p => IntunePublisher.RunInAppAsync(intune, p, certificate ? null : session.RefreshToken, line => post(() => OnPublishLine(item, line)), ct));
                item.Publication = r;
                PublishTexts.NoteAnswer(r);
                if (r?.IsPublished == true)
                {
                    string text = PublishTexts.Summary(r);
                    if (item.Warnings.Count > 0) text += " " + string.Join(" ", item.Warnings);
                    item.Finish(r.IsPartial ? BatchState.Warning : BatchState.Published, text);
                }
                else item.Finish(BatchState.PublishFailed, PublishTexts.Outcome(r, ct.IsCancellationRequested).Text);
            }
            catch (OperationCanceledException)
            {
                item.Finish(BatchState.PublishFailed, T("Ed_PublishCancelled"));
            }
            catch (Exception ex)
            {
                Log.Error(T("Log_BatchFailed", item.Title, ex.Message));
                item.Finish(BatchState.PublishFailed, ex.Message);
            }
        }

        /// <summary>
        /// An application of the Microsoft Store: nothing to download or package, Intune installs it from the Store. With the
        /// publication of the batch it becomes a "Microsoft Store app (new)" of Intune with the same choices.
        /// </summary>
        private static async Task PublishStoreAsync(BatchItem item, AppConfig cfg, BatchOptions o, CancellationToken ct)
        {
            if (o?.Publish != true) { item.Finish(BatchState.Skipped, T("Batch_StoreNeedsPublish")); return; }
            // Intune has no requirement script for these: "only where it already is" would be everyone.
            if (o.UpdateOnly && o.AssignIntent != "uninstall") { item.Finish(BatchState.Skipped, T("Batch_StoreNoUpdateOnly")); return; }
            // Nor a start time: assigned now, everyone would get it now.
            if (o.AssignIntent != "none" && !string.IsNullOrWhiteSpace(o.AvailableTime)) { item.Finish(BatchState.Skipped, T("Batch_StoreNoStart")); return; }
            item.Update(BatchState.Publishing, T("Batch_StoreReading"), 0, measured: false);
            try
            {
                var app = await StoreCatalog.GetAsync(item.App.Id, cfg?.PreferredLocale, ct);
                var r = await StorePublisher.PublishAsync(app, o, text => item.Say(text), ct);
                item.Publication = r;
                if (r.IsPublished)
                {
                    string text = PublishTexts.Summary(r);
                    item.Finish(r.IsPartial ? BatchState.Warning : BatchState.Published, text);
                }
                else if (r.Status == "exists") item.Finish(BatchState.Skipped, T("Batch_StoreExists", app.Name));
                else item.Finish(BatchState.PublishFailed, PublishTexts.Summary(r));
            }
            catch (OperationCanceledException)
            {
                item.Finish(BatchState.Cancelled, T("Batch_CancelledItem"));
            }
            catch (Exception ex)
            {
                Log.Error(T("Log_BatchFailed", item.Title, ex.Message));
                item.Finish(BatchState.PublishFailed, ex.Message);
            }
        }

        /// <summary>A line printed by the publishing script: a step, the percentage of the upload, or a message.</summary>
        internal static void OnPublishLine(BatchItem item, string line)
        {
            Log.Info(line);
            if (item.State != BatchState.Publishing) return;
            var pct = Regex.Match(line ?? "", @"^\s*(\d{1,3})\s*%\s*$");
            if (pct.Success) { item.Update(BatchState.Publishing, item.Message, int.Parse(pct.Groups[1].Value)); return; }
            string text = (line ?? "").Trim();
            if (text.Length == 0 || text.StartsWith("OK", StringComparison.Ordinal)) return;   // the step text stays until the next step
            if (text.StartsWith("> ", StringComparison.Ordinal)) item.Step(PublishTexts.StepText(text.Substring(2)));
            else item.Say(text);
        }

        /// <summary>The batch as tab-separated text (application, version, state, package, details), to paste in a ticket or a sheet.</summary>
        public static string Report(IEnumerable<BatchItem> items)
        {
            static string Cell(string text) => Regex.Replace(text ?? "", @"[\t\r\n]+", " ").Trim();
            var sb = new StringBuilder();
            sb.Append(T("Batch_ReportHeader")).Append("\r\n");
            foreach (var i in items ?? Enumerable.Empty<BatchItem>())
                sb.Append(Cell(i.Name)).Append('\t').Append(Cell(i.App?.Version)).Append('\t').Append(Cell(i.StateLabel)).Append('\t')
                  .Append(Cell(i.PackageFolder)).Append('\t').Append(Cell(i.Message)).Append("\r\n");
            return sb.ToString();
        }

        /// <summary>The batch as RFC 4180 CSV text; for Excel, with the list separator of Windows (<see cref="TextFiles.ListSeparator"/>).</summary>
        public static string CsvReport(IEnumerable<BatchItem> items, string separator = ",")
        {
            static string Csv(string text) => TextFiles.CsvField(text);
            var sb = new StringBuilder();
            void Line(IEnumerable<string> fields) => sb.Append(string.Join(separator, fields.Select(Csv))).Append("\r\n");
            Line((T("Batch_ReportHeader") ?? "").Split('\t'));
            foreach (var i in items ?? Enumerable.Empty<BatchItem>()) Line(new[] { i.Name, i.App?.Version, i.StateLabel, i.PackageFolder, i.Message });
            return sb.ToString();
        }

        /// <summary>Saves a reusable batch kit (.j365batch.json) with the application IDs and shared options.</summary>
        public static void SaveManifest(string path, IEnumerable<BatchItem> items, BatchOptions o, string kitName = null)
        {
            var manifest = new BatchManifest
            {
                Name = (kitName ?? Path.GetFileNameWithoutExtension(path) ?? "").Trim(),
                Apps = (items ?? Enumerable.Empty<BatchItem>()).Select(i => i.App?.Id).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                CompanyName = o?.CompanyName ?? "",
                Owner = o?.Owner ?? "",
                DeployMode = DeployModes.Normalize(o?.DeployMode),
                ExistingVersions = o?.ExistingVersions,
                PerUserCopies = o?.PerUserCopies,
                ForceReinstall = o?.ForceReinstall == true,
                SignScripts = o?.SignScripts == true,
                Publish = o?.Publish == true,
                IfExists = o?.IfExists ?? "",
                SupersedenceType = o?.SupersedenceType ?? "",
                AssignIntent = o?.AssignIntent ?? "",
                AssignTo = o?.AssignTo ?? "",
                GroupId = o?.GroupId ?? "",
                ExcludeGroupId = o?.ExcludeGroupId ?? "",
                UpdateOnly = o?.UpdateOnly == true,
                MaxInstallMinutes = o?.MaxInstallMinutes ?? 0,
                MinimumFreeDiskMB = o?.MinimumFreeDiskMB ?? 0,
                FilterId = string.IsNullOrWhiteSpace(o?.FilterId) ? null : o.FilterId.Trim(),
                FilterMode = string.IsNullOrWhiteSpace(o?.FilterId) ? null : o.FilterMode,
                AutoUpdate = o?.AutoUpdate == true
            };
            Json.Save(path, manifest);
        }

        /// <summary>
        /// Loads a reusable batch kit (.j365batch.json). A value or a field nobody knows (a kit written by hand) stops here with
        /// its name, instead of becoming another choice: an unknown target used to be everyone, and an excluded group under
        /// another name nobody.
        /// </summary>
        public static BatchManifest LoadManifest(string path)
        {
            string text = File.ReadAllText(path, Encoding.UTF8);
            var m = System.Text.Json.JsonSerializer.Deserialize<BatchManifest>(text, Json.Options)
                    ?? throw new InvalidDataException(T("Err_ProjectInvalid"));
            m.Apps ??= new List<string>();
            var fields = typeof(BatchManifest).GetProperties().Select(p => p.Name).ToArray();
            using (var kit = System.Text.Json.JsonDocument.Parse(text, new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true }))
                foreach (string name in kit.RootElement.EnumerateObject().Select(p => p.Name))
                {
                    // "$schema", "_note", "//": a note somebody left there.
                    if (name.Length == 0 || name[0] is '$' or '_' or '/' || fields.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
                    throw new InvalidDataException(CommandLine.Similar(name, fields) is string similar ? T("Batch_KitUnknownSimilar", name, similar) : T("Batch_KitUnknown", name));
                }
            void Known(string name, string value, string[] choices, string[] alsoAccepted = null)
            {
                if (!string.IsNullOrWhiteSpace(value) && BatchOptions.Choice(value, choices.Concat(alsoAccepted ?? Array.Empty<string>()).ToArray()) == null)
                    throw new InvalidDataException(T("Batch_KitValue", name, value, string.Join(" | ", choices)));
            }
            Known(nameof(m.DeployMode), m.DeployMode, DeployModes.All, CommandLine.OldModes);
            Known(nameof(m.ExistingVersions), m.ExistingVersions, ExistingVersions.All);
            Known(nameof(m.PerUserCopies), m.PerUserCopies, PerUserCopies.All);
            Known(nameof(m.IfExists), m.IfExists, CommandLine.ExistingApps);
            Known(nameof(m.SupersedenceType), m.SupersedenceType, CommandLine.SupersedenceTypes);
            Known(nameof(m.AssignIntent), m.AssignIntent, CommandLine.Intents);
            Known(nameof(m.AssignTo), m.AssignTo, CommandLine.Targets);
            Known(nameof(m.FilterMode), m.FilterMode, CommandLine.FilterModes);
            if (m.MaxInstallMinutes < 0 || m.MaxInstallMinutes > PackageBuilder.LongestInstallMinutes)
                throw new InvalidDataException(T("Batch_KitValue", nameof(m.MaxInstallMinutes), m.MaxInstallMinutes, $"1-{PackageBuilder.LongestInstallMinutes}"));
            return m;
        }
    }
}
