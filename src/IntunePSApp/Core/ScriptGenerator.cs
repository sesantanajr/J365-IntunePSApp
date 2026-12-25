using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// Generates Invoke-AppDeployToolkit.ps1 from the PSAppDeployToolkit v4 template, patches the toolkit
    /// config/strings and writes the Intune detection script. Generated code is commented in English and the
    /// detection script is pure ASCII (Windows PowerShell 5.1 reads BOM-less files as ANSI).
    /// </summary>
    public static class ScriptGenerator
    {
        /// <summary>Single-quoted PowerShell literal (typographic quotes are doubled too: PowerShell treats them as quotes).</summary>
        public static string Lit(string text) => "'" + Regex.Replace(text ?? "", "['\u2018\u2019\u201A\u201B]", "$0$0") + "'";

        public static (string Install, string Uninstall, string Repair) Commands(PackageSettings s)
        {
            // "Notify" needs no switch: the toolkit decides by itself to stay silent when nobody is signed in or during OOBE/ESP.
            string mode = IsSilent(s) ? " -DeployMode Silent" : "";
            return ($"Invoke-AppDeployToolkit.exe -DeploymentType Install{mode}",
                    $"Invoke-AppDeployToolkit.exe -DeploymentType Uninstall{mode}",
                    $"Invoke-AppDeployToolkit.exe -DeploymentType Repair{mode}");
        }

        /// <summary>Exit codes the installer may return on success (0 plus the extra ones typed by the user).</summary>
        public static List<int> SuccessCodes(PackageSettings s)
        {
            var codes = new List<int> { 0 };
            foreach (var c in Regex.Split(s.ExtraSuccessCodes ?? "", @"[,;\s]+"))
                if (int.TryParse(c, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n) && !codes.Contains(n)) codes.Add(n);
            return codes;
        }

        /// <summary>
        /// True when the text is empty or a list of whole numbers (32-bit, as exit codes are) separated by commas,
        /// semicolons or spaces. Anything else ("3010-3015", "0x10", 3221225477) would be dropped without notice when the
        /// script is written, or refused by PowerShell when it runs.
        /// </summary>
        public static bool IsCodeList(string text)
            => Regex.Split((text ?? "").Trim(), @"[,;\s]+").All(c => c.Length == 0
                || int.TryParse(c, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out _));

        /// <summary>Text for a comment line: one line, and never the end of a block comment.</summary>
        private static string Comment(string text) => Ascii(Regex.Replace(text ?? "", @"[\r\n]+", " ").Replace("#>", "# >"));

        /// <summary>
        /// Wildcard pattern in pure ASCII: every other character becomes "?", which matches exactly one character.
        /// Accents are NOT removed first: "Aplicacao*" does not match "Aplicação 1.0", "Aplica??o*" does.
        /// </summary>
        public static string AsciiWildcard(string pattern)
        {
            var sb = new StringBuilder();
            foreach (char c in (pattern ?? "").Normalize(NormalizationForm.FormC)) sb.Append(c < 128 ? c : '?');
            return sb.ToString();
        }

        /// <summary>
        /// PowerShell expression, written in pure ASCII, that evaluates to the exact text: 'Sped Cont' + [char]0x00E1 + 'bil'.
        /// Used where a wildcard is not acceptable (file paths).
        /// </summary>
        public static string AsciiExpression(string text)
        {
            text = (text ?? "").Normalize(NormalizationForm.FormC);
            if (text.All(c => c < 128)) return Lit(text);
            var parts = new List<string>();
            var run = new StringBuilder();
            foreach (char c in text)
            {
                if (c < 128) { run.Append(c); continue; }
                if (run.Length > 0) { parts.Add(Lit(run.ToString())); run.Clear(); }
                parts.Add("[char]0x" + ((int)c).ToString("X4", CultureInfo.InvariantCulture));
            }
            if (run.Length > 0) parts.Add(Lit(run.ToString()));
            return "(" + string.Join(" + ", parts) + ")";
        }

        // ------------------------------------------------------------------ exit codes

        /// <summary>A copy already installed could not be removed before the installation (the new version is not installed next to it).</summary>
        public const int ExitRemovalFailed = 69001;
        /// <summary>The uninstallation left the application installed.</summary>
        public const int ExitUninstallLeftCopy = 69002;
        /// <summary>Windows Installer or another setup of the application was busy: Intune tries again (its default return code "Retry").</summary>
        public const int ExitRetry = 1618;

        /// <summary>The file name of the installer in the package ("setup.exe" of "Files\\setup.exe"), whatever the separator.</summary>
        internal static string SetupName(string installerRel)
        {
            string name = installerRel ?? "";
            int cut = Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\'));
            return cut >= 0 ? name.Substring(cut + 1) : name;
        }

        // ------------------------------------------------------------------ package mark

        /// <summary>Registry key, under HKLM (64-bit view) or HKCU, where every package writes its mark.</summary>
        public const string MarkRoot = @"SOFTWARE\J365\IntunePSApp\Apps";

        /// <summary>
        /// Name of the mark key of an application, in ASCII, without characters a key name cannot have: the id of the
        /// database entry when there is one (side-by-side products such as .NET 8 and .NET 9 share a name), otherwise the
        /// name of the application.
        /// </summary>
        public static string MarkId(PackageSettings s)
        {
            string source = !string.IsNullOrWhiteSpace(s.CatalogId) ? s.CatalogId : s.AppName;
            string id = Regex.Replace(Ascii(source ?? "", '_'), @"[^A-Za-z0-9 ._+()\-]", "_");
            id = Regex.Replace(id, @"\s+", " ").Trim().TrimEnd('.', ' ');
            if (id.Length > 80) id = id.Substring(0, 80).TrimEnd('.', ' ');
            return id.Length == 0 ? "App" : id;
        }

        public static string MarkKey(PackageSettings s) => MarkRoot + "\\" + MarkId(s);

        /// <summary>First words of the line of the Intune notes that names the package mark: every app of one product carries the same line.</summary>
        public const string MarkNotePrefix = "J365 package mark: ";

        /// <summary>"J365 package mark: HKLM\SOFTWARE\J365\IntunePSApp\Apps\7zip.7zip": tells the apps of the same product apart in Intune.</summary>
        public static string MarkNote(PackageSettings s) => MarkNotePrefix + MarkDisplayPath(s);

        /// <summary>The mark line of the notes of an app; null when they have none (published before 3.0.6, or by hand).</summary>
        public static string MarkNoteIn(string notes)
            => (notes ?? "").Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith(MarkNotePrefix, StringComparison.OrdinalIgnoreCase));

        /// <summary>Where the mark is, as shown to people: HKLM\SOFTWARE\J365\IntunePSApp\Apps\7-Zip.</summary>
        public static string MarkDisplayPath(PackageSettings s) => (s.InstallBehavior == "User" ? "HKCU\\" : "HKLM\\") + MarkKey(s);

        /// <summary>Version written in the mark (compared with the minimum version of the detection).</summary>
        public static string MarkVersion(PackageSettings s)
            => Ascii(string.IsNullOrWhiteSpace(s.DetectionVersion) ? s.AppVersion ?? "" : s.DetectionVersion).Trim();

        /// <summary>A new reinstall round: the moment it was asked for, in UTC (yyyy-MM-ddTHH:mm:ssZ).</summary>
        public static string NewReinstallRound() => DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        /// <summary>True when the package reinstalls also where the application already is: the mark carries the round and the detection asks for it.</summary>
        public static bool Reinstalls(PackageSettings s) => s != null && s.ForceReinstall && s.DetectionRequireMark && !string.IsNullOrWhiteSpace(s.ReinstallRound);

        /// <summary>A round as people read it: the local date and time.</summary>
        public static string RoundLabel(string round)
            => DateTime.TryParse(round, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var utc)
                ? utc.ToLocalTime().ToString("g", Localization.Loc.Instance.Culture) : (round ?? "");

        /// <summary>
        /// Version that the package installs, for the check that keeps a newer copy: the greater of the application
        /// version and the minimum version of the detection. The minimum may be lower on purpose (older copies count as
        /// installed); compared with it, a copy older than the package would count as newer and never be updated.
        /// </summary>
        public static string PackageVersion(PackageSettings s)
        {
            string app = Ascii(s.AppVersion ?? "").Trim(), min = Ascii(s.DetectionVersion ?? "").Trim();
            bool hasApp = Regex.IsMatch(app, @"\d"), hasMin = Regex.IsMatch(min, @"\d");
            if (!hasApp) return hasMin ? min : "";
            if (!hasMin) return app;
            return VersionUtil.Compare(app, min) >= 0 ? app : min;
        }

        /// <summary>
        /// PowerShell expression that opens the hive of the mark. The 64-bit view is explicit: the package and the
        /// detection script read the same key whatever the bitness of the PowerShell that runs them.
        /// </summary>
        private static string MarkHive(PackageSettings s) => s.InstallBehavior == "User"
            ? "[Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::CurrentUser, [Microsoft.Win32.RegistryView]::Default)"
            : "[Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::LocalMachine, [Microsoft.Win32.RegistryView]::Registry64)";

        private static List<string> WriteMarkLines(PackageSettings s)
        {
            string key = Lit(MarkKey(s)), shown = MarkDisplayPath(s), version = MarkVersion(s);
            string round = Reinstalls(s) ? Ascii(s.ReinstallRound).Trim() : null;
            var lines = new List<string>
            {
                "    ## Package mark: tells the Intune detection that this package installed the application. A copy installed",
                "    ## some other way (by hand, by another tool) has no mark, so Intune runs the package there and replaces it.",
                $"    $markRoot = {MarkHive(s)}",
                $"    $markKey = $markRoot.CreateSubKey({key})",
                $"    $markKey.SetValue('Version', {Lit(version)})",
                $"    $markKey.SetValue('Name', {Lit(s.AppName)})",
                $"    $markKey.SetValue('Vendor', {Lit(s.AppVendor)})",
                $"    $markKey.SetValue('PackageVersion', {Lit(s.AppVersion)})",
                "    $markKey.SetValue('InstalledUtc', [System.DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ', [System.Globalization.CultureInfo]::InvariantCulture))",
                $"    $markKey.SetValue('Generator', {Lit(AppInfo.Name + " " + AppInfo.Version)})",
                "    $markKey.Close()",
                "    $markRoot.Close()",
                $"    Write-ADTLogEntry -Message {Lit($"Package mark written: {shown} (version {version}{(round == null ? "" : ", reinstall round " + round)}).")}",
                ""
            };
            // Reinstall also where the application already is: the detection asks for the mark of this round.
            if (round != null) lines.Insert(lines.IndexOf("    $markKey.Close()"), $"    $markKey.SetValue('ReinstallRound', {Lit(round)})");
            return lines;
        }

        private static List<string> RemoveMarkLines(PackageSettings s) => new List<string>
        {
            "    ## Removes the package mark: the Intune detection no longer reports the application as installed.",
            $"    $markRoot = {MarkHive(s)}",
            $"    $markRoot.DeleteSubKeyTree({Lit(MarkKey(s))}, $false)",
            "    $markRoot.Close()",
            $"    Write-ADTLogEntry -Message {Lit($"Package mark removed: {MarkDisplayPath(s)}.")}",
            ""
        };

        // ------------------------------------------------------------------ note of an update that started

        /// <summary>
        /// Registry key, in the hive of the mark, where a package that only updates (<see cref="PackageSettings.UpdateOnly"/>) notes
        /// that it started: one value per application, named like its mark, with the time the mark had then. It is not a mark: a
        /// mark says "installed by this package" just by being there.
        /// </summary>
        public const string PendingRoot = @"SOFTWARE\J365\IntunePSApp\PendingUpdates";

        /// <summary>What the note says where the application had no package mark (it was installed some other way).</summary>
        private const string NoMark = "no mark";

        /// <summary>
        /// The old version is removed before the new one is installed. A setup that fails in between leaves the device without the
        /// application, and a requirement that only looked for it would answer "not installed" from then on: no new attempt, and
        /// "Not applicable" in the reports. This note answers for the application until the new version is in. Another package of
        /// this application, which knows nothing of the note, may install or uninstall it afterwards and leave the note behind:
        /// the mark has another time, or is gone.
        /// </summary>
        private static List<string> WriteNoteLines(PackageSettings s) => new List<string>
        {
            "    ## This package only updates: Intune runs it where the application is installed. From here on the old version may be gone",
            "    ## before the new one is in. The requirement rule reads this note, so an update that fails is tried again. It repeats",
            "    ## the time of the package mark: the note counts until some package gives the mark another one, or takes it away.",
            $"    $noteRoot = {MarkHive(s)}",
            $"    $noteTime = {Lit(NoMark)}",
            $"    $noteMark = $noteRoot.OpenSubKey({Lit(MarkKey(s))})",
            "    if ($noteMark) { $noteTime = [System.String]$noteMark.GetValue('InstalledUtc'); $noteMark.Close() }",
            $"    $noteKey = $noteRoot.CreateSubKey({Lit(PendingRoot)})",
            $"    $noteKey.SetValue({Lit(MarkId(s))}, $noteTime)",
            "    $noteKey.Close()",
            "    $noteRoot.Close()",
            ""
        };

        private static List<string> RemoveNoteLines(PackageSettings s, string reason) => new List<string>
        {
            "    ## " + reason,
            $"    $noteRoot = {MarkHive(s)}",
            $"    $noteKey = $noteRoot.OpenSubKey({Lit(PendingRoot)}, $true)",
            $"    if ($noteKey) {{ $noteKey.DeleteValue({Lit(MarkId(s))}, $false); $noteKey.Close() }}",
            "    $noteRoot.Close()",
            ""
        };

        /// <summary>
        /// Clear-J365UpdateNote: a package that only updates and stops with a version still installed (the removal failed, the
        /// setup gave up before it changed anything) leaves nothing pending. With the note left behind, the application would come
        /// back to whoever removes it later. It looks for what the requirement rule looks for (<see cref="RequirementScript"/>).
        /// </summary>
        private static List<string> NoteHelpers(PackageSettings s)
        {
            string file = InstalledCopies(s).File;
            bool userCopies = s.RemovePreviousVersions && RemovesUserCopies(s);
            var L = new List<string>();
            if (userCopies) L.AddRange(new[] { "", "## True from the moment this package gets to the copies installed for one user.", "$script:j365UsersServed = $false" });
            L.AddRange(new[]
            {
                "",
                "function Clear-J365UpdateNote",
                "{",
                "    ## This package only updates, and it stops here. Where a version is still installed nothing is pending: the",
                "    ## application answers for itself, and it does not come back when somebody removes it later.",
                "    try",
                "    {",
                "        $there = @(Get-J365InstalledCopies).Count -gt 0"
            });
            if (file.Length > 0) L.Add($"        if (-not $there) {{ $there = Test-Path -LiteralPath ([System.Environment]::ExpandEnvironmentVariables({Lit(file)})) -PathType Leaf }}");
            if (userCopies)
            {
                L.Add("        ## Once the package got to them, the copy that is left may be of another user: who lost theirs gets the new version.");
                L.Add("        if (-not $there -and -not $script:j365UsersServed) { $there = @(Get-J365UserCopies).Count -gt 0 }");
            }
            L.Add("        if (-not $there) { return }");
            L.AddRange(RemoveNoteLines(s, "A version is still installed: the note goes.").Where(x => x.Length > 0).Select(x => "    " + x));
            L.AddRange(new[]
            {
                "    }",
                "    catch { Write-ADTLogEntry -Message \"The note of this update stays: $($_.Exception.Message)\" -Severity 2 }",
                "}"
            });
            return L;
        }

        // ------------------------------------------------------------------ Invoke-AppDeployToolkit.ps1

        public static string DeployScript(string templateText, PackageSettings s, string installerRelative)
        {
            var mStart = Regex.Match(templateText, @"(?m)^\$adtSession\s*=\s*@\{");
            var mInit = Regex.Match(templateText, @"(?m)^##=+\r?\n## MARK: Initialization");
            var mVer = Regex.Match(templateText, @"DeployAppScriptVersion\s*=\s*'([^']+)'");
            if (!mStart.Success || !mInit.Success || !mVer.Success || mInit.Index < mStart.Index)
                throw new InvalidDataException(T("Err_TemplateStructure"));
            string header = templateText.Substring(0, mStart.Index);
            string tail = templateText.Substring(mInit.Index);

            var sb = new StringBuilder();
            sb.Append("# Generated by ").Append(AppInfo.Name).Append(' ').Append(AppInfo.Version).Append(" on ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))
              .Append(" - ").Append(Comment(s.AppName + " " + s.AppVersion)).Append(" - ").Append(AppInfo.RepoUrl).Append("\r\n");
            sb.Append(header);
            sb.Append(Variables(s, mVer.Groups[1].Value)).Append("\r\n\r\n");
            sb.Append(string.Join("\r\n", RemovalHelpers(s))).Append("\r\n\r\n");
            sb.Append(Function("Install-ADTDeployment", InstallBody(s, installerRelative))).Append("\r\n\r\n");
            sb.Append(Function("Uninstall-ADTDeployment", UninstallBody(s))).Append("\r\n\r\n");
            sb.Append(Function("Repair-ADTDeployment", RepairBody(s, installerRelative))).Append("\r\n\r\n\r\n");
            sb.Append(tail);
            return sb.ToString();
        }

        private static string Variables(PackageSettings s, string deployVersion)
        {
            string procs = s.ProcessesToClose.Count == 0 ? "@()"
                : "@(" + string.Join(", ", s.ProcessesToClose.Select(p => $"@{{ Name = {Lit(p)}; Description = {Lit(s.AppName)} }}")) + ")";
            string author = string.IsNullOrWhiteSpace(s.Author) ? AppInfo.Name : s.Author;
            string lang = string.IsNullOrEmpty(s.Language) || s.Language == "Auto" ? "EN" : s.Language.ToUpperInvariant();
            var L = new List<string>
            {
                "$adtSession = @{",
                $"    # Application variables (generated by {AppInfo.Name}).",
                $"    AppVendor = {Lit(s.AppVendor)}",
                $"    AppName = {Lit(s.AppName)}",
                $"    AppVersion = {Lit(s.AppVersion)}",
                $"    AppArch = {Lit(s.AppArch)}",
                $"    AppLang = {Lit(lang)}",
                "    AppRevision = '01'",
                $"    AppSuccessExitCodes = @({string.Join(", ", SuccessCodes(s))})",
                "    AppRebootExitCodes = @(1641, 3010)",
                $"    AppProcessesToClose = {procs}",
                "    AppScriptVersion = '1.0.0'",
                $"    AppScriptDate = '{DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}'",
                $"    AppScriptAuthor = {Lit(author)}",
                $"    RequireAdmin = {(s.InstallBehavior == "User" ? "$false" : "$true")}",
            };
            // "Notify": the toolkit's Auto mode turns the deployment silent when none of the applications to close is
            // running, so users only saw Intune's notification. Without that check the branded dialogs are shown whenever
            // someone is signed in; with no user, or during OOBE/ESP, the deployment stays silent.
            if (!IsSilent(s))
            {
                L.Add("    # Dialogs whenever a user is signed in (silent with nobody signed in or during OOBE/ESP).");
                L.Add("    NoProcessDetection = $true");
            }
            L.AddRange(new[]
            {
                "",
                "    # Dialog titles.",
                "    InstallName = ''",
                $"    InstallTitle = {Lit(s.AppName.Trim())}",
                "",
                "    # Script variables (do not change).",
                "    DeployAppScriptFriendlyName = $MyInvocation.MyCommand.Name",
                "    DeployAppScriptParameters = $PSBoundParameters",
                $"    DeployAppScriptVersion = '{deployVersion}'",
                "}"
            });
            return string.Join("\r\n", L);
        }

        /// <summary>
        /// The package never shows anything to the user (the toolkit's Silent mode, and Intune's toasts hidden). The other
        /// mode, "Notify", shows the windows of the package whenever a user is signed in (<see cref="DeployModes"/>).
        /// </summary>
        public static bool IsSilent(PackageSettings s) => DeployModes.Normalize(s?.DeployMode) == DeployModes.Silent;

        private static string Function(string name, List<string> body)
        {
            var L = new List<string> { $"function {name}", "{", "    [CmdletBinding()]", "    param", "    (", "    )", "" };
            L.AddRange(body);
            L.Add("}");
            return string.Join("\r\n", L);
        }

        private static void Mark(List<string> L, string title, string phaseExpr)
        {
            L.Add("    ##================================================");
            L.Add($"    ## MARK: {title}");
            L.Add("    ##================================================");
            L.Add($"    $adtSession.InstallPhase = {phaseExpr}");
            L.Add("");
        }

        private static void AddActions(List<string> L, PackageSettings s, string phase)
        {
            foreach (var a in s.Actions.Where(a => a.Phase == phase)) L.AddRange(ActionCatalog.Generate(a, s.InstallBehavior == "User"));
        }

        private static List<string> InstallBody(PackageSettings s, string installerRel)
        {
            var L = new List<string>();
            bool userContext = s.InstallBehavior == "User";
            Mark(L, "Pre-Install", "\"Pre-$($adtSession.DeploymentType)\"");
            L.AddRange(KeepNewerLines(s));
            // A silent package shows nothing: no message, no countdown (the toolkit closes the applications in use without
            // a dialog). Writing them anyway would only suggest a dialog that never appears.
            // The installation is never deferred: the dialog only appears to warn that an application is about to be closed.
            bool silent = IsSilent(s);
            bool hasProc = s.ProcessesToClose.Count > 0;
            bool hasMsg = !silent && !string.IsNullOrWhiteSpace(s.WelcomeMessage);
            if (hasProc || hasMsg)
            {
                L.Add(silent
                    ? "    ## Silent package: the applications in use are closed without a dialog and the free disk space is checked."
                    : "    ## Welcome dialog: warns that the applications in use are closed, and checks the free disk space. No deferral.");
                L.Add("    $saiwParams = @{");
                if (!silent) L.Add("        PersistPrompt = $true");
                if (s.CheckDiskSpace) L.Add("        CheckDiskSpace = $true");
                if (hasMsg) L.Add("        CustomText = $true");
                L.Add("    }");
                L.Add("    if ($adtSession.AppProcessesToClose.Count -gt 0)");
                L.Add("    {");
                L.Add("        $saiwParams.Add('CloseProcesses', $adtSession.AppProcessesToClose)");
                if (s.CloseAppsCountdown > 0 && !silent) L.Add($"        $saiwParams.Add('CloseProcessesCountdown', {Math.Min(s.CloseAppsCountdown, 3000)})");
                // Blocking execution writes to HKLM, so it is only available when the package runs elevated. A silent package
                // does not block: PSAppDeployToolkit shows a dialog to whoever starts a blocked application, in any mode.
                if (s.BlockExecution && !userContext && !silent) L.Add("        $saiwParams.Add('BlockExecution', $true)");
                L.Add("    }");
                L.Add("    Show-ADTInstallationWelcome @saiwParams");
                L.Add("");
            }
            else
            {
                L.Add("    ## Welcome dialog disabled (no applications to close and no custom message).");
                if (s.CheckDiskSpace)
                {
                    L.Add("    ## Free disk space is still checked (no dialog is shown for it).");
                    L.Add("    Show-ADTInstallationWelcome -CheckDiskSpace");
                }
                L.Add("");
            }
            L.Add("    ## Progress dialog.");
            L.Add(string.IsNullOrWhiteSpace(s.ProgressMessage) ? "    Show-ADTInstallationProgress" : $"    Show-ADTInstallationProgress -StatusMessage {Lit(s.ProgressMessage)}");
            L.Add("");
            if (s.UpdateOnly)
            {
                L.AddRange(WriteNoteLines(s));
                // Not indented: the code of an action is written as it was typed (a here-string ends at the first column).
                L.Add("    ## Whatever stops the update from here on goes through the end of this block (its lines keep their margin).");
                L.Add("    try");
                L.Add("    {");
            }
            // Pre-install actions prepare the device (stop a service, install a dependency): they run before the
            // removal of the versions already installed, so they can help it.
            AddActions(L, s, "PreInstall");
            // The removal and the installer leave their own exit codes after it.
            bool remembersRestart = s.Actions.Any(a => a.Phase == "PreInstall" && (ActionCatalog.LeavesExitCode(a) || a.Type == "RunPowerShell"));
            if (remembersRestart)
            {
                L.Add("    ## A restart one of the actions above needs (a dependency, for example) is also reported after the installation.");
                L.Add("    $j365RestartNeeded = $adtSession.GetExitCode() -in 3010, 1641");
                L.Add("");
            }
            if (s.RemovePreviousVersions) { L.AddRange(RemoveBeforeInstallLines(s, installerRel)); L.Add(""); }
            if (s.RemovePreviousVersions && RemovesUserCopies(s))
            {
                L.Add("    ## Copies installed for one user are not seen by the removal above, which runs as SYSTEM: they are removed as that user.");
                if (s.UpdateOnly) L.Add("    $script:j365UsersServed = $true");
                L.Add("    Invoke-J365UserCleanup");
                L.Add("");
            }
            L.Add("");
            Mark(L, "Install", "$adtSession.DeploymentType");
            L.Add("    ## Installs " + Comment($"{s.AppName} {s.AppVersion}".Trim()) + ".");
            L.Add(InstallCommand(s, installerRel, "Install"));
            if (remembersRestart) L.Add("    if ($j365RestartNeeded -and ($adtSession.GetExitCode() -ne 1641)) { $adtSession.SetExitCode(3010) }");
            L.Add("");
            if (s.UpdateOnly)
            {
                L.AddRange(new[] { "    }", "    catch", "    {", "        Clear-J365UpdateNote", "        throw", "    }" });
                L.AddRange(RemoveNoteLines(s, "The new version is in: the application answers for itself again."));
            }
            L.Add("");
            Mark(L, "Post-Install", "\"Post-$($adtSession.DeploymentType)\"");
            AddActions(L, s, "PostInstall");
            // Written after the post-install actions: a failed action leaves no mark, so Intune tries again.
            if (s.DetectionRequireMark) L.AddRange(WriteMarkLines(s));
            if (silent && (!string.IsNullOrWhiteSpace(s.CompletionMessage) || s.RestartPrompt))
            {
                L.Add("    ## Silent package: no completion message and no restart prompt (a restart the installer needs is left to the user).");
                L.Add("");
            }
            else if (!string.IsNullOrWhiteSpace(s.CompletionMessage))
            {
                L.Add("    ## Message shown when the installation finishes.");
                L.Add($"    Show-ADTInstallationPrompt -Message {Lit(s.CompletionMessage)} -ButtonRightText 'OK' -Icon 'Information' -NoWait");
                L.Add("");
            }
            if (s.RestartPrompt && !silent)
            {
                int cd = Math.Clamp(s.RestartCountdown, 60, 86400);
                L.Add("    ## Asks the user to restart the computer.");
                L.Add($"    Show-ADTInstallationRestartPrompt -CountdownSeconds {cd} -CountdownNoHideSeconds {Math.Min(60, cd)}");
            }
            return L;
        }

        /// <summary>
        /// A newer version than the package is already installed (the application updated itself, or another tool put
        /// it there): the package keeps it, because installing would downgrade it, and only records its mark so the
        /// detection reports it as installed. Browsers and similar applications refuse a profile written by a newer
        /// version, so a downgrade is never done silently.
        /// </summary>
        private static List<string> KeepNewerLines(PackageSettings s)
        {
            var L = new List<string>();
            string version = PackageVersion(s);
            string pattern = KeepPattern(s);
            if (!s.KeepNewerVersion || !Regex.IsMatch(version, @"\d") || pattern.Trim('*', '?', ' ').Length < 3) return L;
            string pat = Lit(pattern);
            L.Add("    ## A newer version than this package is already installed (the application updated itself, or it was installed");
            L.Add("    ## some other way): it is kept, because installing this package would downgrade it. It is the only copy the");
            L.Add("    ## package keeps: the same version and every older one are removed below, before the installation.");
            L.AddRange(NewerVersionFunction());
            L.Add($"    $keptApps = @(Get-ADTApplication -Name {pat} -NameMatch 'Wildcard' | Where-Object {{ Test-J365NewerVersion -Installed $_.DisplayVersion -Package {Lit(version)} }})");
            if (RemovalFamily(s) != null)
            {
                // The removal below also takes the other versions of the product (same upgrade code): a newer one among
                // them is kept like a newer copy found by name, or the package would downgrade it.
                L.Add("    ## A newer version of the same MSI product (same upgrade code) is kept too, whatever name it registered.");
                L.Add("    foreach ($familyCode in @(Get-J365FamilyProductCodes))");
                L.Add("    {");
                L.Add($"        $keptApps += @(Get-ADTApplication -ProductCode $familyCode -ApplicationType 'MSI' | Where-Object {{ ($keptApps.ProductCode -notcontains $_.ProductCode) -and (Test-J365NewerVersion -Installed $_.DisplayVersion -Package {Lit(version)}) }})");
                L.Add("    }");
            }
            L.Add("    if ($keptApps.Count -gt 0)");
            L.Add("    {");
            L.Add("        Write-ADTLogEntry -Message ('A newer version is already installed and is kept (this package would downgrade it): ' + (($keptApps | ForEach-Object { \"$($_.DisplayName) $($_.DisplayVersion)\".Trim() }) -join '; '))");
            if (s.UpdateOnly) L.AddRange(RemoveNoteLines(s, "No update is pending: a newer version is in.").Select(x => x.Length > 0 ? "    " + x : x));
            // The copy that is kept gets the configuration of the package too (registry settings, shortcuts, files): the
            // post-install actions run before the mark, so a failed action leaves no mark and Intune tries again.
            var post = s.Actions.Where(a => a.Phase == "PostInstall").ToList();
            if (post.Count > 0)
            {
                L.Add("        ## The post-install actions of the package also apply to the copy that is kept.");
                foreach (var a in post) L.AddRange(ActionCatalog.Generate(a, s.InstallBehavior == "User", 4));
            }
            if (s.DetectionRequireMark) L.AddRange(WriteMarkLines(s).Select(x => x.Length > 0 ? "    " + x : x));
            L.Add("        return");
            L.Add("    }");
            L.Add("");
            return L;
        }

        /// <summary>
        /// Get-J365VersionKey: <see cref="VersionUtil.Key"/> in PowerShell, with the same patterns. The scripts of the package,
        /// the detection script and Publish-ToIntune.ps1 all carry this text (a test compares them).
        /// </summary>
        internal static List<string> VersionKeyFunction() => new List<string>
        {
            "function Get-J365VersionKey([string]$Version)",
            "{",
            "    # A version as text that sorts as the version does: its numbers, then 0 (a preview: alpha, beta, rc), 1 (the release) or",
            "    # 2 (a service pack, a patch letter, a build) and its name. The architecture and the edition say nothing. Empty: no number.",
            "    $v = ([string]$Version).Trim().ToLowerInvariant()",
            "    $plus = $v.IndexOf('+')",
            "    if ($plus -ge 0) { $v = $v.Substring(0, $plus) }",
            "    $v = [regex]::Replace($v, " + Lit(VersionUtil.QualifierPattern) + ", ' ').Trim()",
            "    $v = [regex]::Replace($v, " + Lit(VersionUtil.SeparatorPattern) + ", '.')",
            "    $v = [regex]::Replace($v, " + Lit(VersionUtil.DatePattern) + ", '$1.$2.$3')",
            "    if (-not [regex]::IsMatch($v, '[0-9]')) { return '' }",
            "    $v = [regex]::Replace($v, " + Lit(VersionUtil.PrefixPattern) + ", '')",
            "    $numbers = [regex]::Match($v, " + Lit(VersionUtil.NumbersPattern) + ").Value",
            "    $parts = @($numbers -split '\\.')",
            "    $key = ''",
            "    for ($i = 0; $i -lt " + VersionUtil.KeyParts + "; $i++)",
            "    {",
            "        $number = if ($i -lt $parts.Count) { ([string]$parts[$i]).TrimStart('0') } else { '' }",
            "        if ($number.Length -gt " + VersionUtil.KeyDigits + ") { $number = $number.Substring(0, " + VersionUtil.KeyDigits + ") }",
            "        $key += $number.PadLeft(" + VersionUtil.KeyDigits + ", '0') + '.'",
            "    }",
            "    $rest = $v.Substring($numbers.Length)",
            "    if ([regex]::IsMatch($rest, " + Lit(VersionUtil.PreviewPattern) + ")) { $key += '0' }",
            "    elseif ([regex]::IsMatch($rest, " + Lit(VersionUtil.PatchPattern) + ")) { $key += '2' }",
            "    else { return ($key + '1') }",
            "    $rest = [regex]::Replace([regex]::Replace($rest, '[^a-z0-9]+', ' ').Trim(), '(?<=[a-z]) (?=[0-9])', '')",
            "    return ($key + [regex]::Replace($rest, '[0-9]+', { param($d) $d.Value.TrimStart('0').PadLeft(" + VersionUtil.KeyDigits + ", '0') }))",
            "}"
        };

        /// <summary>Compare-J365Version: <see cref="VersionUtil.CompareInstalled"/> in PowerShell.</summary>
        internal static List<string> CompareVersionFunction() => new List<string>
        {
            "function Compare-J365Version([string]$Installed, [string]$Package)",
            "{",
            "    # -1: older than the package. 0: the same release. 1: newer. The same numbers with a build or a patch named on one side only",
            "    # are the same release: many applications register '5.0 (Build 1234)' for 5.0, and others only '2.0.1' for 2.0.1-1.",
            "    $a = Get-J365VersionKey $Installed",
            "    $b = Get-J365VersionKey $Package",
            "    if (-not $b) { return 0 }",
            "    if (-not $a) { return -1 }",
            "    $rank = " + VersionUtil.KeyParts * (VersionUtil.KeyDigits + 1),
            "    if ($a.Substring(0, $rank) -eq $b.Substring(0, $rank) -and @('12', '21') -contains ($a.Substring($rank, 1) + $b.Substring($rank, 1))) { return 0 }",
            "    return [System.Math]::Sign([string]::CompareOrdinal($a, $b))",
            "}"
        };

        /// <summary>
        /// Test-J365NewerVersion, written inside a function of the package (four spaces in): true when the installed
        /// version is higher than the version of the package.
        /// </summary>
        internal static List<string> NewerVersionFunction()
        {
            var L = new List<string>
            {
                "function Test-J365NewerVersion([string]$Installed, [string]$Package)",
                "{",
                "    return ((Compare-J365Version $Installed $Package) -gt 0)",
                "}",
                ""
            };
            L.AddRange(CompareVersionFunction());
            L.Add("");
            L.AddRange(VersionKeyFunction());
            return L.Select(x => x.Length == 0 ? x : "    " + x).ToList();
        }

        /// <summary>
        /// The name the kept copy is looked for with: the one the detection uses when it detects by name, so a copy the
        /// package keeps is also one the detection finds (a broader name could keep a copy the detection does not see, and
        /// Intune would report the installation as failed at every check); otherwise the name of the uninstallation.
        /// </summary>
        internal static string KeepPattern(PackageSettings s)
            => ((s.DetectionMethod == "Registry" || s.DetectionMethod == "RegistryAndFile") && !string.IsNullOrWhiteSpace(s.DetectionNamePattern) ? s.DetectionNamePattern
                : string.IsNullOrWhiteSpace(s.UninstallPattern) ? s.DetectionNamePattern : s.UninstallPattern)?.Trim() ?? "";

        private static List<string> UninstallBody(PackageSettings s)
        {
            var L = new List<string>();
            Mark(L, "Pre-Uninstall", "\"Pre-$($adtSession.DeploymentType)\"");
            L.Add(IsSilent(s)
                ? "    ## Silent package: the application is closed without a dialog when it is open."
                : "    ## Asks the user to close the application when it is open (closes automatically after 60 seconds).");
            L.Add("    if ($adtSession.AppProcessesToClose.Count -gt 0)");
            L.Add("    {");
            L.Add(CloseProcessesLine(s));
            L.Add("    }");
            L.Add("");
            L.Add("    ## Progress dialog.");
            L.Add("    Show-ADTInstallationProgress");
            L.Add("");
            AddActions(L, s, "PreUninstall");
            L.Add("");
            Mark(L, "Uninstall", "$adtSession.DeploymentType");
            L.Add("    ## A restart asked for by an action above, or by the removal of one copy, is reported at the end: the next program the");
            L.Add("    ## package starts would replace it.");
            L.Add("    $j365RestartNeeded = $adtSession.GetExitCode() -in 3010, 1641");
            L.Add("    ## Removes the application: every copy found, MSI and EXE. A failed uninstaller fails the uninstallation.");
            L.Add("    $installedCopies = @(Get-J365InstalledCopies)");
            L.Add("    if ($installedCopies.Count -eq 0)");
            L.Add("    {");
            L.Add("        Write-ADTLogEntry -Message 'The application is not installed: nothing to remove.'");
            L.Add("    }");
            L.Add("    foreach ($installedCopy in $installedCopies)");
            L.Add("    {");
            L.Add("        try");
            L.Add("        {");
            L.Add("            Remove-J365InstalledCopy -Application $installedCopy");
            L.Add("        }");
            L.Add("        catch");
            L.Add("        {");
            L.Add($"            if (Test-J365InstallerBusy) {{ Exit-J365Deployment -ExitCode {ExitRetry} -Message ('The uninstaller failed while Windows Installer was busy: ' + $_.Exception.Message + '. Intune tries again') }}");
            if (s.SmartRemoval)
            {
                L.Add("            ## Second chance: the programs still running from the folder of the copy are closed and its uninstaller runs once");
                L.Add("            ## more. Nothing to close, or a second failure: the uninstallation fails as it did.");
                L.Add("            if (-not (Invoke-J365SecondRemoval -Application $installedCopy -KeepFailure)) { throw }");
            }
            else L.Add("            throw");
            L.Add("        }");
            L.Add("        if ($adtSession.GetExitCode() -in 3010, 1641) { $j365RestartNeeded = $true }");
            L.Add("    }");
            L.Add("");
            L.AddRange(VerifyRemovedLines());
            if (RemovesUserCopies(s))
            {
                L.Add("    ## The copies installed for the user who is signed in are removed as that user.");
                L.Add("    Invoke-J365UserCleanup -Uninstall");
                L.Add("");
            }
            L.Add("    if ($j365RestartNeeded -and ($adtSession.GetExitCode() -ne 1641)) { $adtSession.SetExitCode(3010) }");
            L.Add("");
            if (s.DetectionRequireMark) L.AddRange(RemoveMarkLines(s));
            if (s.UpdateOnly) L.AddRange(RemoveNoteLines(s, "No update is pending any more: the application was asked to leave."));
            L.Add("");
            Mark(L, "Post-Uninstallation", "\"Post-$($adtSession.DeploymentType)\"");
            AddActions(L, s, "PostUninstall");
            return L;
        }

        private static List<string> RepairBody(PackageSettings s, string installerRel)
        {
            var L = new List<string>();
            Mark(L, "Pre-Repair", "\"Pre-$($adtSession.DeploymentType)\"");
            L.Add("    if ($adtSession.AppProcessesToClose.Count -gt 0)");
            L.Add("    {");
            L.Add(CloseProcessesLine(s));
            L.Add("    }");
            L.Add("    Show-ADTInstallationProgress");
            L.Add("");
            L.Add("");
            Mark(L, "Repair", "$adtSession.DeploymentType");
            if (s.InstallerType == "MSI") L.Add(InstallCommand(s, installerRel, "Repair"));
            else
            {
                L.Add("    ## Repairing an .exe installer = installing it again over the current version.");
                L.Add(InstallCommand(s, installerRel, "Install"));
            }
            L.Add("");
            L.Add("");
            Mark(L, "Post-Repair", "\"Post-$($adtSession.DeploymentType)\"");
            if (s.DetectionRequireMark) L.AddRange(WriteMarkLines(s));
            return L;
        }

        /// <summary>Closing the applications in use before an uninstallation or a repair (no countdown for a silent package).</summary>
        private static string CloseProcessesLine(PackageSettings s) => IsSilent(s)
            ? "        Show-ADTInstallationWelcome -CloseProcesses $adtSession.AppProcessesToClose"
            : "        Show-ADTInstallationWelcome -CloseProcesses $adtSession.AppProcessesToClose -CloseProcessesCountdown 60";

        /// <summary>
        /// Splits relative .mst transform files out of an MSI argument list ("TRANSFORMS=\"a.mst;b.mst\" ALLUSERS=1") so the
        /// generated script can resolve each .mst in Files\ or SupportFiles\ instead of failing with MSI error 1624.
        /// </summary>
        public static (List<string> RelativeTransforms, string RemainingArgs) SplitMsiTransforms(string args)
        {
            var transforms = new List<string>();
            if (string.IsNullOrWhiteSpace(args)) return (transforms, "");
            var kept = new List<string>();
            foreach (Match tok in Regex.Matches(args, "(?:[^\\s\"]+|\"[^\"]*\")+"))
            {
                string t = tok.Value;
                var m = Regex.Match(t, @"^TRANSFORMS=(.+)$", RegexOptions.IgnoreCase);
                if (!m.Success) { kept.Add(t); continue; }
                string raw = m.Groups[1].Value.Trim().Trim('"');
                var parts = raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                // Keep embedded (:transform) or rooted paths untouched in AdditionalArgumentList; resolve relative .mst files.
                if (parts.Length == 0 || parts.Any(p => p.StartsWith(':') || Path.IsPathRooted(p))) { kept.Add(t); continue; }
                foreach (var p in parts)
                    if (!transforms.Contains(p, StringComparer.OrdinalIgnoreCase)) transforms.Add(p);
            }
            return (transforms, string.Join(" ", kept).Trim());
        }

        /// <summary>What the toolkit throws when Windows Installer stays busy for longer than it waits (10 minutes): it carries no exit code.</summary>
        private const string BusyException = "System.Threading.SynchronizationLockException";

        /// <summary>
        /// The "catch" of a command that waits for Windows Installer. Nothing was started when the wait ends, and the toolkit would
        /// finish with 60001, a failure Intune only tries again hours later.
        /// </summary>
        internal static IEnumerable<string> BusyLines(int margin) => new[]
        {
            $"catch [{BusyException}]",
            "{",
            "    ## Windows Installer stayed busy with another installation and nothing was started: Intune tries again in 5 minutes.",
            $"    Exit-J365Deployment -ExitCode {ExitRetry} -Message ($_.Exception.Message + ' Intune tries again')",
            "}"
        }.Select(l => new string(' ', margin) + l);

        private static string InstallCommand(PackageSettings s, string installerRel, string action)
        {
            string rel = Lit(installerRel);
            string args = (s.InstallArgs ?? "").Trim();
            if (s.InstallerType == "MSI")
            {
                string c = $"    Start-ADTMsiProcess -Action '{action}' -FilePath (Join-Path -Path $adtSession.DirFiles -ChildPath {rel})";
                if (action == "Install" && args.Length > 0)
                {
                    var (msts, rest) = SplitMsiTransforms(args);
                    if (msts.Count > 0)
                    {
                        var mstExprs = msts.Select(m => $"$(if (Test-Path -LiteralPath (Join-Path -Path $adtSession.DirFiles -ChildPath {Lit(m)})) {{ Join-Path -Path $adtSession.DirFiles -ChildPath {Lit(m)} }} else {{ Join-Path -Path $adtSession.DirSupportFiles -ChildPath {Lit(m)} }})");
                        c += $" -Transforms @({string.Join(", ", mstExprs)})";
                        if (rest.Length > 0) c += $" -AdditionalArgumentList {Lit(rest)}";
                    }
                    else
                    {
                        c += $" -AdditionalArgumentList {Lit(args)}";
                    }
                }
                if (action == "Install") c = MinorUpdateLines(s, rel, args, c);
                return string.Join("\r\n", new[] { "    try", "    {" }
                    .Concat(c.Split("\r\n").Select(l => l.Length > 0 ? "    " + l : l))
                    .Concat(new[] { "    }" }).Concat(BusyLines(4)));
            }
            var native = NativeSetup(s, args);
            string cmd = $"        Start-ADTProcess -FilePath (Join-Path -Path $adtSession.DirFiles -ChildPath {rel})";
            if (native.LogArgument != null) cmd += $" -ArgumentList ({Lit(native.Arguments)} + \" {native.LogArgument}\")";
            else if (native.Arguments.Length > 0) cmd += $" -ArgumentList {Lit(native.Arguments)}";
            if (s.WaitForChildProcesses) cmd += " -WaitForChildProcesses";
            cmd += " -WaitForMsiExec";
            string setup = Lit(SetupName(installerRel));
            var lines = new List<string>
            {
                "    ## -WaitForMsiExec: a setup that runs an MSI inside (Adobe, InstallShield, WiX Burn...) waits for Windows Installer",
                "    ## instead of colliding with another installation; still busy after the wait, the package ends with 1618 (retry)."
            };
            lines.AddRange(native.Comments);
            if (native.LogArgument != null) lines.Add("    $setupLog = Join-Path -Path $adtSession.LogPath -ChildPath ($adtSession.InstallName + '_Setup.log')");
            lines.AddRange(new[]
            {
                "    try",
                "    {",
                cmd,
                "    }",
                "    catch",
                "    {",
                "        ## The setup failed while Windows Installer or another copy of it was busy (two apps of the same product at",
                "        ## once, an update): Intune tries again in 5 minutes (1618) instead of reporting a failure.",
                $"        if (($_.Exception -is [{BusyException}]) -or (Test-J365InstallerBusy -SetupName {setup})) {{ Exit-J365Deployment -ExitCode {ExitRetry} -Message ('The setup failed while Windows Installer or another setup was busy: ' + $_.Exception.Message + ' Intune tries again') }}"
            });
            if (native.Hints.Count > 0)
            {
                lines.Add($"        ## What the exit code means for a setup made with {native.Technology}, for whoever reads the log.");
                lines.Add("        $setupHint = switch ($adtSession.GetExitCode()) { " + string.Join(" ", native.Hints.Select(h => $"{h.Code.ToString(CultureInfo.InvariantCulture)} {{ {Lit(h.Text)} }}")) + " }");
                lines.Add($"        if ($setupHint) {{ Write-ADTLogEntry -Message ({Lit(native.Technology + ": ")} + $setupHint) -Severity 3 }}");
            }
            lines.Add("        throw");
            lines.Add("    }");
            return string.Join("\r\n", lines);
        }

        /// <summary>What the package knows about the setup of an .exe from its technology.</summary>
        internal sealed class NativeSetupInfo
        {
            /// <summary>Technology of the setup; "" when it is not known.</summary>
            public string Technology = "";
            /// <summary>The arguments of the package, plus the fixed ones the technology gains.</summary>
            public string Arguments = "";
            /// <summary>Argument that names the log of the setup, as the inside of a PowerShell "..." string that uses $setupLog; null when there is none.</summary>
            public string LogArgument;
            /// <summary>Comment lines of the script that say what was added.</summary>
            public List<string> Comments = new();
            /// <summary>Exit codes of the technology and what each one means.</summary>
            public List<(int Code, string Text)> Hints = new();
        }

        /// <summary>
        /// What the technology of an .exe setup lets the package do better than a blind command: a log written by the
        /// setup itself (the reason of a failure is there, not in the exit code), the restart a silent setup needs
        /// reported to Intune, and the meaning of its exit codes. Nothing is added when the technology is not known, when
        /// the package has no arguments (it is not silent), or when the arguments already say it.
        /// </summary>
        internal static NativeSetupInfo NativeSetup(PackageSettings s, string args)
        {
            args = (args ?? "").Trim();
            var info = new NativeSetupInfo { Arguments = args };
            string tech = (s?.InstallerTechnology ?? "").Trim();
            if (s == null || s.InstallerType != "EXE" || tech.Length == 0) return info;
            info.Technology = tech;
            bool Has(string pattern) => Regex.IsMatch(args, pattern, RegexOptions.IgnoreCase);
            switch (tech)
            {
                case "Inno Setup":
                    info.Hints.AddRange(new[]
                    {
                        (1, "the setup failed to initialize."),
                        (2, "the setup was cancelled before the installation started (it may be asking a question: check the silent arguments)."),
                        (3, "a fatal error occurred while preparing the installation."),
                        (4, "a fatal error occurred during the installation."),
                        (5, "the installation was cancelled while it was running."),
                        (7, "the 'Preparing to Install' stage decided that the setup cannot go on (an application in use, or a requirement that is missing)."),
                        (8, "the setup cannot go on until the computer is restarted.")
                    });
                    break;
                case "NSIS":
                    info.Hints.AddRange(new[]
                    {
                        (1, "the setup was cancelled (it may not accept the silent mode, or a requirement it checks is missing)."),
                        (2, "the script of the setup stopped the installation (a requirement it checks is missing).")
                    });
                    break;
            }
            if (!s.NativeInstallerLog || args.Length == 0) return info;
            switch (tech)
            {
                case "Inno Setup":
                    if (Has(@"(^|\s)/NORESTART(\s|$)") && !Has(@"(^|\s)/RESTARTEXITCODE="))
                    {
                        info.Arguments = args + " /RESTARTEXITCODE=3010";
                        info.Comments.Add("    ## /RESTARTEXITCODE=3010: a restart the setup needs is reported to Intune (soft reboot) instead of being hidden by /NORESTART.");
                    }
                    if (!Has(@"(^|\s)/LOG(=|\s|$)")) info.LogArgument = "/LOG=`\"$setupLog`\"";
                    break;
                case "WiX Burn":
                    if (!Has(@"(^|\s)[/-](l|log)(\s|$)")) info.LogArgument = "/log `\"$setupLog`\"";
                    break;
                case "Advanced Installer":
                    if (!Has(@"(^|\s)/l[*a-z!+]*(\s|$)")) info.LogArgument = "/L*V `\"$setupLog`\"";
                    break;
                case "BitRock InstallBuilder":
                    if (!Has(@"--debugtrace")) info.LogArgument = "--debugtrace `\"$setupLog`\"";
                    break;
            }
            if (info.LogArgument != null)
                info.Comments.Add($"    ## {tech}: the setup writes a log of its own, kept next to the log of the toolkit (the reason of a failure is there).");
            return info;
        }

        /// <summary>
        /// An MSI with the product code of the package and an older version is a minor update of the product: Windows
        /// Installer installs it over the copy only when asked to reinstall from the new package, and the toolkit skips
        /// an MSI whose product code is installed. It matters when the installed copy is not removed first.
        /// </summary>
        private static string MinorUpdateLines(PackageSettings s, string rel, string args, string normal)
        {
            string code = MsiCode(s);
            string version = Ascii(s.AppVersion ?? "").Trim();
            bool removedFirst = s.RemovePreviousVersions && !s.InstallIfRemovalFails;
            if (code == null || removedFirst || !Regex.IsMatch(version, @"\d") || Regex.IsMatch(args, @"(^|\s)REINSTALL(MODE)?=", RegexOptions.IgnoreCase)) return normal;
            var (msts, rest) = SplitMsiTransforms(args);
            string minor = $"        Start-ADTMsiProcess -Action 'Install' -FilePath (Join-Path -Path $adtSession.DirFiles -ChildPath {rel})";
            if (msts.Count > 0)
            {
                var mstExprs = msts.Select(m => $"$(if (Test-Path -LiteralPath (Join-Path -Path $adtSession.DirFiles -ChildPath {Lit(m)})) {{ Join-Path -Path $adtSession.DirFiles -ChildPath {Lit(m)} }} else {{ Join-Path -Path $adtSession.DirSupportFiles -ChildPath {Lit(m)} }})");
                minor += $" -Transforms @({string.Join(", ", mstExprs)})";
            }
            minor += $" -AdditionalArgumentList {Lit(("REINSTALL=ALL REINSTALLMODE=vomus " + rest).Trim())} -SkipMSIAlreadyInstalledCheck";
            var L = new List<string>();
            // The comparison of versions is written once in the function: the check that keeps a newer copy has it too.
            if (KeepNewerLines(s).Count == 0) L.AddRange(NewerVersionFunction());
            L.AddRange(new[]
            {
                "    ## The same product code with an older version is installed: a minor update of the MSI. Windows Installer",
                "    ## updates that copy only when asked to reinstall from the new package (REINSTALL=ALL REINSTALLMODE=vomus);",
                "    ## the toolkit alone would skip the MSI as already installed and the old version would stay.",
                $"    $sameProduct = @(Get-ADTApplication -ProductCode {Lit(code)} -ApplicationType 'MSI')",
                $"    if (($sameProduct.Count -gt 0) -and (Test-J365NewerVersion -Installed {Lit(version)} -Package ([System.String]$sameProduct[0].DisplayVersion)))",
                "    {",
                $"        Write-ADTLogEntry -Message \"Minor update: $($sameProduct[0].DisplayName) $($sameProduct[0].DisplayVersion) has the product code of this package and is updated from it to {Ascii(version).Replace("\"", "").Replace("`", "").Replace("$", "")}.\"",
                minor,
                "    }",
                "    else",
                "    {",
                "    " + normal,
                "    }"
            });
            return string.Join("\r\n", L);
        }

        /// <summary>
        /// After the uninstallation: anything still registered makes the deployment fail, instead of reporting
        /// "uninstalled" to Intune while the program stays (an .exe that registers no silent uninstaller and whose setup
        /// technology is not recognised is not started). The package mark stays, so the detection keeps telling the truth.
        /// </summary>
        private static List<string> VerifyRemovedLines() => new List<string>
        {
            "    ## Checks that nothing is left.",
            "    $remainingApps = @(Wait-J365CopiesRemoved)",
            "    if ($remainingApps.Count -gt 0)",
            "    {",
            $"        if (Test-J365InstallerBusy) {{ Exit-J365Deployment -ExitCode {ExitRetry} -Message ('Still installed after the uninstallation while Windows Installer was busy: ' + (Format-J365Copies -Application $remainingApps) + '. Intune tries again') }}",
            $"        Exit-J365Deployment -ExitCode {ExitUninstallLeftCopy} -Message ('Still installed after the uninstallation (no silent uninstaller was found, or it failed): ' + (Format-J365Copies -Application $remainingApps))",
            "    }",
            ""
        };

        /// <summary>
        /// The Windows Installer product code of the package, as {GUID}: the MSI itself, or the MSI a setup program installs
        /// (Adobe Reader, InstallShield setups), known from the catalog. Null when the field holds no GUID (an uninstall key
        /// name such as "{GUID}_is1" or "7-Zip").
        /// </summary>
        public static string MsiCode(PackageSettings s)
        {
            if (s == null || !(s.InstallerType is "MSI" or "EXE")) return null;
            return Guid.TryParse((s.MsiProductCode ?? "").Trim(), out var g) && g != Guid.Empty ? g.ToString("B").ToUpperInvariant() : null;
        }

        /// <summary>
        /// An .exe of the catalog that installs an MSI, with no uninstall switches of its own: the product code its removal
        /// relies on (msiexec /x), which the catalog gave. Null for an .exe outside the catalog, where a code typed for the
        /// detection may be the key of a setup that is not an MSI, so its warning about switches stays.
        /// </summary>
        public static string ExeMsiCode(PackageSettings s)
            => s != null && s.InstallerType == "EXE" && !string.IsNullOrEmpty(s.CatalogId) && string.IsNullOrWhiteSpace(s.UninstallExeArgs) ? MsiCode(s) : null;

        // ------------------------------------------------------------------ removal of installed copies

        /// <summary>How long the package waits for an uninstaller that finishes in the background, before it says what is left.</summary>
        public const int RemovalWaitSeconds = 30;

        /// <summary>Silent switches of the uninstallers of Inno Setup, used for a copy that registered no silent command.</summary>
        public const string InnoSilentSwitches = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART";

        /// <summary>
        /// The functions the installation and the uninstallation share to remove what is installed, written once at the top
        /// of the script: which copies are installed (by name, and by the product code of the package), how each one is
        /// removed, and what is still there afterwards.
        /// <para>Each copy is removed the way it can be removed without a window: an MSI by its product code (msiexec /x); an
        /// .exe with the switches of the package, or with the silent command it registered, or - when it registered none -
        /// with the switches of its setup technology (Inno Setup by its key name, NSIS by the manifest of the uninstaller).
        /// An .exe nobody knows how to silence is not started: as SYSTEM its window would wait for an answer forever.</para>
        /// </summary>
        private static List<string> RemovalHelpers(PackageSettings s)
        {
            string pat = Lit(s.UninstallPattern);
            string code = MsiCode(s);
            string family = RemovalFamily(s);
            string ua = (s.UninstallExeArgs ?? "").Trim();
            bool userContext = s.InstallBehavior == "User";
            var L = new List<string>
            {
                "##================================================",
                "## MARK: Removal of installed copies",
                "##================================================",
                ""
            };
            if (family != null) L.AddRange(FamilyHelpers(family));
            L.AddRange(new[]
            {
                "function Get-J365InstalledCopies",
                "{",
                code == null
                    ? "    ## Every installed copy of the application: the programs with its name, MSI and EXE."
                    : "    ## Every installed copy of the application: the programs with its name (MSI and EXE) and the MSI with the product code of this package.",
                $"    $found = @(Get-ADTApplication -Name {pat} -NameMatch 'Wildcard')"
            });
            if (code != null)
            {
                // The product of this package also when its name does not match the pattern (counted once when it does).
                L.Add($"    $found += @(Get-ADTApplication -ProductCode {Lit(code)} -ApplicationType 'MSI' | Where-Object {{ $found.ProductCode -notcontains $_.ProductCode }})");
            }
            if (family != null)
            {
                // Every version of the product shares the upgrade code: found also when a version registered another name.
                L.Add("    ## The other versions of the same MSI product (same upgrade code), whatever name they registered.");
                L.Add("    foreach ($familyCode in @(Get-J365FamilyProductCodes))");
                L.Add("    {");
                L.Add("        $found += @(Get-ADTApplication -ProductCode $familyCode -ApplicationType 'MSI' | Where-Object { $found.ProductCode -notcontains $_.ProductCode })");
                L.Add("    }");
            }
            if (userContext)
            {
                // Non-elevated user package: machine-wide copies in HKLM cannot be uninstalled without administrator rights.
                // The toolkit gives the key of an entry in PSPath (RegistryKeyPath is read too, for a toolkit that names it so).
                L.Add("    $found = @($found | Where-Object { $j365Key = if ($_.PSObject.Properties['PSPath']) { [System.String]$_.PSPath } elseif ($_.PSObject.Properties['RegistryKeyPath']) { [System.String]$_.RegistryKeyPath } else { '' }; $j365Key -notmatch '^(?i)(Microsoft\\.PowerShell\\.Core\\\\Registry::)?(HKEY_LOCAL_MACHINE|HKLM:?)\\\\' })");
            }
            L.AddRange(new[]
            {
                "    $found",
                "}",
                "",
                "function Format-J365Copies",
                "{",
                "    param ($Application)",
                "    (@($Application) | ForEach-Object { \"$($_.DisplayName) $($_.DisplayVersion)\".Trim() }) -join '; '",
                "}",
                "",
            });
            L.AddRange(SilentSwitchFunction(false));
            L.AddRange(CommandProductCodeFunction(pat, "Write-ADTLogEntry -Severity 2 -Message"));
            L.AddRange(CopyKeyFunction());
            L.Add("");
            L.Add("## The copies whose uninstaller was not started (no silent command, or a command that names another product).");
            L.Add("$script:j365NotStarted = @()");
            L.AddRange(new[]
            {
                "",
                "function Remove-J365InstalledCopy",
                "{",
                "    param ($Application)",
                "    $script:j365CodeBefore = if ($adtSession -and $adtSession.PSObject.Methods['GetExitCode']) { $adtSession.GetExitCode() } else { 0 }",
                "    ## The toolkit knows the product code of a Windows Installer product only when the key of its entry is the code.",
                "    $hasCode = $Application.PSObject.Properties['ProductCode'] -and $Application.ProductCode",
                "    if ($Application.WindowsInstaller -and $hasCode)",
                "    {",
                "        ## Windows Installer: msiexec /x by the product code.",
                "        Uninstall-ADTApplication -InstalledApplication $Application",
                "        return",
                "    }",
                "    ## Some installers create a custom Uninstall key while their UninstallString runs msiexec.exe. The toolkit marks",
                "    ## such an entry as Windows Installer without a product code and skips it: the code is read from the command.",
                "    $rawCmd = (@('UninstallString', 'QuietUninstallString') | ForEach-Object { if ($Application.PSObject.Properties[$_]) { [System.String]$Application.$_ } }) -join ' '",
                "    $msiGuid = Get-J365CommandProductCode -Entry $Application",
                "    if ($msiGuid -eq '!')",
                "    {",
                "        ## Its command would remove another product: nothing is started (and nothing is tried again for it).",
                "        $script:j365NotStarted += (Get-J365CopyKey -Application $Application)",
                "        return",
                "    }",
                "    if ($msiGuid)",
                "    {",
                "        $msiProc = Start-Process -FilePath (Join-Path -Path $env:SystemRoot -ChildPath 'System32\\msiexec.exe') -ArgumentList ('/x ' + $msiGuid + ' /qn REBOOT=ReallySuppress') -Wait -PassThru -NoNewWindow",
                "        if ($msiProc.ExitCode -notin @(0, 1605, 1641, 3010)) { $adtSession.SetExitCode($msiProc.ExitCode); throw \"msiexec /x $msiGuid exited with $($msiProc.ExitCode).\" }",
                "        ## A restart Windows Installer asks for is reported like the toolkit reports it for its own removals.",
                "        if ($msiProc.ExitCode -in @(1641, 3010)) { $adtSession.SetExitCode(3010) }",
                "        return",
                "    }",
                "    if ($Application.WindowsInstaller)",
                "    {",
                "        ## A Windows Installer entry whose command names no product code: left to the toolkit, which logs why it skips it.",
                "        $script:j365NotStarted += (Get-J365CopyKey -Application $Application)",
                "        Uninstall-ADTApplication -InstalledApplication $Application",
                "        return",
                "    }",
                "    ## -WaitForChildProcesses: many uninstallers (NSIS, 7-Zip) copy themselves to %TEMP%, start the copy and exit at",
                "    ## once. Without waiting for that copy the removal 'finishes' while the program is still installed.",
                "    ## -PassThru: the toolkit records the exit code of an MSI it removes, and not of an .exe that asks for a restart."
            });
            const string ended = " -WaitForChildProcesses -PassThru | ForEach-Object { if ($_.ExitCode -in 1641, 3010) { $adtSession.SetExitCode(3010) } }";
            if (ua.Length > 0)
            {
                L.Add("    ## The silent switches this package gives to the .exe uninstaller (preserving /allusers or /currentuser when registered by Electron NSIS).");
                L.Add($"    $pkgSwitches = {Lit(ua)}");
                L.Add("    if (($rawCmd -match '(?i)(?:^|\\s)(/(?:allusers|currentuser))(?:\\s|$)') -and ($pkgSwitches -notmatch '(?i)/(?:allusers|currentuser)'))");
                L.Add("    {");
                L.Add("        Uninstall-ADTApplication -InstalledApplication $Application -ArgumentList ($Matches[1] + ' ' + $pkgSwitches)" + ended);
                L.Add("    }");
                L.Add("    else");
                L.Add("    {");
                L.Add($"        Uninstall-ADTApplication -InstalledApplication $Application -ArgumentList {Lit(ua)}" + ended);
                L.Add("    }");
            }
            else
            {
                L.AddRange(new[]
                {
                    "    if (-not [System.String]::IsNullOrWhiteSpace($Application.QuietUninstallString))",
                    "    {",
                    "        ## The silent command the program registered.",
                    "        Uninstall-ADTApplication -InstalledApplication $Application" + ended,
                    "        return",
                    "    }",
                    "    $copy = Format-J365Copies -Application $Application",
                    "    $switches = Get-J365SilentSwitches -Application $Application",
                    "    if ($switches)",
                    "    {",
                    "        Write-ADTLogEntry -Message \"[$copy] registers no silent uninstall command: its uninstaller is started with the switches of its setup technology ($switches).\"",
                    "        Uninstall-ADTApplication -InstalledApplication $Application -ArgumentList $switches" + ended,
                    "        return",
                    "    }",
                    "    ## Not started: without silent switches its window would wait for an answer nobody can give.",
                    "    $script:j365NotStarted += (Get-J365CopyKey -Application $Application)",
                    "    Write-ADTLogEntry -Message \"[$copy] registers no silent uninstall command and its setup technology was not recognised: it was not removed.\" -Severity 2"
                });
            }
            L.AddRange(new[]
            {
                "}",
                "",
                "function Wait-J365CopiesRemoved",
                "{",
                $"    ## What is still installed. An uninstaller that finishes in the background gets up to {RemovalWaitSeconds} seconds.",
                "    $remaining = @(Get-J365InstalledCopies)",
                $"    $deadline = [System.DateTime]::UtcNow.AddSeconds({RemovalWaitSeconds})",
                "    $delay = 1",
                "    while (($remaining.Count -gt 0) -and ([System.DateTime]::UtcNow -lt $deadline))",
                "    {",
                "        Start-Sleep -Seconds $delay",
                "        if ($delay -lt 5) { $delay = [System.Math]::Min(5, $delay * 2) }",
                "        $remaining = @(Get-J365InstalledCopies)",
                "    }",
            });
            if (s.SmartRemoval) L.Add("    if ($remaining.Count -gt 0) { $remaining = @(Invoke-J365RemovalRecovery -Application $remaining) }");
            L.AddRange(new[]
            {
                "    $remaining",
                "}",
                "",
                "function Test-J365InstallerBusy",
                "{",
                "    ## True while Windows Installer is busy (another installation holds its mutex: an app Intune installs at the same",
                "    ## time, an update) or while another copy of this setup runs: the deployment then asks Intune to try again.",
                "    param ([System.String]$SetupName)",
                "    if (!(Test-ADTMutexAvailability -MutexName 'Global\\_MSIExecute')) { return $true }",
                "    if ($SetupName -and @(Get-Process -Name ([System.IO.Path]::GetFileNameWithoutExtension($SetupName)) -ErrorAction Ignore).Count -gt 0) { return $true }",
                "    return $false",
                "}",
                "",
                "function Exit-J365Deployment",
                "{",
                "    ## Ends the deployment with an exit code of this package (PSAppDeployToolkit keeps 60000-68999 for itself and",
                "    ## 60001 for any error): Intune shows the code, and the log says why.",
                "    param ([System.Int32]$ExitCode, [System.String]$Message)",
                "    Write-ADTLogEntry -Message ($Message + ' (exit code ' + $ExitCode + ')') -Severity 3"
            });
            if (s.UpdateOnly) L.Add("    Clear-J365UpdateNote");
            L.AddRange(new[] { "    Close-ADTSession -ExitCode $ExitCode", "}" });
            if (s.UpdateOnly) L.AddRange(NoteHelpers(s));
            if (s.SmartRemoval) L.AddRange(RecoveryHelpers());
            if (RemovesUserCopies(s)) L.AddRange(UserCopyHelpers(s));
            return L;
        }

        /// <summary>
        /// Before the installation: every copy already installed is removed, and what is left decides what happens next.
        /// By default the installation stops (the new version is never installed next to an old one, and Intune reports the
        /// failure with the reason in the log); with <see cref="PackageSettings.InstallIfRemovalFails"/> the new version is
        /// installed over the copy that could not be removed.
        /// </summary>
        private static List<string> RemoveBeforeInstallLines(PackageSettings s, string installerRel = null)
        {
            string setup = Lit(SetupName(installerRel));
            var L = new List<string>
            {
                "    ## Existing versions: every copy already installed is removed first, then the new version is installed.",
                "    ## No detection rule is consulted here: the removal runs whenever a copy is found (Get-J365InstalledCopies).",
                "    $existingApps = @(Get-J365InstalledCopies)",
                "    if ($existingApps.Count -eq 0)",
                "    {",
                "        Write-ADTLogEntry -Message 'No version already installed was found: nothing to remove.'",
                "    }",
                "    else",
                "    {",
                "        Write-ADTLogEntry -Message ('Versions already installed, removed before installing: ' + (Format-J365Copies -Application $existingApps))",
                // The toolkit records the exit code of a failed process before it throws: restored, so a failed removal
                // (judged below by what is still installed) does not make the whole installation report that code.
                "        $j365ExitCode = $adtSession.GetExitCode()",
                "        foreach ($existingApp in $existingApps)",
                "        {",
                "            try",
                "            {",
                "                Remove-J365InstalledCopy -Application $existingApp",
                "            }",
                "            catch",
                "            {",
                "                Write-ADTLogEntry -Message \"Could not remove the previous version: $($_.Exception.Message)\" -Severity 2",
                "                $adtSession.SetExitCode($j365ExitCode)",
                "            }",
                "        }",
                "        if ($adtSession.GetExitCode() -in 3010, 1641) { Write-ADTLogEntry -Message 'The removal asked for a restart, to take away files of the old version that were in use. The installer of the new version says whether the package needs one.' }",
                "        $remainingApps = @(Wait-J365CopiesRemoved)",
                "        if ($remainingApps.Count -gt 0)",
                "        {"
            };
            if (s.InstallIfRemovalFails)
            {
                L.Add("            ## This package installs over a copy that could not be removed.");
                L.Add("            Write-ADTLogEntry -Message ('Still installed after the removal (the new version is installed over it): ' + (Format-J365Copies -Application $remainingApps)) -Severity 2");
            }
            else
            {
                L.Add("            ## The new version is never installed next to a copy that could not be removed: the installation stops here,");
                L.Add($"            ## with a code of its own ({ExitRemovalFailed}), or asks Intune to try again (1618) while something else installs.");
                L.Add($"            if (Test-J365InstallerBusy -SetupName {setup}) {{ Exit-J365Deployment -ExitCode {ExitRetry} -Message ('Still installed after the removal while Windows Installer or another setup was busy: ' + (Format-J365Copies -Application $remainingApps) + '. Intune tries again') }}");
                L.Add($"            Exit-J365Deployment -ExitCode {ExitRemovalFailed} -Message ('Still installed after the removal: ' + (Format-J365Copies -Application $remainingApps) + '. The installation was stopped so that two versions do not end up side by side. Give the package the silent switches of the uninstaller, or allow it to install over a copy that cannot be removed.')");
            }
            L.Add("        }");
            L.Add("    }");
            return L;
        }

        // ------------------------------------------------------------------ 3.1: MSI family, recovery, per-user copies

        /// <summary>
        /// Get-J365CommandProductCode: the product code in the uninstall command of an entry that runs msiexec under a key
        /// that is not the code. Nothing when the command does not run msiexec; "!" when it names a product that is not
        /// this application (the entry of that product has another name: an add-in whose command changes the suite it
        /// belongs to), because removing it would remove more than was asked. <paramref name="pattern"/> is the
        /// PowerShell expression of the name of the application; <paramref name="log"/> the command that writes the log.
        /// </summary>
        internal static List<string> CommandProductCodeFunction(string pattern, string log) => new List<string>
        {
            "",
            "function Get-J365CommandProductCode",
            "{",
            "    ## The product code in the uninstall command of an entry that runs msiexec (\"MsiExec.exe /X{GUID}\" under a key",
            "    ## that is not the code): the first code after msiexec, never one further on in the text. '!' when that product",
            "    ## is registered with another name: it is not this application (an add-in whose command changes its suite).",
            "    param ($Entry)",
            "    $guid = '\\{[0-9A-Fa-f]{8}-(?:[0-9A-Fa-f]{4}-){3}[0-9A-Fa-f]{12}\\}'",
            "    foreach ($property in @('UninstallString', 'QuietUninstallString'))",
            "    {",
            "        if (-not $Entry.PSObject.Properties[$property]) { continue }",
            "        if ([System.String]$Entry.$property -notmatch \"(?i)\\bmsiexec(?:\\.exe)?\\b[^\\r\\n{]*($guid)\") { continue }",
            "        $code = $Matches[1].ToUpperInvariant()",
            "        foreach ($hive in @([Microsoft.Win32.RegistryHive]::LocalMachine, [Microsoft.Win32.RegistryHive]::CurrentUser))",
            "        {",
            "            foreach ($view in @([Microsoft.Win32.RegistryView]::Registry64, [Microsoft.Win32.RegistryView]::Registry32))",
            "            {",
            "                $name = ''",
            "                try",
            "                {",
            "                    $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey($hive, $view)",
            "                    try",
            "                    {",
            "                        $key = $base.OpenSubKey('SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\' + $code)",
            "                        if ($key) { try { $name = [System.String]$key.GetValue('DisplayName') } finally { $key.Close() } }",
            "                    }",
            "                    finally { $base.Close() }",
            "                }",
            "                catch { }",
            $"                if ($name -and ($name -notlike {pattern}))",
            "                {",
            $"                    {log} \"The uninstall command of [$($Entry.DisplayName)] runs msiexec for $code, which is [$name]: another product, so it is not removed.\"",
            "                    return '!'",
            "                }",
            "            }",
            "        }",
            "        return $code",
            "    }",
            "}"
        };

        /// <summary>Get-J365CopyKey: what tells one installed copy from another (the key of its entry, when the toolkit gives it).</summary>
        private static List<string> CopyKeyFunction() => new List<string>
        {
            "",
            "function Get-J365CopyKey",
            "{",
            "    param ($Application)",
            "    if ($Application.PSObject.Properties['PSPath'] -and $Application.PSPath) { return [System.String]$Application.PSPath }",
            "    $child = if ($Application.PSObject.Properties['PSChildName']) { [System.String]$Application.PSChildName } else { '' }",
            "    return \"$($Application.DisplayName)|$($Application.DisplayVersion)|$child\"",
            "}"
        };

        /// <summary>
        /// Get-J365SilentSwitches: the silent switches of an .exe uninstaller that registered none, from the technology of
        /// its file. <paramref name="standalone"/>: the form used by the script that runs as the user, which has no
        /// toolkit (it takes the key name, the command and the file instead of an application of the toolkit).
        /// </summary>
        internal static List<string> SilentSwitchFunction(bool standalone)
        {
            var L = new List<string>
            {
                "function Get-J365SilentSwitches",
                "{",
                "    ## An .exe uninstaller that registered no silent command: the switches of its setup technology, when it is recognised.",
                "    param ($Application)",
                "    ## Inno Setup registers its uninstall key as '<AppId>_is1'.",
                $"    if ([System.String]$Application.PSChildName -like '*_is1') {{ return {Lit(InnoSilentSwitches)} }}",
                "    $rawCmd = if ($Application.PSObject.Properties['UninstallString']) { [System.String]$Application.UninstallString } else { '' }",
                "    $scopeFlag = if ($rawCmd -match '(?i)(?:^|\\s)(/(?:allusers|currentuser))(?:\\s|$)') { $Matches[1] } else { '' }",
                "    $file = [System.String]$Application.UninstallStringFilePath",
                "    if ([System.String]::IsNullOrWhiteSpace($file) -or -not (Test-Path -LiteralPath $file -PathType Leaf)) { return $null }",
                "    try",
                "    {",
                "        ## Scans the first 4 MB (and last 512 KB when larger) in both ASCII and UTF-16LE for known uninstaller stubs.",
                "        $stream = [System.IO.File]::Open($file, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)",
                "        try",
                "        {",
                "            $buffer = New-Object -TypeName 'System.Byte[]' -ArgumentList ([System.Int32][System.Math]::Min($stream.Length, 4194304))",
                "            $read = 0",
                "            while ($read -lt $buffer.Length)",
                "            {",
                "                $count = $stream.Read($buffer, $read, $buffer.Length - $read)",
                "                if ($count -le 0) { break }",
                "                $read += $count",
                "            }",
                "            $tail = $null; $tailRead = 0",
                "            if ($stream.Length -gt $buffer.Length)",
                "            {",
                "                $tailLen = [System.Int32][System.Math]::Min($stream.Length - $buffer.Length, 524288)",
                "                # UTF-16 text starts at even offsets: an odd start would hide every marker of the tail.",
                "                if ((($stream.Length - $tailLen) % 2) -ne 0) { $tailLen-- }",
                "                $tail = New-Object -TypeName 'System.Byte[]' -ArgumentList $tailLen",
                "                $null = $stream.Seek(-$tailLen, [System.IO.SeekOrigin]::End)",
                "                while ($tailRead -lt $tailLen)",
                "                {",
                "                    $count = $stream.Read($tail, $tailRead, $tailLen - $tailRead)",
                "                    if ($count -le 0) { break }",
                "                    $tailRead += $count",
                "                }",
                "            }",
                "        }",
                "        finally",
                "        {",
                "            $stream.Dispose()",
                "        }",
                "        $text = [System.Text.Encoding]::ASCII.GetString($buffer, 0, $read)",
                "        $utext = [System.Text.Encoding]::Unicode.GetString($buffer, 0, $read)",
                "        if ($tailRead -gt 0)",
                "        {",
                "            $text += [System.Text.Encoding]::ASCII.GetString($tail, 0, $tailRead)",
                "            $utext += [System.Text.Encoding]::Unicode.GetString($tail, 0, $tailRead)",
                "        }",
                "        if ($text.Contains('Nullsoft.NSIS') -or $text.Contains('NullsoftInst') -or $utext.Contains('NullsoftInst')) { return $(if ($scopeFlag) { \"$scopeFlag /S\" } else { '/S' }) }",
                "        if ($text.Contains('.wixburn') -or $utext.Contains('.wixburn') -or $text.Contains('WixBurnManifest') -or $utext.Contains('WixBundleProviderKey')) { return '/uninstall /quiet /norestart' }",
                "        if ($text.Contains('BitRock InstallBuilder') -or $text.Contains('--unattendedmodeui') -or $utext.Contains('BitRock InstallBuilder')) { return '--mode unattended --unattendedmodeui none' }",
                "        if ($text.Contains('install4j') -or $utext.Contains('install4j')) { return '-q' }",
                "        if ($text.Contains('Inno Setup') -or $utext.Contains('Inno Setup') -or $text.Contains('JR.Inno.Setup')) { return " + Lit(InnoSilentSwitches) + " }",
                "        if ($text.Contains('QtInstallerFramework') -or $text.Contains('QInstaller::') -or $utext.Contains('QtInstallerFramework')) { return '--default-answer --confirm-command purge' }",
                "        if ($text.Contains('Velopack') -or $utext.Contains('Velopack')) { return '--uninstall --silent' }",
                "        if ($text.Contains('InstallAnywhere') -or $text.Contains('LaunchAnywhere') -or $utext.Contains('InstallAnywhere')) { return '-i silent' }",
                "        if ($text.Contains('Squirrel.Windows') -or $text.Contains('SquirrelSetup') -or $utext.Contains('Squirrel.Windows')) { return '--uninstall -s' }",
                "        if (($rawCmd -match '(?i)--uninstall') -and ($text.Contains('--force-uninstall') -or $utext.Contains('--force-uninstall')))",
                "        {",
                "            $existingArgs = if ($Application.PSObject.Properties['UninstallStringArgumentList'] -and $Application.UninstallStringArgumentList) { [System.String]$Application.UninstallStringArgumentList } else { '--uninstall' }",
                "            return ($existingArgs + ' --force-uninstall').Trim()",
                "        }",
                "    }",
                "    catch",
                "    {",
                "        Write-ADTLogEntry -Message \"Could not read the uninstaller [$file]: $($_.Exception.Message)\" -Severity 2",
                "    }",
                "    return $null",
                "}"
            };
            if (!standalone) return L;
            var swaps = new (string From, string To)[]
            {
                ("    param ($Application)", "    param ([System.String]$KeyName, [System.String]$RawCommand, [System.String]$File, [System.String]$Arguments)"),
                ("[System.String]$Application.PSChildName -like", "$KeyName -like"),
                ("    $rawCmd = if ($Application.PSObject.Properties['UninstallString']) { [System.String]$Application.UninstallString } else { '' }", "    $rawCmd = $RawCommand"),
                ("    $file = [System.String]$Application.UninstallStringFilePath", "    $file = [System.Environment]::ExpandEnvironmentVariables($File)"),
                ("$existingArgs = if ($Application.PSObject.Properties['UninstallStringArgumentList'] -and $Application.UninstallStringArgumentList) { [System.String]$Application.UninstallStringArgumentList } else { '--uninstall' }", "$existingArgs = if ($Arguments) { $Arguments } else { '--uninstall' }"),
                ("Write-ADTLogEntry -Message \"Could not read the uninstaller [$file]: $($_.Exception.Message)\" -Severity 2", "Write-J365Log \"Could not read the uninstaller [$file]: $($_.Exception.Message)\""),
            };
            foreach (var (from, to) in swaps)
            {
                int at = L.FindIndex(l => l.Contains(from));
                if (at < 0) throw new InvalidOperationException("Get-J365SilentSwitches changed: " + from);
                L[at] = L[at].Replace(from, to);
            }
            if (L.Any(l => l.Contains("$Application") || l.Contains("-ADT"))) throw new InvalidOperationException("Get-J365SilentSwitches still needs the toolkit.");
            return L;
        }


        /// <summary>The upgrade code of the package as {GUID}; null when it has none.</summary>
        public static string UpgradeCode(PackageSettings s)
            => s != null && MsiReader.NormalizeGuid(s.MsiUpgradeCode) is { Length: > 0 } g ? g : null;

        /// <summary>
        /// The upgrade code whose products the package removes with the copies it finds by name: only that of an MSI
        /// that removes the earlier versions of its own product when it installs (a major upgrade): its versions replace
        /// each other. Products that share an upgrade code to be installed side by side are left alone. Null otherwise.
        /// </summary>
        public static string RemovalFamily(PackageSettings s) => s != null && s.MsiMajorUpgrade ? UpgradeCode(s) : null;

        /// <summary>
        /// PowerShell expression that turns the 32 characters Windows Installer writes under its registry keys ($packed,
        /// upper case) back into a product code: the first three groups reversed, the characters of every other byte swapped.
        /// </summary>
        private const string UnpackGuid = "'{' + (-join $packed[7..0]) + '-' + (-join $packed[11..8]) + '-' + (-join $packed[15..12]) + '-' + (-join $packed[17, 16, 19, 18]) + '-' + (-join $packed[21, 20, 23, 22, 25, 24, 27, 26, 29, 28, 31, 30]) + '}'";

        /// <summary>
        /// The products Windows Installer registered under the upgrade code of the package: every version of the product
        /// shares that code, so a version that registered another name (or none) is found too.
        /// </summary>
        private static List<string> FamilyHelpers(string upgradeCode) => new List<string>
        {
            "function Get-J365FamilyProductCodes",
            "{",
            $"    ## The product codes registered under the upgrade code {upgradeCode} of this package: every version of the product.",
            "    ## Read from the 64-bit view of the registry, where Windows Installer keeps them for both architectures.",
            "    $codes = @()",
            $"    $family = {Lit(MsiReader.PackedGuid(upgradeCode))}",
            "    $roots = @(",
            "        @([Microsoft.Win32.RegistryHive]::LocalMachine, 'SOFTWARE\\Classes\\Installer\\UpgradeCodes\\'),",
            "        @([Microsoft.Win32.RegistryHive]::LocalMachine, 'SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Installer\\UpgradeCodes\\'),",
            "        @([Microsoft.Win32.RegistryHive]::CurrentUser, 'Software\\Microsoft\\Installer\\UpgradeCodes\\')",
            "    )",
            "    foreach ($root in $roots)",
            "    {",
            "        try",
            "        {",
            "            $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey($root[0], [Microsoft.Win32.RegistryView]::Registry64)",
            "            try",
            "            {",
            "                $key = $base.OpenSubKey($root[1] + $family)",
            "                if (-not $key) { continue }",
            "                try { $names = @($key.GetValueNames()) } finally { $key.Close() }",
            "                foreach ($name in $names)",
            "                {",
            "                    if ($name -notmatch '^[0-9A-Fa-f]{32}$') { continue }",
            "                    $packed = $name.ToUpperInvariant()",
            $"                    $code = [System.Guid]({UnpackGuid})",
            "                    if ($codes -notcontains $code) { $codes += $code }",
            "                }",
            "            }",
            "            finally { $base.Close() }",
            "        }",
            "        catch { }",
            "    }",
            "    $codes",
            "}",
            ""
        };

        /// <summary>
        /// The second chance of a copy that is still installed after its removal: an entry whose program is gone is taken
        /// out of "Installed apps", and for any other copy the programs still running from its folder are closed and its
        /// uninstaller runs once more. Only the folder of the application itself is touched, never a shared one.
        /// </summary>
        private static List<string> RecoveryHelpers() => new List<string>
        {
            "",
            "function Test-J365AppFolder",
            "{",
            "    ## True for a folder that belongs to one application: it exists, it is at least two levels below the root of its",
            "    ## drive, and it is neither Windows, nor a profile, nor one of the folders every application shares.",
            "    param ([System.String]$Path)",
            "    if ([System.String]::IsNullOrWhiteSpace($Path)) { return $false }",
            "    $raw = [System.Environment]::ExpandEnvironmentVariables($Path.Trim().Trim('\"'))",
            "    if ($raw -notmatch '^[A-Za-z]:\\\\') { return $false }",
            "    try { $full = [System.IO.Path]::GetFullPath($raw).TrimEnd('\\') } catch { return $false }",
            "    if ($full -notmatch '^[A-Za-z]:\\\\[^\\\\]+\\\\[^\\\\]+') { return $false }",
            "    if (-not (Test-Path -LiteralPath $full -PathType Container)) { return $false }",
            "    $windows = ([System.String]$env:SystemRoot).TrimEnd('\\')",
            "    if ($windows -and (($full -ieq $windows) -or $full.StartsWith($windows + '\\', [System.StringComparison]::OrdinalIgnoreCase))) { return $false }",
            "    foreach ($shared in @($env:ProgramFiles, ${env:ProgramFiles(x86)}, $env:ProgramW6432, $env:CommonProgramFiles, ${env:CommonProgramFiles(x86)}, $env:CommonProgramW6432, $env:ProgramData, $env:PUBLIC))",
            "    {",
            "        if ($shared -and ($full -ieq ([System.String]$shared).TrimEnd('\\'))) { return $false }",
            "    }",
            "    if ($full -match '(?i)^[A-Za-z]:\\\\Users\\\\[^\\\\]+(\\\\(AppData(\\\\(Local(\\\\(Programs|Temp))?|LocalLow|Roaming))?|Desktop|Documents|Downloads))?$') { return $false }",
            "    ## Common Files holds components several applications use, WindowsApps the packaged apps of every user.",
            "    foreach ($common in @($env:CommonProgramFiles, ${env:CommonProgramFiles(x86)}, $env:CommonProgramW6432))",
            "    {",
            "        if ($common -and $full.StartsWith(([System.String]$common).TrimEnd('\\') + '\\', [System.StringComparison]::OrdinalIgnoreCase)) { return $false }",
            "    }",
            "    if ($full -match '(?i)\\\\WindowsApps(\\\\|$)') { return $false }",
            "    return $true",
            "}",
            "",
            "function Stop-J365CopyProcesses",
            "{",
            "    ## Closes the programs running from the folder of an installed copy (its helpers, its tray agent, its updater):",
            "    ## they keep its files open and make its uninstaller fail. Returns how many were closed.",
            "    param ($Application)",
            "    $folder = [System.String]$Application.InstallLocation",
            "    if ([System.String]::IsNullOrWhiteSpace($folder))",
            "    {",
            "        $file = [System.String]$Application.UninstallStringFilePath",
            "        if (-not [System.String]::IsNullOrWhiteSpace($file) -and ($file -match '^[A-Za-z]:\\\\')) { $folder = [System.IO.Path]::GetDirectoryName($file) }",
            "    }",
            "    if (-not (Test-J365AppFolder -Path $folder)) { return 0 }",
            "    $prefix = [System.IO.Path]::GetFullPath([System.Environment]::ExpandEnvironmentVariables($folder.Trim().Trim('\"'))).TrimEnd('\\') + '\\'",
            "    ## A folder other applications are installed in too is the folder of a suite, not of this copy (Microsoft 365 Apps,",
            "    ## Visio and Project share one): closing what runs from it would close programs nobody asked to remove.",
            "    $mine = @(Get-J365InstalledCopies | ForEach-Object { Get-J365CopyKey -Application $_ }) + (Get-J365CopyKey -Application $Application)",
            "    foreach ($other in @(Get-ADTApplication))",
            "    {",
            "        if (-not $other.PSObject.Properties['InstallLocation'] -or ($mine -contains (Get-J365CopyKey -Application $other))) { continue }",
            "        $place = [System.String]$other.InstallLocation",
            "        if ([System.String]::IsNullOrWhiteSpace($place)) { continue }",
            "        try { $place = [System.IO.Path]::GetFullPath([System.Environment]::ExpandEnvironmentVariables($place.Trim().Trim('\"'))).TrimEnd('\\') + '\\' } catch { continue }",
            "        if ($place.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase))",
            "        {",
            "            Write-ADTLogEntry -Message \"[$prefix] is also the folder of [$($other.DisplayName)]: the programs running from it are not closed.\"",
            "            return 0",
            "        }",
            "    }",
            "    $closed = 0",
            "    foreach ($process in @(Get-Process -ErrorAction Ignore))",
            "    {",
            "        $path = $null",
            "        ## GetFullPath also writes a short (8.3) name in full, as it did for the folder: both are compared alike.",
            "        try { $path = [System.String]$process.Path; if ($path) { $path = [System.IO.Path]::GetFullPath($path) } } catch { }",
            "        if (-not $path -or ($process.Id -eq $PID) -or -not $path.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase)) { continue }",
            "        try",
            "        {",
            "            Stop-Process -Id $process.Id -Force -ErrorAction Stop",
            "            Write-ADTLogEntry -Message \"Closed [$($process.ProcessName)], which was running from [$prefix].\"",
            "            $closed++",
            "        }",
            "        catch",
            "        {",
            "            Write-ADTLogEntry -Message \"Could not close [$($process.ProcessName)]: $($_.Exception.Message)\" -Severity 2",
            "        }",
            "    }",
            "    if ($closed -gt 0) { Start-Sleep -Seconds 2 }",
            "    return $closed",
            "}",
            "",
            "function Test-J365OrphanEntry",
            "{",
            "    ## True for an entry of \"Installed apps\" whose program is gone: the uninstaller it names no longer exists, and",
            "    ## neither does the folder it registered, on a drive that is there. Such a leftover of a broken uninstallation",
            "    ## would stop every installation. Windows Installer products are never judged here: msiexec knows them.",
            "    param ($Application)",
            "    if ($Application.WindowsInstaller) { return $false }",
            "    if (-not $Application.PSObject.Properties['PSPath'] -or [System.String]::IsNullOrWhiteSpace([System.String]$Application.PSPath)) { return $false }",
            "    $file = [System.Environment]::ExpandEnvironmentVariables(([System.String]$Application.UninstallStringFilePath).Trim().Trim('\"'))",
            "    $folder = [System.Environment]::ExpandEnvironmentVariables(([System.String]$Application.InstallLocation).Trim().Trim('\"'))",
            "    if (($file -notmatch '^[A-Za-z]:\\\\.') -or ($folder -notmatch '^[A-Za-z]:\\\\.')) { return $false }",
            "    if (-not (Test-Path -LiteralPath $file.Substring(0, 3)) -or -not (Test-Path -LiteralPath $folder.Substring(0, 3))) { return $false }",
            "    return (-not (Test-Path -LiteralPath $file)) -and (-not (Test-Path -LiteralPath $folder))",
            "}",
            "",
            "function Invoke-J365SecondRemoval",
            "{",
            "    ## Closes the programs still running from the folder of a copy and runs its uninstaller once more. True when that",
            "    ## second removal ended without an error. -KeepFailure: a second failure keeps its exit code (the caller reports it).",
            "    param ($Application, [switch]$KeepFailure)",
            "    ## A copy whose uninstaller was never started (no silent command, or a command that names another product) would not",
            "    ## be removed the second time either: nothing is closed for it.",
            "    if ($script:j365NotStarted -contains (Get-J365CopyKey -Application $Application)) { return $false }",
            "    $before = $script:j365CodeBefore",
            "    $closed = Stop-J365CopyProcesses -Application $Application",
            "    if ($closed -le 0) { return $false }",
            "    $copy = Format-J365Copies -Application $Application",
            "    Write-ADTLogEntry -Message \"[$copy] could not be removed: $closed program(s) still running from its folder were closed and its uninstaller runs once more.\"",
            "    try",
            "    {",
            "        Remove-J365InstalledCopy -Application $Application",
            "        if ($null -ne $before) { $adtSession.SetExitCode($before) }",
            "        return $true",
            "    }",
            "    catch",
            "    {",
            "        Write-ADTLogEntry -Message \"The second removal of [$copy] failed: $($_.Exception.Message)\" -Severity 2",
            "        if (-not $KeepFailure -and ($null -ne $before)) { $adtSession.SetExitCode($before) }",
            "        return $false",
            "    }",
            "}",
            "",
            "function Invoke-J365RemovalRecovery",
            "{",
            "    ## A second chance for what is still installed after its removal. Returns what is left afterwards.",
            "    param ($Application)",
            "    $retried = $false",
            "    foreach ($copy in @($Application))",
            "    {",
            "        if (Test-J365OrphanEntry -Application $copy)",
            "        {",
            "            Write-ADTLogEntry -Message \"[$(Format-J365Copies -Application $copy)] is an orphan entry (its uninstaller and its folder no longer exist): removed from the list of installed applications.\" -Severity 2",
            "            try { Remove-Item -LiteralPath $copy.PSPath -Recurse -Force -ErrorAction Stop }",
            "            catch { Write-ADTLogEntry -Message \"Could not remove the orphan entry: $($_.Exception.Message)\" -Severity 2 }",
            "            continue",
            "        }",
            "        if (Invoke-J365SecondRemoval -Application $copy) { $retried = $true }",
            "    }",
            "    $left = @(Get-J365InstalledCopies)",
            "    if ($retried)",
            "    {",
            $"        $deadline = [System.DateTime]::UtcNow.AddSeconds({RemovalWaitSeconds})",
            "        while (($left.Count -gt 0) -and ([System.DateTime]::UtcNow -lt $deadline))",
            "        {",
            "            Start-Sleep -Seconds 2",
            "            $left = @(Get-J365InstalledCopies)",
            "        }",
            "    }",
            "    $left",
            "}"
        };

        /// <summary>File name, in SupportFiles, of the script that removes the copies of the current user.</summary>
        public const string UserCleanupFile = "J365-UserCleanup.ps1";

        /// <summary>Name of the Active Setup entry of a package (one per application).</summary>
        public static string UserCleanupKey(PackageSettings s) => "J365.UserCleanup." + MarkId(s);

        /// <summary>Minutes one uninstaller of a per-user copy may take before the script moves on.</summary>
        public const int UserCleanupMinutesPerCopy = 5;

        /// <summary>
        /// True when the package removes the copies installed for one user: a package that runs as SYSTEM, set to remove
        /// them, with a name precise enough to look for (three characters besides the wildcards).
        /// </summary>
        public static bool RemovesUserCopies(PackageSettings s)
            => s != null && PerUserCopies.Applies(s) && (s.UninstallPattern ?? "").Trim().Trim('*', '?', ' ').Length >= 3;

        /// <summary>
        /// Copies installed for one user. Each user has a list of "Installed apps" of their own, which a package that runs
        /// as SYSTEM does not see: they are found in the registry hive of every user who is signed in, and removed by a
        /// script of the package that runs as the user (<see cref="UserCleanupScript"/>).
        /// </summary>
        private static List<string> UserCopyHelpers(PackageSettings s)
        {
            bool allUsers = PerUserCopies.Of(s) == PerUserCopies.AllUsers;
            string key = Lit(UserCleanupKey(s));
            string description = Lit((Ascii(s.AppName ?? "").Trim() + " (per-user copies)").Trim());
            var L = new List<string>
            {
                "",
                "function Get-J365UserCopies",
                "{",
                "    ## Copies installed for one user: each user has a list of \"Installed apps\" of their own, which the removal above",
                "    ## does not see while the package runs as SYSTEM. Read from the registry hive of every user who is signed in.",
                "    $copies = @()",
                "    try",
                "    {",
                "        $users = [Microsoft.Win32.Registry]::Users",
                "        foreach ($sid in $users.GetSubKeyNames())",
                "        {",
                "            ## Accounts of the domain or of the computer (S-1-5-21) and of Microsoft Entra ID (S-1-12-1).",
                "            if ($sid -notmatch '^S-1-(5-21|12-1)(-\\d+)+$') { continue }",
                "            $key = $users.OpenSubKey($sid + '\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall')",
                "            if (-not $key) { continue }",
                "            try",
                "            {",
                "                foreach ($sub in $key.GetSubKeyNames())",
                "                {",
                "                    $entry = $key.OpenSubKey($sub)",
                "                    if (-not $entry) { continue }",
                "                    try { $name = [System.String]$entry.GetValue('DisplayName'); $version = [System.String]$entry.GetValue('DisplayVersion') }",
                "                    finally { $entry.Close() }",
                $"                    if ($name -and ($name -like {Lit((s.UninstallPattern ?? "").Trim())})) {{ $copies += [pscustomobject]@{{ Sid = $sid; DisplayName = $name; DisplayVersion = $version }} }}",
                "                }",
                "            }",
                "            finally { $key.Close() }",
                "        }",
                "    }",
                "    catch",
                "    {",
                "        Write-ADTLogEntry -Message \"Could not read the applications installed per user: $($_.Exception.Message)\" -Severity 2",
                "    }",
                "    $copies",
                "}",
                "",
                "function Invoke-J365UserCleanup",
                "{",
                $"    ## Copies installed for one user are removed by {UserCleanupFile}, a script of this package that runs as that user",
                "    ## (an uninstaller started as SYSTEM would look in the profile of SYSTEM). It is copied to a folder only",
                "    ## administrators can write to. Nothing here stops the deployment: a copy that stays is said in the log.",
                "    param ([switch]$Uninstall)",
                "    $j365Code = $adtSession.GetExitCode()",
                "    $target = $null",
                "    try",
                "    {",
                "        $userCopies = @(Get-J365UserCopies)"
            };
            // Nothing installed for a user and nothing to register: the package goes on without touching anything.
            if (!allUsers) L.Add("        if ($userCopies.Count -eq 0) { return }");
            L.AddRange(new[]
            {
                $"        $source = Join-Path -Path $adtSession.DirSupportFiles -ChildPath {Lit(UserCleanupFile)}",
                "        $folder = Join-Path -Path ([System.Environment]::GetFolderPath('ProgramFiles')) -ChildPath 'J365\\IntunePSApp\\UserCleanup'",
                // Set-ADTActiveSetup copies a file of Files\ with the name of the stub over it: the name is one no file of a package has.
                $"        $target = Join-Path -Path $folder -ChildPath {Lit(UserCleanupKey(s) + ".ps1")}",
                "        $mode = if ($Uninstall) { ' -Uninstall' } else { '' }",
                "        $present = Test-Path -LiteralPath $source -PathType Leaf"
            });
            if (allUsers)
            {
                L.AddRange(new[]
                {
                    "        if ($present)",
                    "        {",
                    "            ## Active Setup: Windows runs the script once for every user at their next sign-in, so the copies of the users",
                    "            ## who are not signed in now are removed too. The user who is signed in is served right below. -Detach: Windows",
                    "            ## runs Active Setup before the desktop appears, so the script goes on in the background and the sign-in is not held.",
                    "            $null = New-Item -Path $folder -ItemType Directory -Force",
                    "            Copy-Item -LiteralPath $source -Destination $target -Force",
                    $"            if ($Uninstall) {{ Set-ADTActiveSetup -StubExePath $target -Arguments '-Detach -Uninstall' -Key {key} -Description {description} -ExecutionPolicy Bypass -NoExecuteForCurrentUser }}",
                    $"            else {{ Set-ADTActiveSetup -StubExePath $target -Arguments '-Detach' -Key {key} -Description {description} -ExecutionPolicy Bypass -NoExecuteForCurrentUser }}",
                    "        }"
                });
            }
            if (allUsers) L.Add("        if ($userCopies.Count -eq 0) { return }");
            L.AddRange(new[]
            {
                "        Write-ADTLogEntry -Message ('Copies installed for one user: ' + (Format-J365Copies -Application $userCopies))",
                "        if (-not $present) { throw \"$source is not in the package.\" }",
                "        $activeUser = (Get-ADTEnvironmentTable).RunAsActiveUser",
                "        $activeSid = if ($activeUser) { [System.String]$activeUser.SID } else { '' }",
                "        $mine = @($userCopies | Where-Object { $_.Sid -eq $activeSid })",
                "        if ($mine.Count -eq 0)",
                "        {",
                allUsers
                    ? "            Write-ADTLogEntry -Message 'None of them belongs to the user who is signed in now: each one is removed when its user signs in.'"
                    : "            Write-ADTLogEntry -Message 'None of them belongs to the user who is signed in now: they stay installed.' -Severity 2",
                "            return",
                "        }",
                "        $null = New-Item -Path $folder -ItemType Directory -Force",
                "        Copy-Item -LiteralPath $source -Destination $target -Force",
                "        $shell = Join-Path -Path $env:SystemRoot -ChildPath 'System32\\WindowsPowerShell\\v1.0\\powershell.exe'",
                "        Start-ADTProcessAsUser -FilePath $shell -ArgumentList \"-ExecutionPolicy Bypass -NoProfile -NoLogo -NonInteractive -WindowStyle Hidden -File `\"$target`\"$mode\" -CreateNoWindow -Timeout (New-TimeSpan -Minutes 30) -TimeoutAction SilentlyContinue -IgnoreExitCodes '*'",
                "        $left = @(Get-J365UserCopies | Where-Object { $_.Sid -eq $activeSid })",
                "        if ($left.Count -gt 0) { Write-ADTLogEntry -Message ('Still installed for the user who is signed in (a newer version that is kept, or an uninstaller with no silent mode): ' + (Format-J365Copies -Application $left) + '. The log of the removal is in %LOCALAPPDATA%\\J365\\IntunePSApp\\Logs of that user.') -Severity 2 }",
                "        else { Write-ADTLogEntry -Message 'The copies installed for the user who is signed in were removed.' }",
                "    }",
                "    catch",
                "    {",
                "        Write-ADTLogEntry -Message \"The copies installed per user could not be removed now: $($_.Exception.Message)\" -Severity 2",
                "        $adtSession.SetExitCode($j365Code)",
                "    }"
            });
            if (!allUsers)
            {
                L.AddRange(new[]
                {
                    "    finally",
                    "    {",
                    "        ## The copy of the script is of this run only.",
                    "        if ($target -and (Test-Path -LiteralPath $target -PathType Leaf)) { Remove-Item -LiteralPath $target -Force -ErrorAction SilentlyContinue }",
                    "    }"
                });
            }
            L.Add("}");
            return L;
        }

        /// <summary>
        /// The script that removes the copies installed for the current user, in ASCII. It runs as that user, without the
        /// toolkit and without elevation: started by the package for the user who is signed in, and by Active Setup at the
        /// next sign-in of every other user when the package removes the copies of all users. It always ends with 0 (a
        /// sign-in must never fail because of it): what it does is written to a log in the profile of the user.
        /// </summary>
        public static string UserCleanupScript(PackageSettings s)
        {
            string pattern = (s.UninstallPattern ?? "").Trim();
            string version = PackageVersion(s);
            bool keepNewer = s.KeepNewerVersion && Regex.IsMatch(version ?? "", @"\d");
            string switches = (s.UninstallExeArgs ?? "").Trim();
            var L = new List<string>
            {
                "<#",
                $"    {AppInfo.Name} - removes the copies of an application installed for the current user",
                $"    Application : {Comment($"{s.AppName} {s.AppVersion}")}",
                $"    Generated by: {AppInfo.Name} ({AppInfo.RepoUrl})",
                "    Runs as the user, never elevated: every user has a list of \"Installed apps\" of their own, which a package",
                "    that runs as SYSTEM cannot uninstall. It is started by the package for the user who is signed in and, when the",
                "    package removes the copies of all users, by Active Setup at the next sign-in of each other user.",
                "    -Uninstall  : the application is being uninstalled, so a newer copy is removed too.",
                "    Result      : always 0. What was removed, kept or left is written to the log:",
                "                  %LOCALAPPDATA%\\J365\\IntunePSApp\\Logs",
                "#>",
                "[CmdletBinding()]",
                "param ([switch]$Uninstall, [switch]$Detach)",
                "",
                "if ($Detach)",
                "{",
                "    ## Started by Active Setup, which Windows runs before the desktop appears: the removal goes on in the background,",
                "    ## in a process of its own, so the sign-in of the user is not held by an uninstaller.",
                "    try",
                "    {",
                "        $again = '-ExecutionPolicy Bypass -NoProfile -NoLogo -NonInteractive -WindowStyle Hidden -File \"' + $PSCommandPath + '\"'",
                "        if ($Uninstall) { $again += ' -Uninstall' }",
                "        $null = Start-Process -FilePath (Join-Path -Path $env:SystemRoot -ChildPath 'System32\\WindowsPowerShell\\v1.0\\powershell.exe') -ArgumentList $again -WindowStyle Hidden",
                "    }",
                "    catch { }",
                "    exit 0",
                "}",
                "",
                "$ErrorActionPreference = 'Stop'",
                $"$NamePattern = {Lit(AsciiWildcard(pattern))}",
                $"$PackageVersion = {Lit(Ascii(version ?? ""))}",
                $"$KeepNewer = {(keepNewer ? "$true" : "$false")}",
                $"$PackageSwitches = {Lit(Ascii(switches))}",
                $"$WaitMinutes = {UserCleanupMinutesPerCopy.ToString(CultureInfo.InvariantCulture)}",
                "$logFolder = Join-Path -Path ([System.Environment]::GetFolderPath('LocalApplicationData')) -ChildPath 'J365\\IntunePSApp\\Logs'",
                $"$logFile = Join-Path -Path $logFolder -ChildPath {Lit(MarkId(s) + "_UserCleanup.log")}",
                "",
                "function Write-J365Log([string]$Message)",
                "{",
                "    ## The log never stops the removal: a folder that cannot be written to is ignored.",
                "    try",
                "    {",
                "        if (-not (Test-Path -LiteralPath $logFolder -PathType Container)) { $null = New-Item -Path $logFolder -ItemType Directory -Force }",
                "        if ((Test-Path -LiteralPath $logFile -PathType Leaf) -and ((Get-Item -LiteralPath $logFile).Length -gt 524288)) { Remove-Item -LiteralPath $logFile -Force }",
                "        Add-Content -LiteralPath $logFile -Value ('{0:yyyy-MM-dd HH:mm:ss} {1}' -f [System.DateTime]::Now, $Message) -Encoding UTF8",
                "    }",
                "    catch { }",
                "}",
                ""
            };
            L.AddRange(NewerVersionFunction().Select(x => x.StartsWith("    ", StringComparison.Ordinal) ? x.Substring(4) : x));
            L.Add("");
            L.AddRange(SilentSwitchFunction(true));
            L.AddRange(CommandProductCodeFunction("$NamePattern", "Write-J365Log"));
            L.AddRange(new[]
            {
                "",
                "function Get-J365OwnCopies",
                "{",
                "    ## The applications with the name of the package in the list of \"Installed apps\" of the current user.",
                "    $list = @()",
                "    $root = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall')",
                "    if (-not $root) { return $list }",
                "    try",
                "    {",
                "        foreach ($sub in $root.GetSubKeyNames())",
                "        {",
                "            $entry = $root.OpenSubKey($sub)",
                "            if (-not $entry) { continue }",
                "            try",
                "            {",
                "                $name = [System.String]$entry.GetValue('DisplayName')",
                "                if (-not $name -or ($name -notlike $NamePattern)) { continue }",
                "                $list += [pscustomobject]@{",
                "                    KeyName              = $sub",
                "                    DisplayName          = $name",
                "                    DisplayVersion       = [System.String]$entry.GetValue('DisplayVersion')",
                "                    UninstallString      = [System.String]$entry.GetValue('UninstallString')",
                "                    QuietUninstallString = [System.String]$entry.GetValue('QuietUninstallString')",
                "                    WindowsInstaller     = ([System.String]$entry.GetValue('WindowsInstaller') -eq '1')",
                "                }",
                "            }",
                "            finally { $entry.Close() }",
                "        }",
                "    }",
                "    finally { $root.Close() }",
                "    $list",
                "}",
                "",
                "function Split-J365Command([string]$Command)",
                "{",
                "    ## The file and the arguments of a registered command: \"C:\\folder\\uninstall.exe\" /x, or without quotes (then the",
                "    ## file ends at the first .exe that exists, because its folder may have spaces).",
                "    $text = ([System.String]$Command).Trim()",
                "    if ($text -match '^\"([^\"]+)\"\\s*(.*)$') { return @($Matches[1], $Matches[2]) }",
                "    foreach ($m in [regex]::Matches($text, '(?i)\\.(exe|com|bat|cmd)(?=\\s|$)'))",
                "    {",
                "        $file = $text.Substring(0, $m.Index + $m.Length)",
                "        if (Test-Path -LiteralPath ([System.Environment]::ExpandEnvironmentVariables($file)) -PathType Leaf) { return @($file, $text.Substring($m.Index + $m.Length).Trim()) }",
                "    }",
                "    @($text, '')",
                "}",
                "",
                "function Remove-J365OwnCopy($Copy)",
                "{",
                "    ## Each copy is removed the way it can be removed without a window. One nobody knows how to silence is not started.",
                "    $label = \"$($Copy.DisplayName) $($Copy.DisplayVersion)\".Trim()",
                "    $guid = '\\{[0-9A-Fa-f]{8}-(?:[0-9A-Fa-f]{4}-){3}[0-9A-Fa-f]{12}\\}'",
                "    $file = $null; $arguments = ''",
                "    $ownCode = $Copy.WindowsInstaller -and ($Copy.KeyName -match \"^$guid$\")",
                "    $commandCode = if ($ownCode) { $null } else { Get-J365CommandProductCode -Entry $Copy }",
                "    ## Its command would remove another product: nothing is started.",
                "    if ($commandCode -eq '!') { return }",
                "    if ($ownCode)",
                "    {",
                "        ## Windows Installer: msiexec /x by the product code.",
                "        $file = Join-Path -Path $env:SystemRoot -ChildPath 'System32\\msiexec.exe'",
                "        $arguments = '/x ' + $Copy.KeyName + ' /qn /norestart'",
                "    }",
                "    elseif ($commandCode)",
                "    {",
                "        ## A custom key whose command runs msiexec: the product code is read from the command.",
                "        $file = Join-Path -Path $env:SystemRoot -ChildPath 'System32\\msiexec.exe'",
                "        $arguments = '/x ' + $commandCode + ' /qn /norestart'",
                "    }",
                "    elseif ($PackageSwitches)",
                "    {",
                "        ## The silent switches this package gives to the .exe uninstaller (keeping /allusers or /currentuser when registered).",
                "        $parts = Split-J365Command $Copy.UninstallString",
                "        $file = $parts[0]; $arguments = $PackageSwitches",
                "        if (($Copy.UninstallString -match '(?i)(?:^|\\s)(/(?:allusers|currentuser))(?:\\s|$)') -and ($PackageSwitches -notmatch '(?i)/(?:allusers|currentuser)')) { $arguments = $Matches[1] + ' ' + $PackageSwitches }",
                "    }",
                "    elseif ($Copy.QuietUninstallString)",
                "    {",
                "        ## The silent command the program registered.",
                "        $parts = Split-J365Command $Copy.QuietUninstallString",
                "        $file = $parts[0]; $arguments = [System.String]$parts[1]",
                "    }",
                "    elseif ($Copy.UninstallString)",
                "    {",
                "        ## No silent command registered: the switches of the setup technology of the uninstaller, when it is recognised.",
                "        $parts = Split-J365Command $Copy.UninstallString",
                "        $file = $parts[0]",
                "        $arguments = Get-J365SilentSwitches -KeyName $Copy.KeyName -RawCommand $Copy.UninstallString -File $file -Arguments ([System.String]$parts[1])",
                "        if (-not $arguments)",
                "        {",
                "            Write-J365Log \"Left installed: [$label] registers no silent uninstall command and its setup technology was not recognised.\"",
                "            return",
                "        }",
                "    }",
                "    if (-not $file)",
                "    {",
                "        Write-J365Log \"Left installed: [$label] registers no uninstall command.\"",
                "        return",
                "    }",
                "    $file = [System.Environment]::ExpandEnvironmentVariables($file)",
                "    Write-J365Log \"Removing [$label]: `\"$file`\" $arguments\"",
                "    ## Windows PowerShell 5.1 refuses an empty -ArgumentList; the handle is read so the exit code is kept.",
                "    if ($arguments) { $process = Start-Process -FilePath $file -ArgumentList $arguments -PassThru -WindowStyle Hidden }",
                "    else { $process = Start-Process -FilePath $file -PassThru -WindowStyle Hidden }",
                "    $null = $process.Handle",
                "    if (-not $process.WaitForExit($WaitMinutes * 60000))",
                "    {",
                "        Write-J365Log \"The uninstaller of [$label] is still running after $WaitMinutes minutes: it is left to finish.\"",
                "        return",
                "    }",
                "    Write-J365Log \"The uninstaller of [$label] ended with $($process.ExitCode).\"",
                "}",
                "",
                "try",
                "{",
                "    $copies = @(Get-J365OwnCopies)",
                "    if ($copies.Count -eq 0) { exit 0 }",
                "    Write-J365Log ('Installed for this user: ' + (($copies | ForEach-Object { \"$($_.DisplayName) $($_.DisplayVersion)\".Trim() }) -join '; '))",
                "    foreach ($copy in $copies)",
                "    {",
                "        if ($KeepNewer -and -not $Uninstall -and (Test-J365NewerVersion -Installed $copy.DisplayVersion -Package $PackageVersion))",
                "        {",
                "            Write-J365Log \"Kept: [$($copy.DisplayName) $($copy.DisplayVersion)] is newer than the package ($PackageVersion).\"",
                "            continue",
                "        }",
                "        try { Remove-J365OwnCopy $copy }",
                "        catch { Write-J365Log \"[$($copy.DisplayName)] could not be removed: $($_.Exception.Message)\" }",
                "    }",
                "    ## Uninstallers that copy themselves to %TEMP% end before the removal does: the entries are given a moment to go.",
                "    $deadline = [System.DateTime]::UtcNow.AddSeconds(" + RemovalWaitSeconds.ToString(CultureInfo.InvariantCulture) + ")",
                "    do",
                "    {",
                "        $left = @(Get-J365OwnCopies | Where-Object { $Uninstall -or -not $KeepNewer -or -not (Test-J365NewerVersion -Installed $_.DisplayVersion -Package $PackageVersion) })",
                "        if ($left.Count -eq 0) { break }",
                "        Start-Sleep -Seconds 2",
                "    }",
                "    while ([System.DateTime]::UtcNow -lt $deadline)",
                "    if ($left.Count -gt 0) { Write-J365Log ('Still installed for this user: ' + (($left | ForEach-Object { \"$($_.DisplayName) $($_.DisplayVersion)\".Trim() }) -join '; ')) }",
                "    else { Write-J365Log 'The copies installed for this user were removed.' }",
                "}",
                "catch",
                "{",
                "    Write-J365Log \"Stopped: $($_.Exception.Message)\"",
                "}",
                "exit 0"
            });
            return Ascii(string.Join("\r\n", L) + "\r\n");
        }

        // ------------------------------------------------------------------ config.psd1 and strings.psd1

        private static string SetPsd1Value(string text, string section, string key, string value)
        {
            var rx = new Regex(@"(?ms)(^\s*" + Regex.Escape(section) + @"\s*=\s*@\{.*?^\s*" + Regex.Escape(key) + @"\s*=[ \t]*)([^\r\n]*)");
            if (!rx.IsMatch(text)) throw new InvalidDataException(T("Err_ConfigKeyMissing", section + "." + key));
            return rx.Replace(text, m => m.Groups[1].Value + value, 1);
        }

        /// <summary>
        /// A value that PowerShell expands as a double-quoted string reaches it as plain text: "$" and "`" are escaped,
        /// and so are the typographic double quotes, which PowerShell also takes as quotes (unescaped, they cut the text
        /// short). Straight double quotes stay as they are: ExpandString keeps them, and escaped they cut the text.
        /// </summary>
        public static string EscapeExpandable(string text)
            => Regex.Replace(text ?? "", "[`$\u201C\u201D\u201E]", "`$0");

        public static void UpdateConfig(string configPath, PackageSettings s)
        {
            var (t, bom) = TextFiles.Read(configPath);
            // PSAppDeployToolkit expands variables in every value of the config: "$" and "`" must reach it as plain text.
            if (!string.IsNullOrWhiteSpace(s.CompanyName)) t = SetPsd1Value(t, "Toolkit", "CompanyName", Lit(EscapeExpandable(s.CompanyName)));
            if (s.LogsInIntuneFolder) t = SetPsd1Value(t, "Toolkit", "LogPath", "'$envProgramData\\Microsoft\\IntuneManagementExtension\\Logs'");
            t = SetPsd1Value(t, "UI", "DialogStyle", s.DialogStyle == "Classic" ? "'Classic'" : "'Fluent'");
            var hex = (s.AccentColor ?? "").Trim().TrimStart('#');
            if (Regex.IsMatch(hex, "^[0-9A-Fa-f]{6}$")) t = SetPsd1Value(t, "UI", "FluentAccentColor", "0xFF" + hex.ToUpperInvariant());
            if (!string.IsNullOrEmpty(s.Language) && s.Language != "Auto") t = SetPsd1Value(t, "UI", "LanguageOverride", Lit(s.Language));
            TextFiles.Write(configPath, t, bom);
        }

        /// <summary>Writes the custom welcome text into every language file of the toolkit. Returns the number of files changed.</summary>
        public static int UpdateStrings(string stringsDir, PackageSettings s)
        {
            string msg = (s.WelcomeMessage ?? "").Trim();
            if (msg.Length == 0 || !Directory.Exists(stringsDir)) return 0;
            int count = 0;
            foreach (var f in Directory.GetFiles(stringsDir, "strings.psd1", SearchOption.AllDirectories))
            {
                var (t, bom) = TextFiles.Read(f);
                string n = SetCustomMessage(t, "CloseAppsPrompt", msg);
                if (n != t) { TextFiles.Write(f, n, bom); count++; }
            }
            return count;
        }

        private static string SetCustomMessage(string text, string section, string message)
        {
            var start = Regex.Match(text, @"(?m)^[ \t]*" + Regex.Escape(section) + @"[ \t]*=[ \t]*@\{");
            if (!start.Success) return text;
            int from = start.Index + start.Length;
            var next = Regex.Match(text.Substring(from), @"(?m)^ {4}\w+[ \t]*=[ \t]*@\{");
            int limit = next.Success ? from + next.Index : text.Length;
            var m = new Regex("CustomMessage[ \\t]*=[ \\t]*('(?:[^']|'')*'|\"[^\"]*\"|\\$null)").Match(text, start.Index);
            if (!m.Success || m.Index >= limit) return text;
            return text.Substring(0, m.Index) + "CustomMessage = " + Lit(message) + text.Substring(m.Index + m.Length);
        }

        // ------------------------------------------------------------------ Intune detection script

        /// <summary>First words the detection script writes when the application is there but the package mark is not.</summary>
        public const string NoMarkPrefix = "Not detected:";

        /// <summary>
        /// True when the detection by product code also accepts another version of the same MSI product (same upgrade
        /// code) that is equal to or higher than the package: an application that updates itself changes its product code.
        /// Only for an MSI that declares a major upgrade, whose versions replace each other: products that share an upgrade
        /// code to be installed side by side are different applications to the detection.
        /// </summary>
        public static bool DetectsFamily(PackageSettings s)
            => s != null && s.DetectionMethod == "ProductCode" && s.MsiMajorUpgrade && UpgradeCode(s) != null && MsiCode(s) != null && Regex.IsMatch(PackageVersion(s), @"\d");

        public static string DetectionScript(PackageSettings s)
        {
            bool check = s.DetectionCheckVersion && !string.IsNullOrWhiteSpace(s.DetectionVersion);
            bool mark = s.DetectionRequireMark;
            string title = Comment($"{s.AppName} {s.AppVersion}");
            var sb = new StringBuilder();
            sb.AppendLine("<#");
            sb.AppendLine("    Detection script - Microsoft Intune (Win32 app)");
            sb.AppendLine($"    Application : {title}");
            sb.AppendLine($"    Generated   : {DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} by {AppInfo.Name} ({AppInfo.RepoUrl})");
            sb.AppendLine("    In Intune   : Detection rules > Use a custom detection script");
            sb.AppendLine("                  - Run script as 32-bit process on 64-bit clients: No");
            sb.AppendLine("                  - Enforce script signature check: No");
            sb.AppendLine("    Result      : writes to STDOUT and exits with 0 when the application is installed.");
            if (mark)
            {
                sb.AppendLine($"    Package mark: {Comment(MarkDisplayPath(s))}");
                sb.AppendLine("                  Written by the package when the installation finishes. An application installed some");
                sb.AppendLine("                  other way has no mark: it is reported as not installed, so Intune runs the package,");
                sb.AppendLine("                  which removes that copy (when set to) and installs this version.");
            }
            if (Reinstalls(s))
            {
                sb.AppendLine($"    Reinstall   : round {Ascii(s.ReinstallRound).Trim()}. Only the mark of this round counts: where an earlier");
                sb.AppendLine("                  package of the application left its mark, Intune runs this package once, which removes");
                sb.AppendLine("                  the installed versions as set and installs again.");
            }
            sb.AppendLine("#>");
            sb.AppendLine("$ErrorActionPreference = 'SilentlyContinue'");
            sb.AppendLine($"$CheckVersion = {(check ? "$true" : "$false")}");
            sb.AppendLine($"$MinimumVersion = {Lit(Ascii(s.DetectionVersion ?? ""))}");
            sb.AppendLine($"$RequireMark = {(mark ? "$true" : "$false")}");
            sb.AppendLine($"$MarkPath = {Lit(MarkKey(s))}");
            sb.AppendLine($"$RequiredRound = {Lit(Reinstalls(s) ? Ascii(s.ReinstallRound).Trim() : "")}");
            sb.AppendLine();
            sb.AppendLine(@"function Test-VersionOk([string]$Installed)
{
    if (-not $CheckVersion) { return $true }
    if ([string]::IsNullOrWhiteSpace($Installed)) { return $false }
    return ((Compare-J365Version $Installed $MinimumVersion) -ge 0)
}
");
            foreach (string line in CompareVersionFunction()) sb.AppendLine(line);
            sb.AppendLine();
            foreach (string line in VersionKeyFunction()) sb.AppendLine(line);
            sb.AppendLine(@"
function Test-PackageMark
{
    # The package writes this key when the installation finishes. A mark of any version counts: the version is checked
    # on the installed application, which may have updated itself since an older package wrote the mark.
    $base = " + MarkHive(s) + @"
    try
    {
        $k = $base.OpenSubKey($MarkPath)
        if (-not $k) { return $false }
        try
        {
            $round = [string]$k.GetValue('ReinstallRound')
        }
        finally { $k.Close() }
        # Reinstall also where the application already is: only the mark of this round counts.
        if ($RequiredRound -and $round -ne $RequiredRound) { return $false }
        return $true
    }
    finally { $base.Close() }
}

function Get-J365MajorVersion([string]$Version)
{
    $m = [regex]::Match(([string]$Version).Trim(), '^[^0-9]*(\d+)')
    if ($m.Success) { return [decimal]$m.Groups[1].Value }
    return $null
}

function Get-J365FileVersion([string]$Path)
{
    if ([string]::IsNullOrWhiteSpace($Path) -or -not (Test-Path -LiteralPath $Path -PathType Leaf)) { return $null }
    $fv = (Get-Item -LiteralPath $Path).VersionInfo
    $installed = '{0}.{1}.{2}.{3}' -f $fv.FileMajorPart, $fv.FileMinorPart, $fv.FileBuildPart, $fv.FilePrivatePart
    if ($installed -eq '0.0.0.0')
    {
        if (-not [string]::IsNullOrWhiteSpace($fv.FileVersion)) { $installed = $fv.FileVersion.Trim() }
        elseif (-not [string]::IsNullOrWhiteSpace($fv.ProductVersion)) { $installed = $fv.ProductVersion.Trim() }
    }
    # The product version counts only when it follows the numbering of the minimum version and the file version does
    # not (a file 2.5.0.0 of the product 2024.1): an older file is never taken for a newer product.
    $product = ([string]$fv.ProductVersion).Trim()
    $wanted = Get-J365MajorVersion $MinimumVersion
    if ($CheckVersion -and $product -and $null -ne $wanted -and (Get-J365MajorVersion $installed) -ne $wanted -and (Get-J365MajorVersion $product) -eq $wanted) { $installed = $product }
    return $installed
}

function Get-J365IconVersion([string]$DisplayIcon)
{
    # Fallback only when an installer wrote DisplayName without DisplayVersion: reads the version of its main .exe in DisplayIcon.
    $raw = ([string]$DisplayIcon).Trim()
    if (-not $raw) { return $null }
    if ($raw.StartsWith('""')) { $end = $raw.IndexOf('""', 1); if ($end -gt 1) { $raw = $raw.Substring(1, $end - 1) } }
    else { $raw = ($raw -replace '\s*,\s*-?\d+\s*$', '').Trim() }
    if (-not $raw.EndsWith('.exe', [System.StringComparison]::OrdinalIgnoreCase)) { return $null }
    if ([System.IO.Path]::GetFileNameWithoutExtension($raw) -match '^(?i)(unins|uninst|remove|setup|install|msiexec)') { return $null }
    return Get-J365FileVersion $raw
}
");
            if (s.DetectionMethod == "File")
            {
                sb.AppendLine("# Rule: the file exists (and its version is equal to or higher than the minimum).");
                sb.AppendLine($"$FilePath = [Environment]::ExpandEnvironmentVariables({AsciiExpression(s.DetectionFilePath)})");
                sb.AppendLine(@"
function Find-Application
{
    if (-not (Test-Path -LiteralPath $FilePath -PathType Leaf)) { return $null }
    $installed = Get-J365FileVersion $FilePath
    if ($null -ne $installed -and (Test-VersionOk $installed)) { return ""$FilePath ($installed)"" }
    return $null
}");
            }
            else if (s.DetectionMethod == "ProductCode")
            {
                string code = (s.MsiProductCode ?? "").Trim();
                if (Guid.TryParse(code, out var g)) code = g.ToString("B").ToUpperInvariant();
                sb.AppendLine("# Rule: the uninstall key (product code) exists (and the version is equal to or higher than the minimum).");
                sb.AppendLine($"$ProductCode = {Lit(Ascii(code))}");
                sb.AppendLine($"$IncludeCurrentUser = {(s.InstallBehavior == "User" ? "$true" : "$false")}");
                sb.AppendLine(@"
function Find-Application
{
    $targets = @(
        @([Microsoft.Win32.RegistryHive]::LocalMachine, [Microsoft.Win32.RegistryView]::Registry64),
        @([Microsoft.Win32.RegistryHive]::LocalMachine, [Microsoft.Win32.RegistryView]::Registry32)
    )
    if ($IncludeCurrentUser) { $targets += ,@([Microsoft.Win32.RegistryHive]::CurrentUser, [Microsoft.Win32.RegistryView]::Default) }
    foreach ($t in $targets)
    {
        $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey($t[0], $t[1])
        try
        {
            $k = $base.OpenSubKey('SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\' + $ProductCode)
            if (-not $k) { continue }
            $di = ''
            try
            {
                $dn = [string]$k.GetValue('DisplayName')
                $dv = [string]$k.GetValue('DisplayVersion')
                $di = [string]$k.GetValue('DisplayIcon')
            }
            finally { $k.Close() }
            if ([string]::IsNullOrWhiteSpace($dv) -and $CheckVersion) { $dv = [string](Get-J365IconVersion $di) }
            if (Test-VersionOk $dv)
            {
                if (-not $dn) { $dn = $ProductCode }
                if ($dv -and -not $dn.Contains($dv)) { return ""$dn $dv"" }
                return $dn
            }
        }
        finally { $base.Close() }
    }
    return $null
}");
                if (DetectsFamily(s))
                {
                    sb.AppendLine(@"
# Rule of the family: another version of the same MSI product (same upgrade code), equal to or higher than this
# package. An application that updated itself changed its product code: it still counts as installed, otherwise
# Intune would run the package at every check and put the older version back.");
                    sb.AppendLine($"$UpgradeCodePacked = {Lit(MsiReader.PackedGuid(UpgradeCode(s)))}");
                    sb.AppendLine($"$FamilyVersion = {Lit(PackageVersion(s))}");
                    sb.AppendLine(@"
function Find-FamilyApplication
{
    $roots = @(
        @([Microsoft.Win32.RegistryHive]::LocalMachine, 'SOFTWARE\Classes\Installer\UpgradeCodes\'),
        @([Microsoft.Win32.RegistryHive]::LocalMachine, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Installer\UpgradeCodes\')
    )
    if ($IncludeCurrentUser) { $roots += ,@([Microsoft.Win32.RegistryHive]::CurrentUser, 'Software\Microsoft\Installer\UpgradeCodes\') }
    $codes = @()
    foreach ($root in $roots)
    {
        $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey($root[0], [Microsoft.Win32.RegistryView]::Registry64)
        try
        {
            $k = $base.OpenSubKey($root[1] + $UpgradeCodePacked)
            if (-not $k) { continue }
            try { $names = @($k.GetValueNames()) } finally { $k.Close() }
            foreach ($name in $names)
            {
                if ($name -notmatch '^[0-9A-Fa-f]{32}$') { continue }
                $packed = $name.ToUpperInvariant()
                $code = " + UnpackGuid + @"
                if ($code -ne $ProductCode -and $codes -notcontains $code) { $codes += $code }
            }
        }
        finally { $base.Close() }
    }
    # Find-Application reads these three names: here they hold a member of the family, and its version must reach the
    # version of this package whatever the rule of the version says (an older member is not this application installed).
    $CheckVersion = $true
    $MinimumVersion = $FamilyVersion
    foreach ($code in $codes)
    {
        $ProductCode = $code
        $hit = Find-Application
        if ($hit) { return $hit }
    }
    return $null
}");
                }
            }
            else
            {
                bool composite = s.DetectionMethod == "RegistryAndFile";
                sb.AppendLine(composite
                    ? "# Rule (Composite): an installed program matches the pattern + version AND the target file exists on disk."
                    : "# Rule: an installed program whose name matches the pattern (and its version is equal to or higher than the minimum).");
                sb.AppendLine($"$NamePattern = {Lit(AsciiWildcard(s.DetectionNamePattern))}");
                if (composite) sb.AppendLine($"$FilePath = [Environment]::ExpandEnvironmentVariables({AsciiExpression(s.DetectionFilePath)})");
                sb.AppendLine($"$IncludeCurrentUser = {(s.InstallBehavior == "User" ? "$true" : "$false")}");
                sb.AppendLine(@"
function Find-Application
{" + (composite ? "\r\n    if (-not (Test-Path -LiteralPath $FilePath -PathType Leaf)) { return $null }" : "") + @"
    $targets = @(
        @([Microsoft.Win32.RegistryHive]::LocalMachine, [Microsoft.Win32.RegistryView]::Registry64),
        @([Microsoft.Win32.RegistryHive]::LocalMachine, [Microsoft.Win32.RegistryView]::Registry32)
    )
    if ($IncludeCurrentUser) { $targets += ,@([Microsoft.Win32.RegistryHive]::CurrentUser, [Microsoft.Win32.RegistryView]::Default) }
    foreach ($t in $targets)
    {
        $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey($t[0], $t[1])
        try
        {
            $key = $base.OpenSubKey('SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall')
            if (-not $key) { continue }
            try
            {
                foreach ($sub in $key.GetSubKeyNames())
                {
                    $k = $key.OpenSubKey($sub)
                    if (-not $k) { continue }
                    $di = ''
                    try
                    {
                        $dn = [string]$k.GetValue('DisplayName')
                        $dv = [string]$k.GetValue('DisplayVersion')
                        $di = [string]$k.GetValue('DisplayIcon')
                    }
                    finally { $k.Close() }
                    if (-not ($dn -and ($dn -like $NamePattern))) { continue }" +
                    (composite
                        ? "\r\n                    if ([string]::IsNullOrWhiteSpace($dv) -and $CheckVersion) { $dv = [string](Get-J365FileVersion $FilePath) }"
                        : "\r\n                    if ([string]::IsNullOrWhiteSpace($dv) -and $CheckVersion) { $dv = [string](Get-J365IconVersion $di) }") + @"
                    if (Test-VersionOk $dv)
                    {
                        if ($dv -and -not $dn.Contains($dv)) { return ""$dn $dv"" }
                        return $dn
                    }
                }
            }
            finally { $key.Close() }
        }
        finally { $base.Close() }
    }
    return $null
}");
            }
            sb.AppendLine(@"
$found = Find-Application" + (DetectsFamily(s) ? "\r\nif (-not $found) { $found = Find-FamilyApplication }" : "") + @"
if (-not $found) { exit 1 }
if ($RequireMark -and -not (Test-PackageMark))
{
    # Not installed by this package, or not in its reinstall round: a nonzero exit code means ""not installed"" for Intune,
    # whatever is written.
    if ($RequiredRound) { Write-Output """ + NoMarkPrefix + @" $found is installed, but this package has not reinstalled it yet (no mark of the round $RequiredRound in $MarkPath). Intune runs the package."" }
    else { Write-Output """ + NoMarkPrefix + @" $found is installed, but not by this package (no package mark in $MarkPath). Intune runs the package."" }
    exit 1
}
Write-Output ""Detected: $found""
exit 0");
            return Ascii(sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n"));
        }

        /// <summary>What the script of the requirement writes where the package may install.</summary>
        public const string RequirementMet = "Installed";

        /// <summary>
        /// How the versions of the application that are already installed are recognised, whatever they are: the names of the
        /// removal and of the detection, the uninstall keys (product code), the family of the MSI and the file of the detection.
        /// </summary>
        private static (List<string> Names, List<string> Keys, string PackedFamily, string File) InstalledCopies(PackageSettings s)
        {
            bool byName = s.DetectionMethod is "Registry" or "RegistryAndFile", byFile = s.DetectionMethod is "File" or "RegistryAndFile";
            return (
                new[] { s.UninstallPattern, byName ? s.DetectionNamePattern : "" }.Where(p => Names.PatternLetters(p) >= 2).Select(p => p.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                new[] { MsiCode(s), s.DetectionMethod == "ProductCode" ? s.MsiProductCode?.Trim() : "" }.Where(k => !string.IsNullOrEmpty(k)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                RemovalFamily(s) is string family ? MsiReader.PackedGuid(family) : "",
                byFile ? (s.DetectionFilePath ?? "").Trim() : "");
        }

        /// <summary>Something tells whether the application is already installed: what a package that only updates needs.</summary>
        public static bool KnowsInstalledCopies(PackageSettings s)
        {
            var (names, keys, family, file) = InstalledCopies(s);
            return names.Count > 0 || keys.Count > 0 || family.Length > 0 || file.Length > 0;
        }

        /// <summary>Line of the script by which the publication finds the requirement of an earlier package in the app.</summary>
        internal const string RequirementMark = "# J365 requirement: only where the application is already installed";

        /// <summary>
        /// The requirement of a package that only updates (<see cref="PackageSettings.UpdateOnly"/>), in ASCII: writes
        /// "Installed" where some version of the application already is, whatever its version. It is known by the names of
        /// the removal and of the detection, by the product code, by the family of the MSI and by the file of the detection.
        /// Intune compares the text, so the script always ends with 0 and writes nothing else.
        /// </summary>
        public static string RequirementScript(PackageSettings s)
        {
            bool user = s.InstallBehavior == "User";
            var (names, keys, packedFamily, file) = InstalledCopies(s);
            var sb = new StringBuilder();
            sb.AppendLine("<#");
            sb.AppendLine("    Requirement script - Microsoft Intune (Win32 app)");
            sb.AppendLine($"    Application : {Comment($"{s.AppName} {s.AppVersion}")}");
            sb.AppendLine($"    Generated   : {DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} by {AppInfo.Name} ({AppInfo.RepoUrl})");
            sb.AppendLine("    In Intune   : Requirements > Configure additional requirement rules > Script");
            sb.AppendLine("                  - Run script as 32-bit process on 64-bit clients: No");
            sb.AppendLine($"                  - Run this script using the logged on credentials: {(user ? "Yes" : "No")}");
            sb.AppendLine($"                  - Output data type: String, Operator: Equals, Value: {RequirementMet}");
            sb.AppendLine("    Result      : where no version of the application is installed, Intune answers \"Not applicable\" and");
            sb.AppendLine("                  installs nothing: the package only updates. A device that lost the application to an update");
            sb.AppendLine("                  that failed still counts, so Intune tries again.");
            sb.AppendLine("#>");
            sb.AppendLine(RequirementMark);
            sb.AppendLine("$ErrorActionPreference = 'SilentlyContinue'");
            sb.AppendLine($"$NamePatterns = @({string.Join(", ", names.Select(n => Lit(AsciiWildcard(n))))})");
            sb.AppendLine($"$UninstallKeys = @({string.Join(", ", keys.Select(k => Lit(Ascii(k))))})");
            sb.AppendLine($"$UpgradeCodePacked = {Lit(packedFamily)}");
            sb.AppendLine($"$FilePath = {(file.Length > 0 ? $"[Environment]::ExpandEnvironmentVariables({AsciiExpression(file)})" : "''")}");
            sb.AppendLine($"$NotePath = {Lit(PendingRoot)}");
            sb.AppendLine($"$NoteName = {Lit(MarkId(s))}");
            sb.AppendLine($"$MarkPath = {Lit(MarkKey(s))}");
            sb.AppendLine(@"
function Test-InstalledApps($Base, [string]$Path)
{
    $list = $Base.OpenSubKey($Path)
    if (-not $list) { return $false }
    try
    {
        foreach ($sub in $list.GetSubKeyNames())
        {
            if ($UninstallKeys -contains $sub) { return $true }
            # An entry that cannot be read says nothing about the others.
            try { $entry = $list.OpenSubKey($sub) } catch { continue }
            if (-not $entry) { continue }
            try { $name = [string]$entry.GetValue('DisplayName') } finally { $entry.Close() }
            foreach ($pattern in $NamePatterns) { if ($name -and $name -like $pattern) { return $true } }
        }
    }
    finally { $list.Close() }
    return $false
}

function Test-Family($Base, [string]$Path)
{
    # Windows Installer lists here every installed version of the MSI, whatever its name.
    if (-not $UpgradeCodePacked) { return $false }
    $family = $Base.OpenSubKey($Path + $UpgradeCodePacked)
    if (-not $family) { return $false }
    try { return @($family.GetValueNames() | Where-Object { $_ -match '^[0-9A-Fa-f]{32}$' }).Count -gt 0 } finally { $family.Close() }
}

function Test-PendingUpdate
{
    # The package notes that it started and takes the note away once the new version is in, or when it stops with a version still
    # installed: a device that has the note lost the old version to an update that failed. The note repeats the time the package
    # mark had then. Where some package finished after it, the mark has another time; where some package uninstalled the
    # application, the mark is gone: the note says nothing there. Which time is later does not matter: the clock of the device may
    # have been wrong.
    $base = " + MarkHive(s) + @"
    try
    {
        $notes = $base.OpenSubKey($NotePath)
        if (-not $notes) { return $false }
        try { $noted = $notes.GetValue($NoteName) } finally { $notes.Close() }
        if ($null -eq $noted) { return $false }
        $mark = $base.OpenSubKey($MarkPath)
        if (-not $mark) { return ([string]$noted -ceq " + Lit(NoMark) + @") }
        try { return ([string]$mark.GetValue('InstalledUtc') -ceq [string]$noted) } finally { $mark.Close() }
    }
    finally { $base.Close() }
}

function Test-Application
{
    if ($FilePath -and (Test-Path -LiteralPath $FilePath -PathType Leaf)) { return $true }
    $uninstall = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall'" + (user ? @"
    # The package installs for the user and leaves a copy of the computer alone: only the versions of the user are its own.
    $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::CurrentUser, [Microsoft.Win32.RegistryView]::Default)
    try { if ((Test-InstalledApps $base $uninstall) -or (Test-Family $base 'Software\Microsoft\Installer\UpgradeCodes\')) { return $true } } finally { $base.Close() }" : @"
    foreach ($view in [Microsoft.Win32.RegistryView]::Registry64, [Microsoft.Win32.RegistryView]::Registry32)
    {
        $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::LocalMachine, $view)
        try { if (Test-InstalledApps $base $uninstall) { return $true } } finally { $base.Close() }
    }
    $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::LocalMachine, [Microsoft.Win32.RegistryView]::Registry64)
    try { if ((Test-Family $base 'SOFTWARE\Classes\Installer\UpgradeCodes\') -or (Test-Family $base 'SOFTWARE\Microsoft\Windows\CurrentVersion\Installer\UpgradeCodes\')) { return $true } }
    finally { $base.Close() }") + (s.RemovePreviousVersions && RemovesUserCopies(s) ? @"
    # Copies installed for one user, of everyone who is signed in: the package replaces them with one for the computer.
    $users = [Microsoft.Win32.Registry]::Users
    foreach ($sid in $users.GetSubKeyNames())
    {
        if ($sid -notmatch '^S-1-(5-21|12-1)(-\d+)+$') { continue }
        try { if (Test-InstalledApps $users ($sid + '\' + $uninstall)) { return $true } } catch { continue }
    }" : "") + @"
    return $false
}

if ((Test-Application) -or (Test-PendingUpdate)) { Write-Output '" + RequirementMet + @"' } else { Write-Output 'NotInstalled' }
exit 0");
            return Ascii(sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n"));
        }

        /// <summary>Keeps the text 100% ASCII (accents are removed; any other character becomes the replacement).</summary>
        public static string Ascii(string text, char replacement = '?')
        {
            var norm = (text ?? "").Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(norm.Length);
            foreach (char c in norm)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(c < 128 ? c : replacement);
            }
            return sb.ToString();
        }
    }
}
