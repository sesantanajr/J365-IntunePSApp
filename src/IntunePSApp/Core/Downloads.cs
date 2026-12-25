using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>The server answered with a web page (the sign-in of a proxy or of a guest network) where a file was expected.</summary>
    public sealed class WebPageException : IOException
    {
        public WebPageException(string host) : base(T("Err_WebPage", host)) { }
    }

    /// <summary>The server refused the request (any status that is not a success, except 404 and 410).</summary>
    internal sealed class RefusedException : HttpRequestException
    {
        public RefusedException(string message, HttpStatusCode status, TimeSpan? retryAfter) : base(message, null, status) => RetryAfter = retryAfter;
        /// <summary>How long the server asks to be left alone (429 and 503).</summary>
        public TimeSpan? RetryAfter { get; }
    }

    public static partial class Http
    {
        /// <summary>Files are asked for as they are: a compressed answer has no positions to go on from.</summary>
        private static readonly HttpClient Files = Create(DecompressionMethods.None);

        /// <summary>The wait before the second attempt; each one after it waits twice as long, up to half a minute. The tests shorten it.</summary>
        internal static TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

        private const int DownloadAttempts = 3;
        /// <summary>With much already received the server works and the file is wanted: two minutes for the network to come back.</summary>
        private const int PatientAttempts = 8;
        /// <summary>An attempt that brought at least this much proves that the server works: the attempts count again from the first.</summary>
        private const long WorthwhileBytes = 1L << 20;
        private static readonly TimeSpan Silence = TimeSpan.FromSeconds(60);

        /// <summary>
        /// Downloads a file with progress and (optionally) verifies its SHA256. An interrupted download goes on from where it
        /// stopped when the server allows it, and only failures that may pass are tried again.
        /// The file only appears at <paramref name="destination"/> when complete and verified.
        /// </summary>
        public static async Task DownloadAsync(string url, string destination, IProgress<(long read, long? total)> progress, CancellationToken ct, string expectedSha256 = null)
        {
            destination = Path.GetFullPath(destination);
            string folder = Path.GetDirectoryName(destination);
            Directory.CreateDirectory(folder);
            using var work = LongWork.Begin(T("Work_Downloading", Path.GetFileName(destination)), holdsSession: false);
            RemoveAbandonedParts(destination);
            // A name of its own: a batch and the editor (or two windows) may be downloading the same installer.
            string part = $"{destination}.{Guid.NewGuid().ToString("N")[..8]}.part";
            try
            {
                string actual;
                using (var file = new PartialFile(part))
                {
                    long best = 0;
                    for (int failures = 0; ;)
                    {
                        try { await ReceiveAsync(url, file, progress, ct); break; }
                        catch (Exception ex) when (!ct.IsCancellationRequested && MayPass(ex))
                        {
                            if (file.Length >= best + WorthwhileBytes) { best = file.Length; failures = 0; }
                            int attempts = best > 0 ? PatientAttempts : DownloadAttempts;
                            if (++failures >= attempts) throw;
                            Log.Warn(T("Log_DownloadRetry", failures, attempts - 1, ex.Message));
                            await Task.Delay(WaitFor(ex, failures), ct);
                        }
                        catch (IOException ex) when (DiskSpace.IsFull(ex) && ex is not DiskSpaceException)
                        {
                            DiskSpace.Require(folder, Math.Max(file.Total ?? 0, file.Length + 1));
                            throw new DiskSpaceException(ex.Message, ex);
                        }
                    }
                    actual = file.Sha256();
                }
                if (!string.IsNullOrWhiteSpace(expectedSha256) && !actual.Equals(expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase))
                    throw new HashMismatchException(T("Err_HashMismatch", expectedSha256, actual));
                await Task.Run(() => FileSwap.Replace(part, destination), ct);
            }
            finally { try { File.Delete(part); } catch { } }    // it failed or was cancelled: no half-downloaded file is left behind
        }

        /// <summary>
        /// True when asking again may work: the line fell, the server is busy or had a problem of its own. An answer such as
        /// 401 or 403, a file that is gone, a certificate that is not trusted or a full disk stay the same however often it is asked.
        /// A connection cut before it was encrypted has the same name as a refused certificate, and only the cause tells them apart.
        /// </summary>
        internal static bool MayPass(Exception ex) => ex switch
        {
            DownloadGoneException or WebPageException or HashMismatchException => false,
            _ when DiskSpace.IsFull(ex) => false,
            HttpRequestException { StatusCode: HttpStatusCode status } => (int)status is 408 or 425 or 429 || (int)status >= 500,
            HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError } => ex.InnerException is not System.Security.Authentication.AuthenticationException,
            HttpRequestException { HttpRequestError: HttpRequestError.ProxyTunnelError } => false,
            HttpRequestException or IOException or TimeoutException or OperationCanceledException => true,
            _ => false
        };

        private static TimeSpan WaitFor(Exception ex, int failures)
        {
            var asked = (ex as RefusedException)?.RetryAfter;
            return asked > TimeSpan.Zero ? (asked < Silence ? asked.Value : Silence) : RetryDelay * Math.Min(1 << (failures - 1), 15);
        }

        /// <summary>Asks for the file, or for the rest of it, and adds what arrives to <paramref name="file"/>.</summary>
        private static async Task ReceiveAsync(string url, PartialFile file, IProgress<(long read, long? total)> progress, CancellationToken ct)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("identity"));
            if (file.Validator == null) file.Restart();          // nothing says that it would still be the same file
            if (file.Length > 0)
            {
                request.Headers.Range = new RangeHeaderValue(file.Length, null);
                request.Headers.IfRange = file.Validator;        // a file that changed meanwhile comes whole (200)
            }

            // One clock for the whole request: a server that says nothing for a minute fails instead of hanging.
            using var silence = CancellationTokenSource.CreateLinkedTokenSource(ct);
            silence.CancelAfter(Silence);
            try
            {
                using var resp = await Files.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, silence.Token);
                int status = (int)resp.StatusCode;
                if (status is 404 or 410) throw new DownloadGoneException(url, status);
                if (!resp.IsSuccessStatusCode && !(status == 416 && file.Length > 0)) throw new RefusedException(Describe(resp), resp.StatusCode, RetryAfter(resp));

                var headers = resp.Content.Headers;
                long? length = headers.ContentLength;
                if (file.Length > 0 && resp.StatusCode == HttpStatusCode.PartialContent
                    && headers.ContentRange?.From == file.Length && (headers.ContentRange.Length ?? file.Total) == file.Total)
                    Log.Info(T("Log_DownloadResumed", DiskSpace.Text(file.Length)));
                else if (file.Length > 0 && !(resp.StatusCode == HttpStatusCode.OK))
                {
                    // An answer for another part of the file (or none): what arrived is put aside and the whole file is asked for.
                    file.Restart();
                    file.Validator = null;
                    await ReceiveAsync(url, file, progress, ct);
                    return;
                }
                else
                {
                    file.Restart();
                    file.Total = length;
                    file.Validator = Validator(resp);
                }

                string coding = headers.ContentEncoding.LastOrDefault()?.ToLowerInvariant() ?? "";
                using Stream raw = await resp.Content.ReadAsStreamAsync(silence.Token);
                // Some servers compress whatever is asked: such an answer is decoded here, and never resumed.
                using Stream source = coding switch { "gzip" or "x-gzip" => new GZipStream(raw, CompressionMode.Decompress), "deflate" => new ZLibStream(raw, CompressionMode.Decompress), "br" => new BrotliStream(raw, CompressionMode.Decompress), _ => raw };
                if (source != raw) { file.Total = null; file.Validator = null; }

                if (file.Total.HasValue) DiskSpace.Require(Path.GetDirectoryName(file.Path), file.Total.Value - file.Length);
                var buffer = new byte[1 << 17];
                long reported = 0;
                while (true)
                {
                    silence.CancelAfter(Silence);
                    int n = await source.ReadAsync(buffer, silence.Token);
                    if (n <= 0) break;
                    if (file.Length == 0 && IsWebPage(buffer.AsSpan(0, n)) && !ExpectsText(file.Path)) throw new WebPageException(resp.RequestMessage?.RequestUri?.Host ?? new Uri(url).Host);
                    await file.AppendAsync(buffer.AsMemory(0, n), ct);
                    if (Environment.TickCount64 - reported > 120) { progress?.Report((file.Length, file.Total)); reported = Environment.TickCount64; }
                }
                if (file.Total.HasValue && file.Length != file.Total) throw new IOException(T("Err_DownloadCut", DiskSpace.Text(file.Length), DiskSpace.Text(file.Total.Value)));
                progress?.Report((file.Length, file.Total));
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new TimeoutException(T("Err_DownloadStalled")); }
        }

        /// <summary>What says that it is still the same file: a strong ETag, or the date of the file.</summary>
        private static RangeConditionHeaderValue Validator(HttpResponseMessage resp)
        {
            if (resp.Headers.AcceptRanges.Contains("none")) return null;
            if (resp.Headers.ETag is { IsWeak: false } tag) return new RangeConditionHeaderValue(tag);
            return resp.Headers.ETag == null && resp.Content.Headers.LastModified is DateTimeOffset date ? new RangeConditionHeaderValue(date) : null;
        }

        private static TimeSpan? RetryAfter(HttpResponseMessage resp)
            => resp.Headers.RetryAfter?.Delta ?? (resp.Headers.RetryAfter?.Date is DateTimeOffset date ? date - DateTimeOffset.UtcNow : null);

        private static bool IsWebPage(ReadOnlySpan<byte> start)
        {
            if (start.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF })) start = start[3..];
            while (start.Length > 0 && start[0] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n') start = start[1..];
            foreach (string mark in new[] { "<!doctype html", "<html", "<head", "<script" })
                if (start.Length >= mark.Length && System.Text.Encoding.Latin1.GetString(start[..mark.Length]).Equals(mark, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>True when the file asked for may be text itself ("….part" is taken off the name first).</summary>
        private static bool ExpectsText(string part)
        {
            string name = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(part));
            return Path.GetExtension(name).ToLowerInvariant() is ".html" or ".htm" or ".xml" or ".txt" or ".svg";
        }

        private static void RemoveAbandonedParts(string destination)
            => RemoveAbandonedParts(Path.GetDirectoryName(destination), Path.GetFileName(destination) + "*.part", SearchOption.TopDirectoryOnly);

        /// <summary>
        /// The unfinished files of an application that crashed, or that Windows closed. Only those of more than an hour ago:
        /// another window may be downloading now.
        /// </summary>
        internal static void RemoveAbandonedParts(string folder, string pattern, SearchOption where)
        {
            try
            {
                foreach (string f in Directory.GetFiles(folder, pattern, where))
                    try { if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddHours(-1)) File.Delete(f); } catch { }
            }
            catch { }
        }

        /// <summary>The file being received, with the SHA256 of what is already in it (it is never read again to be verified).</summary>
        private sealed class PartialFile : IDisposable
        {
            private readonly FileStream _stream;
            private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

            public PartialFile(string path)
            {
                Path = path;
                _stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
            }

            public string Path { get; }
            public long Length { get; private set; }
            public long? Total { get; set; }
            public RangeConditionHeaderValue Validator { get; set; }

            public void Restart()
            {
                if (Length == 0) return;
                _hash.GetHashAndReset();
                _stream.SetLength(0);
                Length = 0;
                Total = null;
            }

            public async Task AppendAsync(ReadOnlyMemory<byte> data, CancellationToken ct)
            {
                // The position is set because an earlier write may have been interrupted half way.
                _stream.Position = Length;
                await _stream.WriteAsync(data, ct);
                _hash.AppendData(data.Span);
                Length += data.Length;
            }

            public string Sha256()
            {
                if (_stream.Length != Length) _stream.SetLength(Length);
                return Convert.ToHexString(_hash.GetHashAndReset());
            }

            public void Dispose() { _hash.Dispose(); _stream.Dispose(); }
        }
    }

    /// <summary>Puts a finished file in the place of another, which an antivirus, a backup or a synchronisation may hold for a moment.</summary>
    internal static class FileSwap
    {
        public static void Replace(string from, string to) => Patiently(() => File.Move(from, to, true));

        /// <summary>Runs an action on a file, waiting up to two seconds for whoever is using it.</summary>
        public static void Patiently(Action action)
        {
            for (int attempt = 1; ; attempt++)
            {
                try { action(); return; }
                catch (Exception ex) when (attempt < 12 && IsHeld(ex)) { Thread.Sleep(Math.Min(250, 25 * attempt)); }
            }
        }

        /// <summary>Sharing and lock violations, and the "access denied" Windows gives for a file being deleted or scanned.</summary>
        public static bool IsHeld(Exception ex) => (ex is IOException && (ex.HResult & 0xFFFF) is 32 or 33) || ex is UnauthorizedAccessException;
    }
}
