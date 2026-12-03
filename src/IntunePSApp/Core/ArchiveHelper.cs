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
        public static List<string> ExtractInnerExecutables(string installerPath, string workDir, int maxCandidates = 3)
        {
            var extracted = new List<string>();
            string sevenZip = InstalledSevenZip;
            if (!OperatingSystem.IsWindows() || sevenZip == null || !File.Exists(installerPath)) return extracted;

            try
            {
                var listPsi = new ProcessStartInfo(sevenZip)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                listPsi.ArgumentList.Add("l");
                listPsi.ArgumentList.Add("-slt");
                listPsi.ArgumentList.Add("-ba");
                listPsi.ArgumentList.Add(installerPath);

                using var lp = Process.Start(listPsi);
                if (lp == null) return extracted;
                string stdout = lp.StandardOutput.ReadToEnd();
                _ = lp.StandardError.ReadToEnd();
                if (!lp.WaitForExit(20000)) { try { lp.Kill(true); } catch { } return extracted; }

                var candidates = new List<(string Path, long Size)>();
                string curPath = null;
                long curSize = 0;
                foreach (var raw in stdout.Split(new[] { '\r', '\n' }))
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
                    var exPsi = new ProcessStartInfo(sevenZip)
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    };
                    exPsi.ArgumentList.Add("e");
                    exPsi.ArgumentList.Add("-y");
                    exPsi.ArgumentList.Add("-o" + outSub);
                    exPsi.ArgumentList.Add(installerPath);
                    exPsi.ArgumentList.Add(pick.Path);

                    using var ep = Process.Start(exPsi);
                    if (ep == null) continue;
                    _ = ep.StandardOutput.ReadToEndAsync();
                    _ = ep.StandardError.ReadToEndAsync();
                    if (!ep.WaitForExit(30000)) { try { ep.Kill(true); } catch { } continue; }
                    var file = Directory.GetFiles(outSub, "*.exe", SearchOption.TopDirectoryOnly).FirstOrDefault();
                    if (file != null) extracted.Add(file);
                }
            }
            catch { }
            return extracted;
        }
    }
}
