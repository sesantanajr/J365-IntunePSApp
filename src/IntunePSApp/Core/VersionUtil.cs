using System;
using System.Text;
using System.Text.RegularExpressions;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// The order of versions. One set of rules for everything that compares them: the application, the scripts that run on
    /// the devices (<see cref="ScriptGenerator.VersionKeyFunction"/> writes the same rules in PowerShell with the patterns
    /// below), Publish-ToIntune.ps1 and the builder of the application database, which compiles this file.
    /// <para>
    /// A version is its numbers and what follows them. The numbers decide first ("5.0.1" is newer than "5.0 build 1234").
    /// Of what follows, the name of an architecture or of an edition says nothing ("1.2.3 (64-bit)" is 1.2.3), a preview
    /// (alpha, beta, rc...) comes before the release, and a service pack, a patch letter or a build comes after it.
    /// </para>
    /// </summary>
    public static class VersionUtil
    {
        /// <summary>Numbers compared, and digits of each one: enough for any date or build number.</summary>
        internal const int KeyParts = 8, KeyDigits = 18;

        // For lower-case text. No single quote in them: PowerShell reads the same patterns between single quotes.
        internal const string QualifierPattern = @"(?<![a-z])(?:x86[_\-]64|x64|x86|amd64|arm64|ia64|win64|win32)(?![a-z0-9])|(?<![a-z0-9.])(?:64|32)[ \-]?bits?(?![a-z0-9])";
        /// <summary>What joins two numbers of a version besides the dot: "2, 5, 1, 0" (Win32), "21.0.5_11" (Java). A dash starts a revision.</summary>
        internal const string SeparatorPattern = @"(?<=[0-9])(?:,[ ]*|_+)(?=[0-9])";
        /// <summary>A date with dashes, which other places write with dots ("2026-12-23" registers "2026.12.23").</summary>
        internal const string DatePattern = @"(?<![0-9])((?:19|20)[0-9]{2})-([0-9]{1,2})-([0-9]{1,2})(?![0-9])";
        /// <summary>What comes before the first number ("v2.7.6", "b12532", "Release 27").</summary>
        internal const string PrefixPattern = @"^(?!\.[0-9])[^0-9]+";
        internal const string NumbersPattern = @"^[0-9]*(?:\.[0-9]+)*";
        /// <summary>A preview, by its word, or by its letter as Python and Firefox write it ("147.0b1", "3.13.0a2"): three digits, or a dash before, are a build.</summary>
        internal const string PreviewPattern = @"(?<![a-z])(?:alpha|beta|rc|cr|pre|preview|prerelease|candidate|dev|devel|nightly|canary|insiders?|snapshot|ea|eap|ctp|tp|early|test|unstable|experimental|next)(?![a-z])|^[ab][0-9]{1,2}(?![a-z0-9])|(?<![a-z0-9])m[0-9]{1,2}(?![a-z0-9])";
        /// <summary>A patch of the release: anything with a number, or a letter alone ("1.1.1w").</summary>
        internal const string PatchPattern = @"[0-9]|^[^a-z0-9]*[a-z][^a-z0-9]*$";

        private static readonly Regex Qualifier = new Regex(QualifierPattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex Separator = new Regex(SeparatorPattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex Date = new Regex(DatePattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex Prefix = new Regex(PrefixPattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex Numbers = new Regex(NumbersPattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex Preview = new Regex(PreviewPattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex Patch = new Regex(PatchPattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// Text that sorts as the version does: eight numbers of eighteen digits, then 0 (a preview), 1 (the release) or 2 (a
        /// patch of it) and the name of the preview or patch. Empty when there is no number ("latest"): it sorts first.
        /// </summary>
        public static string Key(string version)
        {
            string v = (version ?? "").Trim().ToLowerInvariant();
            int plus = v.IndexOf('+');
            if (plus >= 0) v = v[..plus];                      // SemVer build metadata ("1.2.3+20261206")
            if (!IsNumbers(v))
            {
                v = Qualifier.Replace(v, " ").Trim();
                v = Date.Replace(Separator.Replace(v, "."), "$1.$2.$3");
                if (v.AsSpan().IndexOfAnyInRange('0', '9') < 0) return "";
                v = Prefix.Replace(v, "");
            }
            if (v.Length == 0) return "";

            int end = Numbers.Match(v).Length;
            var key = new StringBuilder(KeyParts * (KeyDigits + 1) + 1);
            string[] parts = v[..end].Split('.');
            for (int i = 0; i < KeyParts; i++)
            {
                string number = i < parts.Length ? parts[i].TrimStart('0') : "";
                if (number.Length > KeyDigits) number = number[..KeyDigits];
                key.Append('0', KeyDigits - number.Length).Append(number).Append('.');
            }

            string rest = v[end..];
            if (rest.Length == 0) return key.Append('1').ToString();
            char rank = Preview.IsMatch(rest) ? '0' : Patch.IsMatch(rest) ? '2' : '1';
            key.Append(rank);
            return rank == '1' ? key.ToString() : key.Append(SuffixKey(rest)).ToString();
        }

        /// <summary>"-RC.10" -&gt; "rc000000000000000010": words and numbers, whatever separates them, the numbers in their order.</summary>
        private static string SuffixKey(string rest)
        {
            string text = Regex.Replace(rest, "[^a-z0-9]+", " ").Trim();
            text = Regex.Replace(text, "(?<=[a-z]) (?=[0-9])", "");
            return Regex.Replace(text, "[0-9]+", m => m.Value.TrimStart('0').PadLeft(KeyDigits, '0'));
        }

        private static bool IsNumbers(string v)
        {
            foreach (char c in v) if (c != '.' && !char.IsAsciiDigit(c)) return false;
            return v.Length > 0 && v[0] != '.';
        }

        public static int Compare(string a, string b) => Math.Sign(string.CompareOrdinal(Key(a), Key(b)));

        /// <summary>
        /// An installed version against the version of a package, as the scripts on the devices see it: -1 older, 0 the same
        /// release, 1 newer. The same numbers with a patch or a build named on one side only are the same release: many
        /// applications register "5.0 (Build 1234)" for the version 5.0, and others only "2.0.1" for the version 2.0.1-1.
        /// </summary>
        public static int CompareInstalled(string installed, string package)
        {
            string a = Key(installed), b = Key(package);
            if (b.Length == 0) return 0;                       // a package without a number says nothing about what is installed
            const int rank = KeyParts * (KeyDigits + 1);
            if (a.Length > rank && b.Length > rank && string.CompareOrdinal(a, 0, b, 0, rank) == 0 && (a[rank], b[rank]) is ('1', '2') or ('2', '1')) return 0;
            return Math.Sign(string.CompareOrdinal(a, b));
        }
    }
}
