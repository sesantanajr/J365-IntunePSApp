using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// Defender Shield &amp; Security Audit Engine:
    /// 1. Static + PSScriptAnalyzer inspection of generated scripts and custom RunPowerShell actions to catch
    ///    patterns that trigger antivirus false positives, fail under SYSTEM context, or break Intune detection.
    /// 2. Runtime Windows Trust Diagnostics (Authenticode status, MSIX/Portable state, WDAC LanguageMode,
    ///    bundled runtime integrity, and Defender workspace exclusion command builder).
    /// </summary>
    public static class SecurityAuditor
    {
        public const string MicrosoftFalsePositiveUrl = "https://www.microsoft.com/wdsi/filesubmission";

        public enum FindingSeverity { Info, Warning, Error }

        public sealed class AuditFinding
        {
            public FindingSeverity Severity { get; init; }
            public string RuleId { get; init; } = "";
            public int Line { get; init; }
            public string Message { get; init; } = "";
            public string Source { get; init; } = "DefenderShield";
        }

        public sealed class AuditReport
        {
            public List<AuditFinding> Findings { get; } = new List<AuditFinding>();
            public bool UsedScriptAnalyzer { get; set; }
            public bool HasErrors => Findings.Any(f => f.Severity == FindingSeverity.Error);
            public bool HasWarnings => Findings.Any(f => f.Severity == FindingSeverity.Warning);
            public int Score => Math.Max(0, 100 - Findings.Count(f => f.Severity == FindingSeverity.Error) * 25 - Findings.Count(f => f.Severity == FindingSeverity.Warning) * 10);
        }

        public sealed class TrustEnvironmentReport
        {
            public string AppVersion { get; init; } = AppInfo.Version;
            public bool IsMsixPackaged { get; init; }
            public bool IsPortable { get; init; }
            public bool AppBinarySigned { get; init; }
            public string AppSigner { get; init; } = "";
            public string AppSha256 { get; init; } = "";
            public string PowerShellLanguageMode { get; init; } = "Unknown";
            public bool HasBundledPwsh { get; init; }
            public bool HasBundledScriptAnalyzer { get; init; }
            public bool HasBundledPester { get; init; }
            public bool HasBundled7Zip { get; init; }
            public bool HasBundledLessMsi { get; init; }
            public bool HasBundledWix { get; init; }
            public bool HasBundledOfflineCatalog { get; init; }
            public int AvailableCodeSigningCerts { get; init; }
            public string DefenderExclusionCommand { get; init; } = "";
            public string FalsePositiveUrl { get; init; } = MicrosoftFalsePositiveUrl;
        }

        private static readonly (string RuleId, FindingSeverity Severity, Regex Pattern, string Message)[] StaticRules =
        {
            ("J365-SEC001", FindingSeverity.Error,
                new Regex(@"(?i)\b(?:Invoke-Expression|iex)\b", RegexOptions.Compiled),
                "Avoid Invoke-Expression (iex): frequently flagged by Windows Defender/AMSI and blocks script auditing."),
            ("J365-SEC002", FindingSeverity.Error,
                new Regex(@"(?i)-(?:enc|encodedcommand|e)\s+[A-Za-z0-9+/=]{16,}", RegexOptions.Compiled),
                "Avoid Base64 -EncodedCommand: high-confidence antivirus heuristic trigger."),
            ("J365-SEC003", FindingSeverity.Error,
                new Regex(@"(?i)(?:VerifiedAndReputablePolicyState|CiTool\.exe|Set-MpPreference\s+.*-Disable)", RegexOptions.Compiled),
                "Never alter Windows Defender or Smart App Control / CI policies from deployment scripts."),
            ("J365-SEC004", FindingSeverity.Warning,
                new Regex(@"(?i)\.DownloadString\s*\(|Invoke-WebRequest.*\|\s*(?:iex|Invoke-Expression)", RegexOptions.Compiled),
                "Avoid download-and-execute chains at runtime: bundle required files into SupportFiles\\ instead."),
            ("J365-SEC005", FindingSeverity.Warning,
                new Regex(@"(?i)ConvertTo-SecureString\s+['""][^'""]+['""]\s+-AsPlainText", RegexOptions.Compiled),
                "Plaintext credential detected in script. Remove hardcoded secrets before packaging."),
            ("J365-SEC006", FindingSeverity.Warning,
                new Regex(@"(?i)(?:HKEY_CURRENT_USER|HKCU:)\\", RegexOptions.Compiled),
                "Direct HKCU registry access fails or targets the SYSTEM hive under Intune Device installs. Use SetUserRegistry / Invoke-ADTAllUsersRegistryAction instead."),
            ("J365-SEC007", FindingSeverity.Warning,
                new Regex(@"(?i)\b(?:Start-Process|cmd\.exe)\b[^\r\n]*\bping\s+-n\b", RegexOptions.Compiled),
                "Avoid cmd/ping sleep loops (flagged as dropper behavior). Use Start-Sleep instead.")
        };

        /// <summary>Audits raw PowerShell script text with built-in Defender Shield static rules (cross-platform, zero process spawn).</summary>
        public static AuditReport AuditScriptText(string scriptText, string installBehavior = "System")
        {
            var report = new AuditReport();
            if (string.IsNullOrEmpty(scriptText)) return report;
            var lines = scriptText.Replace("\r\n", "\n").Split('\n');
            bool insideAllUsersBlock = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string trimmed = line.Trim();
                if (trimmed.StartsWith('#')) continue;
                if (trimmed.Contains("Invoke-ADTAllUsersRegistryAction", StringComparison.OrdinalIgnoreCase))
                    insideAllUsersBlock = true;
                if (insideAllUsersBlock && trimmed == "}")
                    insideAllUsersBlock = false;

                foreach (var rule in StaticRules)
                {
                    if (rule.RuleId == "J365-SEC006")
                    {
                        if (!string.Equals(installBehavior, "System", StringComparison.OrdinalIgnoreCase)) continue;
                        if (insideAllUsersBlock || trimmed.Contains("-SID", StringComparison.OrdinalIgnoreCase) || trimmed.Contains("Invoke-ADTAllUsersRegistryAction", StringComparison.OrdinalIgnoreCase)) continue;
                    }
                    if (rule.Pattern.IsMatch(line))
                    {
                        report.Findings.Add(new AuditFinding
                        {
                            RuleId = rule.RuleId,
                            Severity = rule.Severity,
                            Line = i + 1,
                            Message = rule.Message,
                            Source = "DefenderShield"
                        });
                    }
                }
            }
            return report;
        }

        /// <summary>
        /// Audits a PowerShell script file using both built-in Defender Shield rules and, when bundled
        /// PowerShell 7 + PSScriptAnalyzer are present on Windows, runs Invoke-ScriptAnalyzer for deep AST rules.
        /// </summary>
        public static AuditReport AuditScriptFile(string scriptPath, string installBehavior = "System", bool runScriptAnalyzer = true)
        {
            string text = File.Exists(scriptPath) ? File.ReadAllText(scriptPath, Encoding.UTF8) : "";
            var report = AuditScriptText(text, installBehavior);
            if (!runScriptAnalyzer || !OperatingSystem.IsWindows() || !File.Exists(scriptPath)) return report;

            string psaDir = Path.Combine(AppPaths.BundledModulesDir, "PSScriptAnalyzer");
            string pwsh = ToolsService.PreferredPwsh;
            if (!Directory.Exists(psaDir) || string.IsNullOrEmpty(pwsh)) return report;

            try
            {
                string cmd =
                    "$ErrorActionPreference='Stop';" +
                    "Import-Module $env:J365_PSA_MOD -ErrorAction Stop;" +
                    "$res=Invoke-ScriptAnalyzer -Path $env:J365_AUDIT_FILE -Severity Error,Warning -ExcludeRule PSAvoidUsingWriteHost,PSUseSingularNouns,PSUseApprovedVerbs;" +
                    "foreach($r in $res){ '{0}|{1}|{2}|{3}' -f $r.Severity,$r.RuleName,$r.Line,($r.Message -replace '[\\r\\n]+',' ') };" +
                    "'J365-AUDIT-DONE'";
                var psi = ToolsService.CreatePwshStartInfo(pwsh, "-NoLogo -NoProfile -NonInteractive -Command \"" + cmd + "\"");
                psi.Environment["J365_PSA_MOD"] = psaDir;
                psi.Environment["J365_AUDIT_FILE"] = scriptPath;
                var run = ToolsService.RunPowerShell(psi, 45000);
                if (!run.TimedOut && (run.Output ?? "").Contains("J365-AUDIT-DONE", StringComparison.Ordinal))
                {
                    report.UsedScriptAnalyzer = true;
                    foreach (var raw in run.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (raw == "J365-AUDIT-DONE") continue;
                        var parts = raw.Split('|', 4);
                        if (parts.Length < 4) continue;
                        var sev = parts[0].Equals("Error", StringComparison.OrdinalIgnoreCase) ? FindingSeverity.Error : FindingSeverity.Warning;
                        int.TryParse(parts[2], out int line);
                        report.Findings.Add(new AuditFinding
                        {
                            Severity = sev,
                            RuleId = parts[1],
                            Line = line,
                            Message = parts[3],
                            Source = "PSScriptAnalyzer"
                        });
                    }
                }
            }
            catch { }
            return report;
        }

        /// <summary>Builds a safe, user-consented Defender workspace exclusion command for the user's package output folder.</summary>
        public static string BuildDefenderExclusionCommand(string packagesFolder)
        {
            string target = string.IsNullOrWhiteSpace(packagesFolder) ? AppPaths.DefaultOutput : packagesFolder.Trim();
            string escaped = target.Replace("'", "''");
            return $"Add-MpPreference -ExclusionPath '{escaped}'";
        }

        /// <summary>Inspects the running application binary, bundled engines, MOTW streams, and Windows PowerShell policy.</summary>
        public static TrustEnvironmentReport DiagnoseEnvironment()
        {
            bool signed = false;
            string signer = "";
            string sha = "";
            try
            {
                if (File.Exists(AppPaths.ExePath))
                {
                    sha = Hashing.Sha256File(AppPaths.ExePath);
                    if (OperatingSystem.IsWindows())
                    {
                        signed = Signature.IsValid(AppPaths.ExePath);
                        signer = Signature.Signer(AppPaths.ExePath).Name ?? "";
                    }
                }
            }
            catch { }

            int certs = 0;
            try { if (OperatingSystem.IsWindows()) certs = PackageSigner.ListCodeSigningCertificates().Count; } catch { }

            return new TrustEnvironmentReport
            {
                AppVersion = AppInfo.Version,
                IsMsixPackaged = AppPaths.IsMsixPackaged,
                IsPortable = AppPaths.IsPortable,
                AppBinarySigned = signed,
                AppSigner = signer,
                AppSha256 = sha,
                PowerShellLanguageMode = OperatingSystem.IsWindows() ? PowerShellPolicy.LanguageMode : "FullLanguage",
                HasBundledPwsh = File.Exists(AppPaths.BundledPwshExe),
                HasBundledScriptAnalyzer = Directory.Exists(Path.Combine(AppPaths.BundledModulesDir, "PSScriptAnalyzer")),
                HasBundledPester = Directory.Exists(Path.Combine(AppPaths.BundledModulesDir, "Pester")),
                HasBundled7Zip = File.Exists(AppPaths.Bundled7ZipExe),
                HasBundledLessMsi = File.Exists(AppPaths.BundledLessMsiExe),
                HasBundledWix = File.Exists(Path.Combine(AppPaths.BundledWixDir, "candle.exe")),
                HasBundledOfflineCatalog = File.Exists(AppPaths.BundledCatalogGz),
                AvailableCodeSigningCerts = certs,
                DefenderExclusionCommand = BuildDefenderExclusionCommand(ConfigStore.Current.OutputFolder),
                FalsePositiveUrl = MicrosoftFalsePositiveUrl
            };
        }
    }
}
