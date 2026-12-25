using System;
using System.IO;
using System.Runtime.InteropServices;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>There is no room for the file. It is said before the work starts and is not tried again: waiting does not help.</summary>
    public sealed class DiskSpaceException : IOException
    {
        public DiskSpaceException(string message, Exception inner = null) : base(message, inner) { }
    }

    /// <summary>The free space of the disk (or of the network share) a file goes to.</summary>
    public static class DiskSpace
    {
        /// <summary>The bytes this user may still write in a folder, or null when nobody says. The tests replace it.</summary>
        internal static Func<string, long?> Free = Read;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetDiskFreeSpaceExW(string directory, out ulong available, out ulong total, out ulong free);

        private static long? Read(string folder)
        {
            // The folder may not exist yet: its first parent that does says the same.
            string dir = Path.GetFullPath(folder);
            while (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) dir = Path.GetDirectoryName(dir);
            if (string.IsNullOrEmpty(dir)) return null;
            // Works for shares, mounted folders and quotas too, which DriveInfo does not see.
            return GetDiskFreeSpaceExW(dir.EndsWith('\\') ? dir : dir + "\\", out ulong available, out _, out _) ? (long)Math.Min(available, long.MaxValue) : null;
        }

        /// <summary>Throws when <paramref name="bytes"/> do not fit in the disk of <paramref name="folder"/>.</summary>
        public static void Require(string folder, long bytes, string message = "Err_DiskSpace")
        {
            long? free = FreeIn(folder);
            if (free < bytes) throw new DiskSpaceException(T(message, Path.GetPathRoot(Path.GetFullPath(folder)), Text(bytes), Text(free.Value)));
        }

        private static long? FreeIn(string folder) { try { return Free(folder); } catch { return null; } }

        /// <summary>
        /// Throws when a package does not fit while it is made: a copy of its content and the .intunewin go to the folder of the
        /// packages, the zip of that copy and its encrypted copy to the temporary folder. <paramref name="content"/> is only
        /// what hardly gets smaller (<see cref="IntuneWinBuilder.DenseBytes"/>), and a compressed copy counts for nine tenths
        /// of it. The one package that would fit and is refused has an installer that gets much smaller, on a disk almost full.
        /// </summary>
        internal static void RequireForPackage(string temporary, string output, long content)
        {
            if (content <= 0) return;
            long packed = content / 10 * 9;
            // The same free space is the same disk, whatever the paths say (a share, a mounted folder). The zip is gone when the
            // .intunewin is written, so one disk holds the copy of the content and two compressed copies at most.
            bool oneDisk = FreeIn(temporary) == FreeIn(output);
            Require(temporary, 2 * packed + (oneDisk ? content : 0), "Err_DiskSpacePackage");
            Require(output, content + packed, "Err_DiskSpacePackage");
        }

        /// <summary>True for the errors Windows gives when a disk is full (ERROR_DISK_FULL, ERROR_HANDLE_DISK_FULL).</summary>
        public static bool IsFull(Exception ex) => ex is DiskSpaceException || (ex is IOException && (ex.HResult & 0xFFFF) is 0x70 or 0x27);

        /// <summary>"1,9 GB" or "350 MB", in the language of the interface.</summary>
        public static string Text(long bytes)
        {
            var culture = Localization.Loc.Instance.Culture;
            return bytes >= 1L << 30 ? (bytes / 1073741824d).ToString("N1", culture) + " GB" : (bytes / 1048576d).ToString(bytes >= 10L << 20 ? "N0" : "N1", culture) + " MB";
        }
    }
}
