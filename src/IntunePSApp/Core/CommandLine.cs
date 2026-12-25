using System;
using System.Collections.Generic;
using System.Linq;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// The command line: its commands, the options each one takes and what is wrong with a call. An option that does not
    /// exist, that the command does not use or that has no value stops the command with the reason. They used to be
    /// ignored: a mistyped option sent the packages to another folder, or an application to everyone, without a word.
    /// </summary>
    public static class CommandLine
    {
        /// <summary>A text for the console: the arrow of the window ("1.0 \u2192 2.0") is a control character in its code page.</summary>
        public static string Plain(string text) => (text ?? "").Replace("\u2192", "->");

        private static readonly string[] None = Array.Empty<string>();
        /// <summary>What only an assignment uses.</summary>
        private static readonly string[] Assignment = { "--exclude-group", "--available-time", "--deadline", "--utc", "--filter", "--filter-mode", "--auto-update" };
        private static readonly string[] Package = { "--mode", "--company", "--existing", "--peruser", "--reinstall", "--update-only", "--install-time", "--disk-space", "--out", "--native" };
        /// <summary>What only a publication uses.</summary>
        private static readonly string[] Publication = new[] { "--if-exists", "--supersedence", "--assign", "--assign-to", "--group" }.Concat(Assignment).ToArray();

        /// <summary>The commands that run without the window, with the options of each.</summary>
        public static readonly IReadOnlyDictionary<string, string[]> Commands = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["--help"] = None, ["-h"] = None, ["/?"] = None, ["--version"] = None,
            ["--build"] = Package,
            ["--batch"] = Package.Append("--publish").Concat(Publication).ToArray(),
            // Each package keeps its own settings: only where they are, how they are packed and the publication are said.
            ["--update-packages"] = new[] { "--check", "--out", "--native", "--publish" }.Concat(Publication).ToArray(),
            ["--analyze"] = new[] { "--out" },
            ["--audit"] = new[] { "--user", "--out" },
            ["--catalog-search"] = new[] { "--out" },
            ["--status"] = new[] { "--out" },
            ["--sandbox"] = None,
            ["--setup"] = None,
            ["--update-catalog"] = new[] { "--force" },
            ["--update"] = new[] { "--check" },
            ["--install"] = new[] { "--desktop-shortcut", "--quiet" },
            ["--uninstall"] = new[] { "--purge", "--quiet" },
        };

        /// <summary>
        /// The commands that do what the settings say: the company in the package, the folder of the packages, the connection
        /// to Intune. With the default ones in their place, one of them looked in another folder and found nothing to do.
        /// </summary>
        public static readonly string[] UseSettings = { "--build", "--batch", "--update-packages", "--status" };

        /// <summary>Options of every command, and those the application passes to itself.</summary>
        public static readonly string[] Global = { "--lang", "--theme", "--no-update", "--no-setup", "--updated", "--installed" };

        /// <summary>What takes no value after it.</summary>
        private static readonly HashSet<string> Flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "--help", "-h", "/?", "--version", "--setup", "--update-catalog", "--update", "--install", "--uninstall",
            "--reinstall", "--update-only", "--native", "--publish", "--utc", "--auto-update", "--user", "--force", "--check", "--desktop-shortcut", "--quiet", "--purge",
            "--no-update", "--no-setup", "--updated", "--installed"
        };

        /// <summary>Names the documents of 3.0.10 and 3.1.0 gave to options of other names: accepted.</summary>
        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["--output"] = "--out", ["--reinstall-mark"] = "--reinstall", ["--remove-previous"] = "--existing"
        };
        private static readonly Dictionary<string, string> RemovePrevious = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["any"] = ExistingVersions.RemoveAll, ["all"] = ExistingVersions.RemoveAll, ["older"] = ExistingVersions.KeepNewer, ["none"] = ExistingVersions.InstallOver
        };

        /// <summary>Commands whose value is a list: PowerShell passes a,b without quotes as two arguments.</summary>
        private static readonly string[] Lists = { "--batch", "--update-packages" };

        public static readonly string[] Intents = { "none", "available", "required", "uninstall" };
        public static readonly string[] Targets = { "AllUsers", "AllDevices", "Group" };
        public static readonly string[] ExistingApps = { "Update", "Supersede", "CreateNew", "Fail" };
        public static readonly string[] SupersedenceTypes = { "Update", "Replace" };
        public static readonly string[] FilterModes = { "include", "exclude" };
        /// <summary>The modes of versions before 3.0, still accepted as Notify.</summary>
        internal static readonly string[] OldModes = { "Auto", "WhenNeeded", "Interactive" };

        private static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        private static bool IsOption(string arg) => arg != null && arg.StartsWith("--", StringComparison.Ordinal);
        private static readonly string[] Known = Commands.Keys.Concat(Commands.Values.SelectMany(o => o)).Concat(Global).Distinct().ToArray();
        private static bool Exists(string option) => Known.Contains(option, StringComparer.OrdinalIgnoreCase);

        /// <summary>The arguments with the names of today, --option=value in two, and a list in one piece.</summary>
        public static string[] Normalize(IEnumerable<string> args)
        {
            var parts = new List<string>();
            foreach (var arg in args ?? None)
            {
                int eq = IsOption(arg) ? arg.IndexOf('=') : -1;
                bool pair = eq > 0 && (Exists(arg.Substring(0, eq)) || Aliases.ContainsKey(arg.Substring(0, eq)));
                if (pair) { parts.Add(arg.Substring(0, eq)); parts.Add(arg.Substring(eq + 1)); }
                else parts.Add(arg);
            }
            var result = new List<string>();
            for (int i = 0; i < parts.Count; i++)
            {
                string arg = parts[i];
                bool hasValue = i + 1 < parts.Count && !IsOption(parts[i + 1]);
                if (IsOption(arg)) result.Add(Aliases.TryGetValue(arg, out var today) ? today : Known.FirstOrDefault(o => Is(o, arg)) ?? arg);
                else { result.Add(arg); continue; }
                if (Is(arg, "--remove-previous") && hasValue) result.Add(RemovePrevious.TryGetValue(parts[++i], out var choice) ? choice : parts[i]);
                if (!Lists.Contains(result[^1])) continue;
                var items = new List<string>();
                while (i + 1 < parts.Count && !IsOption(parts[i + 1])) items.Add(parts[++i].Trim(',', ' '));
                if (items.Count > 0) result.Add(string.Join(",", items.Where(v => v.Length > 0)));
            }
            return result.ToArray();
        }

        /// <summary>The command of these arguments; null when they open the window. --help wins wherever it is.</summary>
        public static string Command(string[] args)
        {
            args ??= None;
            if (args.FirstOrDefault(a => Is(a, "--help") || Is(a, "-h") || Is(a, "/?")) is string help) return help;
            for (int i = 0; i < args.Length; i++)
            {
                if (Commands.Keys.FirstOrDefault(c => Is(c, args[i])) is string command) return command;
                if (IsOption(args[i]) && Exists(args[i]) && !Flags.Contains(args[i])) i++;   // its value is not a command
            }
            return null;
        }

        public static bool Has(string[] args, string name) => args.Any(a => Is(a, name));

        public static string Value(string[] args, string name)
        {
            int i = Array.FindIndex(args, a => Is(a, name));
            return i >= 0 && i + 1 < args.Length && !IsOption(args[i + 1]) ? args[i + 1] : null;
        }

        /// <summary>What is wrong with a command line, in the language of the interface; null when it can run, or opens the window.</summary>
        public static string Problem(string[] args)
        {
            args ??= None;
            if (Command(args) is not string command) return ProblemWithoutCommand(args);
            if (Is(command, "--help") || Is(command, "-h") || Is(command, "/?")) return null;
            // The toasts of Intune follow the mode since 3.0: a script that still chooses them is told, not silently ignored.
            if (Has(args, "--notifications")) return T("Cli_NotificationsRemoved");
            var given = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                bool isCommand = Is(arg, command);
                if (!isCommand && !IsOption(arg)) return T("Cli_ExtraArgument", arg);
                if (!isCommand && !Exists(arg)) return Unknown(arg, Commands[command]);
                if (!isCommand && !Commands[command].Concat(Global).Contains(arg, StringComparer.OrdinalIgnoreCase)) return T("Cli_OptionNotUsed", arg, command);
                if (Flags.Contains(arg)) continue;
                // Only one of the values would be used: two groups, and one of them without the application.
                if (!given.Add(arg)) return T("Cli_OptionTwice", arg);
                bool hasValue = i + 1 < args.Length && !IsOption(args[i + 1]) && args[i + 1].Trim().Length > 0;
                if (hasValue) i++;
                else if (!isCommand) return T("Cli_OptionNeedsValue", arg);   // a command without its value shows how it is used
            }
            return null;
        }

        /// <summary>
        /// Arguments without a command open the window, with a file or not. A command with a typing mistake is none: the window
        /// would open in a pipeline or in a scheduled task, where nobody sees it, and nothing would be done.
        /// </summary>
        private static string ProblemWithoutCommand(string[] args)
        {
            foreach (string arg in args.Where(a => a.StartsWith('-') && !Global.Contains(a, StringComparer.OrdinalIgnoreCase)))
            {
                if (arg.StartsWith("--snapshot", StringComparison.OrdinalIgnoreCase)) continue;   // the captures of the documents
                return Exists(arg) ? T("Cli_NeedsCommand", arg) : Unknown(arg, Commands.Keys.Concat(Global));
            }
            return null;
        }

        private static string Unknown(string arg, IEnumerable<string> options)
            => Similar(arg, options) is string similar ? T("Cli_UnknownOptionSimilar", arg, similar) : T("Cli_UnknownOption", arg);

        /// <summary>The name a mistyped one is closest to; null when none is close.</summary>
        internal static string Similar(string typed, IEnumerable<string> names)
            => names.Select(n => (n, d: Distance(typed.ToLowerInvariant(), n.ToLowerInvariant()))).Where(x => x.d <= 2).OrderBy(x => x.d).Select(x => x.n).FirstOrDefault();

        private static int Distance(string a, string b)
        {
            var row = Enumerable.Range(0, b.Length + 1).ToArray();
            for (int i = 1; i <= a.Length; i++)
            {
                int diagonal = row[0];
                row[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int above = row[j];
                    row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                    diagonal = above;
                }
            }
            return row[b.Length];
        }

        /// <summary>The value of an option as the application writes it; the text of what is wrong when it is none of the choices.</summary>
        private static string Choose(string[] args, string option, Action<string> set, string[] choices, string[] alsoAccepted = null)
        {
            if (Value(args, option) is not string value) return null;
            string choice = BatchOptions.Choice(value, choices.Concat(alsoAccepted ?? None).ToArray());
            if (choice == null) return T("Cli_OptionChoice", option, value, string.Join(" | ", choices));
            set(choice);
            return null;
        }

        /// <summary>A whole number from 1 to <paramref name="most"/>; the text of what is wrong otherwise.</summary>
        private static string Number(string[] args, string option, Action<int> set, int most)
        {
            if (Value(args, option) is not string value) return null;
            if (!int.TryParse(value, out int number) || number < 1 || number > most) return T("Cli_OptionNumber", option, value, 1, most);
            set(number);
            return null;
        }

        /// <summary>The choices of one package (--mode, --existing, --peruser, the requirements): what is wrong with them, or null.</summary>
        public static string ApplyPackage(BatchOptions o, string[] args) => Apply(o, args, publication: false);

        /// <summary>The options of the command line over those of the batch. Returns what is wrong, in the language of the interface, or null.</summary>
        public static string Apply(BatchOptions o, string[] args) => Apply(o, args, publication: true);

        private static string Apply(BatchOptions o, string[] args, bool publication)
        {
            string problem = Choose(args, "--mode", v => o.DeployMode = DeployModes.Normalize(v), DeployModes.All, OldModes)
                ?? Choose(args, "--existing", v => o.ExistingVersions = v, ExistingVersions.All)
                ?? Choose(args, "--peruser", v => o.PerUserCopies = v, PerUserCopies.All)
                ?? Number(args, "--install-time", v => o.MaxInstallMinutes = v, PackageBuilder.LongestInstallMinutes)
                ?? Number(args, "--disk-space", v => o.MinimumFreeDiskMB = v, int.MaxValue);
            if (Has(args, "--update-only")) o.UpdateOnly = true;
            if (problem != null || !publication) return problem;
            if (Value(args, "--company") is string company) o.CompanyName = company;
            if (Value(args, "--out") is string output) o.OutputRoot = output;
            if (Has(args, "--reinstall")) o.ForceReinstall = true;
            if (Has(args, "--native")) o.NativePackager = true;
            // A kit that publishes keeps doing so; --publish adds the publication to any batch.
            if (Has(args, "--publish")) o.Publish = true;
            if (!o.Publish) return Publication.FirstOrDefault(p => Has(args, p)) is string unused ? T("Cli_NeedsPublish", unused) : null;

            problem = Choose(args, "--if-exists", v => o.IfExists = v, ExistingApps)
                ?? Choose(args, "--supersedence", v => o.SupersedenceType = v, SupersedenceTypes)
                ?? Choose(args, "--assign", v => o.AssignIntent = v, Intents)
                ?? Choose(args, "--assign-to", v => o.AssignTo = v, Targets)
                ?? Choose(args, "--filter-mode", v => o.FilterMode = v, FilterModes);
            if (problem != null) return problem;
            if (Has(args, "--supersedence") && o.IfExists != "Supersede") return T("Cli_SupersedenceAlone");
            if (Value(args, "--group") is string group)
            {
                if (!IntunePublisher.IsGuid(group)) return T("Publish_InvalidGroup");
                // A group given and no target: the group is the target. With another target one of the two is a mistake.
                if (!Has(args, "--assign-to")) o.AssignTo = "Group";
                if (o.AssignTo != "Group") return T("Cli_GroupNotUsed", o.AssignTo);
                if (o.AssignIntent == "none") return T("Cli_GroupWithoutAssign");
                o.GroupId = group;
            }
            if (o.AssignIntent == "none" && Assignment.FirstOrDefault(a => Has(args, a)) is string alone) return T("Cli_NeedsAssign", alone);
            if (Value(args, "--exclude-group") is string excluded) o.ExcludeGroupId = excluded;
            if (Value(args, "--available-time") is string from) o.AvailableTime = from;
            if (Value(args, "--deadline") is string deadline) o.DeadlineTime = deadline;
            if (Has(args, "--utc")) o.UtcTime = true;
            if (Value(args, "--filter") is string filter)
            {
                o.FilterId = filter;
                if (!Has(args, "--filter-mode")) o.FilterMode = FilterModes[0];   // that of a kit was for its own filter
            }
            if (Has(args, "--filter-mode") && string.IsNullOrWhiteSpace(o.FilterId)) return T("Cli_FilterModeAlone");
            if (Has(args, "--auto-update")) o.AutoUpdate = true;
            return IntunePublisher.CheckAssignment(o.PublishOptions(certificate: false)) is string wrong ? T(wrong) : null;
        }
    }
}
