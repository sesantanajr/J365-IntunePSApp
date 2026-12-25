using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// Names of the files and folders of a generated package. Version 1.x used Portuguese names;
    /// the Find* helpers keep those packages readable.
    /// </summary>
    public static class PackageLayout
    {
        public const string PackageDir = "Package";
        public const string IntuneDir = "Intune";
        public const string SandboxDir = "Sandbox";
        public const string ProjectFile = "project.json";
        public const string BuildLog = "build.log";
        public const string MetadataFile = "intune-app.json";
        public const string PublishScript = "Publish-ToIntune.ps1";
        public const string SandboxScript = "Sandbox-Test.ps1";
        public const string InstructionsHtml = "Intune-Instructions.html";
        public const string InstructionsTxt = "Intune-Instructions.txt";
        public const string AppIcon = "AppIcon.png";
        public const string DetectionPrefix = "Detection_";
        public const string RequirementPrefix = "Requirement_";

        private const string LegacyPackageDir = "Pacote_PSADT";
        private const string LegacyProjectFile = "projeto.json";
        private const string LegacyInstructionsHtml = "INSTRUCOES_INTUNE.html";
        private const string LegacyAppIcon = "Icone_App.png";
        private const string LegacyDetectionPrefix = "Deteccao_";

        private static string FirstFile(string dir, params string[] names)
            => names.Select(n => Path.Combine(dir, n)).FirstOrDefault(File.Exists);

        public static string FindProject(string folder) => FirstFile(folder, ProjectFile, LegacyProjectFile);

        /// <summary>Intune\intune-app.json: what the package tells Intune; null when it is not there or cannot be read.</summary>
        public static JsonNode ReadMetadata(string intuneFolder)
        {
            try { return JsonNode.Parse(File.ReadAllText(Path.Combine(intuneFolder, MetadataFile))); }
            catch { return null; }
        }

        public static string FindInstructions(string folder) => FirstFile(Path.Combine(folder, IntuneDir), InstructionsHtml, LegacyInstructionsHtml);
        public static string FindIcon(string folder) => FirstFile(Path.Combine(folder, IntuneDir), AppIcon, LegacyAppIcon);

        public static string FindPackageDir(string folder)
            => new[] { PackageDir, LegacyPackageDir }.Select(n => Path.Combine(folder, n)).FirstOrDefault(Directory.Exists);

        public static string FindIntuneWin(string folder)
        {
            string dir = Path.Combine(folder, IntuneDir);
            return Directory.Exists(dir) ? Directory.GetFiles(dir, "*.intunewin").FirstOrDefault() : null;
        }

        /// <summary>The script of the requirement of a package that only updates; null in the others.</summary>
        public static string FindRequirement(string folder)
        {
            string dir = Path.Combine(folder, IntuneDir);
            return Directory.Exists(dir) ? Directory.GetFiles(dir, RequirementPrefix + "*.ps1").FirstOrDefault() : null;
        }

        public static string FindDetection(string folder)
        {
            string dir = Path.Combine(folder, IntuneDir);
            if (!Directory.Exists(dir)) return null;
            return Directory.GetFiles(dir, "*.ps1").FirstOrDefault(f =>
                Path.GetFileName(f).StartsWith(DetectionPrefix, StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(f).StartsWith(LegacyDetectionPrefix, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>Machine-readable description of the Intune app (intune-app.json), consumed by Publish-ToIntune.ps1 and Sandbox-Test.ps1.</summary>
    public class IntuneAppMetadata
    {
        public int Schema { get; set; } = 1;
        public string Generator { get; set; }
        public string GeneratedUtc { get; set; }
        public string PsadtVersion { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public string Publisher { get; set; }
        public string AppVersion { get; set; }
        public string InformationUrl { get; set; }
        public string PrivacyInformationUrl { get; set; }
        public string Developer { get; set; }
        public string Owner { get; set; }
        public string Notes { get; set; }
        public string IntuneWinFile { get; set; }
        public string IntuneWinSha256 { get; set; }
        public string DetectionScript { get; set; }
        /// <summary>Script of the requirement of a package that only updates; absent in the others.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string RequirementScript { get; set; }
        public string Icon { get; set; }
        public string InstallCommandLine { get; set; }
        public string UninstallCommandLine { get; set; }
        public string InstallExperience { get; set; }
        public string RestartBehavior { get; set; } = "basedOnReturnCode";
        /// <summary>Toasts of the assignment: hideAll for a silent package, showAll for one that notifies.</summary>
        public string Notifications { get; set; } = "showAll";
        public int MaximumInstallationTimeInMinutes { get; set; } = PackageBuilder.DefaultInstallMinutes;
        /// <summary>Free disk space the device needs; absent when the package does not ask for any.</summary>
        [JsonPropertyName("minimumFreeDiskSpaceInMB")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int MinimumFreeDiskSpaceInMB { get; set; }
        public bool AllowAvailableUninstall { get; set; } = true;
        public string Architecture { get; set; }
        public string MinimumSupportedWindowsRelease { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<int> ExtraSuccessCodes { get; set; }
    }

    /// <summary>Orchestrates a build: PSADT template + installer + actions + branding + detection + .intunewin + instructions.</summary>
    public static class PackageBuilder
    {
        /// <summary>Minutes Intune gives an installation when the package asks for nothing else.</summary>
        public const int DefaultInstallMinutes = 60;
        /// <summary>The most Intune accepts: 24 hours.</summary>
        public const int LongestInstallMinutes = 1440;
        public static int InstallMinutes(PackageSettings s) => s.MaxInstallMinutes > 0 ? s.MaxInstallMinutes : DefaultInstallMinutes;

        public static readonly string[] MinimumOsOptions = { "W10_1607", "W10_1809", "W10_1909", "W10_2004", "W10_21H2", "W10_22H2", "W11_21H2", "W11_22H2", "W11_23H2", "W11_24H2", "W11_25H2" };

        private static readonly JsonSerializerOptions MetadataJson = new JsonSerializerOptions(Json.Options) { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        /// <summary>"W10_22H2" -> "Windows 10 22H2"</summary>
        public static string MinimumOsLabel(string code)
        {
            var m = Regex.Match(code ?? "", @"^W(\d+)_(\w+)$");
            return m.Success ? $"Windows {m.Groups[1].Value} {m.Groups[2].Value}" : code ?? "";
        }

        /// <summary>
        /// Toasts Intune shows on the device for the assignment (win32LobAppAssignmentSettings.notifications). The mode of
        /// the package decides: none for a silent package ("hideAll"), so the user is not told about the installation at
        /// all, and every toast for a package that notifies ("showAll").
        /// </summary>
        public static string IntuneNotifications(PackageSettings s) => ScriptGenerator.IsSilent(s) ? "hideAll" : "showAll";

        /// <summary>
        /// Device restart behavior of the app in Intune. A silent package never makes Intune restart the device or ask
        /// for it ("suppress"): a restart the installer needs happens at the next restart of the user.
        /// </summary>
        public static string RestartBehavior(PackageSettings s) => ScriptGenerator.IsSilent(s) ? "suppress" : "basedOnReturnCode";

        /// <summary>Architecture value understood by the Intune requirement rule (x86 installers also run on x64).</summary>
        public static string IntuneArchitecture(PackageSettings s) => s.AppArch switch { "x64" => "x64", "arm64" => "arm64", _ => "x64x86" };

        // ------------------------------------------------------------------ projects

        /// <summary>
        /// The project as it was saved: nothing is migrated and the installer is not opened (see <see cref="LoadProject"/>).
        /// A file that is not a project is refused: any JSON would otherwise open as an empty package, and saving it would
        /// overwrite the file.
        /// </summary>
        public static PackageSettings ReadProject(string file)
        {
            using var json = JsonDocument.Parse(Json.ReadShared(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            switch (KindOf(json.RootElement))
            {
                case JsonKind.Kit: throw new InvalidDataException(T("Err_ProjectIsKit", Path.GetFileName(file)));
                case JsonKind.Other: throw new InvalidDataException(T("Err_ProjectNotOne", Path.GetFileName(file)));
            }
            return json.RootElement.Deserialize<PackageSettings>(Json.Options) ?? throw new InvalidDataException(T("Err_ProjectInvalid"));
        }

        private enum JsonKind { Project, Kit, Other }

        /// <summary>A project names an application or an installer (in every version of the format); a batch kit has a list of applications.</summary>
        private static JsonKind KindOf(JsonElement root)
        {
            if (root.ValueKind != JsonValueKind.Object) return JsonKind.Other;
            bool Has(string name) => root.EnumerateObject().Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            if (Has(nameof(PackageSettings.AppName)) || Has(nameof(PackageSettings.InstallerPath))) return JsonKind.Project;
            return Has(nameof(BatchManifest.Apps)) ? JsonKind.Kit : JsonKind.Other;
        }

        /// <summary>True for the file of a batch kit, whatever its name.</summary>
        public static bool IsBatchKit(string file)
        {
            if (file.EndsWith(".j365batch.json", StringComparison.OrdinalIgnoreCase)) return true;
            try
            {
                using var json = JsonDocument.Parse(Json.ReadShared(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                return KindOf(json.RootElement) == JsonKind.Kit;
            }
            catch { return false; }
        }

        /// <summary>The project ready to be edited or built, whatever version of the application saved it.</summary>
        public static PackageSettings LoadProject(string file)
        {
            var s = ReadProject(file);
            Migrate(s);
            // A project from another computer (or an output folder that was moved) builds into the folder of Settings.
            if (!string.IsNullOrWhiteSpace(s.OutputRoot) && !Directory.Exists(s.OutputRoot)) s.OutputRoot = "";
            return s;
        }

        /// <summary>Brings a project saved by an older version up to the current schema (idempotent).</summary>
        public static void Migrate(PackageSettings s)
        {
            s.Actions ??= new List<PackageAction>();
            s.ExtraFiles ??= new List<string>();
            s.ProcessesToClose ??= new List<string>();
            s.InstallerCompanions ??= new List<string>();
            s.InstallerTechnology ??= "";
            s.MsiUpgradeCode ??= "";
            s.PerUserCopies = PerUserCopies.Normalize(s.PerUserCopies) ?? PerUserCopies.ActiveUser;
            foreach (var a in s.Actions) ActionCatalog.Normalize(a);
            if (string.IsNullOrEmpty(s.MinimumOs)) s.MinimumOs = MinimumOsOptions[0];
            if (string.IsNullOrEmpty(s.InstallerType) && !string.IsNullOrEmpty(s.InstallerPath))
                s.InstallerType = Path.GetExtension(s.InstallerPath).TrimStart('.').ToUpperInvariant();
            // 3.0: two modes. Auto, WhenNeeded and Interactive of earlier versions showed the windows of the package: "Notify".
            // What 3.0 no longer has (deferrals, the choice of Intune toasts, keeping the same version) is simply not read.
            s.DeployMode = DeployModes.Normalize(s.DeployMode);
            // 3.1: the script uses what the installer file says (technology, upgrade code, external cabinets). A project
            // saved before does not have it: it is read from the file, when the file is still there.
            if (s.SchemaVersion < 4) InstallerAnalyzer.FillInstallerFacts(s);
            s.SchemaVersion = PackageSettings.CurrentSchema;
        }

        // ------------------------------------------------------------------ validation

        public static ValidationResult Validate(PackageSettings s)
        {
            var v = new ValidationResult();
            bool hasInstaller = !string.IsNullOrWhiteSpace(s.InstallerPath) && File.Exists(s.InstallerPath);
            if (!hasInstaller) v.Errors.Add(T("Val_Installer"));
            else if (!Regex.IsMatch(Path.GetExtension(s.InstallerPath), @"^\.(msi|exe)$", RegexOptions.IgnoreCase)) v.Errors.Add(T("Val_InstallerType"));
            else if (s.IncludeInstallerFolder && IsSharedFolder(Path.GetDirectoryName(Path.GetFullPath(s.InstallerPath))))
                v.Errors.Add(T("Val_InstallerFolderUnsafe", Path.GetDirectoryName(Path.GetFullPath(s.InstallerPath))));
            else if (s.IncludeInstallerFolder && IsInside(Path.GetDirectoryName(Path.GetFullPath(s.InstallerPath)), string.IsNullOrWhiteSpace(s.OutputRoot) ? ConfigStore.Current.OutputFolder : s.OutputRoot))
                // Files under the output folder are never copied into a package (they are other packages): the installer itself would be left out.
                v.Errors.Add(T("Val_InstallerFolderInOutput"));
            if (string.IsNullOrWhiteSpace(s.AppName)) v.Errors.Add(T("Val_AppName"));
            if (string.IsNullOrWhiteSpace(s.AppVersion)) v.Errors.Add(T("Val_AppVersion"));

            foreach (var url in new[] { s.Homepage, s.PrivacyUrl })
                if (!string.IsNullOrWhiteSpace(url) && (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                    || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) || string.IsNullOrEmpty(uri.Host)))
                    v.Errors.Add(T("Val_WebUrl", url));

            string pat = s.UninstallPattern ?? "";
            if (string.IsNullOrWhiteSpace(pat)) v.Errors.Add(T("Val_UninstallPattern"));
            else if (Names.PatternLetters(pat) < 3) v.Errors.Add(T("Val_PatternTooGeneric", pat));

            if (s.InstallerType == "EXE" && string.IsNullOrWhiteSpace(s.InstallArgs)) v.Warnings.Add(T("Val_Warn_NoSilentArgs"));
            // A setup program of the catalog that installs an MSI is removed with msiexec /x by its product code: no switches needed.
            if (s.InstallerType == "EXE" && string.IsNullOrWhiteSpace(s.UninstallExeArgs) && ScriptGenerator.ExeMsiCode(s) == null)
            {
                v.Warnings.Add(T("Val_Warn_NoUninstallArgs"));
                // The installation stops when a copy cannot be removed: without switches, that is every device whose copy
                // registered no silent uninstaller and is neither Inno Setup nor NSIS.
                if (s.RemovePreviousVersions && !s.InstallIfRemovalFails) v.Warnings.Add(T("Val_Warn_StrictRemovalNoArgs"));
            }
            foreach (var p in s.ProcessesToClose) if (!Regex.IsMatch(p, @"^[\w\.\-\+ ]+$")) v.Errors.Add(T("Val_ProcessName", p));
            if (s.CloseAppsCountdown < 0 || s.CloseAppsCountdown > 3000) v.Errors.Add(T("Val_CloseCountdown"));
            if (s.RestartPrompt && (s.RestartCountdown < 60 || s.RestartCountdown > 86400)) v.Errors.Add(T("Val_RestartCountdown"));
            if (s.MaxInstallMinutes < 0 || s.MaxInstallMinutes > LongestInstallMinutes) v.Errors.Add(T("Val_InstallTime"));
            if (s.MinimumFreeDiskMB < 0) v.Errors.Add(T("Val_FreeDisk"));
            if (s.UpdateOnly && !ScriptGenerator.KnowsInstalledCopies(s)) v.Errors.Add(T("Val_UpdateOnly"));
            // The time of Intune runs while the package waits for the applications to be closed.
            int wait = ScriptGenerator.IsSilent(s) || s.ProcessesToClose.Count == 0 ? 0 : (s.CloseAppsCountdown + 59) / 60;
            if (wait * 4 > InstallMinutes(s) * 3) v.Warnings.Add(T("Val_Warn_InstallTime", wait, InstallMinutes(s)));
            if (!string.IsNullOrWhiteSpace(s.LogoPath) && !File.Exists(s.LogoPath)) v.Errors.Add(T("Val_LogoMissing", s.LogoPath));
            if (!string.IsNullOrWhiteSpace(s.AppIconPath) && !File.Exists(s.AppIconPath)) v.Errors.Add(T("Val_IconMissing", s.AppIconPath));
            if (!string.IsNullOrWhiteSpace(s.AccentColor) && !Regex.IsMatch(s.AccentColor.Trim(), "^#?[0-9A-Fa-f]{6}$")) v.Errors.Add(T("Val_AccentColor"));
            if (!ScriptGenerator.IsCodeList(s.ExtraSuccessCodes)) v.Errors.Add(T("Val_SuccessCodes"));
            // PSAppDeployToolkit only shows the welcome dialog when there is something to tell: an open application that will be closed.
            if (!ScriptGenerator.IsSilent(s) && !string.IsNullOrWhiteSpace(s.WelcomeMessage) && s.ProcessesToClose.Count == 0) v.Warnings.Add(T("Val_Warn_WelcomeNotShown"));
            // Silent: the messages and the restart prompt typed for this package are never shown.
            if (ScriptGenerator.IsSilent(s) && (s.RestartPrompt || new[] { s.WelcomeMessage, s.ProgressMessage, s.CompletionMessage }.Any(m => !string.IsNullOrWhiteSpace(m))))
                v.Warnings.Add(T("Val_Warn_SilentHidesDialogs"));

            var extraNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in s.ExtraFiles)
            {
                if (!File.Exists(f) && !Directory.Exists(f)) { v.Errors.Add(T("Val_ExtraMissing", f)); continue; }
                string name = Path.GetFileName(f.TrimEnd('\\'));
                if (!extraNames.Add(name)) v.Errors.Add(T("Val_ExtraDuplicate", name));
            }
            if (s.InstallerType == "MSI" && !string.IsNullOrWhiteSpace(s.InstallArgs))
            {
                if (Regex.IsMatch(s.InstallArgs, @"(?i)(?:^|\s)(?:msiexec(?:\.exe)?|[/-](?:i|x|package|uninstall))(?:$|\s)"))
                    v.Errors.Add(T("Val_MsiFullCommand"));
                string instDir = hasInstaller ? Path.GetDirectoryName(Path.GetFullPath(s.InstallerPath)) : null;
                foreach (var mst in ScriptGenerator.SplitMsiTransforms(s.InstallArgs).RelativeTransforms)
                {
                    bool inFiles = s.IncludeInstallerFolder && instDir != null && File.Exists(Path.Combine(instDir, mst));
                    bool inSupport = extraNames.Contains(Path.GetFileName(mst));
                    if (!inFiles && !inSupport) v.Errors.Add(T("Val_MsiTransformMissing", mst));
                }
            }
            else if (s.InstallerType == "EXE" && hasInstaller && !string.IsNullOrWhiteSpace(s.InstallArgs))
            {
                string firstToken = CatalogService.Switches(s.InstallArgs).FirstOrDefault()?.Trim('"') ?? "";
                string instName = Path.GetFileName(s.InstallerPath);
                if (instName.Length > 0 && (string.Equals(firstToken, instName, StringComparison.OrdinalIgnoreCase)
                    || firstToken.EndsWith("\\" + instName, StringComparison.OrdinalIgnoreCase)))
                    v.Warnings.Add(T("Val_Warn_ExeNameInArgs", instName));
            }
            foreach (var a in s.Actions)
            {
                v.Errors.AddRange(ActionCatalog.Validate(a));
                v.Warnings.AddRange(ActionCatalog.Warnings(a, s.InstallBehavior == "User"));
                if (a.Type == "ImportRegFile" && s.InstallBehavior != "User" && WritesUserHive(ExtraFile(s, a.P("Source"))))
                    v.Warnings.Add(T("Val_Warn_ActionHkcu", $"HKEY_CURRENT_USER ({a.P("Source").Trim()})"));
                foreach (var reference in PackageFileReferences(a))
                {
                    string first = reference.Replace('/', '\\').TrimStart('.', '\\').Split('\\')[0];
                    if (first.Length == 0 || first.IndexOfAny(new[] { '*', '?' }) >= 0) continue;
                    if (!extraNames.Contains(first)) v.Errors.Add(T("Val_ActionFileMissing", a.TypeLabel, first));
                }
            }

            switch (s.DetectionMethod)
            {
                case "Registry":
                    if (Names.PatternLetters(s.DetectionNamePattern) < 2) v.Errors.Add(T("Val_DetName"));
                    break;
                case "ProductCode":
                    if (string.IsNullOrWhiteSpace(s.MsiProductCode)) v.Errors.Add(T("Val_DetCode"));
                    else if (s.MsiProductCode.IndexOfAny(new[] { '\\', '/', '*', '?' }) >= 0) v.Errors.Add(T("Val_DetCodeInvalid", s.MsiProductCode.Trim()));
                    break;
                case "File":
                    if (string.IsNullOrWhiteSpace(s.DetectionFilePath)) v.Errors.Add(T("Val_DetFile"));
                    else ValidateDetectionFileWarnings(s, v);
                    break;
                case "RegistryAndFile":
                    if (Names.PatternLetters(s.DetectionNamePattern) < 2) v.Errors.Add(T("Val_DetName"));
                    if (string.IsNullOrWhiteSpace(s.DetectionFilePath)) v.Errors.Add(T("Val_DetFile"));
                    else ValidateDetectionFileWarnings(s, v);
                    break;
                default: v.Errors.Add(T("Val_DetUnknown")); break;
            }
            if (s.DetectionCheckVersion && !Regex.IsMatch(s.DetectionVersion ?? "", @"\d")) v.Errors.Add(T("Val_DetVersion"));
            // Intune runs the detection rule before the package: when an older version already counts as "installed",
            // the package (and its removal of existing versions) never runs. A product code changes with the version.
            if (s.RemovePreviousVersions && !s.DetectionCheckVersion && s.DetectionMethod != "ProductCode") v.Warnings.Add(T("Val_Warn_DetectionHidesOldVersions"));
            // Without the package mark, a copy installed some other way (same name, same or newer version) already counts
            // as installed: Intune never runs this package on that device, so the removal never happens there.
            else if (s.RemovePreviousVersions && !s.DetectionRequireMark) v.Warnings.Add(T("Val_Warn_NoPackageMark"));
            // A newer version usually has another product code: the package keeps it, but the detection by the code of
            // this version does not find it, so Intune reports a failure at every check on that device.
            // With the upgrade code of the product the detection finds the newer version too (same family): nothing to warn.
            if (s.KeepNewerVersion && s.DetectionMethod == "ProductCode" && !ScriptGenerator.DetectsFamily(s)) v.Warnings.Add(T("Val_Warn_KeepNewerProductCode"));
            ValidateCompanions(s, v, hasInstaller);
            // The reinstall lives in the mark: without it, the option would change nothing.
            if (s.ForceReinstall && !s.DetectionRequireMark) v.Warnings.Add(T("Val_Warn_ReinstallNeedsMark"));
            return v;
        }

        /// <summary>
        /// Files the installer needs next to it (the external cabinets of an MSI): without them in the package the
        /// installation fails on the device with error 1311 or 2356, after everything looked right here.
        /// </summary>
        private static void ValidateCompanions(PackageSettings s, ValidationResult v, bool hasInstaller)
        {
            if (!hasInstaller || s.InstallerCompanions == null || s.InstallerCompanions.Count == 0) return;
            string folder = Path.GetDirectoryName(Path.GetFullPath(s.InstallerPath));
            var present = s.InstallerCompanions.Where(c => !string.IsNullOrWhiteSpace(c) && File.Exists(Path.Combine(folder, c))).ToList();
            var missing = s.InstallerCompanions.Where(c => !string.IsNullOrWhiteSpace(c) && !present.Contains(c)).ToList();
            if (missing.Count > 0) v.Warnings.Add(T("Val_Warn_CompanionMissing", string.Join(", ", missing)));
            if (present.Count > 0 && !s.IncludeInstallerFolder) v.Errors.Add(T("Val_CompanionNeedsFolder", string.Join(", ", present)));
        }

        private static void ValidateDetectionFileWarnings(PackageSettings s, ValidationResult v)
        {
            if (s.InstallBehavior != "User" && Regex.IsMatch(s.DetectionFilePath, "%(LOCALAPPDATA|APPDATA|USERPROFILE|TEMP|TMP|HOMEPATH)%", RegexOptions.IgnoreCase))
                v.Warnings.Add(T("Val_Warn_DetUserPath"));
            if (string.Equals(s.AppArch, "x86", StringComparison.OrdinalIgnoreCase) && Regex.IsMatch(s.DetectionFilePath.Trim(), @"^%ProgramFiles%\\", RegexOptions.IgnoreCase))
                v.Warnings.Add(T("Val_Warn_DetX86ProgramFiles"));
            else if (string.Equals(s.AppArch, "x64", StringComparison.OrdinalIgnoreCase) && Regex.IsMatch(s.DetectionFilePath.Trim(), @"^%ProgramFiles\(x86\)%\\", RegexOptions.IgnoreCase))
                v.Warnings.Add(T("Val_Warn_DetX64ProgramFilesX86"));
        }

        /// <summary>
        /// The folder of a package: "7-Zip_26.06". A long name is cut (application 40 characters, version 20): the folder
        /// sits in a path that may already be long (Documents moved into OneDrive), and the PSAppDeployToolkit template
        /// adds 95 characters under it, so "Microsoft_Visual_C++_2015-2022_Redistributable_(x64)_14.44.35211.0" took the
        /// paths of its package past the 260 characters IntuneWinAppUtil.exe accepts.
        /// </summary>
        public static string FolderName(PackageSettings s)
        {
            string name = Names.Safe($"{s.AppName}_{s.AppVersion}");
            if (name.Length <= 61) return name;
            string app = Names.Safe(s.AppName), version = Names.Safe(s.AppVersion);
            if (app.Length > 40) app = app[..40].TrimEnd('_', '.', '-', ' ');
            if (version.Length > 20) version = version[..20].TrimEnd('_', '.', '-', ' ');
            return Names.Safe($"{app}_{version}");
        }

        /// <summary>The file on this computer that an action names inside SupportFiles ("settings.reg", "folder\settings.reg"), or null.</summary>
        private static string ExtraFile(PackageSettings s, string reference)
        {
            var parts = (reference ?? "").Trim().Replace('/', '\\').TrimStart('.', '\\').Split('\\', 2);
            string extra = s.ExtraFiles.FirstOrDefault(f => string.Equals(Path.GetFileName(f.TrimEnd('\\')), parts[0], StringComparison.OrdinalIgnoreCase));
            return extra == null ? null : parts.Length > 1 ? Path.Combine(extra, parts[1]) : extra;
        }

        /// <summary>True for a .reg file with a key of HKEY_CURRENT_USER: imported by SYSTEM, it goes to the hive of SYSTEM.</summary>
        private static bool WritesUserHive(string file)
        {
            try { return file != null && File.Exists(file) && File.ReadLines(file).Any(l => Regex.IsMatch(l, @"^\s*\[-?HKEY_CURRENT_USER(\\|\])", RegexOptions.IgnoreCase)); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return false; }
        }

        private static IEnumerable<string> PackageFileReferences(PackageAction a)
        {
            switch (a.Type)
            {
                case "InstallDependency":
                case "CopyFile":
                case "ExtractArchive":
                case "CopyToUserProfiles":
                case "ImportRegFile":
                case "InstallCertificate":
                case "InstallFont":
                    if (!string.IsNullOrWhiteSpace(a.P("Source"))) yield return a.P("Source").Trim();
                    break;
                case "RunProgram":
                    if (a.P("Source") == "Package" && !string.IsNullOrWhiteSpace(a.P("FilePath"))) yield return a.P("FilePath").Trim();
                    break;
            }
        }

        /// <summary>True when <paramref name="dir"/> is <paramref name="root"/> or a folder below it.</summary>
        public static bool IsInside(string dir, string root)
        {
            if (string.IsNullOrWhiteSpace(dir) || string.IsNullOrWhiteSpace(root)) return false;
            string d = Path.GetFullPath(dir).TrimEnd('\\') + "\\", r = Path.GetFullPath(root).TrimEnd('\\') + "\\";
            return d.StartsWith(r, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// True for folders that hold unrelated files (Downloads, Desktop, a drive root...). "Include every file of the
        /// installer folder" must never be used there: the whole folder would end up inside the package.
        /// </summary>
        public static bool IsSharedFolder(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return true;
            string d = Path.GetFullPath(dir).TrimEnd('\\');
            if (d.Length == 2 && d[1] == ':') return true; // drive root
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var shared = new[]
            {
                profile,
                Path.Combine(profile, "Downloads"),
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Path.GetTempPath(),
                AppPaths.Downloads,
                AppPaths.Data,
            };
            return shared.Any(x => !string.IsNullOrEmpty(x) && string.Equals(Path.GetFullPath(x).TrimEnd('\\'), d, StringComparison.OrdinalIgnoreCase));
        }

        // ------------------------------------------------------------------ build

        private static readonly SemaphoreSlim BuildGate = new SemaphoreSlim(1, 1);

        public static async Task<BuildResult> BuildAsync(PackageSettings input, bool forceNative, CancellationToken ct, IProgress<BuildProgressInfo> progress = null)
        {
            // The package log and tool cache are process-wide. Capture inputs before waiting.
            var snapshot = input.Clone();
            using var work = LongWork.Begin(T("Work_Building", $"{input.AppName} {input.AppVersion}".Trim()));
            await BuildGate.WaitAsync(ct);
            try { return await BuildCoreAsync(snapshot, forceNative, ct, progress); }
            finally { BuildGate.Release(); }
        }

        private static async Task<BuildResult> BuildCoreAsync(PackageSettings input, bool forceNative, CancellationToken ct, IProgress<BuildProgressInfo> progress)
        {
            var s = input.Clone();
            Migrate(s);
            if (string.IsNullOrWhiteSpace(s.DetectionNamePattern)) s.DetectionNamePattern = s.UninstallPattern;
            // A reinstall asked without a round (a project edited by hand): the round starts with this package.
            if (s.ForceReinstall && string.IsNullOrWhiteSpace(s.ReinstallRound)) s.ReinstallRound = ScriptGenerator.NewReinstallRound();
            var check = Validate(s);
            foreach (var w in check.Warnings) Log.Warn(w);
            if (!check.IsValid) throw new InvalidOperationException(T("Err_FixBeforeBuild") + "\n• " + string.Join("\n• ", check.Errors));
            if (ScriptGenerator.ExeMsiCode(s) is string msiCode) Log.Info(T("Log_UninstallByCode", msiCode));

            string outRoot = string.IsNullOrWhiteSpace(s.OutputRoot) ? ConfigStore.Current.OutputFolder : s.OutputRoot;
            var bp = PlanProgress(s, outRoot, forceNative, progress);
            var sw = Stopwatch.StartNew();
            Log.Step(T("Log_BuildStart", s.AppName, s.AppVersion));
            RequireSpace(s, outRoot);
            if (ScriptGenerator.Reinstalls(s)) Log.Info(T("Log_ReinstallRound", ScriptGenerator.RoundLabel(s.ReinstallRound)));
            Log.Step(T("Log_CheckingPsadt"));
            bp.Begin("psadt", T("Log_CheckingPsadt"));
            // Checked again before every build: the copy in the tools folder could have been changed since it was installed
            // (a copy that fails is installed again from the official release).
            string template = await ToolsService.EnsureVerifiedPsadtAsync(ct);
            string psadtVersion = Path.GetFileName(template);
            Log.Ok($"{AppInfo.PsadtName} {psadtVersion}");

            Directory.CreateDirectory(outRoot);
            string name = FolderName(s);
            using var reservation = PackageDirectory.Reserve(outRoot, name);
            string pkgRoot = reservation.Folder;
            string srcDir = Path.Combine(pkgRoot, PackageLayout.PackageDir);
            string intuneDir = Path.Combine(pkgRoot, PackageLayout.IntuneDir);
            Directory.CreateDirectory(srcDir);
            Directory.CreateDirectory(intuneDir);
            Log.PackageLogFile = Path.Combine(pkgRoot, PackageLayout.BuildLog);
            try
            {
                Log.Info(T("Log_PackageFolder", pkgRoot));

                Log.Step(T("Log_CopyingTemplate"));
                bp.Begin("template", T("Log_CopyingTemplate"));
                long templateBytes = BuildProgress.FolderSize(template);
                await Task.Run(() => CopyDirectory(template, srcDir, bp.Bytes(templateBytes), ct), ct);
                foreach (var ph in new[] { @"Files\Add Setup Files Here.txt", @"SupportFiles\Add Supporting Files Here.txt" })
                {
                    var p = Path.Combine(srcDir, ph);
                    if (File.Exists(p)) File.Delete(p);
                }
                string filesDir = Path.Combine(srcDir, "Files");
                string supportDir = Path.Combine(srcDir, "SupportFiles");
                Directory.CreateDirectory(filesDir);
                Directory.CreateDirectory(supportDir);

                Log.Step(T("Log_CopyingInstaller"));
                bp.Begin("installer", T("Log_CopyingInstaller"));
                var inst = new FileInfo(s.InstallerPath);
                if (s.IncludeInstallerFolder) await Task.Run(() => CopyInstallerFolder(inst, filesDir, outRoot, ct, bp), ct);
                else await Task.Run(() => BuildProgress.CopyFile(inst.FullName, Path.Combine(filesDir, inst.Name), bp.Bytes(inst.Length), ct), ct);
                // A package without its installer would only fail on the devices.
                if (!File.Exists(Path.Combine(filesDir, inst.Name))) throw new InvalidOperationException(T("Val_Installer"));

                if (s.ExtraFiles.Count > 0)
                {
                    Log.Step(T("Log_CopyingExtras", s.ExtraFiles.Count));
                    bp.Begin("extras", T("Log_CopyingExtras", s.ExtraFiles.Count));
                    var extraBytes = bp.Bytes(ExtraBytes(s));
                    await Task.Run(() =>
                    {
                        foreach (var f in s.ExtraFiles)
                        {
                            ct.ThrowIfCancellationRequested();
                            if (File.Exists(f)) BuildProgress.CopyFile(f, Path.Combine(supportDir, Path.GetFileName(f)), extraBytes, ct);
                            else if (Directory.Exists(f)) CopyDirectory(f, Path.Combine(supportDir, Path.GetFileName(f.TrimEnd('\\'))), extraBytes, ct);
                        }
                    }, ct);
                }

                Log.Step(T("Log_GeneratingScript"));
                bp.Begin("script", T("Log_GeneratingScript"));
                var (tpl, _) = TextFiles.Read(Path.Combine(template, "Invoke-AppDeployToolkit.ps1"));
                string scriptPath = Path.Combine(srcDir, "Invoke-AppDeployToolkit.ps1");
                TextFiles.Write(scriptPath, ScriptGenerator.DeployScript(tpl, s, inst.Name), true);
                var errors = await Task.Run(() => PowerShellValidator.Validate(scriptPath), ct);
                if (errors.Length > 0) throw new InvalidDataException(T("Err_ScriptSyntax") + "\n" + string.Join("\n", errors.Take(5)));
                Log.Ok(T("Log_ScriptOk", s.Actions.Count));

                // The script that removes the copies installed for one user: the package starts it as the user.
                string userCleanupPath = null;
                if (ScriptGenerator.RemovesUserCopies(s))
                {
                    userCleanupPath = Path.Combine(supportDir, ScriptGenerator.UserCleanupFile);
                    File.WriteAllText(userCleanupPath, ScriptGenerator.UserCleanupScript(s), Encoding.ASCII);
                    var cleanupErrors = await Task.Run(() => PowerShellValidator.Validate(userCleanupPath), ct);
                    if (cleanupErrors.Length > 0) throw new InvalidDataException(T("Err_ScriptSyntax") + "\n" + string.Join("\n", cleanupErrors.Take(5)));
                    Log.Info(T("Log_UserCleanupScript", ScriptGenerator.UserCleanupFile));
                }

                Log.Step(T("Log_ApplyingBranding"));
                bp.Begin("branding", T("Log_ApplyingBranding"));
                ScriptGenerator.UpdateConfig(Path.Combine(srcDir, "Config", "config.psd1"), s);
                int n = ScriptGenerator.UpdateStrings(Path.Combine(srcDir, "Strings"), s);
                if (n > 0) Log.Info(T("Log_WelcomeApplied", n));
                string assets = Path.Combine(srcDir, "Assets");
                Directory.CreateDirectory(assets);

                // Application icon for Intune and the Company Portal: always written, nothing to download separately.
                string icon = Path.Combine(intuneDir, PackageLayout.AppIcon);
                string iconSource = ImageTools.SaveAppIcon(s.AppIconPath, inst.FullName, s.AppName, s.CatalogId, icon, s.UninstallPattern);
                Log.Info(iconSource switch
                {
                    ImageTools.IconCustom => T("Log_AppIconCustom"),
                    ImageTools.IconInstaller => T("Log_AppIconInstaller"),
                    ImageTools.IconInstalled => T("Log_AppIconInstalled"),
                    _ => T("Log_AppIconGenerated")
                });

                string logoPng = null;
                if (!string.IsNullOrWhiteSpace(s.LogoPath))
                {
                    logoPng = Path.Combine(assets, "AppIcon.png");
                    ImageTools.SaveLogoPng(s.LogoPath, logoPng, 256);
                    Log.Ok(T("Log_LogoApplied"));
                }
                else if (iconSource != ImageTools.IconGenerated)
                {
                    // No company logo: the dialogs show the application's own icon instead of the toolkit's.
                    File.Copy(icon, Path.Combine(assets, "AppIcon.png"), true);
                }
                if (!string.IsNullOrWhiteSpace(s.LogoPath) || !string.IsNullOrWhiteSpace(s.CompanyName))
                    ImageTools.SaveBanner(logoPng ?? Path.Combine(assets, "AppIcon.png"), s.CompanyName, s.AccentColor, Path.Combine(assets, "Banner.Classic.png"));

                Log.Step(T("Log_GeneratingDetection"));
                bp.Begin("detection", T("Log_GeneratingDetection"));
                string detPath = Path.Combine(intuneDir, PackageLayout.DetectionPrefix + name + ".ps1");
                File.WriteAllText(detPath, ScriptGenerator.DetectionScript(s), Encoding.ASCII);
                var detErr = await Task.Run(() => PowerShellValidator.Validate(detPath), ct);
                if (detErr.Length > 0) throw new InvalidDataException(T("Err_DetectionSyntax", detErr[0]));
                Log.Ok(T("Log_DetectionOk", Path.GetFileName(detPath)));
                string reqPath = null;
                if (s.UpdateOnly)
                {
                    reqPath = Path.Combine(intuneDir, PackageLayout.RequirementPrefix + name + ".ps1");
                    File.WriteAllText(reqPath, ScriptGenerator.RequirementScript(s), Encoding.ASCII);
                    var reqErrors = await Task.Run(() => PowerShellValidator.Validate(reqPath), ct);
                    if (reqErrors.Length > 0) throw new InvalidDataException(T("Err_ScriptSyntax") + "\n" + string.Join("\n", reqErrors.Take(5)));
                    Log.Ok(T("Log_RequirementOk", Path.GetFileName(reqPath)));
                }

                // The scripts that run on the devices are signed before they are sealed in the .intunewin.
                if (s.SignScripts) await SignDeviceScriptsAsync(new[] { scriptPath, detPath, reqPath, userCleanupPath }.Where(f => f != null), check.Warnings, ct);

                Log.Step(T("Log_CreatingIntuneWin"));
                bp.Begin("intunewin", T("Log_CreatingIntuneWin"));
                string iwPath = Path.Combine(intuneDir, name + ".intunewin");
                string tool = await IntuneWinBuilder.BuildAsync(srcDir, iwPath, forceNative, ct, bp.Report);
                bp.Begin("validate", T("Log_CheckingIntuneWin"));
                var val = await Task.Run(() => IntuneWinBuilder.Validate(iwPath, bp.Report, ct), ct);
                if (!val.Valid) throw new InvalidDataException(T("Err_IntuneWinInvalid"));
                long size = new FileInfo(iwPath).Length;
                bp.Begin("hash", T("Log_CheckingIntuneWin"));
                string sha = await Task.Run(() => Hashing.Sha256File(iwPath, bp.Report, ct), ct);
                Log.Ok(T("Log_IntuneWinOk", (size / 1024d / 1024d).ToString("N1", Culture()), val.FileCount, tool));
                bp.Begin("finish", T("Log_Finishing"));

                var cmds = ScriptGenerator.Commands(s);
                var result = new BuildResult
                {
                    PackageFolder = pkgRoot,
                    PsadtFolder = srcDir,
                    IntuneFolder = intuneDir,
                    IntuneWinFile = iwPath,
                    IntuneWinTool = tool,
                    IntuneWinSize = size,
                    Sha256 = sha,
                    DetectionScript = detPath,
                    RequirementScript = reqPath,
                    AppIcon = icon,
                    InstallCommand = cmds.Install,
                    UninstallCommand = cmds.Uninstall,
                    PsadtVersion = psadtVersion,
                    ProjectFile = Path.Combine(pkgRoot, PackageLayout.ProjectFile),
                    Warnings = check.Warnings
                };
                WriteCompanions(s, result);
                var (html, txt) = SummaryWriter.Write(s, result, intuneDir);
                result.SummaryHtml = html;
                result.SummaryTxt = txt;
                Json.Save(result.ProjectFile, s);
                PackageRevision.Save(pkgRoot, s);
                Log.Ok(T("Log_BuildDone", sw.Elapsed.TotalSeconds.ToString("N0", Culture())));
                bp.Complete(T("Ed_Done"));
                return result;
            }
            catch (Exception ex)
            {
                Log.Error(ex is OperationCanceledException ? T("Log_BuildCancelled") : T("Log_BuildFailed"));
                Log.PackageLogFile = null;
                // The folder was created by this run and is incomplete: remove it (the application log keeps every entry).
                try { Directory.Delete(pkgRoot, true); } catch { }
                throw;
            }
            finally { Log.PackageLogFile = null; }
        }

        private static CultureInfo Culture() => Localization.Loc.Instance.Culture;

        /// <summary>intune-app.json, Publish-ToIntune.ps1 and the Windows Sandbox test script.</summary>
        private static void WriteCompanions(PackageSettings s, BuildResult r)
        {
            string desc = !string.IsNullOrWhiteSpace(s.Description) ? s.Description : $"{s.AppName} {s.AppVersion}".Trim();
            var extraCodes = ScriptGenerator.SuccessCodes(s).Where(c => c is not (0 or 1707 or 3010 or 1641 or 1618)).ToList();
            var meta = new IntuneAppMetadata
            {
                Generator = $"{AppInfo.Name} {AppInfo.Version}",
                GeneratedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                PsadtVersion = r.PsadtVersion,
                DisplayName = s.AppName.Trim(),
                Description = desc,
                Publisher = string.IsNullOrWhiteSpace(s.AppVendor) ? s.AppName : s.AppVendor,
                AppVersion = s.AppVersion,
                InformationUrl = s.Homepage ?? "",
                PrivacyInformationUrl = s.PrivacyUrl ?? "",
                Developer = string.IsNullOrWhiteSpace(s.Developer) ? s.AppVendor : s.Developer,
                Owner = string.IsNullOrWhiteSpace(s.Owner) ? s.CompanyName : s.Owner,
                // The second line names the package mark: the publication finds by it another app of the same product.
                Notes = $"Packaged with {AppInfo.Name} {AppInfo.Version} ({AppInfo.PsadtName} {r.PsadtVersion})\n{ScriptGenerator.MarkNote(s)}",
                IntuneWinFile = Path.GetFileName(r.IntuneWinFile),
                IntuneWinSha256 = r.Sha256,
                DetectionScript = Path.GetFileName(r.DetectionScript),
                RequirementScript = r.RequirementScript == null ? null : Path.GetFileName(r.RequirementScript),
                MaximumInstallationTimeInMinutes = InstallMinutes(s),
                MinimumFreeDiskSpaceInMB = s.MinimumFreeDiskMB,
                Icon = r.AppIcon != null ? Path.GetFileName(r.AppIcon) : "",
                InstallCommandLine = r.InstallCommand,
                UninstallCommandLine = r.UninstallCommand,
                InstallExperience = s.InstallBehavior == "User" ? "user" : "system",
                RestartBehavior = RestartBehavior(s),
                Notifications = IntuneNotifications(s),
                Architecture = IntuneArchitecture(s),
                MinimumSupportedWindowsRelease = string.IsNullOrEmpty(s.MinimumOs) ? MinimumOsOptions[0] : s.MinimumOs,
                ExtraSuccessCodes = extraCodes.Count > 0 ? extraCodes : null,
            };
            r.MetadataFile = Path.Combine(r.IntuneFolder, PackageLayout.MetadataFile);
            File.WriteAllText(r.MetadataFile, JsonSerializer.Serialize(meta, MetadataJson), TextFiles.Utf8NoBom);

            r.PublishScript = Path.Combine(r.IntuneFolder, PackageLayout.PublishScript);
            File.WriteAllText(r.PublishScript, CompanionScript(PackageLayout.PublishScript), Encoding.ASCII);

            string sandboxDir = Path.Combine(r.PackageFolder, PackageLayout.SandboxDir);
            Directory.CreateDirectory(sandboxDir);
            File.WriteAllText(Path.Combine(sandboxDir, PackageLayout.SandboxScript), CompanionScript(PackageLayout.SandboxScript), Encoding.ASCII);
        }

        /// <summary>
        /// Signs the scripts that run on the devices with the certificate chosen in Settings > Components. What could not be
        /// signed (no certificate chosen, certificate gone, PowerShell error) is a warning of the build: the package still
        /// works on devices that run unsigned scripts.
        /// </summary>
        private static async Task SignDeviceScriptsAsync(IEnumerable<string> scripts, List<string> warnings, CancellationToken ct)
        {
            if (!OperatingSystem.IsWindows()) return;
            string thumbprint = AppCertificate.Normalize(ConfigStore.Current.SigningCertThumbprint);
            string tsa = ConfigStore.Current.SigningUseTimestamp ? ConfigStore.Current.SigningTimestampUrl : "";
            string warning = thumbprint.Length == 0 ? T("Log_ScriptSignNoCert") : null;
            var done = new List<(string, PackageSigner.Result)>();
            foreach (string script in thumbprint.Length == 0 ? Enumerable.Empty<string>() : scripts)
            {
                var signed = await Task.Run(() => PackageSigner.SignScriptFile(script, thumbprint, tsa), ct);
                if (signed.Ok)
                {
                    Log.Ok(T("Log_ScriptSigned", Path.GetFileName(script), signed.Signer));
                    done.Add((Path.GetFileName(script), signed));
                    continue;
                }
                warning = T("Log_ScriptSignFailed", Path.GetFileName(script) + ": " + signed.Error);
                break;
            }
            warning ??= SignatureWarning(done, tsa);
            if (warning == null) return;
            Log.Warn(warning);
            warnings.Add(warning);
        }

        /// <summary>
        /// The warning for scripts signed without the timestamp that was asked for, or null: the devices stop accepting them
        /// when the certificate expires, long after the package was generated.
        /// </summary>
        internal static string SignatureWarning(IEnumerable<(string Script, PackageSigner.Result Result)> signed, string server)
        {
            var without = signed.Where(s => s.Result.ValidUntil != null).ToList();
            return without.Count == 0 ? null
                : T("Log_ScriptSignNoTimestamp", string.Join(", ", without.Select(s => s.Script)), server,
                    without[0].Result.ValidUntil.Value.ToString("d", Culture()));
        }

        /// <summary>Embedded companion script with the product name and repository of this build (forks get their own links).</summary>
        public static string CompanionScript(string resourceName) => Rebrand(EmbeddedText(resourceName));

        /// <summary>
        /// The companion script with the name and repository of this build (forks). Releases carry the scripts signed: the
        /// text is then written byte for byte, so the signature stays valid; when a fork changes the text, the signature
        /// block (now invalid) is removed instead of being left behind.
        /// </summary>
        public static string Rebrand(string script)
        {
            string text = script.Replace("https://github.com/sesantanajr/J365-IntunePSApp", AppInfo.RepoUrl).Replace("J365 IntunePSApp", AppInfo.Name);
            if (text == script) return script;
            int begin = text.IndexOf("# SIG # Begin signature block", StringComparison.Ordinal);
            return begin < 0 ? text : text.Substring(0, begin).TrimEnd() + Environment.NewLine;
        }

        public static string EmbeddedText(string resourceName)
        {
            using var st = typeof(PackageBuilder).Assembly.GetManifestResourceStream(resourceName)
                           ?? throw new InvalidOperationException("Missing embedded resource: " + resourceName);
            using var reader = new StreamReader(st, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        /// <summary>
        /// The steps of a build and what each one weighs (estimated seconds, from the sizes): copies go at disk speed,
        /// the compression of IntuneWinAppUtil is the slow part, the checks read the package once more.
        /// </summary>
        private static BuildProgress PlanProgress(PackageSettings s, string outRoot, bool forceNative, IProgress<BuildProgressInfo> progress)
        {
            long installer = 0, extras = 0, template = 12L * 1024 * 1024;
            try
            {
                var inst = new FileInfo(s.InstallerPath);
                installer = s.IncludeInstallerFolder ? InstallerFolderFiles(inst, outRoot).Sum(f => new FileInfo(f).Length) : inst.Length;
                extras = ExtraBytes(s);
                if (ToolsService.LocalPsadt() is string local) template = BuildProgress.FolderSize(local);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            long content = template + installer + extras;
            bool iwau = !forceNative && ToolsService.HasIntuneWinAppUtil;
            return new BuildProgress(progress, new (string, double)[]
            {
                ("psadt", 1.0),
                ("template", BuildProgress.Seconds(template, 120) + 0.3),
                ("installer", BuildProgress.Seconds(installer, 150) + 0.1),
                ("extras", extras > 0 ? BuildProgress.Seconds(extras, 150) + 0.1 : 0),
                ("script", 1.5),
                ("branding", 0.8),
                ("detection", 1.2),
                ("intunewin", BuildProgress.Seconds(content, iwau ? 15 : 45) + 0.5),
                ("validate", BuildProgress.Seconds(content, 150) + 0.2),
                ("hash", BuildProgress.Seconds(content, 500)),
                ("finish", 0.3)
            });
        }

        /// <summary>
        /// Says before anything is copied that the package does not fit on the disk. It took minutes, twice (IntuneWinAppUtil,
        /// then the built-in packager), and the whole disk to find out.
        /// </summary>
        private static void RequireSpace(PackageSettings s, string outRoot)
        {
            long content;
            try
            {
                var inst = new FileInfo(s.InstallerPath);
                var files = s.IncludeInstallerFolder ? InstallerFolderFiles(inst, outRoot) : new List<string> { inst.FullName };
                foreach (var f in s.ExtraFiles)
                    if (File.Exists(f)) files.Add(f);
                    else if (Directory.Exists(f)) files.AddRange(Directory.GetFiles(f, "*", SearchOption.AllDirectories));
                content = IntuneWinBuilder.DenseBytes(files);
            }
            // A file that cannot be read says so when it is copied.
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return; }
            DiskSpace.RequireForPackage(AppPaths.Temp, outRoot, content);
        }

        private static long ExtraBytes(PackageSettings s) => s.ExtraFiles.Sum(f =>
            File.Exists(f) ? new FileInfo(f).Length : Directory.Exists(f) ? BuildProgress.FolderSize(f) : 0);

        /// <summary>The files of the installer's folder, without the output folder when it is inside it.</summary>
        private static List<string> InstallerFolderFiles(FileInfo inst, string outRoot)
        {
            string outFull = Path.GetFullPath(outRoot).TrimEnd('\\') + "\\";
            return Directory.GetFiles(inst.DirectoryName, "*", SearchOption.AllDirectories)
                .Where(f => !f.StartsWith(outFull, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        private static void CopyInstallerFolder(FileInfo inst, string filesDir, string outRoot, CancellationToken ct, BuildProgress bp)
        {
            var files = InstallerFolderFiles(inst, outRoot);
            long total = files.Sum(f => new FileInfo(f).Length);
            if (files.Count > 2000 || total > 2L * 1024 * 1024 * 1024)
                Log.Warn(T("Log_InstallerFolderLarge", files.Count, (total / 1024d / 1024d / 1024d).ToString("N1", Culture())));
            var bytes = bp?.Bytes(total);
            foreach (var f in files)
            {
                ct.ThrowIfCancellationRequested();
                BuildProgress.CopyFile(f, Path.Combine(filesDir, Path.GetRelativePath(inst.DirectoryName, f)), bytes, ct);
            }
        }

        private static void CopyDirectory(string src, string dest, Action<long> bytes = null, CancellationToken ct = default)
        {
            Directory.CreateDirectory(dest);
            foreach (var d in Directory.GetDirectories(src, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(dest, Path.GetRelativePath(src, d)));
            foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
            {
                ct.ThrowIfCancellationRequested();
                BuildProgress.CopyFile(f, Path.Combine(dest, Path.GetRelativePath(src, f)), bytes, ct);
            }
        }

        // ------------------------------------------------------------------ history

        /// <summary>
        /// The packages of an output folder, the most recent first. A package whose project cannot be read is listed with the
        /// reason instead of disappearing. Several are read at a time: on a share each one costs a few round trips.
        /// A folder that does not exist yet has no packages; one that cannot be reached (the drive disconnected, the server
        /// off, the access removed) is an error, never an empty list.
        /// </summary>
        public static List<PackageHistoryItem> History(string outputRoot, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(outputRoot)) return new List<PackageHistoryItem>();
            try { File.GetAttributes(outputRoot); }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                if (Directory.Exists(Path.GetPathRoot(Path.GetFullPath(outputRoot)))) return new List<PackageHistoryItem>();
                throw new DirectoryNotFoundException(T("Err_OutputUnreachable", outputRoot));
            }
            catch (IOException ex) { throw new IOException(T("Err_OutputUnreachable", outputRoot) + " " + ex.Message, ex); }
            var items = Directory.EnumerateDirectories(outputRoot).AsParallel().WithCancellation(ct).WithDegreeOfParallelism(8)
                .Select(HistoryItem).Where(i => i != null).ToList();
            // The same application packaged again: only its newest package offers the update.
            foreach (var same in items.Where(i => !string.IsNullOrEmpty(i.CatalogId))
                .GroupBy(i => $"{i.CatalogId}|{i.AppName}|{i.Architecture}|{i.InstallBehavior}", StringComparer.OrdinalIgnoreCase))
            {
                var ordered = same.OrderByDescending(i => VersionUtil.Key(i.PackagedVersion), StringComparer.Ordinal).ThenByDescending(i => i.Date).ToList();
                foreach (var older in ordered.Skip(1)) older.NewerPackage = ordered[0].AppVersion;
                // Never published, and no update says where it came from (made in the editor, or before 3.2): the app is the one
                // of the other versions here.
                var known = ordered.FirstOrDefault(i => i.Origin != null)?.Origin;
                foreach (var i in ordered) i.Origin ??= known;
            }
            return items.OrderByDescending(i => i.Date).ToList();
        }

        private static PackageHistoryItem HistoryItem(string dir)
        {
            string proj = null;
            try
            {
                proj = PackageLayout.FindProject(dir);
                if (proj == null) return null;
                var s = ReadProject(proj);
                string intune = Path.Combine(dir, PackageLayout.IntuneDir);
                var published = IntunePublisher.LastPublished(intune);
                var origin = IntunePublisher.ReadOrigin(intune);
                return new PackageHistoryItem
                {
                    Folder = dir,
                    ProjectFile = proj,
                    AppName = s.AppName,
                    AppVersion = s.AppVersion,
                    PackagedVersion = PackagedVersion(s),
                    Architecture = s.AppArch ?? "",
                    InstallerType = s.InstallerType ?? "",
                    InstallBehavior = s.InstallBehavior ?? "",
                    Vendor = s.AppVendor,
                    CatalogId = s.CatalogId,
                    Date = File.GetLastWriteTime(proj),
                    IntuneWin = PackageLayout.FindIntuneWin(dir),
                    SummaryHtml = PackageLayout.FindInstructions(dir),
                    Icon = PackageLayout.FindIcon(dir),
                    LatestVersion = NewerCatalogVersion(s),
                    Publication = published,
                    Origin = published ?? origin.Published,
                    AwaitsPublication = published == null && origin.Publish
                };
            }
            catch (Exception ex)
            {
                DateTime date = DateTime.MinValue;
                try { date = File.GetLastWriteTime(proj ?? dir); } catch { }
                return new PackageHistoryItem { Folder = dir, ProjectFile = proj, AppName = Path.GetFileName(dir), AppVersion = "", Date = date, Problem = ex.Message };
            }
        }

        /// <summary>The version of the application a project packages, as the database writes it when it came from there.</summary>
        public static string PackagedVersion(PackageSettings s) => !string.IsNullOrEmpty(s.CatalogVersion) ? s.CatalogVersion : s.AppVersion ?? "";

        /// <summary>Version available in the application database when it is newer than the packaged one; otherwise null.</summary>
        public static string NewerCatalogVersion(PackageSettings s)
        {
            var app = CatalogService.Instance.ById(s.CatalogId);
            if (app == null || string.IsNullOrEmpty(app.Version)) return null;
            string packaged = PackagedVersion(s);
            if (string.IsNullOrEmpty(packaged)) return null;
            return VersionUtil.Compare(app.Version, packaged) > 0 ? app.Version : null;
        }

        /// <summary>Rebuilds the result of a previous build from its folder (used when a project is reopened).</summary>
        public static BuildResult TryLoadResult(string projectFile, PackageSettings s)
        {
            try
            {
                string dir = Path.GetDirectoryName(projectFile);
                if (!PackageRevision.Matches(dir, s)) return null;
                string iw = PackageLayout.FindIntuneWin(dir);
                string pkg = PackageLayout.FindPackageDir(dir);
                if (iw == null || pkg == null) return null;
                var cmds = ScriptGenerator.Commands(s);
                string intune = Path.Combine(dir, PackageLayout.IntuneDir);
                string meta = Path.Combine(intune, PackageLayout.MetadataFile);
                string publish = Path.Combine(intune, PackageLayout.PublishScript);
                string txt = Path.Combine(intune, PackageLayout.InstructionsTxt);
                IntuneAppMetadata savedMeta = null;
                if (File.Exists(meta)) { try { savedMeta = JsonSerializer.Deserialize<IntuneAppMetadata>(File.ReadAllText(meta, Encoding.UTF8), Json.Options); } catch { } }
                return new BuildResult
                {
                    PackageFolder = dir,
                    PsadtFolder = pkg,
                    IntuneFolder = intune,
                    IntuneWinFile = iw,
                    IntuneWinSize = new FileInfo(iw).Length,
                    Sha256 = savedMeta?.IntuneWinSha256,
                    PsadtVersion = savedMeta?.PsadtVersion,
                    DetectionScript = PackageLayout.FindDetection(dir),
                    RequirementScript = PackageLayout.FindRequirement(dir),
                    AppIcon = PackageLayout.FindIcon(dir),
                    InstallCommand = cmds.Install,
                    UninstallCommand = cmds.Uninstall,
                    SummaryHtml = PackageLayout.FindInstructions(dir),
                    SummaryTxt = File.Exists(txt) ? txt : null,
                    MetadataFile = File.Exists(meta) ? meta : null,
                    PublishScript = File.Exists(publish) ? publish : null,
                    ProjectFile = projectFile
                };
            }
            catch { return null; }
        }

        // ------------------------------------------------------------------ local tests

        /// <summary>
        /// Runs the detection script on this computer. <c>NoMark</c>: the application is installed here, but not by this
        /// package (the package mark is missing or older) - Intune would run the package on a device like this one.
        /// </summary>
        public static (bool Detected, bool NoMark, string Output) TestDetection(PackageSettings s)
        {
            var (exitCode, output) = RunDeviceScript(ScriptGenerator.DetectionScript(s));
            bool detected = exitCode == 0 && output.Length > 0;
            return (detected, !detected && output.StartsWith(ScriptGenerator.NoMarkPrefix, StringComparison.Ordinal), output);
        }

        /// <summary>Runs the requirement of a package that only updates: true when this computer has some version of the application.</summary>
        public static bool MeetsRequirement(PackageSettings s) => RunDeviceScript(ScriptGenerator.RequirementScript(s)).Output == ScriptGenerator.RequirementMet;

        /// <summary>Runs on this computer a script the package gives to Intune. A run that took too long has no output and no exit code.</summary>
        private static (int? ExitCode, string Output) RunDeviceScript(string text)
        {
            PowerShellPolicy.EnsureFullLanguage();
            string tmp = Path.Combine(AppPaths.Temp, $"device_{Guid.NewGuid():N}.ps1");
            File.WriteAllText(tmp, text, Encoding.ASCII);
            try
            {
                // Our own freshly generated script: the execution policy is bypassed for this single process only.
                var run = ToolsService.RunPowerShell(ToolsService.PowerShellStartInfo($"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{tmp}\""));
                return run.TimedOut ? (null, "") : (run.ExitCode, run.Output.Trim());
            }
            finally { try { File.Delete(tmp); } catch { } }
        }

        /// <summary>Runs the package on this computer (elevated for system context, standard user for per-user packages) with the dialogs visible.</summary>
        public static void RunLocalTest(string psadtFolder, string deploymentType, bool userContext = false)
        {
            PowerShellPolicy.EnsureFullLanguage();
            var psi = new ProcessStartInfo(Path.Combine(psadtFolder, "Invoke-AppDeployToolkit.exe"), $"-DeploymentType {deploymentType} -DeployMode Interactive")
            {
                UseShellExecute = true,
                WorkingDirectory = psadtFolder
            };
            if (!userContext) psi.Verb = "runas";
            Process.Start(psi);
        }
    }
}
