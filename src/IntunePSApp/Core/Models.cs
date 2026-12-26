using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using J365.IntunePSApp.Localization;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>Product identity. Forks: change these constants (see docs/FORKING.md).</summary>
    public static class AppInfo
    {
        public const string Name = "J365 IntunePSApp";
        public const string Author = "Sérgio Sant'Ana Junior";
        public const string AuthorLinkedIn = "https://www.linkedin.com/in/sergiosantanacloud/";
        public const string Brand = "Jornada 365";
        /// <summary>
        /// Who may sign the releases of this project (docs/SIGNING.md): the SignPath Foundation certificate (free signing
        /// for open-source projects), or a certificate in the name of the author or of Jornada 365 (Azure Artifact Signing,
        /// a Certum "Open Source Developer" certificate...). An update signed by any of them is accepted.
        /// </summary>
        public static readonly string[] TrustedPublishers = { "SignPath Foundation", Author, Brand };
        public const string BlogUrl = "https://jornada365.cloud";
        public const string GitHubRepo = "sesantanajr/J365-IntunePSApp";
        public const string PsadtName = "PSAppDeployToolkit";
        public const string PsadtUrl = "https://psappdeploytoolkit.com";

        public static string RepoUrl => "https://github.com/" + GitHubRepo;
        public static string ReleasesUrl => RepoUrl + "/releases/latest";
        /// <summary>SHA256SUMS.txt of the latest release: github.com redirects to the file of that release (no API, no rate limit).</summary>
        public static string LatestSumsUrl => RepoUrl + "/releases/latest/download/SHA256SUMS.txt";
        public static string LatestReleaseApi => "https://api.github.com/repos/" + GitHubRepo + "/releases/latest";
        public static string DefaultCatalogUrl => RepoUrl + "/releases/download/catalog/catalog.json.gz";
        public static string PublishDocsUrl => RepoUrl + "/blob/main/docs/INTUNE-PUBLISH.md";

        public static string Version
        {
            get
            {
                var v = typeof(AppInfo).Assembly.GetName().Version;
                return v == null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
            }
        }
    }

    /// <summary>The two ways a package reaches the user: without telling anyone, or telling the user.</summary>
    public static class DeployModes
    {
        public const string Silent = "Silent";
        public const string Notify = "Notify";
        public static readonly string[] All = { Notify, Silent };

        /// <summary>
        /// The mode a stored value stands for. "Silent" in any case is silent; everything else is "Notify": the values of
        /// versions before 3.0 (Auto, WhenNeeded, Interactive), an empty value and a value nobody knows.
        /// </summary>
        public static string Normalize(string mode)
            => string.Equals((mode ?? "").Trim(), Silent, StringComparison.OrdinalIgnoreCase) ? Silent : Notify;

        /// <summary>True when the text names one of the two modes (a command line that says something else is refused).</summary>
        public static bool IsKnown(string mode)
            => All.Any(m => string.Equals(m, (mode ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// What a package does with the copies of the application already on the device: one choice over
    /// <see cref="PackageSettings.RemovePreviousVersions"/> and <see cref="PackageSettings.KeepNewerVersion"/>.
    /// </summary>
    public static class ExistingVersions
    {
        /// <summary>Every copy found is removed (older versions, the same version and newer versions), then this one is installed.</summary>
        public const string RemoveAll = "RemoveAll";
        /// <summary>Older copies and the same version are removed; a newer version is kept (the default since 3.0).</summary>
        public const string KeepNewer = "KeepNewer";
        /// <summary>Nothing is removed: the installer runs over what is installed.</summary>
        public const string InstallOver = "InstallOver";
        public static readonly string[] All = { RemoveAll, KeepNewer, InstallOver };

        public static string Of(bool removePrevious, bool keepNewer) => !removePrevious ? InstallOver : keepNewer ? KeepNewer : RemoveAll;
        public static string Of(PackageSettings s) => Of(s.RemovePreviousVersions, s.KeepNewerVersion);
        public static string Of(AppConfig c) => Of(c.RemovePreviousVersions, c.KeepNewerVersion);

        /// <summary>One of the three choices, typed in any case; null for anything else (a command line that says something else is refused).</summary>
        public static string Normalize(string value) => All.FirstOrDefault(v => string.Equals(v, (value ?? "").Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>The choice over a package. Installing over leaves "keep a newer version" as it was (a newer copy is still not downgraded).</summary>
        public static void Set(PackageSettings s, string choice)
        {
            switch (Normalize(choice))
            {
                case RemoveAll: s.RemovePreviousVersions = true; s.KeepNewerVersion = false; break;
                case KeepNewer: s.RemovePreviousVersions = true; s.KeepNewerVersion = true; break;
                case InstallOver: s.RemovePreviousVersions = false; break;
            }
        }

        public static void Set(AppConfig c, string choice)
        {
            switch (Normalize(choice))
            {
                case RemoveAll: c.RemovePreviousVersions = true; c.KeepNewerVersion = false; break;
                case KeepNewer: c.RemovePreviousVersions = true; c.KeepNewerVersion = true; break;
                case InstallOver: c.RemovePreviousVersions = false; break;
            }
        }

        /// <summary>
        /// What the application database says, over the choice a new package got from the company defaults (or the batch):
        /// a shared component or a part of Windows (Visual C++ runtimes, .NET, WebView2, Edge) is never removed; an application
        /// the database advises not to remove (self-updating browsers, Adobe Acrobat 64-bit) keeps its copy, unless "remove
        /// any version" was chosen, which is said in the notes of the analysis.
        /// </summary>
        public static void FromDatabase(PackageSettings s, InstallerInfo info)
        {
            if (info == null) return;
            if (info.NeverRemove)
            {
                if (s.RemovePreviousVersions) info.Notes.Add(T("Analysis_NeverRemove"));
                s.RemovePreviousVersions = false;
                return;
            }
            if (info.RemovePrevious == false)
            {
                if (Of(s) == RemoveAll) info.Notes.Add(T("Analysis_RemoveAllOverDatabase"));
                else s.RemovePreviousVersions = false;
            }
            else if (info.RemovePrevious == true) s.RemovePreviousVersions = true;
        }
    }

    /// <summary>
    /// What a package does with the copies of the application installed for one user (their own "Installed apps" list, under
    /// their profile): a package that runs as SYSTEM does not see them, so the new version would end up next to them.
    /// </summary>
    public static class PerUserCopies
    {
        /// <summary>Copies installed for a user are left alone.</summary>
        public const string Ignore = "Ignore";
        /// <summary>The copies of the user who is signed in are removed, in the context of that user (the default since 3.1).</summary>
        public const string ActiveUser = "ActiveUser";
        /// <summary>The same, and every other user gets them removed at the next sign-in (Active Setup).</summary>
        public const string AllUsers = "AllUsers";
        public static readonly string[] All = { ActiveUser, AllUsers, Ignore };

        /// <summary>One of the three choices, typed in any case; null for anything else.</summary>
        public static string Normalize(string value) => All.FirstOrDefault(v => string.Equals(v, (value ?? "").Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>The choice a package works with: an empty or unknown value is the default.</summary>
        public static string Of(PackageSettings s) => Normalize(s?.PerUserCopies) ?? ActiveUser;

        /// <summary>
        /// True when the package looks for per-user copies: it runs as SYSTEM (a package installed for the user already
        /// sees the copies of that user) and removes what is installed.
        /// </summary>
        public static bool Applies(PackageSettings s) => s != null && s.InstallBehavior != "User" && Of(s) != Ignore;
    }

    /// <summary>Every option of a package (persisted as project.json).</summary>
    public class PackageSettings
    {
        public const int CurrentSchema = 4;
        public int SchemaVersion { get; set; }

        // Installer
        public string InstallerPath { get; set; } = "";
        public bool IncludeInstallerFolder { get; set; }
        public string InstallerType { get; set; } = "";       // MSI | EXE
        /// <summary>
        /// Setup technology the analysis recognised ("Inno Setup", "NSIS", "WiX Burn"...; empty when unknown or for a
        /// project made before 3.1). The script uses it for what depends on the technology: the log of the setup itself,
        /// the exit code that asks for a restart, and what an exit code means.
        /// </summary>
        public string InstallerTechnology { get; set; } = "";
        /// <summary>
        /// Files the installer needs next to it (the external cabinets of an MSI). Without them the installation fails on
        /// the device, so the package is not built unless the folder of the installer is included.
        /// </summary>
        public List<string> InstallerCompanions { get; set; } = new List<string>();
        public string CatalogId { get; set; } = "";
        public string CatalogVersion { get; set; } = "";     // winget version of the catalog entry the installer came from
        // Application
        public string AppName { get; set; } = "";
        public string AppVendor { get; set; } = "";
        public string AppVersion { get; set; } = "";
        public string AppArch { get; set; } = "";             // "" | x64 | x86 | arm64
        public string InstallArgs { get; set; } = "";
        public string MsiProductCode { get; set; } = "";
        /// <summary>
        /// Upgrade code of the MSI (or of the MSI a setup program installs): the code every version of the product shares.
        /// The removal finds the other versions by it even when their name changed, and the detection by product code
        /// accepts a newer product of the same family.
        /// </summary>
        public string MsiUpgradeCode { get; set; } = "";
        /// <summary>
        /// The MSI removes the earlier versions of its own product when it installs (a major upgrade in its Upgrade
        /// table). Only then does the package remove the products of the upgrade code too: a product whose versions are
        /// meant to stay side by side shares the code without that row.
        /// </summary>
        public bool MsiMajorUpgrade { get; set; }
        public string InstallBehavior { get; set; } = "System"; // System | User
        public bool WaitForChildProcesses { get; set; }
        public string ExtraSuccessCodes { get; set; } = "";
        public string Description { get; set; } = "";
        public string Homepage { get; set; } = "";
        public string PrivacyUrl { get; set; } = "";
        public string Developer { get; set; } = "";
        public string Owner { get; set; } = "";
        public string MinimumOs { get; set; } = "W10_1607";
        /// <summary>Icon shown in Intune and in the Company Portal. Empty: the icon of the installer, or a tile with the initials.</summary>
        public string AppIconPath { get; set; } = "";
        // User experience
        /// <summary>
        /// How the installation reaches the user. There are two ways (<see cref="DeployModes"/>):
        /// "Silent" - nothing is shown: no window of the package and no toast of Intune;
        /// "Notify" - the user is told: the windows of the package (close applications, progress, completion) and the
        /// toasts of Intune. Nobody can defer or refuse the installation in either of them.
        /// The values of earlier versions (Auto, WhenNeeded, Interactive) are read as "Notify".
        /// </summary>
        public string DeployMode { get; set; } = DeployModes.Notify;
        public List<string> ProcessesToClose { get; set; } = new List<string>();
        public int CloseAppsCountdown { get; set; } = 300;
        public bool BlockExecution { get; set; } = true;
        public bool CheckDiskSpace { get; set; } = true;
        public string WelcomeMessage { get; set; } = "";
        public string ProgressMessage { get; set; } = "";
        public string CompletionMessage { get; set; } = "";
        public bool RestartPrompt { get; set; }
        public int RestartCountdown { get; set; } = 600;
        // Uninstall / previous versions
        public bool RemovePreviousVersions { get; set; } = true;
        public string UninstallPattern { get; set; } = "";
        public string UninstallExeArgs { get; set; } = "";
        /// <summary>What happens to the copies installed for one user (<see cref="Core.PerUserCopies"/>).</summary>
        public string PerUserCopies { get; set; } = Core.PerUserCopies.ActiveUser;
        /// <summary>
        /// A second chance for a copy that is still installed after its removal: the programs still running from its
        /// folder are closed and the uninstaller runs once more, and an entry whose program is gone (no uninstaller, no
        /// folder) is taken out of "Installed apps" instead of blocking every installation.
        /// </summary>
        public bool SmartRemoval { get; set; } = true;
        /// <summary>
        /// The setup writes its own log next to the log of the package (Inno Setup, WiX Burn, Advanced Installer, BitRock)
        /// and tells Intune when it needs a restart (Inno Setup returns 3010).
        /// </summary>
        public bool NativeInstallerLog { get; set; } = true;
        // Actions and extra files
        public List<PackageAction> Actions { get; set; } = new List<PackageAction>();
        public List<string> ExtraFiles { get; set; } = new List<string>();
        // Branding (PSADT dialogs)
        public string CompanyName { get; set; } = "";
        public string LogoPath { get; set; } = "";
        public string AccentColor { get; set; } = "";
        public string DialogStyle { get; set; } = "Fluent";
        public string Language { get; set; } = "Auto";
        public bool LogsInIntuneFolder { get; set; } = true;
        public string Author { get; set; } = "";
        // Detection
        public string DetectionMethod { get; set; } = "Registry"; // Registry | ProductCode | File | RegistryAndFile
        public string DetectionNamePattern { get; set; } = "";
        public string DetectionVersion { get; set; } = "";
        public bool DetectionCheckVersion { get; set; } = true;
        public string DetectionFilePath { get; set; } = "";
        /// <summary>The package script and the detection script are signed with the certificate of Settings > Components.</summary>
        public bool SignScripts { get; set; }
        /// <summary>
        /// The package writes a registry mark when it finishes and the detection requires it: a copy of the application
        /// installed some other way (by hand, by another tool) is not "installed" for Intune, so the package runs there,
        /// removes that copy and installs this version.
        /// </summary>
        public bool DetectionRequireMark { get; set; } = true;
        /// <summary>
        /// A newer version already installed is kept (the package does not downgrade it; it only writes its mark). It is the
        /// one copy the package does not remove: any other copy, the same version included, is removed before installing.
        /// </summary>
        public bool KeepNewerVersion { get; set; } = true;
        /// <summary>
        /// What happens when a copy is still installed after its removal was tried (an .exe with no silent uninstaller, an
        /// uninstaller that failed). False (the default): the installation stops with an error, so the new version is never
        /// installed next to the old one and Intune reports the failure. True: the new version is installed over it.
        /// </summary>
        public bool InstallIfRemovalFails { get; set; }
        /// <summary>
        /// Reinstall also where the application is already installed, by an earlier package of the same application too.
        /// Every package of an application writes the same mark, so its detection reports such a device as installed and
        /// Intune never runs a new package there. On: the package writes <see cref="ReinstallRound"/> in its mark and the
        /// detection asks for it, so Intune runs the package once on every device of the assignment, which removes the
        /// installed versions as <see cref="RemovePreviousVersions"/> says and installs again. Needs
        /// <see cref="DetectionRequireMark"/>.
        /// </summary>
        public bool ForceReinstall { get; set; }
        /// <summary>When the reinstall was asked for (UTC, yyyy-MM-ddTHH:mm:ssZ): the round the mark must carry. Packages
        /// generated again with the same round do not reinstall again; a new round does.</summary>
        public string ReinstallRound { get; set; } = "";
        // Requirements. Left out of the project while they are not used: the text of the settings identifies the package
        // (PackageRevision), and one made before 3.2 must not look outdated.
        /// <summary>Minutes Intune waits for the installation (1 to 1440). 0: the default of Intune, <see cref="PackageBuilder.DefaultInstallMinutes"/>.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MaxInstallMinutes { get; set; }
        /// <summary>Free space, in MB, the system drive needs for Intune to install the application. 0: not asked.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MinimumFreeDiskMB { get; set; }
        /// <summary>
        /// Intune installs the package only where some version of the application already is: the application can be assigned
        /// to every device, and those that never had it stay without it ("not applicable").
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool UpdateOnly { get; set; }
        // Output
        public string OutputRoot { get; set; } = "";

        public PackageSettings Clone()
        {
            var json = JsonSerializer.Serialize(this, Json.Options);
            return JsonSerializer.Deserialize<PackageSettings>(json, Json.Options);
        }
    }

    public class PackageAction
    {
        public string Type { get; set; } = "";
        public string Phase { get; set; } = "PostInstall";   // PreInstall | PostInstall | PreUninstall | PostUninstall
        public bool ContinueOnError { get; set; } = true;
        public Dictionary<string, string> Params { get; set; } = new Dictionary<string, string>();

        public string P(string key) => Params != null && Params.TryGetValue(key, out var v) ? v ?? "" : "";

        [JsonIgnore] public string TypeLabel => ActionCatalog.Get(Type)?.Label ?? Type;
        [JsonIgnore] public string PhaseLabel => ActionCatalog.PhaseLabel(Phase);
        [JsonIgnore] public string Summary => ActionCatalog.Summarize(this);
        [JsonIgnore] public string Glyph => ActionCatalog.Get(Type)?.Glyph ?? "";
    }

    /// <summary>Application preferences and company defaults (portable: stored next to the executable).</summary>
    public class AppConfig
    {
        // Application
        public string UiLanguage { get; set; } = "auto";      // auto | en | pt-BR
        public string AppTheme { get; set; } = "System";      // System | Light | Dark
        public bool SetupCompleted { get; set; }
        public bool CheckForUpdates { get; set; } = true;
        public DateTime? LastUpdateCheck { get; set; }
        public string LatestAppVersion { get; set; } = "";
        public string LatestPsadtVersion { get; set; } = "";
        // Main window (size of the last session, in device-independent pixels)
        public double WindowWidth { get; set; }
        public double WindowHeight { get; set; }
        public bool WindowMaximized { get; set; }
        // Company branding
        public string CompanyName { get; set; } = "";
        public string LogoPath { get; set; } = "";
        public string AccentColor { get; set; } = "#0A5CA8";
        public string DialogStyle { get; set; } = "Fluent";
        public string Language { get; set; } = "Auto";
        public bool LogsInIntuneFolder { get; set; } = true;
        public string Author { get; set; } = "";
        // Experience defaults
        public string DeployMode { get; set; } = DeployModes.Notify;
        public int CloseAppsCountdown { get; set; } = 300;
        public bool BlockExecution { get; set; } = true;
        public bool CheckDiskSpace { get; set; } = true;
        public bool RemovePreviousVersions { get; set; } = true;
        /// <summary>
        /// Company default of <see cref="PackageSettings.KeepNewerVersion"/>. False with <see cref="RemovePreviousVersions"/>:
        /// every package removes any version already installed (older, the same or newer) and installs its own.
        /// </summary>
        public bool KeepNewerVersion { get; set; } = true;
        /// <summary>Company default of <see cref="PackageSettings.InstallIfRemovalFails"/>.</summary>
        public bool InstallIfRemovalFails { get; set; }
        public string WelcomeMessage { get; set; } = "";
        public string CompletionMessage { get; set; } = "";
        // Folders, catalog and Intune
        public string OutputFolder { get; set; } = "";
        public string CatalogUrl { get; set; } = "";
        public int CatalogUpdateDays { get; set; } = 1;
        public DateTime? LastCatalogCheck { get; set; }
        public string PreferredArch { get; set; } = "x64";
        public string PreferredLocale { get; set; } = System.Globalization.CultureInfo.CurrentUICulture.Name is { Length: > 0 } culture ? culture : "en-US";
        public string IntuneTenantId { get; set; } = "";
        public string IntuneClientId { get; set; } = "";
        /// <summary>
        /// How this computer connects to Intune: "delegated" (a user signs in) or "certificate" (the app registration
        /// itself, app-only, with a certificate of this computer).
        /// </summary>
        public string IntuneAuthMode { get; set; } = "delegated";
        /// <summary>Thumbprint of the certificate of the certificate mode. Its key stays in the TPM or in the Windows key store.</summary>
        public string IntuneCertificateThumbprint { get; set; } = "";
        /// <summary>The tenant as people read it (the domain of the administrator who set the connection up).</summary>
        public string IntuneTenantName { get; set; } = "";
        /// <summary>
        /// What the tenant has of Microsoft Intune (IntuneSubscription): "active", "basic" (Basic Mobility and Security
        /// only), "inactive" (expired or suspended), "none"; empty when unknown.
        /// </summary>
        public string IntunePlan { get; set; } = "";
        /// <summary>The tenant <see cref="IntunePlan"/> belongs to, as the connection names it.</summary>
        public string IntunePlanTenant { get; set; } = "";
        public DateTime? IntunePlanUtc { get; set; }
        /// <summary>The plans of Intune found by that reading (what the answer rests on), or null.</summary>
        public List<IntunePlanFound> IntunePlans { get; set; }
        /// <summary>How long a new certificate of the connection is valid, in months (6, 12 or 24).</summary>
        public int CertificateMonths { get; set; } = AppCertificate.DefaultMonths;
        /// <summary>Opens the publication to Intune as soon as a package is generated.</summary>
        public bool PublishAfterBuild { get; set; }
        /// <summary>Saved Entra ID group targets (friendly label + object ID) for quick reuse when publishing.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<EntraGroupPreset> SavedGroups { get; set; }
        /// <summary>Script signing (Settings > Components): new packages sign their scripts with this certificate.</summary>
        public bool AutoSignPackages { get; set; }
        public string SigningCertThumbprint { get; set; } = "";
        public string SigningTimestampUrl { get; set; } = "http://timestamp.digicert.com";
        public bool SigningUseTimestamp { get; set; } = true;

        public PackageSettings NewPackage()
        {
            return new PackageSettings
            {
                SchemaVersion = PackageSettings.CurrentSchema,
                CompanyName = CompanyName,
                LogoPath = LogoPath,
                AccentColor = AccentColor,
                DialogStyle = DialogStyle,
                Language = Language,
                LogsInIntuneFolder = LogsInIntuneFolder,
                Author = Author,
                DeployMode = DeployModes.Normalize(DeployMode),
                CloseAppsCountdown = CloseAppsCountdown,
                BlockExecution = BlockExecution,
                CheckDiskSpace = CheckDiskSpace,
                RemovePreviousVersions = RemovePreviousVersions,
                KeepNewerVersion = KeepNewerVersion,
                InstallIfRemovalFails = InstallIfRemovalFails,
                WelcomeMessage = WelcomeMessage,
                CompletionMessage = CompletionMessage,
                SignScripts = AutoSignPackages,
                OutputRoot = OutputFolder,
            };
        }
    }

    /// <summary>Result of analysing an installer file.</summary>
    public class InstallerInfo
    {
        public string Path { get; set; }
        public string FileName { get; set; }
        public double SizeMB { get; set; }
        public string Type { get; set; }          // MSI | EXE
        public string Technology { get; set; }
        /// <summary>How sure the analysis is of the technology: "High" (the structure of the file says it), "Medium" (a text of the setup was found), "" (unknown).</summary>
        public string TechnologyConfidence { get; set; } = "";
        /// <summary>What the technology was recognised by ("PE section .wixburn", "NSIS header in the overlay"...).</summary>
        public List<string> Evidence { get; set; } = new List<string>();
        /// <summary>Version of the setup engine, when the file states it (Inno Setup "6.2.2").</summary>
        public string EngineVersion { get; set; } = "";
        /// <summary>Files the installer needs next to it (external cabinets of an MSI).</summary>
        public List<string> Companions { get; set; } = new List<string>();
        /// <summary>The MSI removes the earlier versions of its product by itself (a major upgrade is authored in its Upgrade table).</summary>
        public bool MsiMajorUpgrade { get; set; }
        /// <summary>Conditions the MSI checks before it installs (table LaunchCondition).</summary>
        public List<string> LaunchConditions { get; set; } = new List<string>();
        public string AppName { get; set; }
        public string AppVendor { get; set; }
        public string AppVersion { get; set; }
        public string AppArch { get; set; }
        public string ProductCode { get; set; }
        public string UpgradeCode { get; set; }
        public string MsiProductName { get; set; }
        public string InstallArgs { get; set; } = "";
        /// <summary>Extra exit codes that mean success, declared by the database for this installer ("3010, 1641").</summary>
        public string SuccessCodes { get; set; } = "";
        public string UninstallExeArgs { get; set; } = "";
        public string UninstallPattern { get; set; } = "";
        public List<string> Processes { get; set; } = new List<string>();
        public string DetectionMethod { get; set; } = "Registry";
        public string DetectionFilePath { get; set; } = "";
        public string DetectionVersion { get; set; } = "";
        public bool DetectionCheckVersion { get; set; } = true;
        public bool? RemovePrevious { get; set; }
        /// <summary>The database marks the application as a shared component or a part of Windows: installed copies are never removed.</summary>
        public bool NeverRemove { get; set; }
        public string InstallBehavior { get; set; } = "System";
        public string Signer { get; set; }
        public string Sha256 { get; set; }
        public string CatalogId { get; set; }
        public string CatalogVersion { get; set; }
        public string CatalogMatch { get; set; }   // hash | productcode | download | name
        public string Description { get; set; }
        public string Homepage { get; set; }
        public string PrivacyUrl { get; set; }
        public List<string> Notes { get; set; } = new List<string>();
        /// <summary>The name a project looked for until this version replaced it (<see cref="InstallerAnalyzer.ApplyNewVersion"/>); null when it stayed.</summary>
        [JsonIgnore] public string ReplacedPattern { get; set; }

        [JsonIgnore] public bool IsCatalogExact => CatalogMatch is "hash" or "productcode" or "download";
    }

    public class BuildResult
    {
        public string PackageFolder { get; set; }
        public string PsadtFolder { get; set; }
        public string IntuneFolder { get; set; }
        public string IntuneWinFile { get; set; }
        public string IntuneWinTool { get; set; }
        public long IntuneWinSize { get; set; }
        public string Sha256 { get; set; }
        public string DetectionScript { get; set; }
        /// <summary>The script of the requirement "only where it is already installed"; null for a package without it.</summary>
        public string RequirementScript { get; set; }
        public string AppIcon { get; set; }
        public string InstallCommand { get; set; }
        public string UninstallCommand { get; set; }
        public string PsadtVersion { get; set; }
        public string SummaryHtml { get; set; }
        public string SummaryTxt { get; set; }
        public string MetadataFile { get; set; }
        public string PublishScript { get; set; }
        public string ProjectFile { get; set; }
        public List<string> Warnings { get; set; } = new List<string>();
    }

    public class ValidationResult
    {
        public List<string> Errors { get; } = new List<string>();
        public List<string> Warnings { get; } = new List<string>();
        public bool IsValid => Errors.Count == 0;
    }

    // ------------------------------------------------------------------ Catalog (application database)

    public class CatalogFile
    {
        [JsonPropertyName("schema")] public int Schema { get; set; }
        [JsonPropertyName("generated")] public DateTime Generated { get; set; }
        [JsonPropertyName("source")] public string Source { get; set; }
        [JsonPropertyName("commit")] public string Commit { get; set; }
        [JsonPropertyName("count")] public int Count { get; set; }
        [JsonPropertyName("apps")] public List<CatalogApp> Apps { get; set; } = new List<CatalogApp>();
    }

    public class CatalogApp : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        private bool _isQueued;

        /// <summary>Chosen in the catalog for batch packaging (several applications with the same settings).</summary>
        [JsonIgnore]
        public bool IsQueued
        {
            get => _isQueued;
            set
            {
                if (_isQueued == value) return;
                _isQueued = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsQueued)));
                QueuedChanged?.Invoke(this);
            }
        }

        /// <summary>Raised when any application of the catalog is added to or removed from the batch.</summary>
        public static event Action<CatalogApp> QueuedChanged;

        [JsonPropertyName("id")] public string Id { get; set; }
        [JsonPropertyName("n")] public string Name { get; set; }
        [JsonPropertyName("p")] public string Publisher { get; set; }
        [JsonPropertyName("v")] public string Version { get; set; }
        [JsonPropertyName("d")] public string Description { get; set; }
        [JsonPropertyName("dpt")] public string DescriptionPt { get; set; }
        [JsonPropertyName("hp")] public string Homepage { get; set; }
        [JsonPropertyName("pu")] public string PrivacyUrl { get; set; }
        [JsonPropertyName("lic")] public string License { get; set; }
        [JsonPropertyName("m")] public string Moniker { get; set; }
        [JsonPropertyName("tg")] public List<string> Tags { get; set; }
        [JsonPropertyName("dep")] public List<string> Dependencies { get; set; }
        [JsonPropertyName("i")] public List<CatalogInstaller> Installers { get; set; } = new List<CatalogInstaller>();
        [JsonPropertyName("x")] public CuratedEntry Extra { get; set; }

        [JsonIgnore] public string SearchText { get; set; }
        [JsonIgnore] public string NameLower { get; set; }
        /// <summary>Words of the name, lower case (search ranks a whole word above a piece of a longer one).</summary>
        [JsonIgnore] public HashSet<string> NameWords { get; set; }
        [JsonIgnore] public string LocalizedDescription => Loc.Instance.IsPortuguese && !string.IsNullOrEmpty(DescriptionPt) ? DescriptionPt : Description;
        [JsonIgnore] public string Initials => Names.Initials(Name);
        [JsonIgnore] public string Subtitle => string.IsNullOrEmpty(Publisher) ? Id : $"{Publisher}  ·  {Id}";
        [JsonIgnore] public string TypesLabel => string.Join("  ", (Installers ?? new List<CatalogInstaller>()).Select(i => i.TypeLabel).Distinct().Take(3));
        [JsonIgnore] public bool HasCuration => Extra != null;
        /// <summary>The newest version in winget, when every link of it was gone and the database took this earlier version.</summary>
        [JsonPropertyName("fb")] public string FallbackFrom { get; set; }
        /// <summary>Can be packaged here: an installer of a supported type whose link gives the file.</summary>
        [JsonIgnore] public bool IsSupported => Installers != null && Installers.Any(i => i.CanDownload);
        /// <summary>Installers of a supported type, but the daily check of the database found every link gone.</summary>
        [JsonIgnore] public bool LinksGone => Installers != null && Installers.Any(i => i.IsSupported) && !Installers.Any(i => i.CanDownload);
        /// <summary>An application of the Microsoft Store (found by a live search): Intune installs it from the Store, nothing is packaged.</summary>
        [JsonIgnore] public bool IsStore { get; set; }
        /// <summary>Can be packaged, or published from the Store: it may join a batch.</summary>
        [JsonIgnore] public bool CanDeploy => IsSupported || IsStore;
        /// <summary>The source shown in the list: the Store, or the types of the installers.</summary>
        [JsonIgnore] public string SourceLabel => IsStore ? T("Type_Store") : LinksGone ? T("Catalog_LinkGoneLabel") : TypesLabel;
        [JsonIgnore] public string VersionLabel => string.IsNullOrEmpty(Version) ? "" : "v" + Version;
        [JsonIgnore] public string AvatarColor => Names.AvatarColor(Id);
        /// <summary>The row of the list for screen readers, and what typing its first letters looks for.</summary>
        public override string ToString() => string.Join(", ", new[] { Name, Publisher, Version, SourceLabel }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    public class CatalogInstaller
    {
        [JsonPropertyName("a")] public string Arch { get; set; }
        [JsonPropertyName("t")] public string Type { get; set; }
        [JsonPropertyName("nt")] public string NestedType { get; set; }
        [JsonPropertyName("s")] public string Scope { get; set; }
        [JsonPropertyName("loc")] public string Locale { get; set; }
        [JsonPropertyName("u")] public string Url { get; set; }
        [JsonPropertyName("h")] public string Sha256 { get; set; }
        [JsonPropertyName("pc")] public string ProductCode { get; set; }
        [JsonPropertyName("sw")] public string Silent { get; set; }
        [JsonPropertyName("swp")] public string SilentWithProgress { get; set; }
        [JsonPropertyName("cu")] public string Custom { get; set; }
        [JsonPropertyName("el")] public string Elevation { get; set; }
        [JsonPropertyName("sc")] public List<long> SuccessCodes { get; set; }
        [JsonPropertyName("ub")] public string UpgradeBehavior { get; set; }
        [JsonPropertyName("dep")] public List<string> Dependencies { get; set; }
        [JsonPropertyName("arp")] public List<ArpEntry> Arp { get; set; }
        /// <summary>Why the link no longer gives the file ("404", "410", "dns"), from the daily check of the database; null when it does.</summary>
        [JsonPropertyName("g")] public string Gone { get; set; }

        [JsonIgnore] public bool IsMsi => Type == "msi" || Type == "wix";
        /// <summary>The link gave the file at the last check of the database.</summary>
        [JsonIgnore] public bool IsAvailable => string.IsNullOrEmpty(Gone);
        /// <summary>A supported type whose link gives the file: it can be downloaded and packaged.</summary>
        [JsonIgnore] public bool CanDownload => IsSupported && IsAvailable;
        /// <summary>What the check found, for people: "HTTP 404", or an address that no longer exists.</summary>
        [JsonIgnore] public string GoneLabel => Gone == "dns" ? T("Catalog_GoneDns") : "HTTP " + Gone;
        /// <summary>An installer of the Microsoft Store: Intune installs it, there is nothing to download or package.</summary>
        [JsonIgnore] public bool IsStore => Type == StoreCatalog.InstallerType;
        [JsonIgnore] public bool IsSupported => Type is "exe" or "msi" or "wix" or "inno" or "nullsoft" or "burn";
        [JsonIgnore] public string TypeLabel => Type switch
        {
            "msi" => "MSI",
            "wix" => "MSI (WiX)",
            "inno" => "Inno Setup",
            "nullsoft" => "NSIS",
            "burn" => "WiX Burn",
            "exe" => "EXE",
            "msix" => "MSIX",
            "appx" => "APPX",
            "zip" => "ZIP",
            "portable" => T("Type_Portable"),
            "msstore" => T("Type_Store"),
            _ => (Type ?? "?").ToUpperInvariant()
        };
        [JsonIgnore] public string ArchLabel => string.IsNullOrEmpty(Arch) ? "—" : Arch;
        [JsonIgnore] public string ScopeLabel => Scope switch { "machine" => T("Scope_Machine"), "user" => T("Scope_User"), _ => T("Scope_Both") };
        /// <summary>For the column of the scope, whose title says what it is about.</summary>
        [JsonIgnore] public string ScopeShort => Scope is "machine" or "user" ? ScopeLabel : T("Scope_BothShort");
        [JsonIgnore] public string LocaleLabel => string.IsNullOrEmpty(Locale) ? T("Locale_Neutral") : Locale;
        [JsonIgnore] public string SilentLabel
        {
            get
            {
                if (IsStore) return T("Silent_Store");
                var s = CatalogService.SilentArgsFor(this);
                if (IsMsi) return string.IsNullOrEmpty(s) ? T("Silent_MsiAuto") : "/qn + " + s;
                return string.IsNullOrEmpty(s) ? T("Silent_Unknown") : s;
            }
        }
        /// <summary>The row of the list for screen readers.</summary>
        public override string ToString() => string.Join(", ", TypeLabel, Arch, ScopeLabel, LocaleLabel, SilentLabel);
    }

    public class ArpEntry
    {
        [JsonPropertyName("dn")] public string DisplayName { get; set; }
        [JsonPropertyName("dv")] public string DisplayVersion { get; set; }
        [JsonPropertyName("pub")] public string Publisher { get; set; }
        [JsonPropertyName("pc")] public string ProductCode { get; set; }
        [JsonPropertyName("uc")] public string UpgradeCode { get; set; }
    }

    public class CuratedFile
    {
        [JsonPropertyName("apps")] public Dictionary<string, CuratedEntry> Apps { get; set; }
    }

    /// <summary>Curated knowledge the winget manifests do not carry (catalog/curated.json).</summary>
    public class CuratedEntry
    {
        [JsonPropertyName("processes")] public List<string> Processes { get; set; }
        [JsonPropertyName("namePattern")] public string NamePattern { get; set; }
        [JsonPropertyName("uninstallArgs")] public string UninstallArgs { get; set; }
        [JsonPropertyName("installArgs")] public string InstallArgs { get; set; }
        [JsonPropertyName("detectionFile")] public string DetectionFile { get; set; }
        [JsonPropertyName("checkVersion")] public bool? CheckVersion { get; set; }
        [JsonPropertyName("removePrevious")] public bool? RemovePrevious { get; set; }
        /// <summary>A shared component or a part of Windows: no choice of a package removes its installed copies.</summary>
        [JsonPropertyName("neverRemove")] public bool? NeverRemove { get; set; }
        [JsonPropertyName("notes")] public string Notes { get; set; }
        [JsonPropertyName("notesEn")] public string NotesEn { get; set; }

        [JsonIgnore]
        public string LocalizedNotes
        {
            get
            {
                if (Loc.Instance.IsPortuguese) return string.IsNullOrEmpty(Notes) ? NotesEn : Notes;
                return string.IsNullOrEmpty(NotesEn) ? Notes : NotesEn;
            }
        }
    }

    public class InstalledProgram
    {
        public string Name { get; set; }
        public string Version { get; set; }
        public string Publisher { get; set; }
        public string Type { get; set; }
        public bool QuietUninstall { get; set; }
        /// <summary>Detected silent removal method when QuietUninstallString is absent ("Inno Setup", "NSIS", "MSI", "WiX Burn"...).</summary>
        public string SilentMethod { get; set; } = "";
        public string Scope { get; set; }
        public string KeyName { get; set; }
        /// <summary>Icon shown in "Installed apps" ("C:\Program Files\7-Zip\7zFM.exe",0).</summary>
        public string DisplayIcon { get; set; } = "";
        public string InstallLocation { get; set; } = "";
        public string SilentLabel => !string.IsNullOrEmpty(SilentMethod) ? $"{T("Common_Yes")} ({SilentMethod})"
            : Type == "MSI" || QuietUninstall ? T("Common_Yes")
            : T("Installed_NeedsParameter");
        /// <summary>The row of the list for screen readers.</summary>
        public override string ToString() => string.Join(", ", new[] { Name, Version, Type, Scope }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    public class PackageHistoryItem
    {
        public string Folder { get; set; }
        public string ProjectFile { get; set; }
        public string AppName { get; set; }
        public string AppVersion { get; set; }
        public string Vendor { get; set; }
        public string CatalogId { get; set; }
        public DateTime Date { get; set; }
        public string IntuneWin { get; set; }
        public string SummaryHtml { get; set; }
        /// <summary>Version in the application database when it is newer than the packaged one, or null.</summary>
        public string LatestVersion { get; set; }
        /// <summary>Version of a newer package of the same application and architecture in the same folder, or null.</summary>
        public string NewerPackage { get; set; }
        public string NewerPackageLabel => string.IsNullOrEmpty(NewerPackage) ? "" : T("Packages_NewerPackage", NewerPackage);
        public bool HasNewerPackage => !string.IsNullOrEmpty(NewerPackage);
        /// <summary>The packaged version as the database writes it, when the application came from there.</summary>
        public string PackagedVersion { get; set; } = "";
        public string Architecture { get; set; } = "";
        /// <summary>MSI | EXE</summary>
        public string InstallerType { get; set; } = "";
        public string InstallBehavior { get; set; } = "";
        /// <summary>Why the project of this folder could not be read, or null.</summary>
        public string Problem { get; set; }
        public bool HasProblem => !string.IsNullOrEmpty(Problem);
        public bool IsReadable => !HasProblem;
        /// <summary>Intune\AppIcon.png of the package, when it has one.</summary>
        public string Icon { get; set; }
        public bool HasIcon => !string.IsNullOrEmpty(Icon);
        public bool NoIcon => !HasIcon;
        /// <summary>The last publication of the package to Intune that went through (Intune\publish-result.json), or null.</summary>
        public PublishResult Publication { get; set; }
        /// <summary>
        /// The app of Intune the next version belongs to: the publication of this package or, while it has none, the one of the
        /// package it came from. An update that was refused, that failed or that was only generated forgets neither the app nor
        /// its tenant.
        /// </summary>
        public PublishResult Origin { get; set; }
        /// <summary>Made by an update that was to publish it, and not in Intune yet.</summary>
        public bool AwaitsPublication { get; set; }
        public bool IsPublished => Publication?.IsPublished == true && Guid.TryParse(Publication.AppId, out _);
        public bool CanPublish => !string.IsNullOrEmpty(IntuneWin) && System.IO.File.Exists(IntuneWin)
            && !string.IsNullOrEmpty(Folder) && System.IO.File.Exists(System.IO.Path.Combine(Folder, PackageLayout.IntuneDir, PackageLayout.MetadataFile));

        public string Title => $"{AppName} {AppVersion}".Trim();
        public string DateLabel => Date.ToString("g", Loc.Instance.Culture);
        public string Initials => Names.Initials(AppName);
        public bool HasUpdate => !string.IsNullOrEmpty(LatestVersion) && !HasNewerPackage;
        public string UpdateLabel => HasUpdate ? T("Packages_UpdateTo", LatestVersion) : "";
        /// <summary>The row of the list for screen readers.</summary>
        public override string ToString() => string.Join(", ", new[] { Title, UpdateLabel, Vendor, DateLabel }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    /// <summary>A package dependency declared by the winget manifest of an application.</summary>
    public class DependencyInfo
    {
        public string Id { get; set; }
        public CatalogApp App { get; set; }
        public bool Included { get; set; }

        public string Title => App?.Name ?? Id;
        public string Subtitle => App == null ? T("Deps_NotInCatalog") : $"{App.Publisher}  ·  v{App.Version}  ·  {Id}";
        public bool CanInclude => App != null && App.IsSupported && !Included;
        public string StatusLabel => Included ? T("Deps_Included") : App == null || !App.IsSupported ? T("Deps_Manual") : "";
    }

    /// <summary>An Entra ID group target remembered locally by name and GUID for publishing assignments.</summary>
    public sealed class EntraGroupPreset
    {
        public string Name { get; set; } = "";
        public string Id { get; set; } = "";

        [JsonIgnore]
        public string Display => string.IsNullOrWhiteSpace(Name) ? Id : $"{Name} ({Id})";
    }

    /// <summary>Reusable batch kit (.j365batch.json): application IDs and shared options.</summary>
    public sealed class BatchManifest
    {
        public int Schema { get; set; } = 1;
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public List<string> Apps { get; set; } = new List<string>();
        public string CompanyName { get; set; } = "";
        public string Owner { get; set; } = "";
        public string DeployMode { get; set; } = DeployModes.Notify;
        public string ExistingVersions { get; set; }
        /// <summary>The copies installed for one user (<see cref="Core.PerUserCopies"/>); absent in a kit saved before 3.1.</summary>
        public string PerUserCopies { get; set; }
        public bool ForceReinstall { get; set; }
        public bool SignScripts { get; set; }
        public bool Publish { get; set; }
        public string IfExists { get; set; } = "";
        public string SupersedenceType { get; set; } = "";
        public string AssignIntent { get; set; } = "";
        public string AssignTo { get; set; } = "";
        public string GroupId { get; set; } = "";
        public string ExcludeGroupId { get; set; } = "";
        // Requirements of every package (3.2), only when the kit uses them.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool UpdateOnly { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MaxInstallMinutes { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MinimumFreeDiskMB { get; set; }
        // The devices of the assignment and the update of who installed the version before (3.2). A date is of one publication:
        // a kit is used again and again, and does not have it.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string FilterId { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public string FilterMode { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool AutoUpdate { get; set; }
    }
}
