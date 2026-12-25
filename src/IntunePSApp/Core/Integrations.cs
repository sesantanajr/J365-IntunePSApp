using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    public enum SandboxState
    {
        /// <summary>The feature is enabled and no sandbox is open.</summary>
        Ready,
        /// <summary>A sandbox is already open (Windows allows a single instance).</summary>
        Running,
        /// <summary>This edition of Windows has the feature, but it is turned off.</summary>
        NotEnabled,
        /// <summary>Windows Home or Windows Server: the feature does not exist.</summary>
        NotSupported
    }

    /// <summary>One run recorded by Sandbox-Test.ps1 (install or uninstall followed by the detection rule).</summary>
    public class SandboxStep
    {
        public string Step { get; set; }
        public bool Passed { get; set; }
        public int? ExitCode { get; set; }
        public bool Detected { get; set; }
        /// <summary>The rule answered "installed" before anything was installed: it finds something else, and Intune would never run the package.</summary>
        public bool DetectedBefore { get; set; }
        public int Seconds { get; set; }
    }

    /// <summary>Sandbox\Results\result.json, written inside the sandbox through a writable mapped folder.</summary>
    public class SandboxResult
    {
        public string App { get; set; }
        public bool Passed { get; set; }
        public string LastStep { get; set; }
        public bool LastPassed { get; set; }
        public string UpdatedUtc { get; set; }
        public List<SandboxStep> Steps { get; set; } = new List<SandboxStep>();

        public SandboxStep Last => Steps != null && Steps.Count > 0 ? Steps[^1] : null;
    }

    /// <summary>
    /// Windows Sandbox integration: a disposable Windows where the package can be installed for real
    /// without touching the packaging computer.
    /// </summary>
    public static class SandboxService
    {
        /// <summary>Name of the optional Windows feature ("Windows Sandbox" / "Área Restrita do Windows").</summary>
        public const string FeatureName = "Containers-DisposableClientVM";

        private const string SandboxRoot = @"C:\J365Package";
        private const string SandboxResultsRoot = @"C:\J365Results";
        private const string ResultsDirName = "Results";
        private const string ResultFileName = "result.json";

        // Processes that only exist while a sandbox is open: the window of the classic sandbox (Client), the window and the
        // virtual machine of the current one (RemoteSession, vmmemWindowsSandbox). WindowsSandboxServer is not in the list:
        // it is a background service started by the "wsb" command line and stays up with no sandbox open.
        private static readonly string[] ProcessNames = { "WindowsSandbox", "WindowsSandboxClient", "WindowsSandboxRemoteSession", "vmmemWindowsSandbox" };

        private static string System32 => Environment.GetFolderPath(Environment.SpecialFolder.System);

        public static string SandboxExe => Path.Combine(System32, "WindowsSandbox.exe");

        /// <summary>True when the optional Windows feature "Windows Sandbox" is enabled on this computer.</summary>
        public static bool IsAvailable => File.Exists(SandboxExe);

        /// <summary>True while a sandbox is open: starting a second one fails with a Windows error.</summary>
        public static bool IsRunning
        {
            get
            {
                foreach (var name in ProcessNames)
                {
                    Process[] found;
                    try { found = Process.GetProcessesByName(name); } catch { continue; }
                    foreach (var p in found) p.Dispose();
                    if (found.Length > 0) return true;
                }
                return false;
            }
        }

        public static SandboxState State
            => IsAvailable ? (IsRunning ? SandboxState.Running : SandboxState.Ready)
             : IsSupportedEdition(WindowsEdition, WindowsInstallationType) ? SandboxState.NotEnabled : SandboxState.NotSupported;

        private static string CurrentVersionValue(string name)
        {
            try
            {
                using var key = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64)
                    .OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                return key?.GetValue(name) as string ?? "";
            }
            catch { return ""; }
        }

        public static string WindowsEdition => CurrentVersionValue("EditionID");
        private static string WindowsInstallationType => CurrentVersionValue("InstallationType");

        /// <summary>Windows Sandbox exists in Pro, Enterprise and Education; not in Home ("Core*") nor in Windows Server.</summary>
        public static bool IsSupportedEdition(string editionId, string installationType)
        {
            if (!string.IsNullOrEmpty(installationType) && !installationType.Equals("Client", StringComparison.OrdinalIgnoreCase)) return false;
            return !(editionId ?? "").StartsWith("Core", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// True when hardware virtualization looks disabled in the firmware (BIOS/UEFI). Only meaningful while no
        /// hypervisor is running: under Hyper-V the processor no longer reports the firmware switch.
        /// </summary>
        public static bool VirtualizationLooksDisabled
        {
            get
            {
                try
                {
                    if (System.Runtime.Intrinsics.X86.X86Base.IsSupported && (System.Runtime.Intrinsics.X86.X86Base.CpuId(1, 0).Ecx & (1 << 31)) != 0) return false;
                    return !NativeMethods.IsProcessorFeaturePresent(NativeMethods.PF_VIRT_FIRMWARE_ENABLED);
                }
                catch { return false; }
            }
        }

        /// <summary>
        /// Turns the Windows feature on with DISM, elevated (Windows shows the UAC prompt). Returns DISM's exit code:
        /// 0 = enabled, 3010 = enabled and a restart is required. Throws when the elevation is refused.
        /// </summary>
        public static async Task<int> EnableFeatureAsync()
        {
            var psi = new ProcessStartInfo(Path.Combine(System32, "dism.exe"), $"/Online /Enable-Feature /FeatureName:{FeatureName} /All /NoRestart")
            {
                UseShellExecute = true,
                Verb = "runas"
            };
            using var p = Process.Start(psi) ?? throw new InvalidOperationException("dism.exe");
            await p.WaitForExitAsync();
            return p.ExitCode;
        }

        public static string ResultsDir(string packageFolder) => Path.Combine(packageFolder, PackageLayout.SandboxDir, ResultsDirName);
        public static string ResultFile(string packageFolder) => Path.Combine(ResultsDir(packageFolder), ResultFileName);

        /// <summary>The result written by the test inside the sandbox; null while there is none (or it is being written).</summary>
        public static SandboxResult ReadResult(string packageFolder)
        {
            try
            {
                string file = ResultFile(packageFolder);
                if (!File.Exists(file)) return null;
                var result = JsonSerializer.Deserialize<SandboxResult>(File.ReadAllText(file, Encoding.UTF8), Json.Options);
                if (result != null) result.Steps ??= new List<SandboxStep>();
                return result;
            }
            catch { return null; } // being written by the sandbox right now: read again on the next tick
        }

        /// <summary>One run in one sentence, for the editor and the notification.</summary>
        public static string Summary(SandboxStep step)
        {
            string name = step.Step == "uninstall" ? T("Ed_SandboxStepUninstall") : T("Ed_SandboxStepInstall");
            string detection = step.Detected ? T("Ed_SandboxDetected") : T("Ed_SandboxNotDetected");
            string code = step.ExitCode?.ToString() ?? "—";
            if (step.DetectedBefore && !step.Passed) return T("Ed_SandboxResultTooBroad", name);
            return step.Passed ? T("Ed_SandboxResultOk", name, code, detection, step.Seconds) : T("Ed_SandboxResultFail", name, code, detection);
        }

        /// <summary>True when the folder holds a package this version can test (its intune-app.json describes the commands).</summary>
        public static bool CanTest(string packageFolder)
            => File.Exists(Path.Combine(packageFolder, PackageLayout.IntuneDir, PackageLayout.MetadataFile))
               && PackageLayout.FindPackageDir(packageFolder) == Path.Combine(packageFolder, PackageLayout.PackageDir);

        /// <summary>
        /// Gets a package ready for the test and returns its .wsb file. The test script is written again, so packages
        /// generated by an older version also get the current one (progress, time limit, result on the host).
        /// </summary>
        public static string Prepare(string packageFolder)
        {
            string dir = Path.Combine(packageFolder, PackageLayout.SandboxDir);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, PackageLayout.SandboxScript), PackageBuilder.CompanionScript(PackageLayout.SandboxScript), Encoding.ASCII);
            return CreateConfig(packageFolder);
        }

        /// <summary>
        /// Writes the .wsb file: the package is mapped read-only, Sandbox\Results is mapped writable (result and logs
        /// come back to the host) and the test script starts at logon. The result of a previous test is removed.
        /// </summary>
        public static string CreateConfig(string packageFolder)
        {
            string root = Path.GetFullPath(packageFolder).TrimEnd('\\');
            string dir = Path.Combine(root, PackageLayout.SandboxDir);
            string results = ResultsDir(root);
            Directory.CreateDirectory(results);
            try { File.Delete(ResultFile(root)); } catch { }

            string script = $@"{SandboxRoot}\{PackageLayout.SandboxDir}\{PackageLayout.SandboxScript}";
            // QuickEdit off for the console about to open: with it, one click on the window pauses the whole test.
            string command = "cmd.exe /c reg add HKCU\\Console /v QuickEdit /t REG_DWORD /d 0 /f >nul 2>&1 & " +
                             $"start \"{AppInfo.Name}\" powershell.exe -NoExit -ExecutionPolicy Bypass -File \"{script}\"";
            string xml =
                "<Configuration>\r\n" +
                "  <Networking>Enable</Networking>\r\n" +
                "  <MappedFolders>\r\n" +
                "    <MappedFolder>\r\n" +
                $"      <HostFolder>{SecurityElement.Escape(root)}</HostFolder>\r\n" +
                $"      <SandboxFolder>{SandboxRoot}</SandboxFolder>\r\n" +
                "      <ReadOnly>true</ReadOnly>\r\n" +
                "    </MappedFolder>\r\n" +
                "    <MappedFolder>\r\n" +
                $"      <HostFolder>{SecurityElement.Escape(results)}</HostFolder>\r\n" +
                $"      <SandboxFolder>{SandboxResultsRoot}</SandboxFolder>\r\n" +
                "      <ReadOnly>false</ReadOnly>\r\n" +
                "    </MappedFolder>\r\n" +
                "  </MappedFolders>\r\n" +
                "  <LogonCommand>\r\n" +
                $"    <Command>{SecurityElement.Escape(command)}</Command>\r\n" +
                "  </LogonCommand>\r\n" +
                "</Configuration>\r\n";
            // A short name: the folder of the package is already in the path, and Windows opens a .wsb file by its full
            // path (repeating a long package name took it past 260 characters).
            string wsb = Path.Combine(dir, "Sandbox-Test.wsb");
            File.WriteAllText(wsb, xml, new UTF8Encoding(false));
            return wsb;
        }

        public static void Launch(string wsbFile) => Process.Start(new ProcessStartInfo(wsbFile) { UseShellExecute = true })?.Dispose();
    }

    /// <summary>When an assignment starts and ends, the devices it reaches, and what it does with the version before it.</summary>
    public interface IAssignmentDetails
    {
        /// <summary>When the assignment starts ("yyyy-MM-dd HH:mm"; empty: at once): an available app shows from then on, a required one is downloaded.</summary>
        string AvailableTime { get; set; }
        /// <summary>When a required app is installed, or removed ("yyyy-MM-dd HH:mm"; empty: as soon as possible).</summary>
        string DeadlineTime { get; set; }
        /// <summary>The two times are UTC. Otherwise each device reads them on its own clock.</summary>
        bool UtcTime { get; set; }
        /// <summary>Intune assignment filter (GUID) that narrows the devices of the assignment.</summary>
        string FilterId { get; set; }
        /// <summary>include (only the devices of the filter) or exclude (every device but those).</summary>
        string FilterMode { get; set; }
        /// <summary>Who installed the superseded app from the Company Portal gets the new one by itself (only available + Supersede).</summary>
        bool AutoUpdate { get; set; }
    }

    /// <summary>
    /// The times of an assignment, written "yyyy-MM-dd HH:mm" in every language: a date in the order of one country is another
    /// day in the next one.
    /// </summary>
    public static class AssignmentTime
    {
        private const string Format = "yyyy-MM-dd HH:mm";

        public static bool TryParse(string text, out DateTime time)
            => DateTime.TryParseExact((text ?? "").Trim(), new[] { Format, "yyyy-MM-dd'T'HH:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

        /// <summary>A time as it is shown and handed to the script; "" when there is none.</summary>
        public static string Text(string text) => TryParse(text, out var time) ? time.ToString(Format, CultureInfo.InvariantCulture) : "";

        /// <summary>A time as Microsoft Graph takes it: the hour as it was typed, which Intune reads on the clock of each device or as UTC. Null when there is none.</summary>
        public static string ForGraph(string text) => TryParse(text, out var time) ? time.ToString("yyyy-MM-dd'T'HH:mm:ss'.000Z'", CultureInfo.InvariantCulture) : null;
    }

    /// <summary>Choices of one publication (the tenant and the client id are remembered in the settings).</summary>
    public class PublishOptions : IAssignmentDetails
    {
        public string TenantId { get; set; } = "";
        public string ClientId { get; set; } = "";
        public bool DeviceCode { get; set; }
        /// <summary>
        /// Ask | Fail | Update | CreateNew | Supersede (a new app that supersedes the earlier version: <see cref="AppId"/>, or
        /// the newest app of the same name).
        /// </summary>
        public string IfExists { get; set; } = "Ask";
        /// <summary>With Supersede: Update (Intune installs over the earlier app) or Replace (Intune uninstalls it first).</summary>
        public string SupersedenceType { get; set; } = "Update";
        /// <summary>none | available | required | uninstall</summary>
        public string AssignIntent { get; set; } = "none";
        /// <summary>AllUsers | AllDevices | Group</summary>
        public string AssignTo { get; set; } = "AllUsers";
        public string GroupId { get; set; } = "";
        /// <summary>Optional Entra ID group GUID excluded from the assignment.</summary>
        public string ExcludeGroupId { get; set; } = "";
        public string AvailableTime { get; set; } = "";
        public string DeadlineTime { get; set; } = "";
        public bool UtcTime { get; set; }
        public string FilterId { get; set; } = "";
        public string FilterMode { get; set; } = "include";
        public bool AutoUpdate { get; set; }
        /// <summary>notConfigured (default) or foreground (faster download priority via Delivery Optimization).</summary>
        public string DeliveryOptimizationPriority { get; set; } = "notConfigured";
        /// <summary>Enforce Authenticode signature verification on Detection_*.ps1 inside Intune.</summary>
        public bool EnforceSignatureCheck { get; set; }
        /// <summary>Intune app to update with this package (a previous version), or to supersede; empty: looked up by name.</summary>
        public string AppId { get; set; } = "";
        /// <summary>Certificate of this computer: the script connects as the application (app-only) instead of a user.</summary>
        public string CertificateThumbprint { get; set; } = "";
    }

    /// <summary>Intune\publish-result.json, written by Publish-ToIntune.ps1 on every exit path.</summary>
    public class PublishResult
    {
        /// <summary>published | failed | cancelled</summary>
        public string Status { get; set; }
        /// <summary>created | updated</summary>
        public string Action { get; set; }
        public string AppId { get; set; }
        public string DisplayName { get; set; }
        /// <summary>The tenant as it was typed: its id or a domain of it.</summary>
        public string TenantId { get; set; }
        /// <summary>The id of that tenant, as the sign-in said it (empty in the results of versions before 3.2).</summary>
        public string TenantGuid { get; set; }
        public string PortalUrl { get; set; }
        public string Assignment { get; set; }
        public string Error { get; set; }
        public string Utc { get; set; }
        /// <summary>
        /// created | updated: Intune did not say whether it created or changed the app (its answer was lost, and it could not be
        /// asked again). Empty when it is known.
        /// </summary>
        public string Unsure { get; set; }
        /// <summary>The app is complete and only its supersedence and its assignment are missing: the script does not stop any more.</summary>
        public bool Finishing { get; set; }
        /// <summary>What the package asked for (name, description...): what is different in Intune now was changed there, and an update keeps it.</summary>
        public JsonObject Package { get; set; }
        /// <summary>The earlier app this one supersedes (a new app over an earlier version), when there is one.</summary>
        public string SupersededAppId { get; set; }
        public string SupersededName { get; set; }
        public string SupersededVersion { get; set; }
        /// <summary>update | replace</summary>
        public string SupersedenceType { get; set; }
        /// <summary>Empty when the supersedence was created; "failed: ..." when the app was published without it.</summary>
        public string Supersedence { get; set; }

        public bool IsPublished => string.Equals(Status, "published", StringComparison.OrdinalIgnoreCase);
        public bool Supersedes => !string.IsNullOrWhiteSpace(SupersededAppId);
        public bool SupersedenceFailed => Supersedes && (Supersedence ?? "").StartsWith("failed", StringComparison.OrdinalIgnoreCase);
        /// <summary>In the result of a publication that did not go through: the last one of this package that did.</summary>
        public PublishResult Published { get; set; }
        public bool AssignmentFailed => (Assignment ?? "").StartsWith("failed", StringComparison.OrdinalIgnoreCase);
        /// <summary>The app was already in Intune, nobody gets it (it has no assignment), and an assignment was asked for: an update never adds one.</summary>
        public bool Unassigned => Action == "updated" && string.Equals(Assignment, "none", StringComparison.OrdinalIgnoreCase);
        /// <summary>Published, but not everything that was asked for was done.</summary>
        public bool IsPartial => IsPublished && (SupersedenceFailed || AssignmentFailed || Unassigned);
        /// <summary>The app this publication created is still in Intune without its content (its removal failed, or the process was ended).</summary>
        public bool LeftApp => !IsPublished && Action == "created" && !string.IsNullOrWhiteSpace(AppId);
    }

    /// <summary>What a publication says, in the language of the interface (the script itself writes English).</summary>
    public static class PublishTexts
    {
        /// <summary>A step announced by the script ("> Signing in to Microsoft Graph...").</summary>
        public static string StepText(string step)
        {
            step ??= "";
            if (step.StartsWith("Signing in", StringComparison.Ordinal)) return T("Publish_StepSignIn");
            if (step.StartsWith("Looking for an app", StringComparison.Ordinal) || step.StartsWith("Looking for the app", StringComparison.Ordinal)) return T("Publish_StepLooking");
            if (step.StartsWith("Updating the settings", StringComparison.Ordinal)) return T("Publish_StepUpdating");
            if (step.StartsWith("Preparing the new version", StringComparison.Ordinal)) return T("Publish_StepPreparing");
            if (step.StartsWith("Creating the app", StringComparison.Ordinal)) return T("Publish_StepCreating");
            if (step.StartsWith("Uploading", StringComparison.Ordinal)) return T("Publish_StepUploading", Megabytes(step));
            if (step.StartsWith("Waiting for Intune", StringComparison.Ordinal)) return T("Publish_StepCommitting");
            if (step.StartsWith("Superseding", StringComparison.Ordinal)) return T("Publish_StepSuperseding");
            if (step.StartsWith("Assigning", StringComparison.Ordinal)) return T("Publish_StepAssigning");
            return step;
        }

        /// <summary>The size in a step of the script, which writes its numbers with a point in every country, as this language writes it.</summary>
        private static string Megabytes(string step)
        {
            string size = Regex.Match(step, @"[\d.,]+(?= MB)").Value;
            return (double.TryParse(size, NumberStyles.Float, CultureInfo.InvariantCulture, out double mb) ? mb.ToString("#,##0.#", Instance.Culture) : size) + " MB";
        }

        /// <summary>"7-Zip 25.01": the name and the version of an app, once (names made before 2.5 carry the version).</summary>
        public static string AppLabel(string name, string version)
        {
            name = (name ?? "").Trim();
            version = (version ?? "").Trim();
            return version.Length == 0 || name.EndsWith(version, StringComparison.OrdinalIgnoreCase) ? name : $"{name} {version}";
        }

        /// <summary>Who gets the app and who does not, in one sentence: what a confirmation shows, from the options themselves.</summary>
        public static string AssignmentLabel(PublishOptions o)
        {
            string key = (o?.AssignIntent, o?.AssignTo) switch
            {
                ("available", "Group") => "Publish_AssignAvailableGroup",
                ("available", _) => "Publish_AssignAvailableAll",
                ("required", "Group") => "Publish_AssignRequiredGroup",
                ("required", "AllDevices") => "Publish_AssignRequiredDevices",
                ("required", _) => "Publish_AssignRequiredUsers",
                ("uninstall", "Group") => "Publish_AssignUninstallGroup",
                ("uninstall", "AllDevices") => "Publish_AssignUninstallDevices",
                ("uninstall", _) => "Publish_AssignUninstallUsers",
                _ => null
            };
            if (key == null) return T("Publish_AssignNone");
            string text = T(key);
            if (o.AssignTo == "Group") text += ": " + GroupLabel(o.GroupId);
            if (!string.IsNullOrWhiteSpace(o.ExcludeGroupId)) text += " · " + T("Publish_AssignExcept", GroupLabel(o.ExcludeGroupId));
            if (!string.IsNullOrWhiteSpace(o.FilterId)) text += " · " + T(o.FilterMode == "exclude" ? "Publish_FilterExcluded" : "Publish_FilterIncluded", o.FilterId.Trim());
            string from = AssignmentTime.Text(o.AvailableTime), deadline = AssignmentTime.Text(o.DeadlineTime);
            if (from.Length > 0) text += " · " + T("Publish_From", from);
            if (deadline.Length > 0) text += " · " + T("Publish_Until", deadline);
            if (from.Length + deadline.Length > 0) text += " (" + (o.UtcTime ? "UTC" : T("Publish_DeviceTime")) + ")";
            return o.AutoUpdate ? text + " · " + T("Publish_AutoUpdateOn") : text;
        }

        /// <summary>A group by the name it was saved with, and its id.</summary>
        private static string GroupLabel(string id)
        {
            id = (id ?? "").Trim();
            string name = ConfigStore.Current.SavedGroups?.FirstOrDefault(g => string.Equals(g?.Id, id, StringComparison.OrdinalIgnoreCase))?.Name;
            return string.IsNullOrWhiteSpace(name) ? id : $"{name} ({id})";
        }

        /// <summary>Intune refused the publication (no subscription, no permission): the answer says how Intune treats the connection.</summary>
        public static bool IsRefused(PublishResult r)
            => r != null && !r.IsPublished && r.Status != "cancelled" && IntuneDiagnosis.IsRefusal(r.Error);

        /// <summary>A publication that went through, or that Intune refused, says how Intune answers this connection.</summary>
        public static void NoteAnswer(PublishResult r)
        {
            if (r == null) return;
            if (r.IsPublished) IntuneConnection.NoteIntune(refused: false);
            else if (IsRefused(r)) IntuneConnection.NoteIntune(refused: true);
        }

        /// <summary>
        /// What the end of a publication shows: the outcome in one sentence and how it is told (ok | warn | error). Without a
        /// result the script ended before it wrote one: said too, never silent.
        /// </summary>
        public static (string Text, string Kind) Outcome(PublishResult r, bool cancelled)
        {
            if (r == null) return cancelled ? (T("Publish_InAppCancelled"), "warn") : (T("Batch_PublishNoResult"), "error");
            string kind = r.IsPublished ? (r.IsPartial ? "warn" : "ok") : r.Status == "cancelled" && !r.LeftApp ? "warn" : "error";
            return (Summary(r), kind);
        }

        private static string Reason(string failed) => failed.Substring("failed".Length).TrimStart(':', ' ');

        /// <summary>The outcome of a publication in one sentence.</summary>
        public static string Summary(PublishResult r)
        {
            if (r == null) return "";
            if (r.IsPublished)
            {
                string text = r.Action == "updated" ? T("Ed_PublishUpdated", r.DisplayName, r.TenantId) : T("Ed_PublishCreated", r.DisplayName, r.TenantId);
                if (r.Supersedes)
                {
                    string earlier = AppLabel(r.SupersededName, r.SupersededVersion);
                    text += " " + (r.SupersedenceFailed ? T("Ed_PublishSupersedeFailed", earlier, Reason(r.Supersedence))
                        : string.Equals(r.SupersedenceType, "replace", StringComparison.OrdinalIgnoreCase) ? T("Ed_PublishSupersedesReplace", earlier)
                        : T("Ed_PublishSupersedesUpdate", earlier));
                }
                if (r.AssignmentFailed) text += " " + T("Ed_PublishAssignFailed", Reason(r.Assignment));
                else if (r.Unassigned) text += " " + T("Ed_PublishUnassigned");
                else if (!string.IsNullOrWhiteSpace(r.Assignment)) text += " " + T("Ed_PublishAssigned", r.Assignment);
                return text;
            }
            string left = r.LeftApp ? T("Ed_PublishLeftApp", r.AppId)
                : r.Unsure == "updated" ? T("Ed_PublishUnsureUpdated", r.DisplayName)
                : r.Unsure == "created" ? T("Ed_PublishUnsureCreated", r.DisplayName) : "";
            if (r.Status == "cancelled") return left.Length > 0 ? left : T("Ed_PublishCancelled");
            // The script stopped before creating anything: the answer is what to do, not a failure of Intune.
            if (Regex.Match(r.Error ?? "", "^The supersedence chain of (.+) is full") is { Success: true } full) return T("Ed_PublishChainFull", full.Groups[1].Value.Replace("\"", ""));
            if (IntunePublisher.AppIsGone(r)) return T("Ed_PublishAppGone", Regex.Match(r.Error, @"\S{36}").Value);
            // Intune refused: said in the language of the interface (the answer of the script is in English).
            string failure = IsRefused(r) && IntuneDiagnosis.ParseScriptError(r.Error) is { } p ? T("Ed_PublishRefused", p.Status) : T("Ed_PublishFailed", r.Error);
            return left.Length > 0 ? failure + " " + left : failure;
        }
    }

    /// <summary>
    /// "Publish to Intune (preview)": runs the generated Publish-ToIntune.ps1 in a visible Windows PowerShell window.
    /// The script talks to Microsoft Graph with the administrator's own sign-in; this application never sees or
    /// stores credentials, and reads the outcome from the result file the script writes.
    /// </summary>
    public static class IntunePublisher
    {
        public const string ResultFileName = "publish-result.json";

        public static bool IsGuid(string value) => Guid.TryParse((value ?? "").Trim(), out _);

        /// <summary>Tenant: a GUID or a domain such as contoso.onmicrosoft.com.</summary>
        public static bool IsTenant(string value)
        {
            value = (value ?? "").Trim();
            return IsGuid(value) || Regex.IsMatch(value, @"^[A-Za-z0-9]([A-Za-z0-9\-]*[A-Za-z0-9])?(\.[A-Za-z0-9]([A-Za-z0-9\-]*[A-Za-z0-9])?)+$");
        }

        /// <summary>The app given by its id is no longer in Intune: nothing was changed there.</summary>
        public static bool AppIsGone(PublishResult r) => r is { IsPublished: false } && Regex.IsMatch(r.Error ?? "", @"^The app \S{36} was not found in Intune");

        /// <summary>Null when the options can be sent; otherwise the key of the text that explains what is wrong.</summary>
        public static string Check(PublishOptions o)
        {
            if (!IsTenant(o.TenantId)) return "Publish_InvalidTenant";
            if (!IsGuid(o.ClientId)) return "Publish_InvalidClient";
            if (!string.IsNullOrWhiteSpace(o.CertificateThumbprint) && AppCertificate.Normalize(o.CertificateThumbprint).Length == 0) return "Publish_InvalidCertificate";
            if (o.IfExists == "Supersede" && o.SupersedenceType is not ("Update" or "Replace")) return "Publish_InvalidSupersedence";
            return CheckAssignment(o);
        }

        /// <summary>Null when the assignment can be asked for; otherwise the key of the text that explains what is wrong (the script refuses the same).</summary>
        public static string CheckAssignment(PublishOptions o)
        {
            // An unknown intent or target is refused: it is never taken for another one, least of all for everyone.
            if (!Core.CommandLine.Intents.Contains(o.AssignIntent)) return "Publish_UnknownAssignment";
            if (o.AssignIntent == "none") return null;
            if (!Core.CommandLine.Targets.Contains(o.AssignTo)) return "Publish_UnknownAssignment";
            if (o.AssignTo == "Group" && !IsGuid(o.GroupId)) return "Publish_InvalidGroup";
            if (!string.IsNullOrWhiteSpace(o.ExcludeGroupId) && !IsGuid(o.ExcludeGroupId)) return "Publish_InvalidGroup";
            if (o.AssignTo == "Group" && IsGuid(o.ExcludeGroupId) && Guid.Parse(o.GroupId.Trim()) == Guid.Parse(o.ExcludeGroupId.Trim())) return "Publish_SameGroup";
            // Intune has no "available" assignment for devices.
            if (o.AssignIntent == "available" && o.AssignTo == "AllDevices") return "Publish_InvalidAssignment";

            bool starts = !string.IsNullOrWhiteSpace(o.AvailableTime), ends = !string.IsNullOrWhiteSpace(o.DeadlineTime);
            DateTime start = default, end = default;
            if (starts && !AssignmentTime.TryParse(o.AvailableTime, out start) || ends && !AssignmentTime.TryParse(o.DeadlineTime, out end)) return "Publish_InvalidTime";
            if (ends && o.AssignIntent == "available") return "Publish_DeadlineAvailable";
            if (starts && ends && end <= start) return "Publish_DeadlineBeforeStart";
            if (ends && end <= (o.UtcTime ? DateTime.UtcNow : DateTime.Now)) return "Publish_DeadlinePassed";
            if (!string.IsNullOrWhiteSpace(o.FilterId) && (!IsGuid(o.FilterId) || !Core.CommandLine.FilterModes.Contains(o.FilterMode))) return "Publish_InvalidFilter";
            // Intune updates from the app that the new one supersedes, for who asked for it in the Company Portal.
            if (o.AutoUpdate && (o.AssignIntent != "available" || o.IfExists is not ("Supersede" or "Ask"))) return "Publish_AutoUpdateNeeds";
            return null;
        }

        /// <summary>Arguments of Windows PowerShell for one publication. Every value was validated by <see cref="Check"/>.</summary>
        public static string Arguments(string publishScript, PublishOptions o, bool pause = false)
        {
            var sb = new StringBuilder($"-NoProfile -ExecutionPolicy Bypass -File \"{publishScript}\" -TenantId \"{o.TenantId.Trim()}\" -ClientId \"{o.ClientId.Trim()}\"");
            if (AppCertificate.Normalize(o.CertificateThumbprint) is { Length: > 0 } thumbprint) sb.Append(" -CertificateThumbprint ").Append(thumbprint);
            else if (o.DeviceCode) sb.Append(" -DeviceCode");
            if (o.IfExists is "Fail" or "Update" or "CreateNew" or "Supersede") sb.Append(" -IfExists ").Append(o.IfExists);
            // Update is the default of the script.
            if (o.IfExists == "Supersede" && o.SupersedenceType == "Replace") sb.Append(" -SupersedenceType Replace");
            if (o.AssignIntent is "available" or "required" or "uninstall")
            {
                sb.Append(" -AssignIntent ").Append(o.AssignIntent).Append(" -AssignTo ").Append(Core.CommandLine.Targets.Contains(o.AssignTo) ? o.AssignTo : throw new ArgumentException("Unknown assignment target: " + o.AssignTo));
                if (o.AssignTo == "Group") sb.Append(" -GroupId ").Append(o.GroupId.Trim());
                if (IsGuid(o.ExcludeGroupId)) sb.Append(" -ExcludeGroupId ").Append(Guid.Parse(o.ExcludeGroupId.Trim()).ToString());
                string from = AssignmentTime.Text(o.AvailableTime), deadline = AssignmentTime.Text(o.DeadlineTime);
                if (from.Length > 0) sb.Append(" -AvailableTime \"").Append(from).Append('"');
                if (deadline.Length > 0) sb.Append(" -DeadlineTime \"").Append(deadline).Append('"');
                if (o.UtcTime && from.Length + deadline.Length > 0) sb.Append(" -UtcTime");
                if (IsGuid(o.FilterId)) sb.Append(" -FilterId ").Append(Guid.Parse(o.FilterId.Trim()).ToString()).Append(" -FilterMode ").Append(o.FilterMode == "exclude" ? "exclude" : "include");
                if (o.AutoUpdate) sb.Append(" -AutoUpdate");
                if (string.Equals(o.DeliveryOptimizationPriority, "foreground", StringComparison.OrdinalIgnoreCase))
                    sb.Append(" -DeliveryOptimizationPriority foreground");
            }
            if (o.EnforceSignatureCheck) sb.Append(" -EnforceSignatureCheck");
            if (IsGuid(o.AppId)) sb.Append(" -AppId ").Append(Guid.Parse(o.AppId.Trim()).ToString());
            if (pause) sb.Append(" -Pause");
            // National clouds and test servers (the same variables the application uses for its own sign-in).
            if (Environment.GetEnvironmentVariable("J365_GRAPH_URL") is { Length: > 0 } graph && Uri.IsWellFormedUriString(graph, UriKind.Absolute)) sb.Append(" -GraphUrl \"").Append(graph).Append('"');
            if (Environment.GetEnvironmentVariable("J365_LOGIN_URL") is { Length: > 0 } login && Uri.IsWellFormedUriString(login, UriKind.Absolute)) sb.Append(" -LoginUrl \"").Append(login).Append('"');
            return sb.ToString();
        }

        /// <summary>Command line shown to the user (to copy and run by hand).</summary>
        public static string CommandLine(string publishScript, PublishOptions o) => "powershell.exe " + Arguments(publishScript, o);

        /// <summary>
        /// Writes the current publishing script into the package (packages generated by an older version carry a script
        /// that depends on a community module) and returns its path.
        /// </summary>
        public static string Prepare(string intuneFolder)
        {
            string script = Path.Combine(intuneFolder, PackageLayout.PublishScript);
            File.WriteAllText(script, PackageBuilder.CompanionScript(PackageLayout.PublishScript), Encoding.ASCII);
            return script;
        }

        /// <summary>Starts the publication in its own window. The caller waits for the process and reads the result file.</summary>
        public static Process Launch(string publishScript, PublishOptions o)
        {
            if (Check(o) != null) throw new ArgumentException("Invalid publishing options.");
            var psi = new ProcessStartInfo(ToolsService.WindowsPowerShell, Arguments(publishScript, o, pause: true))
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(publishScript)
            };
            // Windows PowerShell rebuilds its own module path (user + machine) when the variable is absent;
            // this drops PowerShell 7 paths inherited from a parent process.
            psi.Environment.Remove("PSModulePath");
            return Process.Start(psi);
        }

        /// <summary>The file whose creation asks a running in-app publication to stop (the script then cleans up).</summary>
        public static string CancelFile(string publishScript) => Path.Combine(Path.GetDirectoryName(publishScript) ?? "", "publish-cancel.flag");

        /// <summary>
        /// Publishes inside the application: the script runs without a window, signs in with the session the user opened
        /// in the application (its refresh token goes in an environment variable of that process only, never on the
        /// command line), answers no question (<c>-Force</c>, so <paramref name="o"/> must say what to do with an app of
        /// the same name) and reports every line it prints. The caller waits for the process and reads the result file.
        /// </summary>
        public static Process LaunchInApp(string publishScript, PublishOptions o, string refreshToken, Action<string> output)
        {
            if (Check(o) != null || o.IfExists is not ("Update" or "CreateNew" or "Fail" or "Supersede")) throw new ArgumentException("Invalid publishing options.");
            string cancel = CancelFile(publishScript);
            try { if (File.Exists(cancel)) File.Delete(cancel); } catch { }
            // Windows PowerShell 5.1, present on every Windows and the one the tests run the script with (3.0.8 switched to
            // PowerShell 7 when it was found, a path no test covered).
            var psi = ToolsService.PowerShellStartInfo(Arguments(publishScript, o) + " -Force -CancelFile \"" + cancel + "\"");
            psi.WorkingDirectory = Path.GetDirectoryName(publishScript);
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            psi.Environment.Remove("PSModulePath");
            psi.Environment["J365_GRAPH_REFRESH_TOKEN"] = refreshToken ?? "";
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            p.OutputDataReceived += (s, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) output?.Invoke(e.Data.TrimEnd()); };
            p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) output?.Invoke(e.Data.TrimEnd()); };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            return p;
        }

        /// <summary>Checks the package the way the publication does, without signing in. Returns the text the script printed.</summary>
        public static (bool Ok, string Output) Validate(string publishScript)
        {
            var psi = ToolsService.PowerShellStartInfo($"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{publishScript}\" -ValidateOnly");
            psi.WorkingDirectory = Path.GetDirectoryName(publishScript);
            // The script writes UTF-8 when its output is read by the application (accented names arrive intact).
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            // It hashes the whole .intunewin first: a large package (or one OneDrive has to download) takes longer.
            long size = 0;
            try { size = Directory.GetFiles(Path.GetDirectoryName(publishScript) ?? "", "*.intunewin").Sum(f => new FileInfo(f).Length); } catch { }
            int limit = (int)Math.Clamp(120_000 + size / (1024 * 1024) * 500, 120_000, 1_800_000);
            var run = ToolsService.RunPowerShell(psi, limit);
            if (run.TimedOut) return (false, T("Publish_ValidateTimeout", limit / 60000));
            return (run.ExitCode == 0, (run.Output ?? "").Trim());
        }

        public static string ResultFile(string intuneFolder) => Path.Combine(intuneFolder, ResultFileName);

        /// <summary>Outcome of the last publication of a package; null when it was never published from here.</summary>
        public static PublishResult ReadResult(string intuneFolder)
        {
            try
            {
                string file = ResultFile(intuneFolder);
                if (!File.Exists(file)) return null;
                return JsonSerializer.Deserialize<PublishResult>(File.ReadAllText(file, Encoding.UTF8), Json.Options);
            }
            catch { return null; }
        }

        /// <summary>The last publication of a package that went through, also when a later one failed or was cancelled; null when there is none.</summary>
        public static PublishResult LastPublished(string intuneFolder)
        {
            var r = ReadResult(intuneFolder);
            return r is { IsPublished: true } ? r : r?.Published is { IsPublished: true } earlier ? earlier : null;
        }

        /// <summary>Intune\publish-origin.json, in a package made by an update: what it is the new version of.</summary>
        private const string OriginFileName = "publish-origin.json";

        private sealed class PackageOrigin
        {
            /// <summary>The publication of the package this one was made from.</summary>
            public PublishResult Published { get; set; }
            /// <summary>The update was to publish it.</summary>
            public bool Publish { get; set; }
        }

        /// <summary>
        /// Writes in a package made by an update the app of Intune it is the new version of, and whether it was to be published.
        /// A package whose publication was refused or failed would otherwise forget both: the version after it went to whatever
        /// tenant was connected.
        /// </summary>
        public static void KeepOrigin(string intuneFolder, PublishResult origin, bool publish)
        {
            if (origin == null && !publish) return;
            Json.Save(Path.Combine(intuneFolder, OriginFileName), new PackageOrigin { Published = origin, Publish = publish });
        }

        /// <summary>What <see cref="KeepOrigin"/> wrote; (null, false) in a package made any other way.</summary>
        public static (PublishResult Published, bool Publish) ReadOrigin(string intuneFolder)
        {
            try
            {
                string file = Path.Combine(intuneFolder, OriginFileName);
                if (!File.Exists(file)) return (null, false);
                var o = JsonSerializer.Deserialize<PackageOrigin>(File.ReadAllText(file, Encoding.UTF8), Json.Options);
                return (o?.Published is { IsPublished: true } p ? p : null, o?.Publish == true);
            }
            catch { return (null, false); }
        }

        /// <summary>How long the script has to stop after a cancel before its process is ended.</summary>
        internal static TimeSpan CancelPatience { get; set; } = TimeSpan.FromSeconds(90);

        /// <summary>The result of the run that began at that time; null while it has not written one.</summary>
        private static PublishResult ResultSince(string intuneFolder, DateTime started)
            => ReadResult(intuneFolder) is { } r && File.GetLastWriteTimeUtc(ResultFile(intuneFolder)) >= started.AddSeconds(-5) ? r : null;

        /// <summary>
        /// Ends the process of a publication that does not stop after a cancel. In its last steps the script no longer stops
        /// (the app is being changed, or is complete and only not assigned yet): it is left to finish them.
        /// </summary>
        private static async Task EndAsync(Process p, string intuneFolder, DateTime started, CancellationToken ended)
        {
            try
            {
                await Task.Delay(CancelPatience, ended);
                var clock = Stopwatch.StartNew();
                // Two readings in a row: the script may be writing the file during one of them.
                for (int others = 0; others < 2;)
                {
                    others = clock.Elapsed < TimeSpan.FromMinutes(20) && ResultSince(intuneFolder, started)?.Finishing == true ? 0 : others + 1;
                    await Task.Delay(500, ended);
                }
                if (!p.HasExited) p.Kill(true);
            }
            catch { }   // it ended by itself
        }

        /// <summary>
        /// Runs <c>Publish-ToIntune.ps1</c> inside the application, cancels gracefully via <c>publish-cancel.flag</c>
        /// (with a kill safety net, see <see cref="EndAsync"/>), flushes stdout/stderr and returns the fresh result.
        /// </summary>
        public static async Task<PublishResult> RunInAppAsync(string intuneFolder, PublishOptions o, string refreshToken, Action<string> onLine, CancellationToken ct)
        {
            string script = Prepare(intuneFolder);
            string cancelFile = CancelFile(script);
            var started = DateTime.UtcNow;
            using var work = LongWork.Begin(T("Work_Publishing"));
            using (var p = LaunchInApp(script, o, refreshToken, onLine))
            using (var killCts = new CancellationTokenSource())
            {
                using (ct.Register(() =>
                {
                    try { File.WriteAllText(cancelFile, "cancel"); } catch { }
                    _ = EndAsync(p, intuneFolder, started, killCts.Token);
                }))
                {
                    await p.WaitForExitAsync(CancellationToken.None);
                    // WaitForExit() flushes async OutputDataReceived / ErrorDataReceived callbacks before reading result.
                    p.WaitForExit();
                }
                killCts.Cancel();
            }
            try { if (File.Exists(cancelFile)) File.Delete(cancelFile); } catch { }
            return ResultSince(intuneFolder, started);
        }

        /// <summary>Remembers an Entra ID group GUID (with optional friendly name) in Settings for quick reuse.</summary>
        public static void RememberGroup(string groupId, string friendlyName = null)
        {
            string id = (groupId ?? "").Trim();
            if (!IsGuid(id)) return;
            id = Guid.Parse(id).ToString();
            string name = (friendlyName ?? "").Trim();
            var cfg = ConfigStore.Current;
            cfg.SavedGroups ??= new List<EntraGroupPreset>();
            var existing = cfg.SavedGroups.FirstOrDefault(g => string.Equals(g?.Id, id, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                if (name.Length > 0) existing.Name = name;
                cfg.SavedGroups.Remove(existing);
                cfg.SavedGroups.Insert(0, existing);
            }
            else
            {
                cfg.SavedGroups.Insert(0, new EntraGroupPreset { Id = id, Name = name });
            }
            if (cfg.SavedGroups.Count > 15) cfg.SavedGroups.RemoveRange(15, cfg.SavedGroups.Count - 15);
            ConfigStore.Save();
        }
    }
}
