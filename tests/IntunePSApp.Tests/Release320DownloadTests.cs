using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using Xunit;

namespace J365.IntunePSApp.Tests
{
    /// <summary>A local web server for one file, whose answers each test decides.</summary>
    internal sealed class ScriptedServer : IDisposable
    {
        private readonly HttpListener _listener = new HttpListener();
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private int _count;

        public string Base { get; }
        public ConcurrentQueue<(string Range, string IfRange, string AcceptEncoding)> Asked { get; } = new ConcurrentQueue<(string, string, string)>();

        /// <param name="answer">Receives the request and its number (from 1).</param>
        public ScriptedServer(Func<HttpListenerContext, int, Task> answer)
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            Base = $"http://localhost:{port}/";
            _listener.Prefixes.Add(Base);
            _listener.Start();
            _ = Task.Run(async () =>
            {
                while (!_stop.IsCancellationRequested)
                {
                    HttpListenerContext ctx;
                    try { ctx = await _listener.GetContextAsync(); } catch { return; }
                    int n = Interlocked.Increment(ref _count);
                    var h = ctx.Request.Headers;
                    Asked.Enqueue((h["Range"], h["If-Range"], h["Accept-Encoding"]));
                    _ = Task.Run(async () =>
                    {
                        try { await answer(ctx, n); ctx.Response.Close(); }
                        catch { try { ctx.Response.Abort(); } catch { } }
                    });
                }
            });
        }

        /// <summary>Sends the file as a server with ranges does, and cuts the connection after <paramref name="cutAfter"/> bytes.</summary>
        public static async Task SendAsync(HttpListenerContext ctx, byte[] file, string etag, int cutAfter = int.MaxValue, bool ranges = true)
        {
            var res = ctx.Response;
            int from = 0;
            string range = ctx.Request.Headers["Range"], condition = ctx.Request.Headers["If-Range"];
            if (etag != null) res.Headers["ETag"] = etag;
            if (ranges && range != null && (condition == null || condition == etag))
            {
                from = int.Parse(range.Replace("bytes=", "").TrimEnd('-'));
                res.StatusCode = 206;
                res.Headers["Content-Range"] = $"bytes {from}-{file.Length - 1}/{file.Length}";
            }
            res.ContentLength64 = file.Length - from;
            int send = Math.Min(cutAfter, file.Length - from);
            await res.OutputStream.WriteAsync(file.AsMemory(from, send));
            await res.OutputStream.FlushAsync();
            if (send < file.Length - from) { await Task.Delay(150); throw new IOException("cut"); }   // the client reads what was sent before the cut
        }

