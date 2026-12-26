using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// Script check: static rules over PowerShell text (the code of a "PowerShell script" action, a generated script) that
    /// find what antivirus engines treat as malicious, what fails when Intune runs the package as SYSTEM, and passwords in
    /// clear text. The text is only read, never run.
    /// </summary>
    public static class SecurityAuditor
    {
        public enum FindingSeverity { Info, Warning, Error }

        public sealed class AuditFinding
        {
            public FindingSeverity Severity { get; init; }
            public string RuleId { get; init; } = "";
            public int Line { get; init; }
            public string Message { get; init; } = "";
        }

        public sealed class AuditReport
        {
            public List<AuditFinding> Findings { get; } = new List<AuditFinding>();
            public bool HasErrors => Findings.Any(f => f.Severity == FindingSeverity.Error);
            public bool HasWarnings => Findings.Any(f => f.Severity == FindingSeverity.Warning);

            /// <summary>One line per finding ("Line 12: ..."), for a message box.</summary>
            public string Describe() => string.Join("\n\n", Findings.Select(f => T("Audit_FindingLine", f.Line, f.Message)));
        }

        // The message of each rule is the text "Audit_<rule>" of the interface.
        private static readonly (string RuleId, FindingSeverity Severity, Regex Pattern)[] StaticRules =
        {
            ("J365-SEC001", FindingSeverity.Error, new Regex(@"(?i)\b(?:Invoke-Expression|iex)\b", RegexOptions.Compiled)),
            ("J365-SEC002", FindingSeverity.Error, new Regex(@"(?i)-(?:enc|encodedcommand|e)\s+[A-Za-z0-9+/=]{16,}", RegexOptions.Compiled)),
            ("J365-SEC003", FindingSeverity.Error, new Regex(@"(?i)(?:VerifiedAndReputablePolicyState|CiTool\.exe|Set-MpPreference\s+.*-Disable)", RegexOptions.Compiled)),
            ("J365-SEC004", FindingSeverity.Warning, new Regex(@"(?i)\.DownloadString\s*\(|Invoke-WebRequest.*\|\s*(?:iex|Invoke-Expression)", RegexOptions.Compiled)),
            ("J365-SEC005", FindingSeverity.Warning, new Regex(@"(?i)ConvertTo-SecureString\s+['""][^'""]+['""]\s+-AsPlainText", RegexOptions.Compiled)),
            // HKCU:\ (provider path) and HKCU\ (the -Key / -LiteralPath of the toolkit's registry functions).
            ("J365-SEC006", FindingSeverity.Warning, new Regex(@"(?i)\b(?:HKEY_CURRENT_USER|HKCU:?)\\", RegexOptions.Compiled)),
            ("J365-SEC007", FindingSeverity.Warning, new Regex(@"(?i)\b(?:Start-Process|cmd\.exe)\b[^\r\n]*\bping\s+-n\b", RegexOptions.Compiled))
        };

        /// <summary>Checks PowerShell text. <paramref name="installBehavior"/>: System (the default of a package) or User.</summary>
        public static AuditReport AuditScriptText(string scriptText, string installBehavior = "System")
        {
            var report = new AuditReport();
            if (string.IsNullOrEmpty(scriptText)) return report;
            // A comment says things the script does not do. When one does not end, the whole text is checked.
            var lines = (PowerShellValidator.WithoutComments(scriptText) ?? scriptText).Replace("\r\n", "\n").Split('\n');
            // Depth of the braces of an Invoke-ADTAllUsersRegistryAction script block still open (0: outside of one).
            int allUsersDepth = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string trimmed = line.Trim();
                if (trimmed.StartsWith('#')) continue;
                bool startsBlock = trimmed.Contains("Invoke-ADTAllUsersRegistryAction", StringComparison.OrdinalIgnoreCase);
                bool insideAllUsersBlock = startsBlock || allUsersDepth > 0;
                if (startsBlock || allUsersDepth > 0)
                    allUsersDepth = Math.Max(0, allUsersDepth + trimmed.Count(c => c == '{') - trimmed.Count(c => c == '}'));

                foreach (var rule in StaticRules)
                {
                    if (rule.RuleId == "J365-SEC006")
                    {
                        // HKCU is right in a package installed for the user, and inside the all-users registry action.
                        if (string.Equals(installBehavior, "User", StringComparison.OrdinalIgnoreCase)) continue;
                        if (insideAllUsersBlock || trimmed.Contains("-SID", StringComparison.OrdinalIgnoreCase)) continue;
                    }
                    if (!rule.Pattern.IsMatch(line)) continue;
                    report.Findings.Add(new AuditFinding
                    {
                        RuleId = rule.RuleId,
                        Severity = rule.Severity,
                        Line = i + 1,
                        Message = T("Audit_" + rule.RuleId.Replace("J365-", ""))
                    });
                }
            }
            return report;
        }

        /// <summary>Checks a .ps1 file (read as UTF-8).</summary>
        public static AuditReport AuditScriptFile(string scriptPath, string installBehavior = "System")
            => AuditScriptText(File.Exists(scriptPath) ? File.ReadAllText(scriptPath, Encoding.UTF8) : "", installBehavior);
    }
}
