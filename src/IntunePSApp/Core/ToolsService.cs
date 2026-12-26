using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// Downloads and validates the two external dependencies: the PSAppDeployToolkit v4 template
    /// (official GitHub release) and Microsoft's IntuneWinAppUtil.exe (Win32 Content Prep Tool).
    /// </summary>
    public static class ToolsService
    {
        private const string FallbackVersion = "4.1.8";
        private const string FallbackUrl = "https://github.com/PSAppDeployToolkit/PSAppDeployToolkit/releases/download/4.1.8/PSAppDeployToolkit_Template_v4.zip";
        private const string ReleasesApi = "https://api.github.com/repos/PSAppDeployToolkit/PSAppDeployToolkit/releases?per_page=20";
        private const string IntuneWinAppUtilUrl = "https://github.com/microsoft/Microsoft-Win32-Content-Prep-Tool/raw/master/IntuneWinAppUtil.exe";

        public static string PsadtBase => Path.Combine(AppPaths.Tools, "PSAppDeployToolkit");
        public static string IntuneWinAppUtilPath => Path.Combine(AppPaths.Tools, "IntuneWinAppUtil.exe");

        /// <summary>
        /// The newest installed copy of a final (stable) release. Copies of a pre-release (4.2.0-rc2, installed by the preview
        /// channel of 3.0.8) stay on disk but are never used: packages are built with released versions only.
        /// </summary>
        public static string LocalPsadt()
        {
            if (!Directory.Exists(PsadtBase)) return null;
            RepairMislabeledCopies();
            return Directory.GetDirectories(PsadtBase)
                .Where(d => Regex.IsMatch(Path.GetFileName(d), @"^\d+(\.\d+){1,3}$")
                    && File.Exists(Path.Combine(d, "Invoke-AppDeployToolkit.ps1"))
                    && File.Exists(Path.Combine(d, "PSAppDeployToolkit", "PSAppDeployToolkit.psd1")))
                .OrderByDescending(d => Path.GetFileName(d), Comparer<string>.Create(VersionUtil.Compare))
                .FirstOrDefault();
        }

        /// <summary>
        /// The version a module manifest declares: ModuleVersion, plus "-tag" when it is a pre-release. Only a Prerelease
        /// line that is not a comment counts: the manifest of 4.1.8 carries the example "# Prerelease = 'alpha1'", which
        /// 3.0.8 read as a real tag (its copies of 4.1.8 were named and shown "4.1.8-alpha1"). Null without ModuleVersion.
        /// </summary>
        internal static string ManifestVersion(string psd1Text)
        {
            var m = Regex.Match(psd1Text ?? "", @"(?m)^\s*ModuleVersion\s*=\s*['""]([^'""]+)['""]");
            if (!m.Success) return null;
            string version = m.Groups[1].Value.Trim();
            var pre = Regex.Match(psd1Text, @"(?m)^\s*Prerelease\s*=\s*['""]([^'""]*)['""]");
            if (pre.Success && pre.Groups[1].Value.Trim().TrimStart('-') is string tag && tag.Length > 0) version += "-" + tag;
            return version;
        }

        /// <summary>Gives the copies that 3.0.8 named after the example tag of the manifest ("4.1.8-alpha1") their real name.</summary>
        private static void RepairMislabeledCopies()
        {
            foreach (var dir in Directory.GetDirectories(PsadtBase))
            {
                string name = Path.GetFileName(dir);
                int dash = name.IndexOf('-');
                string psd1 = Path.Combine(dir, "PSAppDeployToolkit", "PSAppDeployToolkit.psd1");
                if (dash <= 0 || !File.Exists(psd1)) continue;
                try
                {
                    // A genuine pre-release ("4.2.0-rc2", whose manifest says so) is left alone.
                    if (!string.Equals(ManifestVersion(File.ReadAllText(psd1)), name[..dash], StringComparison.OrdinalIgnoreCase)) continue;
                    string proper = Path.Combine(PsadtBase, name[..dash]);
                    if (Directory.Exists(proper)) Directory.Delete(dir, true);
                    else Directory.Move(dir, proper);
                }
                catch (Exception ex) { Log.Warn(ex.Message); }
            }
        }

        public static string PsadtVersion => LocalPsadt() is string p ? Path.GetFileName(p) : null;

        /// <summary>Publishers of the official PSAppDeployToolkit releases (the 4.x files are signed by Patch My PC).</summary>
        private static readonly string[] PsadtPublishers = { "Patch My PC", "PSAppDeployToolkit" };

        /// <summary>
        /// Checks the module and the launcher of a toolkit copy: a valid signature of the toolkit publisher. Returns the
        /// signer; throws when a file is missing, unsigned, changed after signing or signed by someone else. Called when
        /// a template is installed and before every build, so a copy changed on disk never reaches a package.
        /// </summary>
        public static string VerifyPsadt(string root)
        {
            string psm1 = Path.Combine(root, "PSAppDeployToolkit", "PSAppDeployToolkit.psm1");
            if (!File.Exists(psm1)) throw new InvalidDataException(T("Err_PsadtModuleMissing"));
            string signer = null;
            foreach (var file in new[] { psm1, Path.Combine(root, "Invoke-AppDeployToolkit.exe") })
            {
                if (!File.Exists(file)) continue;
                if (!Signature.IsValid(file)) throw new InvalidDataException(T("Err_PsadtSignature", Path.GetFileName(file)));
                string name = Signature.Signer(file).Name ?? "";
                if (!PsadtPublishers.Any(p => name.Contains(p, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException(T("Err_PsadtPublisher", Path.GetFileName(file), name));
                signer ??= name;
            }
            return signer;
        }

        /// <summary>
        /// The toolkit for a build, checked again first. A copy that no longer passes (changed on disk or damaged since it
        /// was installed) is removed and installed again from the official release, then checked once more, so one
        /// damaged copy does not make every build fail.
        /// </summary>
        public static async Task<string> EnsureVerifiedPsadtAsync(CancellationToken ct, IProgress<(long, long?)> progress = null)
        {
            string template = await EnsurePsadtAsync(ct, progress);
            try
            {
                await Task.Run(() => VerifyPsadt(template), ct);
                return template;
            }
            catch (InvalidDataException ex)
            {
                Log.Warn(T("Log_PsadtReinstall", Path.GetFileName(template), ex.Message));
                await Task.Run(() => Directory.Delete(template, true), ct);
            }
            template = await EnsurePsadtAsync(ct, progress);
            await Task.Run(() => VerifyPsadt(template), ct);
            return template;
        }

        public static bool HasIntuneWinAppUtil => File.Exists(IntuneWinAppUtilPath);

        public static async Task<string> EnsurePsadtAsync(CancellationToken ct, IProgress<(long, long?)> progress = null)
        {
            var local = LocalPsadt();
            if (local != null) return local;
            // Offline use: a template (.zip, or .7z since 4.2) dropped into the tools folder is installed without any download.
            var archive = Directory.GetFiles(AppPaths.Tools, "PSAppDeployToolkit_Template_v4*.*")
                .Where(f => (f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".7z", StringComparison.OrdinalIgnoreCase))
                    && !Path.GetFileName(f).Contains("ZeroConfig", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(File.GetLastWriteTime)
                .FirstOrDefault();
            if (archive != null)
            {
                Log.Info(T("Log_PsadtLocalZip", Path.GetFileName(archive)));
                return InstallFromArchive(archive);
            }
            return await UpdatePsadtAsync(ct, progress);
        }

        /// <summary>
        /// Latest stable 4.x release of the toolkit template (a .zip up to 4.1, a .7z from 4.2), or null when GitHub cannot be
        /// reached. The API first; when it does not answer (its limit of 60 requests an hour is shared by everyone behind the
        /// same company address), the page of the latest release, which redirects to its tag.
        /// </summary>
        public static async Task<(string Version, string Url)?> GetLatestPsadtReleaseAsync(CancellationToken ct)
            => ParsePsadtReleases(await Http.TryGetStringAsync(ReleasesApi, 30, ct))
               ?? PsadtReleaseFromUrl(await Http.FinalUrlAsync(LatestPsadtPage, 30, ct));

        private const string LatestPsadtPage = "https://github.com/PSAppDeployToolkit/PSAppDeployToolkit/releases/latest";

        /// <summary>
        /// ".../releases/tag/4.1.8" -> ("4.1.8", ".../releases/download/4.1.8/PSAppDeployToolkit_Template_v4.zip"); a .7z from
        /// 4.2 on, as the releases publish it; null for anything but 4.x.
        /// </summary>
        internal static (string Version, string Url)? PsadtReleaseFromUrl(string url)
        {
            var m = Regex.Match(url ?? "", @"/PSAppDeployToolkit/releases/tag/(?<tag>v?(?<v>4\.\d+(\.\d+){0,2}))/?(\?.*)?$", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            string v = m.Groups["v"].Value;
            string ext = VersionUtil.Compare(v, "4.2") < 0 ? "zip" : "7z";
            return (v, $"https://github.com/PSAppDeployToolkit/PSAppDeployToolkit/releases/download/{m.Groups["tag"].Value}/PSAppDeployToolkit_Template_v4.{ext}");
        }

        /// <summary>The newest stable 4.x release with a v4 template (.zip or .7z, not ZeroConfig) in the JSON of the releases API, or null.</summary>
        internal static (string Version, string Url)? ParsePsadtReleases(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                using var doc = JsonDocument.Parse(json);
                foreach (var r in doc.RootElement.EnumerateArray())
                {
                    if (r.GetProperty("prerelease").GetBoolean() || r.GetProperty("draft").GetBoolean()) continue;
                    string tag = r.GetProperty("tag_name").GetString() ?? "";
                    if (!Regex.IsMatch(tag, @"^v?4\.")) continue;
                    foreach (var a in r.GetProperty("assets").EnumerateArray())
                    {
                        string name = a.GetProperty("name").GetString() ?? "";
                        if (name.Contains("ZeroConfig", StringComparison.OrdinalIgnoreCase)) continue;
                        if (Regex.IsMatch(name, @"^PSAppDeployToolkit_Template_v4.*\.(zip|7z)$", RegexOptions.IgnoreCase))
                            return (tag.TrimStart('v', 'V'), a.GetProperty("browser_download_url").GetString());
                    }
                }
            }
            catch { }
            return null;
        }

        public static async Task<string> UpdatePsadtAsync(CancellationToken ct, IProgress<(long, long?)> progress = null)
        {
            var latest = await GetLatestPsadtReleaseAsync(ct);
            if (latest == null) Log.Warn(T("Log_PsadtGitHubFailed", FallbackVersion));
            string ver = latest?.Version ?? FallbackVersion;
            string url = latest?.Url ?? FallbackUrl;

            var local = LocalPsadt();
            if (local != null && string.Equals(Path.GetFileName(local), ver, StringComparison.OrdinalIgnoreCase)) { Log.Ok(T("Log_PsadtUpToDate", ver)); return local; }
            // Without GitHub's answer we never replace a working local copy with the (possibly older) fallback.
            if (local != null && latest == null) return local;
            Log.Step(T("Log_PsadtDownloading", ver));
            string ext = url.EndsWith(".7z", StringComparison.OrdinalIgnoreCase) ? ".7z" : ".zip";
            string archivePath = Path.Combine(AppPaths.Tools, $"PSAppDeployToolkit_Template_v4_{Names.Safe(ver)}{ext}");
            await Http.DownloadAsync(url, archivePath, progress, ct);
            var dest = await Task.Run(() => InstallFromArchive(archivePath), ct);
            try { File.Delete(archivePath); } catch { }
            Log.Ok(T("Log_PsadtReady", Path.GetFileName(dest)));
            return dest;
        }

        private static string InstallFromArchive(string archivePath)
        {
            string tmp = Path.Combine(AppPaths.Tools, "_tmp_" + Guid.NewGuid().ToString("N"));
            try
            {
                ArchiveHelper.ExtractToDirectory(archivePath, tmp, true);
                var launcher = Directory.GetFiles(tmp, "Invoke-AppDeployToolkit.ps1", SearchOption.AllDirectories).FirstOrDefault()
                    ?? throw new InvalidDataException(T("Err_NotPsadtTemplate"));
                string root = Path.GetDirectoryName(launcher);
                string psd1 = Path.Combine(root, "PSAppDeployToolkit", "PSAppDeployToolkit.psd1");
                if (!File.Exists(psd1)) throw new InvalidDataException(T("Err_PsadtModuleMissing"));
                string version = ManifestVersion(File.ReadAllText(psd1)) ?? "4.0.0";
                if (!version.StartsWith("4.")) throw new InvalidDataException(T("Err_PsadtUnsupported", version));
                // Packages run on every device as SYSTEM: a release candidate dropped into the tools folder is not used.
                if (version.Contains('-')) throw new InvalidDataException(T("Err_PsadtPrerelease", version));
                // The toolkit runs as SYSTEM on every device: only the official release, signed by its publisher, goes in.
                Log.Info(T("Log_PsadtSignatureOk", VerifyPsadt(root)));
                ValidateTemplate(root, version);
                Directory.CreateDirectory(PsadtBase);
                string dest = Path.Combine(PsadtBase, version);
                if (Directory.Exists(dest)) Directory.Delete(dest, true);
                Directory.Move(root, dest);
                return dest;
            }
            finally
            {
                try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { }
            }
        }

        /// <summary>Makes sure this application can build packages from a template before it replaces the current one.</summary>
        private static void ValidateTemplate(string root, string version)
        {
            try
            {
                var (tpl, _) = TextFiles.Read(Path.Combine(root, "Invoke-AppDeployToolkit.ps1"));
                var probe = new PackageSettings { AppName = "Probe", AppVersion = "1.0", InstallerType = "EXE", UninstallPattern = "Probe*" };
                ScriptGenerator.DeployScript(tpl, probe, "setup.exe");
                string config = File.ReadAllText(Path.Combine(root, "Config", "config.psd1"));
                foreach (var key in new[] { "CompanyName", "LogPath", "DialogStyle", "FluentAccentColor", "LanguageOverride" })
                    if (!Regex.IsMatch(config, @"(?m)^\s*" + key + @"\s*=")) throw new InvalidDataException(key);
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException)
            {
                throw new InvalidDataException(T("Err_PsadtIncompatible", version), ex);
            }
        }

        /// <summary>Returns the path of a Microsoft-signed IntuneWinAppUtil.exe, or null (the built-in packager is used instead).</summary>
        public static async Task<string> EnsureIntuneWinAppUtilAsync(CancellationToken ct, IProgress<(long, long?)> progress = null)
        {
            string exe = IntuneWinAppUtilPath;
            if (!File.Exists(exe))
            {
                try
                {
                    Log.Step(T("Log_IwauDownloading"));
                    await Http.DownloadAsync(IntuneWinAppUtilUrl, exe, progress, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    Log.Warn(T("Log_IwauDownloadFailed", ex.Message));
                    try { File.Delete(exe); } catch { }
                    return null;
                }
            }
            var signer = Signature.Signer(exe);
            if (!Signature.IsValid(exe) || signer.Subject == null || !signer.Subject.Contains("O=Microsoft Corporation"))
            {
                Log.Warn(T("Log_IwauSignatureInvalid"));
                try { File.Delete(exe); } catch { }
                return null;
            }
            return exe;
        }

        public static string WindowsPowerShell
        {
            get
            {
                string sys = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                string p = Path.Combine(sys, Environment.Is64BitProcess ? "System32" : "Sysnative", "WindowsPowerShell", "v1.0", "powershell.exe");
                return File.Exists(p) ? p : "powershell.exe";
            }
        }

        public static bool HasWindowsPowerShell => File.Exists(WindowsPowerShell);

        /// <summary>PowerShell 7 installed on this computer (Program Files\PowerShell\7), or null: Windows PowerShell 5.1 is the default.</summary>
        public static string InstalledPwsh
        {
            get
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                if (string.IsNullOrEmpty(pf)) return null;
                string installed = Path.Combine(pf, "PowerShell", "7", "pwsh.exe");
                return File.Exists(installed) ? installed : null;
            }
        }

        /// <summary>
        /// Starts Windows PowerShell 5.1 for one of our own generated scripts. PSModulePath is cleared so modules of
        /// PowerShell 7 never leak into the 5.1 session (that breaks Get-AuthenticodeSignature and others).
        /// </summary>
        public static ProcessStartInfo PowerShellStartInfo(string arguments)
        {
            var psi = new ProcessStartInfo(WindowsPowerShell, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            psi.Environment["PSModulePath"] = "";
            return psi;
        }

        /// <summary>
        /// Runs Windows PowerShell and returns its exit code and standard output. Both streams are drained while the
        /// process runs (a full error pipe would otherwise block it) and the process tree is stopped at the time limit.
        /// </summary>
        public static (int ExitCode, string Output, bool TimedOut) RunPowerShell(ProcessStartInfo psi, int timeoutMs = 60000)
        {
            using var p = Process.Start(psi) ?? throw new InvalidOperationException(WindowsPowerShell);
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(true); } catch { }
                return (-1, "", true);
            }
            p.WaitForExit(); // flushes the redirected streams
            _ = stderr.GetAwaiter().GetResult();
            return (p.ExitCode, stdout.GetAwaiter().GetResult(), false);
        }
    }

    /// <summary>
    /// Windows App Control (WDAC) policies with script rules - Smart App Control among them - run unsigned scripts in
    /// Constrained Language Mode: the .NET calls of the detection script, of the local tests and of the publishing script
    /// are refused there. The language mode is read once, so those features say why instead of failing obscurely.
    /// </summary>
    public static class PowerShellPolicy
    {
        private static string _mode;
        private static readonly object Gate = new object();

        /// <summary>FullLanguage, ConstrainedLanguage, or Unknown when PowerShell could not be asked.</summary>
        public static string LanguageMode
        {
            get
            {
                lock (Gate)
                {
                    if (_mode != null) return _mode;
                    try
                    {
                        var psi = ToolsService.PowerShellStartInfo("-NoProfile -NonInteractive -Command \"$ExecutionContext.SessionState.LanguageMode\"");
                        var run = ToolsService.RunPowerShell(psi, 30000);
                        string last = (run.Output ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.Trim() ?? "";
                        _mode = run.TimedOut || last.Length == 0 ? "Unknown" : last;
                    }
                    catch { _mode = "Unknown"; }
                    return _mode;
                }
            }
        }

        public static bool IsRestricted => LanguageMode.Equals("ConstrainedLanguage", StringComparison.OrdinalIgnoreCase);

        /// <summary>Throws the explanation when unsigned scripts cannot run with .NET calls on this computer.</summary>
        public static void EnsureFullLanguage()
        {
            if (IsRestricted) throw new InvalidOperationException(T("Err_PowerShellRestricted"));
        }
    }

    /// <summary>Checks the syntax of generated scripts with the Windows PowerShell 5.1 parser (the engine that runs the package).</summary>
    public static class PowerShellValidator
    {
        /// <summary>Instant feedback while typing: unbalanced braces. Returns null when nothing looks wrong.</summary>
        public static string QuickCheck(string code)
        {
            int depth = 0;
            // Null: a here-string or a comment that does not end yet, which the real parser reports when the package is generated.
            foreach (char c in CodeOnly(code) ?? "")
            {
                if (c == '{') depth++;
                else if (c == '}' && --depth < 0) return T("Val_BraceUnopened");
            }
            return depth != 0 ? T("Val_BraceUnbalanced") : null;
        }

        /// <summary>True when the code runs "exit" (not a word in a text, a comment, a name such as Exit-PSSession or a key of a table).</summary>
        public static bool HasExit(string code)
            => Regex.IsMatch(CodeOnly(code) ?? "", @"(?:^|[;{}(|&\n])\s*exit(?![\w-])(?!\s*=)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// The code without its comments: the texts and the number of each line stay as they are. Null when a comment or a
        /// here-string does not end.
        /// </summary>
        internal static string WithoutComments(string code) => Read(code, keepTexts: true);

        /// <summary>The code without the text of its strings and comments: braces and words there are text (-replace '\{', '' is valid). Null when one of them does not end.</summary>
        private static string CodeOnly(string code) => Read(code, keepTexts: false);

        // What another statement follows, on the same line.
        private static readonly Regex Jump = new(@"\G(return|throw|exit|break|continue)(?=[\s;)}(]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Number = new(@"\G(0x[0-9a-f]+|\d[\d.]*(e[+-]?\d+)?)[dl]?([kmgtp]b)?(?![\w:\\/])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static string Read(string code, bool keepTexts)
        {
            if (string.IsNullOrWhiteSpace(code)) return "";
            int n = code.Length;
            var kept = new StringBuilder(n);
            // "#" and "<#" begin a comment anywhere in an expression ($list[0]#note), and only where a word begins in a command,
            // whose words are texts: a#b, $a#b, a<#b and `# are words. The first word of a statement tells one from the other.
            bool wordBegins = true, statementBegins = true, command = false;
            bool table = false, keyBegins = false; // inside @{ }, where the first word is the name of a key
            int word = 0;
            var around = new Stack<(bool Command, bool Table)>();
            for (int i = 0; i < n; i++)
            {
                char c = code[i];
                char next = i + 1 < n ? code[i + 1] : '\0';
                if (wordBegins) word = i;
                if (statementBegins && !char.IsWhiteSpace(c) && c is not (';' or '`' or '#') && !(c == '<' && next == '#'))
                {
                    var jump = Jump.Match(code, i);
                    if (jump.Success)
                    {
                        kept.Append(jump.Value);
                        i += jump.Length - 1;
                        wordBegins = false;
                        continue;
                    }
                    statementBegins = false;
                    command = !keyBegins && (char.IsLetter(c) || "_&\\/~%?*".Contains(c) || (c == '.' && !char.IsDigit(next)) || (char.IsDigit(c) && !Number.IsMatch(code, i)));
                }
                // $a.b and $a[0] are expressions in a command too: what comes after them is another word.
                bool commentBegins = wordBegins || !command || (code[word] == '$' && code.AsSpan(word, i - word).IndexOfAny('.', '[') > 0);
                bool hereString = c == '@' && (IsSingleQuote(next) || IsDoubleQuote(next));
                if (hereString || IsSingleQuote(c) || IsDoubleQuote(c))
                {
                    int end = hereString ? EndOfHereString(code, i) : EndOfText(code, i);
                    if (end < 0) return null;
                    if (keepTexts) kept.Append(code, i, Math.Min(end + 1, n) - i);
                    else kept.Append('"');
                    i = end; // a text where a word begins is the whole word: what follows it begins another
                }
                else if (c == '<' && next == '#' && commentBegins)
                {
                    int end = code.IndexOf("#>", i + 2, StringComparison.Ordinal);
                    if (end < 0) return null;
                    kept.Append(' ');
                    if (keepTexts) kept.Append('\n', code.AsSpan(i, end - i).Count('\n'));
                    i = end + 1;
                }
                else if (c == '#' && commentBegins)
                {
                    while (i + 1 < n && code[i + 1] != '\n') i++;
                }
                else if (c == '`')
                {
                    // At the end of a line, the statement goes on in the next one.
                    int length = Math.Min(next == '\r' && i + 2 < n && code[i + 2] == '\n' ? 3 : 2, n - i);
                    if (keepTexts) kept.Append(code, i, length);
                    else kept.Append(' ');
                    i += length - 1;
                    wordBegins = next is '\r' or '\n';
                }
                else if (c == '$' && next == '{')
                {
                    int end = EndOfName(code, i);
                    if (keepTexts) kept.Append(code, i, Math.Min(end + 1, n) - i);
                    else kept.Append("$_");
                    i = end;
                    wordBegins = true;
                }
                else
                {
                    kept.Append(c);
                    wordBegins = char.IsWhiteSpace(c) || ";(){}|,&".Contains(c);
                    if (c is '(' or '{')
                    {
                        around.Push((command, table));
                        table = c == '{' && i > 0 && code[i - 1] == '@';
                        (statementBegins, keyBegins, command) = (true, table, false);
                    }
                    else if (c is ')' or '}')
                    {
                        if (around.Count > 0) (command, table) = around.Pop();
                        statementBegins = false;
                    }
                    else if (c is ';' or '\n') (statementBegins, keyBegins) = (true, table);
                    else if (c == '|' || (c == '=' && !command)) (statementBegins, keyBegins) = (true, false);
                }
            }
            return kept.ToString();
        }

        // Windows PowerShell takes the quotes of a word processor for the ones of the keyboard.
        private static bool IsSingleQuote(char c) => c is '\'' or '\u2018' or '\u2019' or '\u201A' or '\u201B';
        private static bool IsDoubleQuote(char c) => c is '"' or '\u201C' or '\u201D' or '\u201E';

        /// <summary>The last character of the here-string that begins at <paramref name="start"/> (@' or @"), or -1.</summary>
        private static int EndOfHereString(string code, int start)
        {
            bool single = IsSingleQuote(code[start + 1]);
            for (int i = start + 2; i + 2 < code.Length; i++)
            {
                if (code[i] == '\n' && code[i + 2] == '@' && (single ? IsSingleQuote(code[i + 1]) : IsDoubleQuote(code[i + 1]))) return i + 2;
                if (!single) i = EndOfPart(code, i);
            }
            return -1;
        }

        /// <summary>The closing quote of the text that begins at <paramref name="start"/>, or the length of the code when it does not end.</summary>
        private static int EndOfText(string code, int start)
        {
            int n = code.Length;
            bool single = IsSingleQuote(code[start]);
            for (int i = start + 1; i < n; i++)
            {
                char c = code[i];
                if (single ? IsSingleQuote(c) : IsDoubleQuote(c))
                {
                    // Twice in a row, the quote is part of the text.
                    if (i + 1 < n && (single ? IsSingleQuote(code[i + 1]) : IsDoubleQuote(code[i + 1]))) { i++; continue; }
                    return i;
                }
                if (!single) i = EndOfPart(code, i);
            }
            return n;
        }

        /// <summary>
        /// The last character of what begins at <paramref name="i"/> inside a text with double quotes: an escaped character,
        /// a ${name} or a $( ), which PowerShell ends where its parentheses are balanced, whatever quotes and comments it has.
        /// Any other character is on its own.
        /// </summary>
        private static int EndOfPart(string code, int i)
        {
            if (code[i] == '`') return i + 1;
            if (code[i] != '$' || i + 1 >= code.Length) return i;
            if (code[i + 1] == '{') return EndOfName(code, i);
            if (code[i + 1] != '(') return i;
            int depth = 0;
            for (i++; i < code.Length; i++)
            {
                if (code[i] == '(') depth++;
                else if (code[i] == ')' && --depth == 0) break;
            }
            return i;
        }

        /// <summary>The brace that closes the ${name} at <paramref name="start"/>, or the length of the code when nothing closes it.</summary>
        private static int EndOfName(string code, int start)
        {
            for (int i = start + 2; i < code.Length; i++)
            {
                if (code[i] == '`') i++;
                else if (code[i] == '}') return i;
            }
            return code.Length;
        }

        /// <summary>Parses the file without running it. Returns one "line: message" entry per syntax error.</summary>
        public static string[] Validate(string file)
        {
            try
            {
                // The last line proves the parser really ran: when PowerShell refuses the command (Constrained Language
                // Mode, a blocked or missing file) there is no output at all, which must not read as "no syntax errors".
                const string done = "J365-PARSE-DONE";
                const string script = "$t=$null;$e=$null;[void][System.Management.Automation.Language.Parser]::ParseFile($env:J365_PS_FILE,[ref]$t,[ref]$e);" +
                                      "foreach($x in $e){'{0}: {1}' -f $x.Extent.StartLineNumber,$x.Message};'" + done + "'";
                var psi = ToolsService.PowerShellStartInfo("-NoProfile -NonInteractive -Command \"" + script + "\"");
                psi.Environment["J365_PS_FILE"] = file;
                var run = ToolsService.RunPowerShell(psi);
                if (run.TimedOut) throw new TimeoutException(ToolsService.WindowsPowerShell);
                var lines = run.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                if (!lines.Remove(done))
                {
                    // Windows PowerShell 5.1 refused the command (Constrained Language Mode, for example): PowerShell 7, when
                    // installed and allowed, parses the file instead.
                    string pwsh = ToolsService.InstalledPwsh;
                    if (!string.IsNullOrEmpty(pwsh))
                    {
                        var psi7 = new ProcessStartInfo(pwsh, "-NoLogo -NoProfile -NonInteractive -Command \"" + script + "\"")
                        {
                            UseShellExecute = false,
                            CreateNoWindow = true,
                            RedirectStandardOutput = true,
                            RedirectStandardError = true
                        };
                        psi7.Environment["J365_PS_FILE"] = file;
                        var run7 = ToolsService.RunPowerShell(psi7);
                        if (!run7.TimedOut)
                        {
                            var lines7 = run7.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                            if (lines7.Remove(done)) return lines7.ToArray();
                        }
                    }
                    throw new InvalidOperationException(lines.FirstOrDefault() ?? ("exit code " + run.ExitCode));
                }
                return lines.ToArray();
            }
            catch (Exception ex)
            {
                Log.Warn(T("Log_SyntaxCheckSkipped", ex.Message));
                return Array.Empty<string>();
            }
        }
    }
}
