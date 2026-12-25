using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using J365.IntunePSApp.Localization;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>One input of an action. Values are stored as language-neutral codes; labels come from the string tables.</summary>
    public class ActionField
    {
        public string Owner { get; set; }
        public string Key { get; set; }
        public string Kind { get; set; } = "text"; // text | multiline | choice | bool | number | code
        public string[] Options { get; set; }
        public string Default { get; set; } = "";
        public bool Required { get; set; }

        public string Label => T($"ActF_{Owner}_{Key}");
        public string Hint => Loc.Instance.Has($"ActH_{Owner}_{Key}") ? T($"ActH_{Owner}_{Key}") : null;
        public string OptionLabel(string code) => ActionCatalog.OptionLabel(Owner, Key, code);
    }

    public class ActionDef
    {
        public string Type { get; set; }
        public string Glyph { get; set; }
        public string Category { get; set; }
        public string DefaultPhase { get; set; } = "PostInstall";
        public List<ActionField> Fields { get; set; } = new List<ActionField>();

        public string Label => T("Act_" + Type);
        public string LabelEn => En("Act_" + Type);
        public string Description => T("ActD_" + Type);
        public string CategoryLabel => T("ActCat_" + Category);
    }

    /// <summary>
    /// Ready-made actions (no scripting required). Each one becomes PSAppDeployToolkit / PowerShell calls
    /// inside the generated Invoke-AppDeployToolkit.ps1.
    /// </summary>
    public static class ActionCatalog
    {
        public static readonly string[] Phases = { "PreInstall", "PostInstall", "PreUninstall", "PostUninstall" };

        public static string PhaseLabel(string phase) => T("Phase_" + (Phases.Contains(phase) ? phase : "PostInstall"));

        private static ActionField F(string key, string kind = "text", bool required = false, string def = "", params string[] options)
            => new ActionField { Key = key, Kind = kind, Required = required, Default = def, Options = options.Length > 0 ? options : null };

        public static readonly List<ActionDef> All = Build();

        private static List<ActionDef> Build()
        {
            var list = new List<ActionDef>
            {
                new ActionDef { Type = "InstallDependency", Category = "Apps", Glyph = "", DefaultPhase = "PreInstall",
                    Fields = { F("Source", required: true), F("Arguments"), F("SuccessCodes", def: "0, 1638, 3010, 1641") } },
                new ActionDef { Type = "UninstallApp", Category = "Apps", Glyph = "", DefaultPhase = "PreInstall",
                    Fields = { F("NamePattern", required: true), F("ExeArguments") } },
                new ActionDef { Type = "RemoveDesktopShortcut", Category = "Shortcuts", Glyph = "",
                    Fields = { F("Name", required: true) } },
                new ActionDef { Type = "RemoveStartMenuShortcut", Category = "Shortcuts", Glyph = "",
                    Fields = { F("Name", required: true) } },
                new ActionDef { Type = "CreateShortcut", Category = "Shortcuts", Glyph = "",
                    Fields = { F("Location", "choice", def: "Desktop", options: new[] { "Desktop", "StartMenu" }), F("Name", required: true), F("Target", required: true), F("Arguments"), F("Icon") } },
                new ActionDef { Type = "CopyFile", Category = "Files", Glyph = "",
                    Fields = { F("Source", required: true), F("Destination", required: true) } },
                new ActionDef { Type = "ExtractArchive", Category = "Files", Glyph = "",
                    Fields = { F("Source", required: true), F("Destination", required: true) } },
                new ActionDef { Type = "CopyToUserProfiles", Category = "Files", Glyph = "",
                    Fields = { F("Source", required: true), F("BasePath", "choice", def: "AppData", options: new[] { "AppData", "LocalAppData", "Desktop", "Documents", "StartMenu", "Profile" }), F("Destination", required: true) } },
                new ActionDef { Type = "DeleteFile", Category = "Files", Glyph = "",
                    Fields = { F("Path", required: true) } },
                new ActionDef { Type = "DeleteFolder", Category = "Files", Glyph = "",
                    Fields = { F("Path", required: true) } },
                new ActionDef { Type = "SetRegistry", Category = "Registry", Glyph = "",
                    Fields = { F("Key", required: true), F("Name", required: true), F("Value"), F("Type", "choice", def: "DWord", options: new[] { "DWord", "String", "ExpandString", "QWord", "MultiString" }) } },
                new ActionDef { Type = "SetUserRegistry", Category = "Registry", Glyph = "",
                    Fields = { F("SubKey", required: true, def: @"Software\Contoso"), F("Name", required: true), F("Value"), F("Type", "choice", def: "String", options: new[] { "String", "DWord", "ExpandString", "QWord", "MultiString" }) } },
                new ActionDef { Type = "RemoveRegistry", Category = "Registry", Glyph = "",
                    Fields = { F("Key", required: true), F("Name") } },
                new ActionDef { Type = "ImportRegFile", Category = "Registry", Glyph = "",
                    Fields = { F("Source", required: true) } },
                new ActionDef { Type = "StopProcess", Category = "System", Glyph = "", DefaultPhase = "PreInstall",
                    Fields = { F("Names", required: true) } },
                new ActionDef { Type = "StopService", Category = "System", Glyph = "",
                    Fields = { F("Name", required: true), F("Mode", "choice", def: "StopDisable", options: new[] { "StopDisable", "StopManual", "StopOnly" }) } },
                new ActionDef { Type = "StartService", Category = "System", Glyph = "",
                    Fields = { F("Name", required: true), F("Mode", "choice", def: "StartAuto", options: new[] { "StartAuto", "StartManual", "StartOnly" }) } },
                new ActionDef { Type = "DisableScheduledTask", Category = "System", Glyph = "",
                    Fields = { F("Name", required: true) } },
                new ActionDef { Type = "SetEnvironment", Category = "System", Glyph = "",
                    Fields = { F("Name", required: true), F("Value") } },
                new ActionDef { Type = "AddFirewallRule", Category = "System", Glyph = "",
                    Fields = { F("Name", required: true), F("Direction", "choice", def: "Inbound", options: new[] { "Inbound", "Outbound" }), F("Action", "choice", def: "Allow", options: new[] { "Allow", "Block" }), F("Program"), F("Protocol", "choice", def: "TCP", options: new[] { "TCP", "UDP", "Any" }), F("Port") } },
                new ActionDef { Type = "RemoveFirewallRule", Category = "System", Glyph = "", DefaultPhase = "PostUninstall",
                    Fields = { F("Name", required: true) } },
                new ActionDef { Type = "InstallCertificate", Category = "System", Glyph = "",
                    Fields = { F("Source", required: true), F("Store", "choice", def: "TrustedPublisher", options: new[] { "TrustedPublisher", "Root", "My" }) } },
                new ActionDef { Type = "InstallFont", Category = "System", Glyph = "",
                    Fields = { F("Source", required: true), F("DisplayName") } },
                new ActionDef { Type = "RemoveAppxPackage", Category = "Apps", Glyph = "", DefaultPhase = "PreInstall",
                    Fields = { F("PackagePattern", required: true) } },
                new ActionDef { Type = "RunProgram", Category = "Run", Glyph = "",
                    Fields = { F("Source", "choice", def: "Path", options: new[] { "Path", "Package" }), F("FilePath", required: true), F("Arguments"), F("IgnoreExitCode", "bool", def: "true") } },
                new ActionDef { Type = "RunPowerShell", Category = "Run", Glyph = "",
                    Fields = { F("Code", "code", required: true) } },
                new ActionDef { Type = "ShowMessage", Category = "User", Glyph = "",
                    Fields = { F("Text", "multiline", required: true), F("Wait", "bool", def: "false") } },
                new ActionDef { Type = "Wait", Category = "User", Glyph = "",
                    Fields = { F("Seconds", "number", required: true, def: "10") } },
            };
            foreach (var d in list) foreach (var f in d.Fields) f.Owner = d.Type;
            return list;
        }

        public static ActionDef Get(string type) => All.FirstOrDefault(d => d.Type == type);

        /// <summary>Display text of a stored option code (codes without a translation, such as registry types, are shown as they are).</summary>
        public static string OptionLabel(string type, string field, string code)
        {
            string key = $"ActO_{type}_{field}_{code}";
            return Loc.Instance.Has(key) ? T(key) : code ?? "";
        }

        public static string Summarize(PackageAction a)
        {
            switch (a.Type)
            {
                case "InstallDependency": return $"{a.P("Source")} {a.P("Arguments")}".Trim();
                case "UninstallApp": return a.P("NamePattern");
                case "RemoveDesktopShortcut":
                case "RemoveStartMenuShortcut": return a.P("Name");
                case "CreateShortcut": return $"{a.P("Name")} → {a.P("Target")}";
                case "CopyFile":
                case "ExtractArchive": return $"{a.P("Source")} → {a.P("Destination")}";
                case "CopyToUserProfiles": return $"{a.P("Source")} → %{a.P("BasePath")}%\\{a.P("Destination")}";
                case "DeleteFile":
                case "DeleteFolder": return a.P("Path");
                case "SetRegistry": return $"{a.P("Key")}\\{a.P("Name")} = {a.P("Value")} ({a.P("Type")})";
                case "SetUserRegistry": return $"HKCU\\{NormalizeUserSubKey(a.P("SubKey"))}\\{a.P("Name")} = {a.P("Value")} ({a.P("Type")})";
                case "RemoveRegistry": return string.IsNullOrEmpty(a.P("Name")) ? a.P("Key") : $"{a.P("Key")}\\{a.P("Name")}";
                case "ImportRegFile": return a.P("Source");
                case "StopProcess": return a.P("Names");
                case "StopService": return $"{a.P("Name")} ({OptionLabel("StopService", "Mode", a.P("Mode"))})";
                case "StartService": return $"{a.P("Name")} ({OptionLabel("StartService", "Mode", a.P("Mode"))})";
                case "DisableScheduledTask": return a.P("Name");
                case "SetEnvironment": return $"{a.P("Name")} = {a.P("Value")}";
                case "AddFirewallRule": return $"{a.P("Name")} ({a.P("Direction")} {a.P("Action")})";
                case "RemoveFirewallRule": return a.P("Name");
                case "InstallCertificate": return $"{a.P("Source")} → LocalMachine\\{a.P("Store")}";
                case "InstallFont": return a.P("Source");
                case "RemoveAppxPackage": return a.P("PackagePattern");
                case "RunProgram": return $"{a.P("FilePath")} {a.P("Arguments")}".Trim();
                case "RunPowerShell": return FirstLine(a.P("Code"));
                case "ShowMessage": return FirstLine(a.P("Text"));
                case "Wait": return T("Act_Wait_Summary", a.P("Seconds"));
                default: return "";
            }
        }

        private static string FirstLine(string s)
        {
            var l = (s ?? "").Split('\n').FirstOrDefault()?.Trim() ?? "";
            return l.Length > 80 ? l[..80] + "…" : l;
        }

        public static List<string> Validate(PackageAction a)
        {
            var errs = new List<string>();
            var def = Get(a.Type);
            if (def == null) { errs.Add(T("Val_ActionUnknown", a.Type)); return errs; }
            foreach (var f in def.Fields.Where(f => f.Required))
                if (string.IsNullOrWhiteSpace(a.P(f.Key))) errs.Add(T("Val_ActionField", def.Label, f.Label));
            if (a.Type == "Wait" && (!int.TryParse(a.P("Seconds"), out int waitSecs) || waitSecs < 1 || waitSecs > 3600)) errs.Add(T("Val_ActionSeconds"));
            if ((a.Type == "SetRegistry" || a.Type == "RemoveRegistry") && !string.IsNullOrWhiteSpace(a.P("Key"))
                && !Regex.IsMatch(a.P("Key"), @"^(HKLM|HKCU|HKCR|HKU|HKEY_[A-Z_]+):?\\", RegexOptions.IgnoreCase)) errs.Add(T("Val_ActionRegistryKey"));
            if (a.Type == "SetUserRegistry" && string.IsNullOrWhiteSpace(NormalizeUserSubKey(a.P("SubKey")))) errs.Add(T("Val_ActionRegistryKey"));
            if (a.Type == "UninstallApp" && Names.PatternLetters(a.P("NamePattern")) < 3) errs.Add(T("Val_PatternTooGeneric", a.P("NamePattern")));
            if (a.Type == "RemoveAppxPackage" && Names.PatternLetters(a.P("PackagePattern")) < 3) errs.Add(T("Val_PatternTooGeneric", a.P("PackagePattern")));
            if (a.Type == "AddFirewallRule" && string.IsNullOrWhiteSpace(a.P("Program")) && string.IsNullOrWhiteSpace(a.P("Port")))
                errs.Add(T("Val_ActionField", def.Label, def.Fields.First(f => f.Key == "Port").Label));
            // A port needs TCP or UDP: with Any, Windows would apply the rule to every port (allow or block everything).
            if (a.Type == "AddFirewallRule" && !string.IsNullOrWhiteSpace(a.P("Port"))
                && (FirewallPorts(a.P("Port")) is not { Count: > 0 } || a.P("Protocol") is not ("TCP" or "UDP")))
                errs.Add(T("Val_FirewallPort", def.Label));
            if (a.Type == "InstallDependency" && !ScriptGenerator.IsCodeList(a.P("SuccessCodes"))) errs.Add(T("Val_SuccessCodes"));
            // A number that cannot be read, or does not fit, would become another one in the registry (or fail on every device).
            if ((a.Type == "SetRegistry" || a.Type == "SetUserRegistry") && a.P("Type") is "DWord" or "QWord" && !RegistryNumber(a.P("Type"), a.P("Value"), out _)) errs.Add(T("Val_ActionRegistryNumber", a.P("Value")));
            if (a.Type is "DeleteFile" or "DeleteFolder" && ProtectedTargets.IsFolder(a.P("Path"))) errs.Add(T("Val_ActionProtectedPath", a.P("Path").Trim()));
            if (a.Type == "RemoveRegistry" && string.IsNullOrWhiteSpace(a.P("Name")) && ProtectedTargets.IsRegistryKey(NormalizeKey(a.P("Key")))) errs.Add(T("Val_ActionProtectedKey", a.P("Key").Trim()));
            // Instant feedback for "Run PowerShell" (braces outside strings and comments); the real parser checks the
            // whole script when the package is generated.
            if (a.Type == "RunPowerShell")
            {
                var perr = PowerShellValidator.QuickCheck(a.P("Code"));
                if (perr != null) errs.Add(T("Val_ActionScript", perr));
            }
            return errs;
        }

        /// <summary>
        /// A DWord (32 bits) or QWord (64 bits) typed as a whole number or as hexadecimal, written in decimal: PowerShell
        /// reads 0xFFFFFFFF as -1, which a QWord would keep as 0xFFFFFFFFFFFFFFFF. False when it is not a number or does not fit.
        /// </summary>
        internal static bool RegistryNumber(string type, string value, out string number)
        {
            number = "0";
            value = (value ?? "").Trim();
            var hex = Regex.Match(value, "^0x([0-9A-Fa-f]{1,64})$");
            BigInteger n;
            if (hex.Success) n = BigInteger.Parse("0" + hex.Groups[1].Value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            else if (value.Length > 64 || !BigInteger.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n)) return false;
            int bits = type == "QWord" ? 64 : 32;
            if (n < -BigInteger.Pow(2, bits - 1) || n >= BigInteger.Pow(2, bits)) return false;
            number = n.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        /// <summary>Things that work but probably not the way the user expects (shown as warnings on the review step).</summary>
        public static List<string> Warnings(PackageAction a, bool userContext)
        {
            var list = new List<string>();
            // Under the System account HKCU is the hive of SYSTEM itself: no user ever sees the value.
            if (!userContext && (a.Type == "SetRegistry" || a.Type == "RemoveRegistry") && Regex.IsMatch(a.P("Key").Trim(), @"^(HKCU|HKEY_CURRENT_USER):?\\", RegexOptions.IgnoreCase))
                list.Add(T("Val_Warn_ActionHkcu", a.P("Key").Trim()));
            // Installed for the user, the package runs without elevation: these actions need an administrator.
            if (userContext)
            {
                bool machineKey = (a.Type == "SetRegistry" || a.Type == "RemoveRegistry") && Regex.IsMatch(a.P("Key").Trim(), @"^(HKLM|HKEY_LOCAL_MACHINE)", RegexOptions.IgnoreCase);
                if (machineKey || a.Type is "StopService" or "StartService" or "DisableScheduledTask" or "CopyToUserProfiles" or "SetUserRegistry" or "InstallDependency" or "ImportRegFile" or "AddFirewallRule" or "RemoveFirewallRule" or "InstallCertificate" or "InstallFont" or "RemoveAppxPackage")
                    list.Add(T("Val_Warn_ActionNeedsAdmin", Get(a.Type)?.Label ?? a.Type));
            }
            if (a.Type == "SetEnvironment" && IsListVariable(a.P("Name").Trim(), a.P("Value")))
                list.Add(T("Val_Info_EnvAppend", a.P("Name").Trim()));
            // "exit" ends powershell.exe itself: the next actions, the package mark and the log of the toolkit never happen.
            if (a.Type == "RunPowerShell" && PowerShellValidator.HasExit(a.P("Code"))) list.Add(T("Val_Warn_ActionExit"));
            return list;
        }

        /// <summary>
        /// True for an action that leaves an exit code in the session of the toolkit: the one of the program it started.
        /// "Run a program" only does when its code counts.
        /// </summary>
        internal static bool LeavesExitCode(PackageAction a)
            => a.Type is "InstallDependency" or "UninstallApp" or "ImportRegFile"
               || (a.Type == "RunProgram" && string.Equals(a.P("IgnoreExitCode"), "false", StringComparison.OrdinalIgnoreCase));

        /// <summary>A list variable (PATH and similar, or a value that refers to the variable itself): entries are appended.</summary>
        public static bool IsListVariable(string name, string value)
            => name.Equals("Path", StringComparison.OrdinalIgnoreCase) || name.Equals("PSModulePath", StringComparison.OrdinalIgnoreCase)
               || name.Equals("PATHEXT", StringComparison.OrdinalIgnoreCase)
               || (name.Length > 0 && (value ?? "").IndexOf("%" + name + "%", StringComparison.OrdinalIgnoreCase) >= 0);

        /// <summary>Converts values saved by version 1.x (Portuguese display texts) into language-neutral codes.</summary>
        public static void Normalize(PackageAction a)
        {
            if (a?.Params == null) return;
            void Map(string key, params (string Old, string Code)[] map)
            {
                if (!a.Params.TryGetValue(key, out var v) || v == null) return;
                foreach (var (old, code) in map) if (v.StartsWith(old, StringComparison.OrdinalIgnoreCase)) { a.Params[key] = code; return; }
            }
            switch (a.Type)
            {
                case "CreateShortcut": Map("Location", ("Área de trabalho", "Desktop"), ("Menu Iniciar", "StartMenu")); break;
                case "StopService": Map("Mode", ("Parar e desativar", "StopDisable"), ("Parar e deixar manual", "StopManual"), ("Somente parar", "StopOnly")); break;
                case "RunProgram": Map("Source", ("Arquivo extra", "Package"), ("Caminho no computador", "Path")); break;
            }
            if (!Phases.Contains(a.Phase)) a.Phase = Get(a.Type)?.DefaultPhase ?? "PostInstall";
        }

        // ------------------------------------------------------------------ code generation

        private static string L(string s) => ScriptGenerator.Lit(s);

        /// <summary>
        /// The ports of a firewall rule, one port or range per element ("443", "8080, 8443", "5000-5010"); null when an
        /// element is not a port or a range from 1 to 65535.
        /// </summary>
        internal static List<string> FirewallPorts(string text)
        {
            var list = new List<string>();
            foreach (var part in (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var m = Regex.Match(part, @"^(\d{1,5})(?:\s*-\s*(\d{1,5}))?$");
                if (!m.Success) return null;
                int from = int.Parse(m.Groups[1].Value), to = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : from;
                if (from < 1 || to > 65535 || to < from) return null;
                list.Add(m.Groups[2].Success ? $"{from}-{to}" : $"{from}");
            }
            return list;
        }

        /// <summary>
        /// Removes the firewall rules of exactly this display name: -DisplayName of the firewall cmdlets is a wildcard
        /// pattern ("App [x64]" would not find itself, "App*" would remove other rules).
        /// </summary>
        private static string RemoveFirewallRuleLine(string displayName)
            => $"Get-NetFirewallRule -ErrorAction SilentlyContinue | Where-Object {{ $_.DisplayName -eq {L((displayName ?? "").Trim())} }} | Remove-NetFirewallRule -ErrorAction SilentlyContinue";
        private static string Exp(string s) => $"([Environment]::ExpandEnvironmentVariables({L(s)}))";
        private static string Support(string name) => $"(Join-Path -Path $adtSession.DirSupportFiles -ChildPath {L(name)})";

        /// <summary>
        /// "-Path" when the text uses * or ? on purpose, otherwise "-LiteralPath": with -Path a name such as
        /// "App [x64].lnk" is read as a wildcard and matches nothing.
        /// </summary>
        private static string PathParameter(string text) => (text ?? "").IndexOfAny(new[] { '*', '?' }) >= 0 ? "-Path" : "-LiteralPath";

        private static string Lnk(string name)
        {
            name = (name ?? "").Trim();
            return name.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || name.EndsWith("*") ? name : name + ".lnk";
        }

        private static string CodeList(string text, string fallback)
        {
            var codes = Regex.Split(text ?? "", @"[,;\s]+").Where(c => Regex.IsMatch(c, @"^-?\d+$")).Distinct().ToList();
            return codes.Count == 0 ? fallback : string.Join(", ", codes);
        }

        /// <summary>
        /// What to give the -Path of a copy of the toolkit (it has no -LiteralPath) for a file of the package: a name with
        /// [ ] would be read as a wildcard, match nothing and copy nothing, without an error. A name with * or ? is a
        /// wildcard on purpose. Native: Robocopy, the other way the toolkit copies, does not understand an escaped name.
        /// </summary>
        private static (string Path, string Mode) CopySource(string name, string expression)
            => name.IndexOfAny(new[] { '[', ']' }) >= 0 && name.IndexOfAny(new[] { '*', '?' }) < 0
                ? ($"({EscapeWildcards}({expression}))", " -FileCopyMode Native") : (expression, "");

        private const string EscapeWildcards = "[System.Management.Automation.WildcardPattern]::Escape";

        /// <summary>PowerShell lines (4-space indented) for one action, including the optional try/catch wrapper.</summary>
        /// <param name="userContext">The package installs for the user without elevation: shortcuts and environment variables go to the user's own folders and scope.</param>
        /// <param name="indent">Spaces before every line, for a block inside another one. The code of the user keeps its own columns.</param>
        public static List<string> Generate(PackageAction a, bool userContext = false, int indent = 0)
        {
            var body = new List<string>();
            switch (a.Type)
            {
                case "InstallDependency":
                    {
                        string file = a.P("Source");
                        string args = a.P("Arguments").Trim();
                        string codes = CodeList(a.P("SuccessCodes"), "0, 1638, 3010, 1641");
                        if (Path.GetExtension(file).Equals(".msi", StringComparison.OrdinalIgnoreCase))
                            body.Add($"Start-ADTMsiProcess -Action 'Install' -FilePath {Support(file)}" + (args.Length > 0 ? $" -AdditionalArgumentList {L(args)}" : "") + $" -SuccessExitCodes @({codes})");
                        else
                            body.Add($"Start-ADTProcess -FilePath {Support(file)}" + (args.Length > 0 ? $" -ArgumentList {L(args)}" : "") + $" -SuccessExitCodes @({codes}) -WaitForMsiExec");
                        break;
                    }
                case "UninstallApp":
                    {
                        string pat = L(a.P("NamePattern"));
                        string ua = a.P("ExeArguments").Trim();
                        body.Add($"Uninstall-ADTApplication -Name {pat} -NameMatch 'Wildcard' -ApplicationType 'MSI'");
                        body.Add("if ($adtSession.GetExitCode() -in 3010, 1641) { $j365ExitCode = $adtSession.GetExitCode() }");
                        // -WaitForChildProcesses: NSIS and 7-Zip uninstallers run from a copy in %TEMP% and return at once.
                        body.Add(ua.Length > 0
                            ? $"Uninstall-ADTApplication -Name {pat} -NameMatch 'Wildcard' -ApplicationType 'EXE' -ArgumentList {L(ua)} -WaitForChildProcesses"
                            : $"Uninstall-ADTApplication -Name {pat} -NameMatch 'Wildcard' -ApplicationType 'EXE' -FilterScript {{ ![System.String]::IsNullOrWhiteSpace($_.QuietUninstallString) }} -WaitForChildProcesses");
                        break;
                    }
                case "RemoveDesktopShortcut":
                    // A per-user installation puts its shortcut on the user's own desktop (and cannot touch the public one).
                    body.Add($"Remove-ADTFile {PathParameter(a.P("Name"))} (Join-Path -Path ([Environment]::GetFolderPath('{(userContext ? "Desktop" : "CommonDesktopDirectory")}')) -ChildPath {L(Lnk(a.P("Name")))})");
                    break;
                case "RemoveStartMenuShortcut":
                    body.Add($"Get-ChildItem -LiteralPath ([Environment]::GetFolderPath('{(userContext ? "Programs" : "CommonPrograms")}')) -Filter {L(Lnk(a.P("Name")))} -Recurse -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue");
                    break;
                case "CreateShortcut":
                    {
                        string folder = a.P("Location") == "StartMenu" ? (userContext ? "Programs" : "CommonPrograms") : (userContext ? "Desktop" : "CommonDesktopDirectory");
                        string cmd = $"New-ADTShortcut -LiteralPath (Join-Path -Path ([Environment]::GetFolderPath('{folder}')) -ChildPath {L(Lnk(a.P("Name")))}) -TargetPath {Exp(a.P("Target"))}";
                        if (!string.IsNullOrWhiteSpace(a.P("Arguments"))) cmd += $" -Arguments {L(a.P("Arguments"))}";
                        if (!string.IsNullOrWhiteSpace(a.P("Icon"))) cmd += $" -IconLocation {Exp(a.P("Icon"))}";
                        body.Add(cmd);
                        break;
                    }
                case "CopyFile":
                    body.Add($"$j365Src = {Support(a.P("Source"))}");
                    body.Add($"$j365Dest = {Exp(a.P("Destination"))}");
                    body.Add("$j365Parent = if ((Test-Path -LiteralPath $j365Src -PathType Leaf) -and ([System.IO.Path]::GetExtension($j365Src).Length -gt 0) -and ([System.IO.Path]::GetExtension($j365Dest) -ieq [System.IO.Path]::GetExtension($j365Src)) -and -not (Test-Path -LiteralPath $j365Dest -PathType Container)) { Split-Path -Path $j365Dest -Parent } else { $j365Dest }");
                    body.Add("if ($j365Parent -and -not (Test-Path -LiteralPath $j365Parent)) { $null = New-Item -Path $j365Parent -ItemType Directory -Force }");
                    var (copyPath, copyMode) = CopySource(a.P("Source"), "$j365Src");
                    body.Add($"Copy-ADTFile -Path {copyPath} -Destination $j365Dest -Recurse{copyMode}");
                    break;
                case "ExtractArchive":
                    body.Add($"$j365ZipDest = {Exp(a.P("Destination"))}");
                    body.Add("if (-not (Test-Path -LiteralPath $j365ZipDest)) { $null = New-Item -Path $j365ZipDest -ItemType Directory -Force }");
                    // -DestinationPath is a wildcard pattern too: "App [x64]" would not find the folder created above.
                    body.Add($"Expand-Archive -LiteralPath {Support(a.P("Source"))} -DestinationPath ({EscapeWildcards}($j365ZipDest)) -Force");
                    break;
                case "CopyToUserProfiles":
                    var (profilePath, profileMode) = CopySource(a.P("Source"), Support(a.P("Source")));
                    body.Add($"Copy-ADTFileToUserProfiles -Path {profilePath} -Destination {L(a.P("Destination"))} -BasePath {L(string.IsNullOrEmpty(a.P("BasePath")) ? "AppData" : a.P("BasePath"))} -Recurse{profileMode}");
                    break;
                case "DeleteFile":
                    body.Add($"Remove-ADTFile {PathParameter(a.P("Path"))} {Exp(a.P("Path"))}");
                    break;
                case "DeleteFolder":
                    body.Add($"$j365Folder = {Exp(a.P("Path"))}");
                    body.Add("if (Test-Path -LiteralPath $j365Folder) { Remove-ADTFolder -LiteralPath $j365Folder }");
                    break;
                case "SetRegistry":
                    {
                        string type = string.IsNullOrEmpty(a.P("Type")) ? "String" : a.P("Type");
                        body.Add($"Set-ADTRegistryKey -LiteralPath {L(NormalizeKey(a.P("Key")))} -Name {L(a.P("Name"))} -Value {RegistryValueExpr(type, a.P("Value"))} -Type {type}");
                        break;
                    }
                case "SetUserRegistry":
                    {
                        string type = string.IsNullOrEmpty(a.P("Type")) ? "String" : a.P("Type");
                        string keyPath = L(@"HKCU:\" + NormalizeUserSubKey(a.P("SubKey")));
                        string valExpr = RegistryValueExpr(type, a.P("Value"));
                        if (userContext)
                            body.Add($"Set-ADTRegistryKey -LiteralPath {keyPath} -Name {L(a.P("Name"))} -Value {valExpr} -Type {type}");
                        else
                            body.Add($"Invoke-ADTAllUsersRegistryAction -ScriptBlock {{ Set-ADTRegistryKey -LiteralPath {keyPath} -Name {L(a.P("Name"))} -Value {valExpr} -Type {type} -SID $_.SID }}");
                        break;
                    }
                case "RemoveRegistry":
                    if (string.IsNullOrWhiteSpace(a.P("Name"))) body.Add($"Remove-ADTRegistryKey -LiteralPath {L(NormalizeKey(a.P("Key")))} -Recurse");
                    else body.Add($"Remove-ADTRegistryKey -LiteralPath {L(NormalizeKey(a.P("Key")))} -Name {L(a.P("Name"))}");
                    break;
                case "ImportRegFile":
                    body.Add($"$j365Reg = {Support(a.P("Source"))}");
                    body.Add("Start-ADTProcess -FilePath (Join-Path -Path $env:SystemRoot -ChildPath 'System32\\reg.exe') -ArgumentList ('import \"' + $j365Reg + '\"')");
                    break;
                case "StopProcess":
                    {
                        var names = Names.ParseProcessList(a.P("Names"));
                        body.Add($"Get-Process -Name @({string.Join(", ", names.Select(L))}) -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue");
                        break;
                    }
                case "StopService":
                    {
                        string n = L(a.P("Name"));
                        body.Add($"Stop-Service -Name {n} -Force -ErrorAction SilentlyContinue");
                        if (a.P("Mode") == "StopDisable") body.Add($"Set-Service -Name {n} -StartupType Disabled");
                        else if (a.P("Mode") == "StopManual") body.Add($"Set-Service -Name {n} -StartupType Manual");
                        break;
                    }
                case "StartService":
                    {
                        string n = L(a.P("Name"));
                        if (a.P("Mode") == "StartAuto") body.Add($"Set-Service -Name {n} -StartupType Automatic");
                        else if (a.P("Mode") == "StartManual") body.Add($"Set-Service -Name {n} -StartupType Manual");
                        body.Add($"Start-Service -Name {n}");
                        break;
                    }
                case "DisableScheduledTask":
                    body.Add($"Get-ScheduledTask -TaskName {L(a.P("Name"))} -ErrorAction SilentlyContinue | Disable-ScheduledTask | Out-Null");
                    break;
                case "SetEnvironment":
                    {
                        string name = a.P("Name").Trim(), value = a.P("Value");
                        string root = userContext ? "[Microsoft.Win32.Registry]::CurrentUser" : "[Microsoft.Win32.Registry]::LocalMachine";
                        string sub = userContext ? "Environment" : @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment";
                        if (IsListVariable(name, value))
                        {
                            // "Path = %PATH%;C:\App" with SetEnvironmentVariable would store the literal text and drop
                            // System32 from the PATH of the device: the entries are added to the current list instead.
                            var entries = value.Split(';').Select(x => x.Trim())
                                .Where(x => x.Length > 0 && !x.Equals("%" + name + "%", StringComparison.OrdinalIgnoreCase)).ToList();
                            body.Add($"$envKey = {root}.OpenSubKey({L(sub)}, $true)");
                            body.Add("if ($null -ne $envKey) { try {");
                            body.Add("    $envItems = New-Object System.Collections.Generic.List[string]");
                            body.Add($"    foreach ($envItem in ([string]$envKey.GetValue({L(name)}, '', [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)).Split(';')) {{ if ($envItem) {{ $envItems.Add($envItem) }} }}");
                            foreach (var e in entries) body.Add($"    if (-not ($envItems -contains {L(e)})) {{ $envItems.Add({L(e)}) }}");
                            body.Add($"    $envKey.SetValue({L(name)}, ($envItems -join ';'), [Microsoft.Win32.RegistryValueKind]::ExpandString)");
                            body.Add("} finally { $envKey.Close() } }");
                        }
                        else if (Regex.IsMatch(value, "%[^%;]+%"))
                        {
                            // SetEnvironmentVariable stores plain text, and Windows only expands %ProgramFiles% in a value of
                            // the expandable type.
                            body.Add($"$envKey = {root}.OpenSubKey({L(sub)}, $true)");
                            body.Add($"try {{ $envKey.SetValue({L(name)}, {L(value)}, [Microsoft.Win32.RegistryValueKind]::ExpandString) }} finally {{ $envKey.Close() }}");
                        }
                        else body.Add($"[Environment]::SetEnvironmentVariable({L(name)}, {L(value)}, '{(userContext ? "User" : "Machine")}')");
                        // The signed-in user's Explorer (and what it starts) sees the change now instead of at the next
                        // sign-in, and so does the rest of this deployment.
                        body.Add("Update-ADTEnvironmentPsProvider");
                        body.Add("Update-ADTDesktop -ErrorAction SilentlyContinue");
                        break;
                    }
                case "RunProgram":
                    {
                        string fp = a.P("Source") == "Package" ? Support(a.P("FilePath")) : Exp(a.P("FilePath"));
                        string cmd = $"Start-ADTProcess -FilePath {fp}";
                        if (!string.IsNullOrWhiteSpace(a.P("Arguments"))) cmd += $" -ArgumentList {L(a.P("Arguments"))}";
                        if (!string.Equals(a.P("IgnoreExitCode"), "false", StringComparison.OrdinalIgnoreCase)) cmd += " -IgnoreExitCodes '*'";
                        body.Add(cmd);
                        break;
                    }
                case "RunPowerShell":
                    // Written exactly as typed (see below): indenting it would break here-strings and change multi-line strings.
                    // In a script block of its own, dot-sourced: "return" ends this script and not the whole installation, and
                    // what it defines is still there for the next actions. The loop that runs once is for "break" and "continue":
                    // outside a loop they look for one in whoever called, and ended the installation there with the code 0.
                    body.Add("do { . {");
                    body.AddRange(a.P("Code").Replace("\r\n", "\n").Split('\n'));
                    body.Add("} } while ($false)");
                    break;
                case "ShowMessage":
                    // Waiting for OK: an unanswered prompt must not end the deployment when it times out (-NoExitOnTimeout).
                    body.Add($"Show-ADTInstallationPrompt -Message {L(a.P("Text"))} -ButtonRightText 'OK' -Icon 'Information'" + (a.P("Wait") == "true" ? " -NoExitOnTimeout" : " -NoWait"));
                    break;
                case "Wait":
                    body.Add($"Start-Sleep -Seconds {(int.TryParse(a.P("Seconds"), out var s) ? Math.Clamp(s, 1, 3600) : 10)}");
                    break;
                case "AddFirewallRule":
                    {
                        string name = L(a.P("Name").Trim());
                        string dir = a.P("Direction") == "Outbound" ? "Outbound" : "Inbound";
                        string act = a.P("Action") == "Block" ? "Block" : "Allow";
                        string proto = a.P("Protocol") is "TCP" or "UDP" ? a.P("Protocol") : "Any";
                        string prog = a.P("Program").Trim();
                        var ports = FirewallPorts(a.P("Port")) ?? new List<string>();
                        body.Add(RemoveFirewallRuleLine(a.P("Name")));
                        string cmd = $"New-NetFirewallRule -DisplayName {name} -Direction '{dir}' -Action '{act}' -Profile Any -Enabled True";
                        if (prog.Length > 0) cmd += $" -Program {Exp(prog)}";
                        if (proto != "Any") cmd += $" -Protocol '{proto}'";
                        // One port or range per element; inbound filters the port the application listens on, outbound the
                        // port it connects to. Never dropped: without TCP/UDP the cmdlet fails instead of opening every port.
                        if (ports.Count > 0) cmd += (dir == "Outbound" ? " -RemotePort " : " -LocalPort ") + "@(" + string.Join(", ", ports.Select(p => L(p))) + ")";
                        body.Add($"$null = {cmd}");
                        break;
                    }
                case "RemoveFirewallRule":
                    body.Add(RemoveFirewallRuleLine(a.P("Name")));
                    break;
                case "InstallCertificate":
                    {
                        string store = a.P("Store") is "Root" or "My" ? a.P("Store") : "TrustedPublisher";
                        body.Add($"$j365Cert = {Support(a.P("Source"))}");
                        body.Add($"$null = Import-Certificate -FilePath $j365Cert -CertStoreLocation 'Cert:\\LocalMachine\\{store}'");
                        break;
                    }
                case "InstallFont":
                    {
                        string srcName = a.P("Source").Trim();
                        string disp = string.IsNullOrWhiteSpace(a.P("DisplayName")) ? Path.GetFileNameWithoutExtension(srcName) : a.P("DisplayName").Trim();
                        string suffix = Path.GetExtension(srcName).Equals(".otf", StringComparison.OrdinalIgnoreCase) ? " (OpenType)" : " (TrueType)";
                        string regName = disp.EndsWith("(TrueType)", StringComparison.OrdinalIgnoreCase) || disp.EndsWith("(OpenType)", StringComparison.OrdinalIgnoreCase) ? disp : disp + suffix;
                        string file = Path.GetFileName(srcName);
                        body.Add($"$j365FontSrc = {Support(srcName)}");
                        body.Add("$j365FontDir = Join-Path -Path $env:SystemRoot -ChildPath 'Fonts'");
                        body.Add("$j365FontHash = (Get-FileHash -LiteralPath $j365FontSrc -Algorithm SHA256).Hash");
                        body.Add($"$j365FontFile = {L(file)}");
                        body.Add("$j365FontDst = Join-Path -Path $j365FontDir -ChildPath $j365FontFile");
                        body.Add("if (-not ((Test-Path -LiteralPath $j365FontDst) -and (Get-FileHash -LiteralPath $j365FontDst -Algorithm SHA256).Hash -eq $j365FontHash))");
                        body.Add("{");
                        body.Add("    # A font in use cannot be replaced: the new version gets a name of its own, which the registry value points to.");
                        body.Add("    try { Copy-Item -LiteralPath $j365FontSrc -Destination $j365FontDst -Force -ErrorAction Stop }");
                        body.Add("    catch");
                        body.Add("    {");
                        body.Add($"        $j365FontFile = {L(Path.GetFileNameWithoutExtension(file) + "_")} + $j365FontHash.Substring(0, 8) + {L(Path.GetExtension(file))}");
                        body.Add("        $j365FontDst = Join-Path -Path $j365FontDir -ChildPath $j365FontFile");
                        body.Add("        if (-not (Test-Path -LiteralPath $j365FontDst)) { Copy-Item -LiteralPath $j365FontSrc -Destination $j365FontDst -ErrorAction Stop }");
                        body.Add("    }");
                        body.Add("}");
                        body.Add($"Set-ADTRegistryKey -LiteralPath 'HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Fonts' -Name {L(regName)} -Value $j365FontFile -Type String");
                        break;
                    }
                case "RemoveAppxPackage":
                    {
                        string pat = L(a.P("PackagePattern").Trim());
                        body.Add($"Get-AppxPackage -AllUsers -Name {pat} -ErrorAction SilentlyContinue | Remove-AppxPackage -AllUsers -ErrorAction SilentlyContinue");
                        body.Add($"Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Where-Object {{ $_.DisplayName -like {pat} }} | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Out-Null");
                        break;
                    }
            }

            var def = Get(a.Type);
            string label = def?.LabelEn ?? a.Type;
            var lines = new List<string>();
            string pad = new string(' ', indent);
            void Add(string line) => lines.Add(pad + line);
            // The code of the user is written as typed, between the two lines around it: a here-string terminator must start
            // the line.
            void AddBody(string margin)
            {
                for (int i = 0; i < body.Count; i++)
                    if (a.Type == "RunPowerShell" && i > 0 && i < body.Count - 1) lines.Add(body[i]); else Add(margin + body[i]);
            }
            Add("    ## Action: " + ScriptGenerator.Ascii(Regex.Replace($"{label} - {Summarize(a)}", @"[\r\n]+", " ").Replace("→", "->")));
            // PSAppDeployToolkit makes the exit code of every program the one of the package, and records the one of a program
            // that failed before it throws. A later action would hide the restart the installer asked for (3010), give the
            // package a code of its own (1638 from a dependency) or report a failure that was only logged: the code is put
            // back after the action, unless the action itself needs a restart.
            const string saveCode = "    $j365ExitCode = $adtSession.GetExitCode()";
            const string restoreCode = "if ($adtSession.GetExitCode() -notin 3010, 1641) { $adtSession.SetExitCode($j365ExitCode) }";
            bool restores = LeavesExitCode(a);
            if (a.ContinueOnError)
            {
                Add(saveCode);
                Add("    try");
                Add("    {");
                AddBody("        ");
                if (restores) Add("        " + restoreCode);
                Add("    }");
                Add("    catch");
                Add("    {");
                Add($"        Write-ADTLogEntry -Message ({L("Action failed [" + label + "]: ")} + $_.Exception.Message) -Severity 2");
                Add("        $adtSession.SetExitCode($j365ExitCode)");
                Add("    }");
            }
            else if (a.Type == "InstallDependency")
            {
                // Windows Installer busy with another installation is not a failure of the dependency.
                Add(saveCode);
                Add("    try");
                Add("    {");
                AddBody("        ");
                Add("    }");
                foreach (string line in ScriptGenerator.BusyLines(4)) Add(line);
                Add("    " + restoreCode);
            }
            else
            {
                if (restores) Add(saveCode);
                AddBody("    ");
                if (restores) Add("    " + restoreCode);
            }
            lines.Add("");
            return lines;
        }

        private static string RegistryValueExpr(string type, string v) => type switch
        {
            "DWord" or "QWord" => RegistryNumber(type, v, out string number) ? number : "0",
            "MultiString" => "@(" + string.Join(", ", (v ?? "").Split(';').Select(x => L(x.Trim()))) + ")",
            _ => L(v ?? "")
        };

        internal static string NormalizeUserSubKey(string subKey)
        {
            subKey = (subKey ?? "").Trim();
            subKey = Regex.Replace(subKey, @"^(HKEY_CURRENT_USER|HKCU):?\\+", "", RegexOptions.IgnoreCase);
            return subKey.Trim('\\');
        }

        private static string NormalizeKey(string key)
        {
            key = (key ?? "").Trim();
            // "HKEY_LOCAL_MACHINE:\", which is neither the name of a hive nor of a drive, is a way people write it too.
            key = Regex.Replace(key, @"^HKEY_LOCAL_MACHINE:?\\", "HKLM:\\", RegexOptions.IgnoreCase);
            key = Regex.Replace(key, @"^HKEY_CURRENT_USER:?\\", "HKCU:\\", RegexOptions.IgnoreCase);
            key = Regex.Replace(key, @"^HKEY_CLASSES_ROOT:?\\", "HKCR:\\", RegexOptions.IgnoreCase);
            key = Regex.Replace(key, @"^HKEY_USERS:?\\", "HKU:\\", RegexOptions.IgnoreCase);
            key = Regex.Replace(key, @"^(HKLM|HKCU|HKCR|HKU)\\", "$1:\\", RegexOptions.IgnoreCase);
            return key;
        }
    }
}
