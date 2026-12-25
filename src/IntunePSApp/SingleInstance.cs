using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using J365.IntunePSApp.Core;

namespace J365.IntunePSApp
{
    /// <summary>
    /// One window of the application per data folder: a second start brings the open window to the front instead of
    /// opening another one that would write the same settings and package history. A portable copy (its own data folder)
    /// and the installed copy can still run side by side.
    /// </summary>
    public static class SingleInstance
    {
        private static Mutex _mutex;
        private static EventWaitHandle _activate;

        private static string Key
        {
            get
            {
                string folder = (AppPaths.Data ?? "").TrimEnd('\\').ToLowerInvariant();
                return @"Local\J365.IntunePSApp." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(folder)))[..16];
            }
        }

        /// <summary>
        /// True when this process is the window of the application for its data folder; it then listens for later starts.
        /// <paramref name="waitForPrevious"/>: the restart after an update, while the previous version is still closing.
        /// </summary>
        public static bool Claim(bool waitForPrevious)
        {
            _mutex = new Mutex(false, Key + ".instance");
            bool owned;
            try { owned = _mutex.WaitOne(waitForPrevious ? TimeSpan.FromSeconds(20) : TimeSpan.Zero); }
            // The previous window ended without letting go (it was stopped): this one takes over.
            catch (AbandonedMutexException) { owned = true; }
            if (!owned) return false;
            _activate = new EventWaitHandle(false, EventResetMode.AutoReset, Key + ".activate");
            var listener = new Thread(() =>
            {
                while (true)
                {
                    _activate.WaitOne();
                    Application.Current?.Dispatcher.BeginInvoke(new Action(BringToFront));
                }
            }) { IsBackground = true, Name = "J365 single instance" };
            listener.Start();
            return true;
        }

        /// <summary>Asks the window already open to come to the front, and to open the file this start was given (this process is about to end).</summary>
        public static void ActivateOther(string file)
        {
            try
            {
                if (file != null) Leave(file);
                // The process started by the user may give the focus away; the open window takes it.
                AllowSetForegroundWindow(-1);
                using var other = EventWaitHandle.OpenExisting(Key + ".activate");
                other.Set();
            }
            catch (WaitHandleCannotBeOpenedException) { }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        /// <summary>Both processes use the same data folder: that is what makes them one application.</summary>
        private static string Requests => Path.Combine(AppPaths.Data, "open-requests");

        /// <summary>Leaves a file for the open window. The full path: the two processes have different current folders.</summary>
        internal static void Leave(string file)
        {
            Directory.CreateDirectory(Requests);
            string name = Path.Combine(Requests, $"{DateTime.UtcNow.Ticks:D19}-{Guid.NewGuid().ToString("N")[..6]}");
            File.WriteAllText(name + ".tmp", Path.GetFullPath(file), Encoding.UTF8);
            File.Move(name + ".tmp", name + ".txt");
        }

        /// <summary>When this process started: what was left before it belongs to an earlier window.</summary>
        internal static DateTime Started { get; set; } = System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime();

        /// <summary>The files left by later starts, in the order they came; each one once.</summary>
        internal static List<string> Take()
        {
            var files = new List<string>();
            if (!Directory.Exists(Requests)) return files;
            foreach (var request in new DirectoryInfo(Requests).GetFiles("*.txt").OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                try
                {
                    string file = File.ReadAllText(request.FullName, Encoding.UTF8);
                    // One of a window that ended without looking at it is not opened hours later. One left to this window
                    // waits as long as it takes: a question of the start may be on the screen for a while.
                    bool recent = request.LastWriteTimeUtc >= Started || DateTime.UtcNow - request.LastWriteTimeUtc < TimeSpan.FromMinutes(1);
                    request.Delete();
                    if (recent) files.Add(file);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return files;
        }

        private static void BringToFront()
        {
            var w = Application.Current?.MainWindow;
            // Still starting: the window looks for files when it is ready.
            if (w == null) return;
            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
            w.Show();
            w.Activate();
            // Over the other windows for a moment, then back to normal.
            w.Topmost = true;
            w.Topmost = false;
            w.Focus();
            if (w is MainWindow main && main.IsReady) _ = main.OpenRequestedAsync();
        }

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int processId);
    }
}
