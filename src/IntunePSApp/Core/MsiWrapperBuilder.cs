using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// Converts a portable application folder, standalone .exe, or extracted .zip into a clean, upgradeable
    /// enterprise Windows Installer (.msi) using the bundled WiX Toolset 3.14 (MS-RL open source).
    /// Generates a deterministic UpgradeCode from Publisher + AppName so future versions perform MajorUpgrade cleanly.
    /// </summary>
    public static class MsiWrapperBuilder
    {
        public sealed class WrapperOptions
        {
            public string SourcePath { get; set; } = ""; // Folder, standalone .exe, or .zip
            public string AppName { get; set; } = "";
            public string Publisher { get; set; } = "";
            public string Version { get; set; } = "1.0.0";
            public string MainExeRelativePath { get; set; } = "";
            public string OutputMsiPath { get; set; } = "";
            public bool CreateStartMenuShortcut { get; set; } = true;
            public bool CreateDesktopShortcut { get; set; }
            public bool Is64Bit { get; set; } = true;
            public string IconPath { get; set; } = "";
        }

        public static bool IsWixAvailable
            => File.Exists(Path.Combine(AppPaths.BundledWixDir, "candle.exe"))
            && File.Exists(Path.Combine(AppPaths.BundledWixDir, "light.exe"));

        /// <summary>Deterministic RFC-4122-like GUID derived from Publisher + AppName so upgrades share the same UpgradeCode.</summary>
        public static Guid DeterministicUpgradeCode(string publisher, string appName)
        {
            string seed = $"J365.IntunePSApp.MsiWrapper|{(publisher ?? "").Trim().ToLowerInvariant()}|{(appName ?? "").Trim().ToLowerInvariant()}";
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
            byte[] guidBytes = new byte[16];
            Array.Copy(hash, guidBytes, 16);
            guidBytes[6] = (byte)((guidBytes[6] & 0x0F) | 0x50); // Version 5
            guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80); // RFC 4122 variant
            return new Guid(guidBytes);
        }

        /// <summary>Normalizes any version text into an MSI-valid 3- or 4-part numeric version (Major.Minor.Build, each <= 65535).</summary>
        public static string NormalizeMsiVersion(string version)
        {
            var nums = Regex.Matches(version ?? "", @"\d+").Select(m => int.TryParse(m.Value, out int v) ? v : 0).Take(4).ToList();
            while (nums.Count < 3) nums.Add(0);
            int major = Math.Clamp(nums[0], 0, 255);
            int minor = Math.Clamp(nums[1], 0, 255);
            int build = Math.Clamp(nums[2], 0, 65535);
            if (major == 0 && minor == 0 && build == 0) major = 1;
            return $"{major}.{minor}.{build}";
        }

        /// <summary>Generates a self-contained WiX v3 (.wxs) source document for the staged files.</summary>
        public static string BuildWxsXml(WrapperOptions opt, string stagedSourceDir)
        {
            string appName = string.IsNullOrWhiteSpace(opt.AppName) ? "PortableApp" : opt.AppName.Trim();
            string publisher = string.IsNullOrWhiteSpace(opt.Publisher) ? "Jornada 365" : opt.Publisher.Trim();
            string msiVer = NormalizeMsiVersion(opt.Version);
            string upgradeCode = DeterministicUpgradeCode(publisher, appName).ToString("D").ToUpperInvariant();
            string progFiles = opt.Is64Bit ? "ProgramFiles64Folder" : "ProgramFilesFolder";
            string win64 = opt.Is64Bit ? "yes" : "no";
            string platform = opt.Is64Bit ? "x64" : "x86";
            string safeFolder = Names.Safe(appName);

            var files = Directory.Exists(stagedSourceDir)
                ? Directory.GetFiles(stagedSourceDir, "*", SearchOption.AllDirectories)
                : Array.Empty<string>();

            string mainRel = (opt.MainExeRelativePath ?? "").TrimStart('\\', '/');
            if (string.IsNullOrEmpty(mainRel))
            {
                var firstExe = files.FirstOrDefault(f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
                if (firstExe != null) mainRel = Path.GetRelativePath(stagedSourceDir, firstExe);
            }

            string Escape(string s) => SecurityElement.Escape(s ?? "") ?? "";
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            sb.AppendLine("<Wix xmlns=\"http://schemas.microsoft.com/wix/2006/wi\">");
            sb.AppendLine($"  <Product Id=\"*\" Name=\"{Escape(appName)}\" Language=\"1033\" Version=\"{msiVer}\" Manufacturer=\"{Escape(publisher)}\" UpgradeCode=\"{upgradeCode}\">");
            sb.AppendLine($"    <Package InstallerVersion=\"500\" Compressed=\"yes\" InstallScope=\"perMachine\" Platform=\"{platform}\" />");
            sb.AppendLine("    <MajorUpgrade DowngradeErrorMessage=\"A newer version of [ProductName] is already installed.\" AllowSameVersionUpgrades=\"yes\" />");
            sb.AppendLine("    <MediaTemplate EmbedCab=\"yes\" CompressionLevel=\"high\" />");

            bool hasIcon = !string.IsNullOrWhiteSpace(opt.IconPath) && File.Exists(opt.IconPath);
            if (hasIcon)
            {
                sb.AppendLine($"    <Icon Id=\"AppProductIcon.ico\" SourceFile=\"{Escape(opt.IconPath)}\" />");
                sb.AppendLine("    <Property Id=\"ARPPRODUCTICON\" Value=\"AppProductIcon.ico\" />");
            }
            sb.AppendLine("    <Property Id=\"ARPNOMODIFY\" Value=\"1\" />");

            // Directory tree
            sb.AppendLine("    <Directory Id=\"TARGETDIR\" Name=\"SourceDir\">");
            sb.AppendLine($"      <Directory Id=\"{progFiles}\">");
            sb.AppendLine($"        <Directory Id=\"INSTALLFOLDER\" Name=\"{Escape(safeFolder)}\" />");
            sb.AppendLine("      </Directory>");
            if (opt.CreateStartMenuShortcut)
            {
                sb.AppendLine("      <Directory Id=\"ProgramMenuFolder\">");
                sb.AppendLine($"        <Directory Id=\"AppProgramsFolder\" Name=\"{Escape(appName)}\" />");
                sb.AppendLine("      </Directory>");
            }
            if (opt.CreateDesktopShortcut)
                sb.AppendLine("      <Directory Id=\"DesktopFolder\" Name=\"Desktop\" />");
            sb.AppendLine("    </Directory>");

            // Build directory subtrees and components
            var compIds = new List<string>();
            var dirMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [""] = "INSTALLFOLDER" };
            var subDirXml = new StringBuilder();
            int dirCounter = 0;

            string EnsureDirId(string relDir)
            {
                relDir = (relDir ?? "").Replace('/', '\\').Trim('\\');
                if (dirMap.TryGetValue(relDir, out var existing)) return existing;
                string parentRel = Path.GetDirectoryName(relDir) ?? "";
                string parentId = EnsureDirId(parentRel);
                string myId = $"DIR_{++dirCounter}";
                dirMap[relDir] = myId;
                subDirXml.AppendLine($"    <DirectoryRef Id=\"{parentId}\"><Directory Id=\"{myId}\" Name=\"{Escape(Path.GetFileName(relDir))}\" /></DirectoryRef>");
                return myId;
            }

            var compXml = new StringBuilder();
            string mainFileId = null;
            int fileCounter = 0;
            foreach (var f in files)
            {
                string rel = Path.GetRelativePath(stagedSourceDir, f);
                string relDir = Path.GetDirectoryName(rel) ?? "";
                string dirId = EnsureDirId(relDir);
                string cId = $"CMP_{++fileCounter}";
                string fId = $"FIL_{fileCounter}";
                compIds.Add(cId);
                if (!string.IsNullOrEmpty(mainRel) && string.Equals(rel.Replace('/', '\\'), mainRel.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase))
                    mainFileId = fId;
                compXml.AppendLine($"    <DirectoryRef Id=\"{dirId}\">");
                compXml.AppendLine($"      <Component Id=\"{cId}\" Guid=\"*\" Win64=\"{win64}\">");
                compXml.AppendLine($"        <File Id=\"{fId}\" Source=\"{Escape(f)}\" KeyPath=\"yes\" />");
                compXml.AppendLine("      </Component>");
                compXml.AppendLine("    </DirectoryRef>");
            }

            if (subDirXml.Length > 0) sb.Append(subDirXml);
            if (compXml.Length > 0) sb.Append(compXml);

            if (!string.IsNullOrEmpty(mainFileId) && opt.CreateStartMenuShortcut)
            {
                compIds.Add("CMP_StartMenuShortcut");
                sb.AppendLine("    <DirectoryRef Id=\"AppProgramsFolder\">");
                sb.AppendLine($"      <Component Id=\"CMP_StartMenuShortcut\" Guid=\"*\" Win64=\"{win64}\">");
                sb.AppendLine($"        <Shortcut Id=\"StartMenuShortcut\" Name=\"{Escape(appName)}\" Target=\"[#{mainFileId}]\" WorkingDirectory=\"INSTALLFOLDER\"{(hasIcon ? " Icon=\"AppProductIcon.ico\"" : "")} />");
                sb.AppendLine("        <RemoveFolder Id=\"RemoveAppProgramsFolder\" Directory=\"AppProgramsFolder\" On=\"uninstall\" />");
                sb.AppendLine($"        <RegistryValue Root=\"HKLM\" Key=\"Software\\{Escape(publisher)}\\{Escape(appName)}\" Name=\"StartMenuShortcut\" Type=\"integer\" Value=\"1\" KeyPath=\"yes\" />");
                sb.AppendLine("      </Component>");
                sb.AppendLine("    </DirectoryRef>");
            }

            if (!string.IsNullOrEmpty(mainFileId) && opt.CreateDesktopShortcut)
            {
                compIds.Add("CMP_DesktopShortcut");
                sb.AppendLine("    <DirectoryRef Id=\"DesktopFolder\">");
                sb.AppendLine($"      <Component Id=\"CMP_DesktopShortcut\" Guid=\"*\" Win64=\"{win64}\">");
                sb.AppendLine($"        <Shortcut Id=\"DesktopShortcut\" Name=\"{Escape(appName)}\" Target=\"[#{mainFileId}]\" WorkingDirectory=\"INSTALLFOLDER\"{(hasIcon ? " Icon=\"AppProductIcon.ico\"" : "")} />");
                sb.AppendLine($"        <RegistryValue Root=\"HKLM\" Key=\"Software\\{Escape(publisher)}\\{Escape(appName)}\" Name=\"DesktopShortcut\" Type=\"integer\" Value=\"1\" KeyPath=\"yes\" />");
                sb.AppendLine("      </Component>");
                sb.AppendLine("    </DirectoryRef>");
            }

            sb.AppendLine("    <Feature Id=\"ProductFeature\" Title=\"Main Application\" Level=\"1\">");
            foreach (var c in compIds)
                sb.AppendLine($"      <ComponentRef Id=\"{c}\" />");
            sb.AppendLine("    </Feature>");
            sb.AppendLine("  </Product>");
            sb.AppendLine("</Wix>");
            return sb.ToString();
        }

        /// <summary>Builds the .msi package asynchronously using bundled WiX Toolset 3.14 (candle.exe + light.exe).</summary>
        public static async Task<string> BuildAsync(WrapperOptions opt, CancellationToken ct)
        {
            if (!IsWixAvailable)
                throw new FileNotFoundException("Bundled WiX Toolset 3.14 (candle.exe / light.exe) was not found in " + AppPaths.BundledWixDir);
            if (string.IsNullOrWhiteSpace(opt.SourcePath) || (!File.Exists(opt.SourcePath) && !Directory.Exists(opt.SourcePath)))
                throw new FileNotFoundException("Source file or folder not found.", opt.SourcePath);

            string work = Path.Combine(AppPaths.Temp, "msiwrap_" + Guid.NewGuid().ToString("N"));
            string staged = Path.Combine(work, "src");
            Directory.CreateDirectory(staged);

            try
            {
                if (Directory.Exists(opt.SourcePath))
                {
                    await Task.Run(() => CopyDirectory(opt.SourcePath, staged), ct);
                }
                else
                {
                    string ext = Path.GetExtension(opt.SourcePath).ToLowerInvariant();
                    if (ext is ".zip" or ".7z")
                        await Task.Run(() => ArchiveHelper.ExtractToDirectory(opt.SourcePath, staged, true), ct);
                    else
                        File.Copy(opt.SourcePath, Path.Combine(staged, Path.GetFileName(opt.SourcePath)), true);
                }

                string wxs = Path.Combine(work, "product.wxs");
                string wixobj = Path.Combine(work, "product.wixobj");
                string outMsi = string.IsNullOrWhiteSpace(opt.OutputMsiPath)
                    ? Path.Combine(AppPaths.Downloads, $"{Names.Safe(opt.AppName)}_{Names.Safe(opt.Version)}.msi")
                    : opt.OutputMsiPath;
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outMsi)));

                string xml = BuildWxsXml(opt, staged);
                File.WriteAllText(wxs, xml, TextFiles.Utf8NoBom);

                string candle = Path.Combine(AppPaths.BundledWixDir, "candle.exe");
                string light = Path.Combine(AppPaths.BundledWixDir, "light.exe");

                await RunToolAsync(candle, new[] { "-nologo", "-arch", opt.Is64Bit ? "x64" : "x86", "-out", wixobj, wxs }, work, ct);
                await RunToolAsync(light, new[] { "-nologo", "-sice:ICE61", "-sice:ICE38", "-sice:ICE64", "-out", outMsi, wixobj }, work, ct);

                if (!File.Exists(outMsi)) throw new IOException("WiX light.exe finished without creating the MSI file.");
                return outMsi;
            }
            finally
            {
                try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch { }
            }
        }

        private static async Task RunToolAsync(string exe, string[] args, string workDir, CancellationToken ct)
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = workDir
            };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi) ?? throw new InvalidOperationException("Could not start " + Path.GetFileName(exe));
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            await p.WaitForExitAsync(ct);
            string outText = await stdout;
            string errText = await stderr;
            if (p.ExitCode != 0)
                throw new InvalidOperationException($"{Path.GetFileName(exe)} failed (exit {p.ExitCode}): {(errText + "\n" + outText).Trim()}");
        }

        private static void CopyDirectory(string source, string dest)
        {
            Directory.CreateDirectory(dest);
            foreach (var f in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(source, f);
                string target = Path.Combine(dest, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(f, target, true);
            }
        }
    }
}
