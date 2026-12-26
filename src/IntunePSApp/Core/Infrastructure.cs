using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>The downloaded file is not the one expected (its SHA256 differs): it is never used.</summary>
    public sealed class HashMismatchException : IOException
    {
        public HashMismatchException(string message) : base(message) { }
    }

    /// <summary>The server says the file is no longer at this address (404 or 410): asking again will not bring it back.</summary>
    public sealed class DownloadGoneException : IOException
    {
        public DownloadGoneException(string url, int status) : base(T("Err_DownloadGone", status)) { Url = url; Status = status; }
        public string Url { get; }
        public int Status { get; }
    }

    public static class Json
    {
        private static readonly object SaveLock = new object();
        /// <summary>Files that could not be read: their content is kept aside before the first save replaces them.</summary>
        private static readonly HashSet<string> NotRead = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never
        };

        public static readonly JsonSerializerOptions Catalog = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = false,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public static TValue Load<TValue>(string path) where TValue : new() => Load<TValue>(path, out _);

        /// <summary>The same, with why the file could not be read (null when it was read, or does not exist yet).</summary>
        internal static TValue Load<TValue>(string path, out Exception problem) where TValue : new()
        {
            problem = null;
            try
            {
                if (File.Exists(path)) return JsonSerializer.Deserialize<TValue>(ReadShared(path), Options) ?? new TValue();
            }
            catch (Exception ex)
            {
                problem = ex;
                // The defaults are used, and the next save replaces the file: the damaged one is kept aside first, so the
                // settings it held (the Intune connection, branding...) can still be recovered by hand.
                Log.Error(T("Log_FileReadFailed", Path.GetFileName(path), ex.Message));
                if (!KeepAside(path)) lock (NotRead) NotRead.Add(Path.GetFullPath(path));
            }
            return new TValue();
        }

        /// <summary>A file that could not be read was read after all: its next save keeps no copy of it.</summary>
        internal static void WasRead(string path) { lock (NotRead) NotRead.Remove(Path.GetFullPath(path)); }

        /// <summary>The text of a file that another program may be writing or scanning at this moment.</summary>
        internal static string ReadShared(string path)
        {
            string text = null;
            FileSwap.Patiently(() =>
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(fs, Encoding.UTF8);
                text = reader.ReadToEnd();
            });
            return text;
        }

        private static bool KeepAside(string path)
        {
            try
            {
                if (IsAside(path)) return true;
                string aside = path + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
                File.Copy(path, aside, true);
                Log.Warn(T("Log_FileKeptAside", aside));
                return true;
            }
            catch { return false; }
        }

        /// <summary>A scheduled command finds the same damaged file every night: one copy of it is enough.</summary>
        private static bool IsAside(string path)
        {
            try
            {
                byte[] damaged = File.ReadAllBytes(path);
                return Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileName(path) + ".bad-*").Any(f => File.ReadAllBytes(f).AsSpan().SequenceEqual(damaged));
            }
            catch { return false; }
        }

        /// <summary>
        /// Atomic save: writes a temporary file, flushes it to the disk and swaps it in. Without the flush, a power cut right
        /// after a save could leave a file of zeros (the rename is journaled, the data not) and every setting was lost.
        /// </summary>
        public static void Save<TValue>(string path, TValue value)
        {
            path = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                // Serialized inside the lock: of two saves at the same time, the newer state is the one that stays.
                lock (SaveLock)
                {
                    // What could not be read when the application started is not lost now.
                    lock (NotRead) if (NotRead.Contains(path) && (!File.Exists(path) || KeepAside(path))) NotRead.Remove(path);
                    byte[] bytes = new UTF8Encoding(false).GetBytes(JsonSerializer.Serialize(value, Options));
                    using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        fs.Write(bytes, 0, bytes.Length);
                        fs.Flush(true);
                    }
                    FileSwap.Replace(tmp, path);
                }
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
    }

    /// <summary>
    /// Application folders. Portable mode keeps everything next to the executable (IntunePSApp-Data);
    /// the per-user installed copy and read-only locations use %LOCALAPPDATA%\J365\IntunePSApp.
    /// </summary>
    public static class AppPaths
    {
        public static string ExeDir { get; } = AppContext.BaseDirectory.TrimEnd('\\');
        public static string ExePath { get; } = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "J365.IntunePSApp.exe");
        public static string InstallDir { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "J365 IntunePSApp");
        public static string UserDataDir { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "J365", "IntunePSApp");
        public static string Data { get; }
        public static bool IsPortable { get; }
        public static bool IsInstalledCopy { get; }

        static AppPaths()
        {
            IsInstalledCopy = string.Equals(ExeDir, InstallDir, StringComparison.OrdinalIgnoreCase);
            string env = Environment.GetEnvironmentVariable("J365_INTUNEPSAPP_DATA");
            if (!string.IsNullOrWhiteSpace(env)) { Data = env; IsPortable = true; }
            else if (!IsInstalledCopy && CanWrite(ExeDir)) { Data = Path.Combine(ExeDir, "IntunePSApp-Data"); IsPortable = true; }
            else { Data = UserDataDir; IsPortable = false; }
            Directory.CreateDirectory(Data);
        }

        public static string Tools => Ensure(Path.Combine(Data, "tools"));
        public static string CatalogDir => Ensure(Path.Combine(Data, "catalog"));
        public static string Downloads => Ensure(Path.Combine(Data, "downloads"));
        public static string Branding => Ensure(Path.Combine(Data, "branding"));
        public static string Logs => Ensure(Path.Combine(Data, "logs"));
        public static string Temp => Ensure(Path.Combine(Data, "temp"));
        /// <summary>Icons already read from installers (a large .msi takes seconds to read).</summary>
        public static string IconCache => Ensure(Path.Combine(Data, "cache", "icons"));
        /// <summary>Portable: next to the data. Installed: Documents (a place the user can find).</summary>
        public static string DefaultOutput => IsPortable
            ? Path.Combine(Data, "Packages")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "J365 IntunePSApp");
        public static string ConfigFile => Path.Combine(Data, "config.json");

        private static string Ensure(string p) { Directory.CreateDirectory(p); return p; }

        /// <summary>
        /// The OneDrive folder that synchronises <paramref name="path"/> (the variables OneDrive sets for the user), or null.
        /// Documents is often moved into OneDrive by company policy: packages there are uploaded to the cloud (an installer
        /// and its .intunewin of hundreds of MB each) and their paths get long.
        /// </summary>
        public static string OneDriveRoot(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            string full;
            try { full = Path.GetFullPath(path.Trim().Trim('"')).TrimEnd('\\') + "\\"; }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException) { return null; }
            foreach (var name in new[] { "OneDriveCommercial", "OneDriveConsumer", "OneDrive" })
            {
                string root = Environment.GetEnvironmentVariable(name);
                if (string.IsNullOrWhiteSpace(root)) continue;
                root = root.Trim().TrimEnd('\\');
                if (full.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) return root;
            }
            return null;
        }

        private static bool CanWrite(string dir)
        {
            try
            {
                if (dir.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), StringComparison.OrdinalIgnoreCase)) return false;
                string probe = Path.Combine(dir, ".j365-write-test");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// Removes leftovers from previous sessions (temporary icons, validation folders). Only entries older than a day:
        /// another instance (a second window, a command-line build) may be using the recent ones right now.
        /// </summary>
        public static void CleanTemp()
        {
            try
            {
                var limit = DateTime.UtcNow.AddDays(-1);
                foreach (var f in Directory.GetFiles(Temp)) { try { if (File.GetLastWriteTimeUtc(f) < limit) File.Delete(f); } catch { } }
                foreach (var d in Directory.GetDirectories(Temp)) { try { if (Directory.GetLastWriteTimeUtc(d) < limit) Directory.Delete(d, true); } catch { } }
                // Each version of an application downloads to its own folder: nothing else would come back to what was left there.
                Http.RemoveAbandonedParts(Downloads, "*.part", SearchOption.AllDirectories);
            }
            catch { }
        }
    }

    public enum LogLevel { Info, Step, Ok, Warn, Error }

    public class LogEntry
    {
        public DateTime Time { get; set; } = DateTime.Now;
        public LogLevel Level { get; set; }
        public string Text { get; set; }
        public string TimeLabel => Time.ToString("HH:mm:ss");
        public string Glyph => Level switch
        {
            LogLevel.Step => "",
            LogLevel.Ok => "",
            LogLevel.Warn => "",
            LogLevel.Error => "",
            _ => ""
        };
        public string Color => Level switch
        {
            LogLevel.Step => "#2563EB",
            LogLevel.Ok => "#16A34A",
            LogLevel.Warn => "#D97706",
            LogLevel.Error => "#DC2626",
            _ => "#64748B"
        };
    }

    public static class Log
    {
        private static readonly object Sync = new object();
        private static readonly AsyncLocal<string> PackageLog = new AsyncLocal<string>();
        public static event Action<LogEntry> Entry;

        /// <summary>When set, entries written by the current async flow are also appended to this file (build.log of a package).</summary>
        public static string PackageLogFile { get => PackageLog.Value; set => PackageLog.Value = value; }

        public static void Write(string text, LogLevel level = LogLevel.Info)
        {
            var e = new LogEntry { Level = level, Text = text };
            string line = $"{e.Time:yyyy-MM-dd HH:mm:ss}\t{level}\t{text}{Environment.NewLine}";
            lock (Sync)
            {
                try { File.AppendAllText(Path.Combine(AppPaths.Logs, $"app-{DateTime.Now:yyyyMMdd}.log"), line, Encoding.UTF8); } catch { }
                var pkg = PackageLogFile;
                if (!string.IsNullOrEmpty(pkg)) { try { File.AppendAllText(pkg, line, Encoding.UTF8); } catch { } }
            }
            try { Entry?.Invoke(e); } catch { }
        }

        public static void Info(string t) => Write(t, LogLevel.Info);
        public static void Step(string t) => Write(t, LogLevel.Step);
        public static void Ok(string t) => Write(t, LogLevel.Ok);
        public static void Warn(string t) => Write(t, LogLevel.Warn);
        public static void Error(string t) => Write(t, LogLevel.Error);

        /// <summary>Keeps the last 14 daily log files.</summary>
        public static void Prune()
        {
            try
            {
                foreach (var f in new DirectoryInfo(AppPaths.Logs).GetFiles("app-*.log").OrderByDescending(f => f.Name).Skip(14)) f.Delete();
            }
            catch { }
        }
    }

    public static class ConfigStore
    {
        private static AppConfig _current;
        public static AppConfig Current => _current ??= Load();

        /// <summary>Why the settings of this session are the defaults: the file could not be read. Null when it was read.</summary>
        public static string LoadProblem { get; private set; }

        /// <summary>The settings this session started with because another program held the file; null when it was read.</summary>
        private static string _insteadOfFile;

        private static AppConfig Load()
        {
            var c = Read(out var problem);
            LoadProblem = problem?.Message;
            _insteadOfFile = problem is IOException or UnauthorizedAccessException ? JsonSerializer.Serialize(c, Json.Options) : null;
            return c;
        }

        /// <summary>
        /// The file could be read after all: what was changed in this session goes over what it holds, and not over the
        /// defaults the session started with (the connection to Intune, the branding... were replaced by them).
        /// </summary>
        private static void TakeFromFile()
        {
            var settings = JsonNode.Parse(Json.ReadShared(AppPaths.ConfigFile)).AsObject();
            var start = JsonNode.Parse(_insteadOfFile).AsObject();
            foreach (var (name, value) in JsonSerializer.SerializeToNode(Current, Json.Options).AsObject())
                if (!JsonNode.DeepEquals(value, start[name])) settings[name] = value?.DeepClone();
            var merged = settings.Deserialize<AppConfig>(Json.Options);
            // The same object: whoever is changing the settings now goes on with them.
            foreach (var p in typeof(AppConfig).GetProperties().Where(p => p.CanWrite)) p.SetValue(Current, p.GetValue(merged));
            _insteadOfFile = null;
            Json.WasRead(AppPaths.ConfigFile);
        }

        private static AppConfig Read(out Exception problem)
        {
            var c = Json.Load<AppConfig>(AppPaths.ConfigFile, out problem);
            if (string.IsNullOrWhiteSpace(c.OutputFolder)) c.OutputFolder = DefaultOutputFolder();
            if (string.IsNullOrWhiteSpace(c.CatalogUrl)) c.CatalogUrl = AppInfo.DefaultCatalogUrl;
            if (c.CatalogUpdateDays < 1) c.CatalogUpdateDays = 1;
            return c;
        }

        /// <summary>Keeps packages created by 1.x (folder "Pacotes") visible after upgrading.</summary>
        private static string DefaultOutputFolder()
        {
            string legacy = Path.Combine(AppPaths.Data, "Pacotes");
            return Directory.Exists(legacy) ? legacy : AppPaths.DefaultOutput;
        }

        /// <summary>Writes the settings. False when the file could not be written: they are only in use until the application closes.</summary>
        public static bool Save() => Save(out _);

        /// <summary>The same, with the reason of a failure.</summary>
        public static bool Save(out string problem)
        {
            problem = null;
            try
            {
                var settings = Current;
                if (_insteadOfFile != null && File.Exists(AppPaths.ConfigFile)) TakeFromFile();
                Json.Save(AppPaths.ConfigFile, settings);
                return true;
            }
            catch (Exception ex)
            {
                problem = ex.Message;
                Log.Warn(T("Log_ConfigSaveFailed", ex.Message));
                return false;
            }
        }
    }

    public static partial class Http
    {
        public static readonly HttpClient Client = Create(DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli);

        private static HttpClient Create(DecompressionMethods decompression)
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = decompression,
                DefaultProxyCredentials = CredentialCache.DefaultCredentials,
                AllowAutoRedirect = true,
                MaxAutomaticRedirections = 15
            };
            var c = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            c.DefaultRequestHeaders.UserAgent.ParseAdd($"J365-IntunePSApp/{AppInfo.Version} (+{AppInfo.RepoUrl})");
            return c;
        }

        /// <summary>
        /// GET with a per-request timeout: the text, or why there is none ("HTTP 403", "timeout", the failure). With
        /// <paramref name="noCache"/> a proxy of the network must ask the server again instead of answering from its cache.
        /// </summary>
        public static async Task<(string Body, string Error)> GetStringAsync(string url, int timeoutSeconds, CancellationToken ct, bool noCache = false)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                if (noCache) request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
                using var resp = await Client.SendAsync(request, cts.Token);
                if (!resp.IsSuccessStatusCode) return (null, Describe(resp));
                return (await resp.Content.ReadAsStringAsync(cts.Token), null);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return (null, "timeout"); }
            catch (Exception ex) { return (null, ex.GetBaseException().Message); }
        }

        /// <summary>
        /// "HTTP 403", and for the API of GitHub when its limit was reached (60 requests an hour per address without
        /// sign-in, shared by everyone behind the same company address) when it frees up again.
        /// </summary>
        internal static string Describe(HttpResponseMessage resp)
        {
            int status = (int)resp.StatusCode;
            string text = $"HTTP {status}";
            if ((status == 403 || status == 429)
                && resp.Headers.TryGetValues("X-RateLimit-Remaining", out var left) && left.FirstOrDefault()?.Trim() == "0")
            {
                string until = resp.Headers.TryGetValues("X-RateLimit-Reset", out var reset) && long.TryParse(reset.FirstOrDefault(), out long epoch)
                    ? DateTimeOffset.FromUnixTimeSeconds(epoch).ToLocalTime().ToString("t", Localization.Loc.Instance.Culture) : "?";
                text += " - " + T("Http_RateLimited", until);
            }
            return text;
        }

        /// <summary>Size of a file on the web from a HEAD request (redirections followed), or null when unknown.</summary>
        public static async Task<long?> ContentLengthAsync(string url, int timeoutSeconds, CancellationToken ct)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
                using var request = new HttpRequestMessage(HttpMethod.Head, url);
                using var resp = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                return resp.IsSuccessStatusCode ? resp.Content.Headers.ContentLength : null;
            }
            catch { return null; }
        }

        /// <summary>
        /// The address a page ends at once its redirections are followed (only the headers are read), or null.
        /// https://github.com/owner/repo/releases/latest ends at …/releases/tag/v2.6.0.
        /// </summary>
        public static async Task<string> FinalUrlAsync(string url, int timeoutSeconds, CancellationToken ct)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
                using var resp = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                return resp.IsSuccessStatusCode ? resp.RequestMessage?.RequestUri?.AbsoluteUri : null;
            }
            catch { return null; }
        }

        /// <summary>GET with a per-request timeout; returns null when the request fails.</summary>
        public static async Task<string> TryGetStringAsync(string url, int timeoutSeconds, CancellationToken ct)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
                using var resp = await Client.GetAsync(url, cts.Token);
                if (!resp.IsSuccessStatusCode) return null;
                return await resp.Content.ReadAsStringAsync(cts.Token);
            }
            catch { return null; }
        }
    }

    public static class Hashing
    {
        public static string Sha256File(string path)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20);
            return Convert.ToHexString(SHA256.HashData(fs));
        }

        /// <summary>The same, saying how far it is (0 to 1).</summary>
        public static string Sha256File(string path, Action<double> progress, CancellationToken ct = default)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20, FileOptions.SequentialScan);
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[1 << 20];
            long total = Math.Max(1, fs.Length), done = 0;
            int n;
            while ((n = fs.Read(buffer, 0, buffer.Length)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                sha.AppendData(buffer, 0, n);
                done += n;
                progress?.Invoke((double)done / total);
            }
            return Convert.ToHexString(sha.GetHashAndReset());
        }
    }

    public static class TextFiles
    {
        public static readonly UTF8Encoding Utf8Bom = new UTF8Encoding(true);
        public static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static (string Text, bool HasBom) Read(string path)
        {
            var bytes = File.ReadAllBytes(path);
            bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            string text = bom ? Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3) : Encoding.UTF8.GetString(bytes);
            return (text, bom);
        }

        public static void Write(string path, string text, bool bom) => File.WriteAllText(path, text, bom ? Utf8Bom : Utf8NoBom);

        /// <summary>
        /// What Excel expects between the columns of a .csv it opens: the list separator of Windows (a semicolon in Brazil
        /// and most of Europe, where a file with commas opened with everything in the first column). Asked to Windows
        /// because the culture of the application follows the language of its interface.
        /// </summary>
        public static string ListSeparator
        {
            get
            {
                var text = new StringBuilder(8);
                return NativeMethods.GetLocaleInfoEx(null, NativeMethods.LOCALE_SLIST, text, text.Capacity) == 2 && text[0] is ',' or ';' or '\t' or '|' ? text.ToString() : ",";
            }
        }

        /// <summary>
        /// A value as one field of a CSV file (RFC 4180, one line). A value that a spreadsheet would run as a formula
        /// (= + - @ at the start: the name of a device or of a user can be anything) gets an apostrophe before it.
        /// </summary>
        public static string CsvField(string value)
        {
            string s = Regex.Replace(value ?? "", @"[\r\n]+", " ").Trim();
            if (s.Length > 1 && s[0] is '=' or '+' or '-' or '@') s = "'" + s;
            return s.IndexOfAny(new[] { ',', '"', ';', '\t', '|' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
    }

    public static class Names
    {
        private static readonly string[] Palette = { "#0A5CA8", "#0E7490", "#6D28D9", "#B45309", "#BE185D", "#15803D", "#1E3A8A", "#9333EA" };

        public static string Safe(string text)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder();
            foreach (char c in text ?? "") sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
            string r = Regex.Replace(sb.ToString(), @"\s+", "_");
            r = Regex.Replace(r, "_+", "_").Trim('_', '.', ' ');
            // CON, NUL, COM1..., alone or before a dot, are devices: Windows creates no folder or file with these names.
            r = Regex.Replace(r, @"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(?=\.|$)", "$1_", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return string.IsNullOrEmpty(r) ? "Package" : r;
        }

        // What follows the name: "(x64 edition)", " 26.06", " V4.0". "Lotus 1-2-3 File Converter" is a name, not a version.
        private const string AfterTheName = @"\s*[\(\[].*$";
        private const string NumberAfterSpace = @"\s+[vV]?(?!\d(?:-\d)+\s+\p{L})\d+([\.\-_]\d+)+.*$";

        /// <summary>
        /// The name to show, without the version in any of the forms vendors write it: "7-Zip 26.06 (x64 edition)",
        /// "HeavyLoad V4.0", "Inno Setup version 6.7.3", "QuPath-0.7.1", "VisIt3.4.2_x64", "Java 8 Update 513".
        /// </summary>
        public static string CleanAppName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string bare = Regex.Replace(name, AfterTheName, ""), n = Regex.Replace(bare, NumberAfterSpace, "");
            string shorter = n;
            if (n.Length < bare.Length) shorter = Regex.Replace(n, @"\s+(?:version|ver|release)\.?\s*$", "", RegexOptions.IgnoreCase);
            shorter = Regex.Replace(shorter, @"[\s_\-]+(?:v|r|ver|version|release)?[\s._]*\d+(?:[._]\d+)+\S*$", "", RegexOptions.IgnoreCase);
            shorter = Regex.Replace(shorter, @"(?<=\p{L}{3})\d+(?:\.\d+){2,}\S*$", "");                 // glued: three numbers are a version, two ("PyPy3.11") a series
            shorter = Regex.Replace(shorter, @"(?<=^Java\b.*\d)\s+Update\s+\d+\s*$", "", RegexOptions.IgnoreCase);
            if (shorter.Count(char.IsLetter) >= 3) n = shorter;
            n = n.Trim(' ', '-', '_', ',');
            return string.IsNullOrEmpty(n) ? name.Trim() : n;
        }

        /// <summary>
        /// Wildcard pattern for "Installed apps": "7-Zip 26.06 (x64)" -> "7-Zip*". A version glued to the name becomes "any
        /// number" ("ELAN_7.1" -> "ELAN_[0-9]*"): it finds the next version, and not "ELAN Touchpad" as "ELAN*" would. Only
        /// the version of the package counts, so "PyPy3.11" (package 7.3.17) stays apart from "PyPy3.10".
        /// </summary>
        /// <param name="versions">The versions of the package, as the manifest, the registry or the file write it.</param>
        public static string NamePattern(string name, params string[] versions)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string n = Regex.Replace(Regex.Replace(name, AfterTheName, ""), NumberAfterSpace, "").Trim(' ', '-', '_', ',');
            if (n.Length == 0) n = name.Trim();
            int at = -1;
            foreach (string version in versions ?? Array.Empty<string>())
            {
                string number = Regex.Match(version ?? "", @"\d+\.\d+").Value;
                var m = number.Length == 0 ? Match.Empty : Regex.Match(n, @"(?<![\d.])" + Regex.Escape(number) + @"(?!\d)");
                if (m.Success) { at = m.Index; break; }
            }
            if (at < 0)
            {
                var update = Regex.Match(n, @"^Java\b.*\d\s+Update\s+(?=\d+$)", RegexOptions.IgnoreCase);
                if (update.Success) at = update.Length;
            }
            string any = "";
            if (at > 0 && n.Take(at).Count(char.IsLetter) >= 3) { n = n.Substring(0, at); any = "[0-9]"; }
            return n.Replace("[", "`[").Replace("]", "`]") + any + "*";
        }

        /// <summary>
        /// True when a pattern carries the old version ("HeavyLoad V4.0*" while the package goes from 4.0 to 4.1), so that it
        /// can never find the new one. "Python 3.12*" still finds 3.12.5.
        /// </summary>
        public static bool PatternIsOfVersion(string pattern, string oldVersion, string newVersion)
        {
            if (Regex.IsMatch(pattern ?? "", @"^Java\b.*\d\s+Update\s+\d+\*?$", RegexOptions.IgnoreCase)) return true;
            string before = Regex.Match(oldVersion ?? "", @"\d+\.\d+").Value, after = Regex.Match(newVersion ?? "", @"\d+\.\d+").Value;
            return before.Length > 0 && before != after && Regex.IsMatch(pattern ?? "", @"(?<![\d.])" + Regex.Escape(before) + @"(?!\d)");
        }

        /// <summary>
        /// True when the number of the version was written by someone, after a space ("QGIS 3.44*"): the application takes the
        /// version away there and never left one. It keeps apart versions that live side by side.
        /// </summary>
        public static bool PatternVersionIsWritten(string pattern, string version)
        {
            string number = Regex.Match(version ?? "", @"\d+\.\d+").Value;
            return number.Length > 0 && Regex.IsMatch(pattern ?? "", @"\s" + Regex.Escape(number) + @"(?!\d)");
        }

        /// <summary>The characters of a pattern that say which application it is (no wildcard, no set, no space).</summary>
        public static int PatternLetters(string pattern) => Regex.Replace(pattern ?? "", @"(?<!`)\[[^\]]*\]|[\*\?\s`]", "").Length;

        public static string CleanVersion(string text)
        {
            var m = Regex.Match(text ?? "", @"\d+(\.\d+)+");
            if (m.Success) return m.Value;
            m = Regex.Match(text ?? "", @"\d+");
            return m.Success ? m.Value : "";
        }

        /// <summary>"26.06.00.0" -> "26.06" (trailing zero parts do not change version comparisons).</summary>
        public static string TrimVersionZeros(string v)
        {
            var parts = new List<string>((v ?? "").Split('.'));
            while (parts.Count > 2 && Regex.IsMatch(parts[^1], "^0+$")) parts.RemoveAt(parts.Count - 1);
            return string.Join(".", parts);
        }

        public static List<string> ParseProcessList(string text)
        {
            var list = new List<string>();
            foreach (var raw in (text ?? "").Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string p = raw.Trim().Trim('"');
                if (p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) p = p[..^4];
                if (p.Length > 0 && !list.Exists(x => x.Equals(p, StringComparison.OrdinalIgnoreCase))) list.Add(p);
            }
            return list;
        }

        public static string Initials(string name)
        {
            var words = Regex.Matches(name ?? "", @"[\p{L}\p{N}]+").Select(m => m.Value).ToList();
            if (words.Count == 0) return "?";
            if (words.Count == 1) return words[0].Substring(0, Math.Min(2, words[0].Length)).ToUpperInvariant();
            return (words[0].Substring(0, 1) + words[1].Substring(0, 1)).ToUpperInvariant();
        }

        public static string AvatarColor(string id)
        {
            int h = 0;
            foreach (char c in id ?? "") h = (h * 31 + c) & 0x7FFFFFFF;
            return Palette[h % Palette.Length];
        }
    }
}