        public void Dispose()
        {
            _stop.Cancel();
            try { _listener.Stop(); _listener.Close(); } catch { }
        }
    }

    /// <summary>3.2.0: an interrupted download goes on from where it stopped, and says why when it cannot.</summary>
    public sealed class Release320DownloadTests : IDisposable
    {
        private readonly TimeSpan _delay = Http.RetryDelay;
        private readonly Func<string, long?> _free = DiskSpace.Free;
        private readonly TempFolder _tmp = new TempFolder();

        public Release320DownloadTests() => Http.RetryDelay = TimeSpan.FromMilliseconds(20);

        public void Dispose() { Http.RetryDelay = _delay; DiskSpace.Free = _free; _tmp.Dispose(); }

        private string Dest(string name = "setup.exe") => Path.Combine(_tmp.Path, name);
        private static byte[] Content(int size, int seed = 1) { var b = new byte[size]; new Random(seed).NextBytes(b); return b; }
        private static string Hash(byte[] b) => Convert.ToHexString(SHA256.HashData(b));
        private Task Get(ScriptedServer s, string dest, string sha = null, IProgress<(long, long?)> progress = null) => Http.DownloadAsync(s.Base + "setup.exe", dest, progress, CancellationToken.None, sha);

        [Fact]
        public async Task An_interrupted_download_goes_on_from_where_it_stopped()
        {
            var file = Content(900_000);
            using var server = new ScriptedServer((ctx, n) => ScriptedServer.SendAsync(ctx, file, "\"v1\"", n == 1 ? 400_000 : int.MaxValue));
            await Get(server, Dest(), Hash(file));
            Assert.Equal(file, File.ReadAllBytes(Dest()));
            var asked = server.Asked.ToList();
            Assert.Equal(2, asked.Count);
            Assert.All(asked, a => Assert.Equal("identity", a.AcceptEncoding));       // a compressed answer could not be resumed
            Assert.Null(asked[0].Range);
            Assert.Equal("bytes=400000-", asked[1].Range);
            Assert.Equal("\"v1\"", asked[1].IfRange);
            Assert.Equal(new[] { Dest() }, Directory.GetFiles(_tmp.Path));
        }

        [Fact]
        public async Task A_file_that_changed_in_between_is_downloaded_again_from_the_start()
        {
            byte[] old = Content(600_000, 1), current = Content(500_000, 2);
            using var server = new ScriptedServer((ctx, n) => n == 1 ? ScriptedServer.SendAsync(ctx, old, "\"v1\"", 300_000) : ScriptedServer.SendAsync(ctx, current, "\"v2\""));
            await Get(server, Dest(), Hash(current));
            Assert.Equal(current, File.ReadAllBytes(Dest()));
        }

        [Fact]
        public async Task A_server_without_ranges_sends_the_whole_file_again()
        {
            var file = Content(300_000);
            using var server = new ScriptedServer((ctx, n) => ScriptedServer.SendAsync(ctx, file, null, n == 1 ? 100_000 : int.MaxValue, ranges: false));
            await Get(server, Dest(), Hash(file));
            Assert.Equal(file, File.ReadAllBytes(Dest()));
            Assert.All(server.Asked, a => Assert.Null(a.Range));       // nothing says that it would be the same file
        }

        [Fact]
        public async Task An_answer_for_another_part_of_the_file_is_not_joined_to_what_arrived()
        {
            var file = Content(400_000);
            using var server = new ScriptedServer(async (ctx, n) =>
            {
                if (n != 2) { await ScriptedServer.SendAsync(ctx, file, "\"v1\"", n == 1 ? 200_000 : int.MaxValue); return; }
                ctx.Response.StatusCode = 206;
                ctx.Response.Headers["ETag"] = "\"v1\"";
                ctx.Response.Headers["Content-Range"] = $"bytes 100000-{file.Length - 1}/{file.Length}";
                ctx.Response.ContentLength64 = file.Length - 100_000;
                await ctx.Response.OutputStream.WriteAsync(file.AsMemory(100_000));
            });
            await Get(server, Dest(), Hash(file));
            Assert.Equal(file, File.ReadAllBytes(Dest()));
        }

        // A line that falls every few megabytes never finished a large installer: three attempts, each from zero.
        [Fact]
        public async Task A_line_that_keeps_falling_still_finishes_the_file()
        {
            var file = Content(9_500_000);
            using var server = new ScriptedServer((ctx, n) => ScriptedServer.SendAsync(ctx, file, "\"v1\"", 1_500_000));
            await Get(server, Dest(), Hash(file));
            Assert.Equal(Hash(file), Hashing.Sha256File(Dest()));
            Assert.InRange(server.Asked.Count, 6, 9);
        }

        // Ten seconds without the network (the Wi-Fi changed, the VPN came back) ended a download of gigabytes and deleted it.
        [Fact]
        public async Task A_large_download_waits_for_the_network_to_come_back()
        {
            var file = Content(4_000_000);
            using var server = new ScriptedServer((ctx, n) => n is > 1 and < 7 ? throw new IOException("no network") : ScriptedServer.SendAsync(ctx, file, "\"v1\"", n == 1 ? 2_500_000 : int.MaxValue));
            await Get(server, Dest(), Hash(file));
            Assert.Equal(Hash(file), Hashing.Sha256File(Dest()));
            Assert.Equal(7, server.Asked.Count);
            Assert.Equal("bytes=2500000-", server.Asked.Last().Range);
        }

        [Fact]
        public async Task A_large_download_that_lost_its_server_ends_too()
        {
            var file = Content(4_000_000);
            using var server = new ScriptedServer((ctx, n) => n > 1 ? throw new IOException("gone") : ScriptedServer.SendAsync(ctx, file, "\"v1\"", 2_500_000));
            await Assert.ThrowsAnyAsync<Exception>(() => Get(server, Dest()));
            Assert.Equal(8, server.Asked.Count);
            Assert.Empty(Directory.GetFiles(_tmp.Path));
        }

        [Fact]
        public async Task A_connection_cut_while_it_starts_is_asked_again_and_a_certificate_nobody_trusts_is_not()
        {
            // A proxy or an antivirus that resets the connection before it is encrypted: 3.1.0 asked again.
            using var listener = new CuttingListener();
            await Assert.ThrowsAnyAsync<Exception>(() => Http.DownloadAsync($"https://localhost:{listener.Port}/setup.exe", Dest(), null, CancellationToken.None));
            Assert.Equal(3, listener.Connections);
            Assert.False(Http.MayPass(new System.Net.Http.HttpRequestException(System.Net.Http.HttpRequestError.SecureConnectionError, "x", new System.Security.Authentication.AuthenticationException("the certificate is not valid"))));
        }

        /// <summary>Accepts a connection and closes it before anything is agreed.</summary>
        private sealed class CuttingListener : IDisposable
        {
            private readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, 0);
            private int _connections;
            public int Connections => _connections;
            public int Port { get; }

            public CuttingListener()
            {
                _listener.Start();
                Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                _ = Task.Run(async () =>
                {
                    while (true)
                    {
                        try
                        {
                            using var client = await _listener.AcceptTcpClientAsync();
                            Interlocked.Increment(ref _connections);
                            await client.GetStream().ReadAtLeastAsync(new byte[512], 1);   // the first words of the client
                            client.LingerState = new LingerOption(true, 0);     // closed with a reset
                        }
                        catch (Exception ex) when (ex is ObjectDisposedException or SocketException or InvalidOperationException) { return; }
                    }
                });
            }

            public void Dispose() => _listener.Stop();
        }

        [Fact]
        public async Task Without_progress_the_download_ends_after_three_attempts()
        {
            using var server = new ScriptedServer((ctx, n) => throw new IOException("cut"));
            await Assert.ThrowsAnyAsync<Exception>(() => Get(server, Dest()));
            Assert.Equal(3, server.Asked.Count);
            Assert.Empty(Directory.GetFiles(_tmp.Path));
        }

        [Theory]
        [InlineData(401, 1)]
        [InlineData(403, 1)]
        [InlineData(407, 1)]
        [InlineData(451, 1)]
        [InlineData(408, 3)]
        [InlineData(429, 3)]
        [InlineData(500, 3)]
        [InlineData(503, 3)]
        public async Task Only_a_failure_that_may_pass_is_asked_again(int status, int requests)
        {
            using var server = new ScriptedServer((ctx, n) => { ctx.Response.StatusCode = status; return Task.CompletedTask; });
            var ex = await Assert.ThrowsAnyAsync<Exception>(() => Get(server, Dest()));
            Assert.Contains("HTTP " + status, ex.Message);
            Assert.Equal(requests, server.Asked.Count);
        }

        [Fact]
        public async Task The_time_a_busy_server_asks_for_is_respected()
        {
            var file = Content(1000);
            using var server = new ScriptedServer((ctx, n) =>
            {
                if (n > 1) return ScriptedServer.SendAsync(ctx, file, null);
                ctx.Response.StatusCode = 503;
                ctx.Response.Headers["Retry-After"] = "1";
                return Task.CompletedTask;
            });
            var started = System.Diagnostics.Stopwatch.StartNew();
            await Get(server, Dest(), Hash(file));
            Assert.True(started.ElapsedMilliseconds >= 950, $"{started.ElapsedMilliseconds} ms");
        }

        [Fact]
        public async Task A_disk_without_room_is_said_at_once()
        {
            var file = Content(2_000_000);
            DiskSpace.Free = _ => 1_000_000;
            using var server = new ScriptedServer((ctx, n) => ScriptedServer.SendAsync(ctx, file, "\"v1\""));
            var ex = await Assert.ThrowsAsync<DiskSpaceException>(() => Get(server, Dest(), Hash(file)));
            Assert.Contains(DiskSpace.Text(file.Length), ex.Message);
            Assert.Contains(DiskSpace.Text(1_000_000), ex.Message);
            Assert.Single(server.Asked);
            Assert.Empty(Directory.GetFiles(_tmp.Path));
        }

        [Fact]
        public async Task Two_downloads_of_the_same_file_do_not_disturb_each_other()
        {
            var file = Content(700_000);
            using var server = new ScriptedServer(async (ctx, n) => { await Task.Delay(100); await ScriptedServer.SendAsync(ctx, file, "\"v1\""); });
            await Task.WhenAll(Get(server, Dest(), Hash(file)), Get(server, Dest(), Hash(file)));
            Assert.Equal(file, File.ReadAllBytes(Dest()));
            Assert.Equal(2, server.Asked.Count);
            Assert.Equal(new[] { Dest() }, Directory.GetFiles(_tmp.Path));
        }

        // The sign-in page of a proxy or of a hotel network answers 200 to every address.
        [Theory]
        [InlineData("setup.exe", "<!DOCTYPE html><html><body>Sign in</body></html>", true)]
        [InlineData("setup.msi", "\r\n  <html lang=\"en\"><head>", true)]
        [InlineData("setup.exe", "MZ this is a program", false)]
        [InlineData("page.html", "<!DOCTYPE html><html></html>", false)]
        public async Task A_web_page_is_not_taken_for_an_installer(string name, string content, bool refused)
        {
            var body = System.Text.Encoding.ASCII.GetBytes(content);
            using var server = new ScriptedServer((ctx, n) => ScriptedServer.SendAsync(ctx, body, null));
            if (!refused) { await Get(server, Dest(name)); Assert.Equal(body, File.ReadAllBytes(Dest(name))); return; }
            var ex = await Assert.ThrowsAsync<WebPageException>(() => Get(server, Dest(name), new string('0', 64)));
            Assert.Equal(Loc.T("Err_WebPage", "localhost"), ex.Message);
            Assert.Single(server.Asked);
            Assert.Empty(Directory.GetFiles(_tmp.Path));
        }

        [Fact]
        public async Task The_progress_of_a_resumed_download_never_goes_back()
        {
            var file = Content(900_000);
            using var server = new ScriptedServer((ctx, n) => ScriptedServer.SendAsync(ctx, file, "\"v1\"", n == 1 ? 500_000 : int.MaxValue));
            var seen = new ConcurrentQueue<(long Read, long? Total)>();
            await Get(server, Dest(), Hash(file), new Direct(p => seen.Enqueue(p)));
            var list = seen.ToList();
            Assert.Equal((file.Length, (long?)file.Length), list[^1]);
            Assert.Equal(list.Select(p => p.Read).OrderBy(r => r), list.Select(p => p.Read));
            Assert.All(list, p => Assert.Equal(file.Length, p.Total));
        }

        private sealed class Direct : IProgress<(long, long?)>
        {
            private readonly Action<(long, long?)> _report;
            public Direct(Action<(long, long?)> report) => _report = report;
            public void Report((long, long?) value) => _report(value);
        }

        [Fact]
        public async Task What_an_application_that_crashed_left_behind_is_removed_later()
        {
            var file = Content(1000);
            string old = Dest("setup.exe.0a1b2c3d.part"), recent = Dest("setup.exe.11111111.part"), other = Dest("notes.txt");
            foreach (var f in new[] { old, recent, other }) File.WriteAllText(f, "x");
            File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-2));
            File.SetLastWriteTimeUtc(other, DateTime.UtcNow.AddDays(-2));
            using var server = new ScriptedServer((ctx, n) => ScriptedServer.SendAsync(ctx, file, null));
            await Get(server, Dest());
            Assert.False(File.Exists(old));
            Assert.True(File.Exists(recent));      // another window may be downloading it now
            Assert.True(File.Exists(other));
        }

        // Windows signs out in the middle of a download: the next version has another name, and the part stayed for good.
        [Fact]
        public void The_unfinished_downloads_of_other_versions_go_when_the_application_starts()
        {
            string folder = Path.Combine(AppPaths.Downloads, "Contoso.Test", "1.0", "x64");
            Directory.CreateDirectory(folder);
            try
            {
                string old = Path.Combine(folder, "setup.exe.0a1b2c3d.part"), recent = Path.Combine(folder, "setup.exe.11111111.part"), installer = Path.Combine(folder, "setup.exe");
                foreach (var f in new[] { old, recent, installer }) File.WriteAllText(f, "x");
                foreach (var f in new[] { old, installer }) File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddHours(-2));
                AppPaths.CleanTemp();
                Assert.False(File.Exists(old));
                Assert.True(File.Exists(recent));
                Assert.True(File.Exists(installer));
            }
            finally { Directory.Delete(Path.Combine(AppPaths.Downloads, "Contoso.Test"), true); }
        }
    }

    /// <summary>3.2.0: the settings survive a file that another program holds for a moment.</summary>
    public class Release320StorageTests
    {
        public sealed class Settings { public string Name { get; set; } = "default"; }

        [Fact]
        public async Task A_file_in_use_for_a_moment_is_read_when_it_is_free()
        {
            using var tmp = new TempFolder();
            string path = tmp.File("config.json", "{ \"Name\": \"mine\" }");
            var held = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            var release = Task.Run(async () => { await Task.Delay(400); held.Dispose(); });
            Assert.Equal("mine", Json.Load<Settings>(path).Name);
            await release;
        }

        [Fact]
        public void Settings_that_could_not_be_read_are_never_lost()
        {
            using var tmp = new TempFolder();
            string path = tmp.File("config.json", "{ \"Name\": \"mine\" }");
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.Equal("default", Json.Load<Settings>(path).Name);
            Json.Save(path, new Settings { Name = "new" });
            Assert.Equal("new", Json.Load<Settings>(path).Name);
            var aside = Assert.Single(Directory.GetFiles(tmp.Path, "config.json.bad-*"));
            Assert.Contains("mine", File.ReadAllText(aside));
            Json.Save(path, new Settings { Name = "newer" });
            Assert.Single(Directory.GetFiles(tmp.Path, "config.json.bad-*"));      // once is enough
        }

        [Fact]
        public async Task Saving_waits_for_a_program_that_is_reading_the_file()
        {
            using var tmp = new TempFolder();
            string path = tmp.File("config.json", "{ \"Name\": \"mine\" }");
            var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);     // an antivirus, a backup
            var release = Task.Run(async () => { await Task.Delay(400); held.Dispose(); });
            Json.Save(path, new Settings { Name = "new" });
            await release;
            Assert.Equal("new", Json.Load<Settings>(path).Name);
            Assert.Equal(new[] { path }, Directory.GetFiles(tmp.Path));
        }
    }
}
