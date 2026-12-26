using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using SharpCompress.Archives;
using SharpCompress.Archives.SevenZip;
using SharpCompress.Common;
using SharpCompress.Readers;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// Safe archive extractor (.zip, .7z and the other formats of SharpCompress) with path-traversal (zip-slip) protection:
    /// the templates of PSAppDeployToolkit are .zip up to 4.1 and .7z from 4.2.
    /// </summary>
    public static class ArchiveHelper
    {
        /// <summary>
        /// Extracts a .zip or .7z (or other SharpCompress-supported archive) into <paramref name="destinationDir"/>,
        /// rejecting any entry that escapes the destination root.
        /// </summary>
        public static void ExtractToDirectory(string archivePath, string destinationDir, bool overwrite = true)
        {
            if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath))
                throw new FileNotFoundException("Archive not found.", archivePath);

            Directory.CreateDirectory(destinationDir);
            string fullRoot = Path.GetFullPath(destinationDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string ext = Path.GetExtension(archivePath).ToLowerInvariant();

            if (ext == ".zip")
            {
                using var zip = ZipFile.OpenRead(archivePath);
                foreach (var entry in zip.Entries)
                {
                    if (string.IsNullOrEmpty(entry.FullName)) continue;
                    string dest = ResolveSafePath(fullRoot, entry.FullName);
                    if (entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry.FullName.EndsWith("\\", StringComparison.Ordinal))
                    {
                        Directory.CreateDirectory(dest);
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    entry.ExtractToFile(dest, overwrite);
                }
                return;
            }

            if (ext == ".7z")
            {
                using var archive = SevenZipArchive.OpenArchive(archivePath);
                ExtractSharpCompressArchive(archive, fullRoot, overwrite);
                return;
            }

            using (var archive = ArchiveFactory.OpenArchive(archivePath))
            {
                ExtractSharpCompressArchive(archive, fullRoot, overwrite);
            }
        }

        /// <summary>
        /// Every entry in archive order, through one reader: a solid .7z (the templates of 4.2) is decompressed once, not
        /// once per file.
        /// </summary>
        private static void ExtractSharpCompressArchive(IArchive archive, string fullRoot, bool overwrite)
        {
            var opts = new ExtractionOptions { ExtractFullPath = false, Overwrite = overwrite };
            using var reader = archive.ExtractAllEntries();
            while (reader.MoveToNextEntry())
            {
                var entry = reader.Entry;
                if (string.IsNullOrEmpty(entry.Key)) continue;
                string dest = ResolveSafePath(fullRoot, entry.Key);
                if (entry.IsDirectory)
                {
                    Directory.CreateDirectory(dest);
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                reader.WriteEntryToFile(dest, opts);
            }
        }

        /// <summary>Resolves an archive entry path inside <paramref name="fullRoot"/> or throws if it escapes (zip-slip).</summary>
        public static string ResolveSafePath(string fullRoot, string entryName)
        {
            string normalized = (entryName ?? "").Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
            string combined = Path.GetFullPath(Path.Combine(fullRoot, normalized));
            if (!combined.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Archive entry escapes destination directory: {entryName}");
            return combined;
        }

        /// <summary>7-Zip installed on this computer (Program Files\7-Zip\7z.exe), or null.</summary>
        public static string InstalledSevenZip
        {
            get
            {
                foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
                {
                    if (string.IsNullOrEmpty(root)) continue;
                    string exe = Path.Combine(root, "7-Zip", "7z.exe");
                    if (File.Exists(exe)) return exe;
                }
                return null;
            }
        }

        /// <summary>
        /// When 7-Zip is installed on this computer, looks inside NSIS, 7z-SFX, Squirrel, Burn or ZIP installers and extracts
        /// up to <paramref name="maxCandidates"/> non-helper .exe files into <paramref name="workDir"/> for their icon. Never
        /// runs the installer. Without 7-Zip it returns nothing and the icon comes from the installer itself.
        /// </summary>
        public static List<string> ExtractInnerExecutables(string installerPath, string workDir, int maxCandidates = 3, string sevenZip = null, TimeSpan? limit = null)
        {
            var extracted = new List<string>();
            sevenZip ??= InstalledSevenZip;
            if (!OperatingSystem.IsWindows() || sevenZip == null || !File.Exists(installerPath)) return extracted;

            try
            {
                string stdout = Run(sevenZip, limit ?? TimeSpan.FromSeconds(20), "l", "-slt", "-ba", "--", installerPath);
                if (stdout == null) return extracted;

                var candidates = new List<(string Path, long Size)>();
                string curPath = null;
                long curSize = 0;
                // An empty line ends a record: "\r\n" is one line break, not two.
                foreach (var raw in stdout.Replace("\r\n", "\n").Split('\n'))
                {
                    if (raw.StartsWith("Path = ", StringComparison.Ordinal)) curPath = raw.Substring(7).Trim();
                    else if (raw.StartsWith("Size = ", StringComparison.Ordinal)) long.TryParse(raw.Substring(7).Trim(), out curSize);
                    else if (string.IsNullOrWhiteSpace(raw) && !string.IsNullOrEmpty(curPath))
                    {
                        if (curPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !MsiReader.IsHelperProgram(Path.GetFileName(curPath)))
                            candidates.Add((curPath, curSize));
                        curPath = null;
                        curSize = 0;
                    }
                }
                if (!string.IsNullOrEmpty(curPath) && curPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !MsiReader.IsHelperProgram(Path.GetFileName(curPath)))
                    candidates.Add((curPath, curSize));

                var picks = candidates
                    .Where(c => !c.Path.Contains("..", StringComparison.Ordinal) && c.Size > 0 && c.Size <= 250L * 1024 * 1024)
                    .OrderByDescending(c => c.Size)
                    .Take(maxCandidates)
                    .ToList();

                Directory.CreateDirectory(workDir);
                foreach (var pick in picks)
                {
                    string outSub = Path.Combine(workDir, "ex_" + Guid.NewGuid().ToString("N")[..8]);
                    Directory.CreateDirectory(outSub);
                    if (Run(sevenZip, limit ?? TimeSpan.FromSeconds(30), "e", "-y", "-o" + outSub, "--", installerPath, pick.Path) == null) continue;
                    var file = Directory.GetFiles(outSub, "*.exe", SearchOption.TopDirectoryOnly).FirstOrDefault();
                    if (file != null) extracted.Add(file);
                }
            }
            catch { }
            return extracted;
        }

        /// <summary>
        /// Runs 7-Zip without a window and returns what it wrote, or null when it did not end in time. An encrypted archive
        /// makes it ask for the password: its input is closed, so the question ends at once, and the limit counts from the
        /// start (reading the output to its end first would wait for as long as the program does).
        /// </summary>
        private static string Run(string exe, TimeSpan limit, params string[] args)
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
            if (p == null) return null;
            p.StandardInput.Close();
            var output = p.StandardOutput.ReadToEndAsync();
            _ = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit((int)limit.TotalMilliseconds) || !output.Wait(limit))
            {
                try { p.Kill(true); } catch { }
                return null;
            }
            return output.Result;
        }
    }
}
