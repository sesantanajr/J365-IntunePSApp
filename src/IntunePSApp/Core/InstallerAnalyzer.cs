using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>Analyses .msi/.exe installers: metadata, installer technology, silent switches and catalog match.</summary>
    public static class InstallerAnalyzer
    {
        public const string TechUnknown = "Unknown";
        public const string TechVendor = "Vendor";
        public const string TechMsi = "MSI";

        /// <summary>Default silent switches per installer technology.</summary>
        private static readonly Dictionary<string, (string Install, string Uninstall)> TechDefaults = new()
        {
            ["NSIS"] = ("/S", "/S"),
            ["Inno Setup"] = ("/SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART", "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART"),
            ["WiX Burn"] = ("/quiet /norestart", "/uninstall /quiet /norestart"),
            // No uninstall switches for these: InstallScript needs a recorded answer file, and the uninstaller of Advanced
            // Installer needs the product code it registered. Guessed switches would leave a window open under SYSTEM.
            ["InstallShield"] = ("/s /v\"/qn REBOOT=ReallySuppress\"", ""),
            ["InstallShield (InstallScript)"] = ("", ""),
            ["Advanced Installer"] = ("/exenoui /qn /norestart", ""),
            ["Install4j"] = ("-q", "-q"),
            ["BitRock InstallBuilder"] = ("--mode unattended --unattendedmodeui none", "--mode unattended --unattendedmodeui none"),
            ["Squirrel"] = ("--silent", "--uninstall -s"),
            ["Velopack"] = ("--silent", "--uninstall --silent"),
            // -y only answers the extraction; the program it then starts (setup.exe) may still wait for clicks.
            ["7-Zip SFX"] = ("", ""),
            // The installer of 7-Zip itself (7zipInstall.exe in front of the archive): silent with /S, like its Uninstall.exe.
            ["7-Zip Installer"] = ("/S", "/S"),
            ["Qt Installer"] = ("--accept-licenses --default-answer --confirm-command install", "--default-answer --confirm-command purge"),
            ["Setup Factory"] = ("/S", ""),
            ["InstallAware"] = ("/s", ""),
            ["Wise Installer"] = ("/s", ""),
            // IExpress: /Q:A hides every dialog of the self-extractor and /R:N never restarts. What it then runs is the
            // command its author packed, which is quiet in the packages Microsoft and most vendors publish.
            ["IExpress"] = ("/Q:A /R:N", ""),
            // /s only answers the extraction, like -y of 7-Zip SFX: the setup inside may still wait for clicks.
            ["WinRAR SFX"] = ("", ""),
            ["InstallAnywhere"] = ("-i silent", "-i silent"),
            [TechUnknown] = ("", ""),
        };

        /// <summary>Silent install switches of an installer technology ("" when unknown).</summary>
        public static string DefaultInstallSwitches(string technology)
            => technology != null && TechDefaults.TryGetValue(technology, out var d) ? d.Install : "";

        /// <summary>Silent uninstall switches of an installer technology ("" when unknown or unsafe to guess).</summary>
        public static string DefaultUninstallSwitches(string technology)
            => technology != null && TechDefaults.TryGetValue(technology, out var d) ? d.Uninstall : "";

        /// <summary>Signatures found in the installer stub, checked in order (first match wins).</summary>
        private static readonly (string Tech, string[] Markers)[] TechSignatures =
        {
            ("Inno Setup", new[] { "Inno Setup", "InnoSetupLdrWindow", "JR.Inno.Setup", "Inno Setup Messages" }),
            ("NSIS", new[] { "Nullsoft", "NSIS Error", "NullsoftInst" }),
            ("BitRock InstallBuilder", new[] { "BitRock InstallBuilder", "--unattendedmodeui" }),
            ("InstallShield", new[] { "InstallShield", "InstallShield(R)" }),
            ("Advanced Installer", new[] { "Advanced Installer", "Caphyon" }),
            ("Install4j", new[] { "install4j" }),
            ("Velopack", new[] { "Velopack", "velopack.io" }),
            ("Squirrel", new[] { "SquirrelSetup", "Squirrel.Windows", "Squirrel installer" }),
            ("Qt Installer", new[] { "QtInstallerFramework", "QInstaller::" }),
            ("Setup Factory", new[] { "Setup Factory", "Indigo Rose" }),
            ("InstallAware", new[] { "InstallAware" }),
            ("Wise Installer", new[] { "WiseMain", "Wise Installation" }),
            ("InstallAnywhere", new[] { "InstallAnywhere", "LaunchAnywhere" }),
            ("IExpress", new[] { "Win32 Cabinet Self-Extractor", "WEXTRACT.EXE" }),
            ("WinRAR SFX", new[] { "WinRAR SFX", "WINRAR.SFX" }),
            ("7-Zip SFX", new[] { ";!@Install@!UTF-8!", "7zS.sfx", "7zSD.sfx" }),
        };

        public static string TechnologyLabel(string tech) => tech switch
        {
            TechUnknown => T("Tech_Unknown"),
            TechVendor => T("Tech_Vendor"),
            TechMsi => "Windows Installer (MSI)",
            null or "" => "",
            _ => tech
        };

        private static string TechNote(string tech) => tech switch
        {
            "NSIS" => T("Tech_Note_NSIS"),
            "Inno Setup" => T("Tech_Note_Inno"),
            "WiX Burn" => T("Tech_Note_Burn"),
            "InstallShield" => T("Tech_Note_InstallShield"),
            "InstallShield (InstallScript)" => T("Tech_Note_InstallScript"),
            "Advanced Installer" => T("Tech_Note_AdvancedInstaller"),
            "Install4j" => T("Tech_Note_Install4j"),
            "BitRock InstallBuilder" => T("Tech_Note_BitRock"),
            "Squirrel" => T("Tech_Note_Squirrel"),
            "Velopack" => T("Tech_Note_Squirrel"),
            "Qt Installer" => T("Tech_Note_Qt"),
            "Setup Factory" or "InstallAware" or "Wise Installer" => T("Tech_Note_LegacySilent", TechDefaults.TryGetValue(tech, out var d) ? d.Install : "/S"),
            "7-Zip SFX" => T("Tech_Note_7zSfx"),
            "7-Zip Installer" => T("Tech_Note_7zInstaller"),
            "IExpress" => T("Tech_Note_IExpress"),
            "WinRAR SFX" => T("Tech_Note_WinRarSfx"),
            "InstallAnywhere" => T("Tech_Note_InstallAnywhere"),
            _ => T("Tech_Note_Unknown")
        };

        public static InstallerInfo Analyze(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException(T("Err_FileNotFound", path), path);
            var fi = new FileInfo(path);
            string ext = fi.Extension.ToLowerInvariant();
            var info = new InstallerInfo
            {
                Path = fi.FullName,
                FileName = fi.Name,
                SizeMB = Math.Round(fi.Length / 1024d / 1024d, 1)
            };

            if (Signature.IsValid(fi.FullName)) info.Signer = Signature.Signer(fi.FullName).Name ?? T("Analysis_Signed");

            string unknownNote = null;
            switch (ext)
            {
                case ".msi":
                    {
                        info.Type = "MSI";
                        info.Technology = TechMsi;
                        var msi = MsiReader.Inspect(fi.FullName);
                        var p = msi.Properties;
                        string template = msi.Template ?? "";
                        p.TryGetValue("ProductName", out var pn);
                        p.TryGetValue("Manufacturer", out var mf);
                        p.TryGetValue("ProductVersion", out var pv);
                        p.TryGetValue("ProductCode", out var pc);
                        p.TryGetValue("UpgradeCode", out var uc);
                        p.TryGetValue("ALLUSERS", out var allUsers);
                        p.TryGetValue("MSIINSTALLPERUSER", out var perUser);
                        p.TryGetValue("ARPSYSTEMCOMPONENT", out var sysComp);
                        info.MsiProductName = pn ?? "";
                        info.AppName = Names.CleanAppName(pn);
                        info.AppVendor = mf ?? "";
                        info.AppVersion = Names.TrimVersionZeros(pv ?? "");
                        info.ProductCode = pc ?? "";
                        info.UpgradeCode = uc ?? "";
                        if (template.Contains("x64") || template.Contains("Intel64") || template.Contains("AMD64")) info.AppArch = "x64";
                        else if (template.Contains("Arm64", StringComparison.OrdinalIgnoreCase)) info.AppArch = "arm64";
                        else if (template.Contains("Intel")) info.AppArch = "x86";
                        info.UninstallPattern = Names.NamePattern(pn, pv);
                        if (msi.SuggestedProcesses.Count > 0) info.Processes = new List<string>(msi.SuggestedProcesses);
                        if (!string.IsNullOrEmpty(msi.SuggestedDetectionFile)) info.DetectionFilePath = msi.SuggestedDetectionFile;
                        info.Notes.Add(T("Analysis_MsiSilent"));
                        if (perUser == "1" && allUsers == "2")
                        {
                            // Dual-purpose MSI (WiX / MSI 5.0): under SYSTEM without MSIINSTALLPERUSER="" it can install per-user into systemprofile.
                            info.InstallArgs = "ALLUSERS=1 MSIINSTALLPERUSER=\"\"";
                            info.Notes.Add(T("Analysis_MsiDualScope"));
                        }
                        else if (perUser == "1" && string.IsNullOrEmpty(allUsers))
                        {
                            info.InstallBehavior = "User";
                            info.Notes.Add(T("Analysis_MsiPerUser"));
                        }
                        if (sysComp == "1") info.Notes.Add(T("Analysis_MsiSystemComponent"));
                        info.TechnologyConfidence = ConfidenceHigh;
                        // What the tables say about installing it: whether it upgrades its own earlier versions, the files
                        // it needs next to it, and what it checks before it starts.
                        info.MsiMajorUpgrade = msi.MajorUpgrade;
                        if (msi.MajorUpgrade) info.Notes.Add(T("Analysis_MsiMajorUpgrade"));
                        if (msi.ExternalCabinets.Count > 0)
                        {
                            info.Companions = new List<string>(msi.ExternalCabinets);
                            info.Notes.Add(T("Analysis_MsiExternalCab", string.Join(", ", msi.ExternalCabinets)));
                        }
                        if (msi.LaunchConditions.Count > 0)
                        {
                            info.LaunchConditions = new List<string>(msi.LaunchConditions);
                            info.Notes.Add(T("Analysis_MsiLaunchConditions", string.Join("  |  ", msi.LaunchConditions.Take(3))));
                            // An InstallShield MSI that refuses to run without its setup.exe: the property the setup would pass.
                            if (MsiReader.NeedsSetupDriven(msi.LaunchConditions) && !p.ContainsKey("ISSETUPDRIVEN"))
                            {
                                info.InstallArgs = (info.InstallArgs + " ISSETUPDRIVEN=1").Trim();
                                info.Notes.Add(T("Analysis_MsiSetupDriven"));
                            }
                        }
                        var transforms = Directory.GetFiles(fi.DirectoryName, "*.mst").Select(Path.GetFileName).ToList();
                        if (transforms.Count > 0) info.Notes.Add(T("Analysis_MstFound", string.Join(", ", transforms), transforms[0]));
                        break;
                    }
                case ".exe":
                    {
                        info.Type = "EXE";
                        var vi = FileVersionInfo.GetVersionInfo(fi.FullName);
                        var stub = InspectExeStub(fi.FullName, vi);
                        info.Technology = stub.Technology;
                        info.TechnologyConfidence = stub.Confidence;
                        info.Evidence = new List<string>(stub.Evidence);
                        info.EngineVersion = stub.EngineVersion;
                        string name = FirstNonEmpty(vi.ProductName, vi.FileDescription, Path.GetFileNameWithoutExtension(fi.Name));
                        info.AppName = Names.CleanAppName(name);
                        info.AppVendor = vi.CompanyName ?? "";
                        info.AppVersion = Names.CleanVersion(FirstNonEmpty(vi.ProductVersion, vi.FileVersion));
                        if (string.IsNullOrEmpty(info.AppVersion)) info.AppVersion = Names.CleanVersion(Path.GetFileNameWithoutExtension(fi.Name));
                        info.AppArch = ArchitectureFromName(fi.Name) ?? (PeArchitecture(fi.FullName) is string pe && pe != "x86" ? pe : "");
                        var td = TechDefaults.TryGetValue(info.Technology, out var defaults) ? defaults : TechDefaults[TechUnknown];
                        info.InstallArgs = td.Install;
                        info.UninstallExeArgs = td.Uninstall;
                        string note = TechNote(info.Technology);
                        if (info.Technology is TechUnknown or "InstallShield (InstallScript)" or "7-Zip SFX" or "WinRAR SFX") unknownNote = note;
                        info.Notes.Add(note);
                        if (stub.Evidence.Count > 0)
                            info.Notes.Add(T("Analysis_TechEvidence", TechnologyLabel(stub.Technology) + (stub.EngineVersion.Length > 0 ? " " + stub.EngineVersion : ""),
                                T(stub.Confidence == ConfidenceHigh ? "Conf_High" : "Conf_Medium"), string.Join("; ", stub.Evidence)));
                        if (stub.ElectronScope == "machine")
                        {
                            // Electron Builder multi-user NSIS defaults to CURRENTUSER unless /allusers is passed: under SYSTEM
                            // it would install into C:\Windows\System32\config\systemprofile\AppData\Local\Programs.
                            info.InstallArgs = "/S /allusers";
                            info.Notes.Add(T("Tech_Note_ElectronNsisMachine"));
                        }
                        else if (stub.ElectronScope == "user")
                        {
                            info.InstallBehavior = "User";
                            info.InstallArgs = "/S /currentuser";
                            info.Notes.Add(T("Tech_Note_ElectronNsisUser"));
                        }
                        if (!string.IsNullOrEmpty(stub.SfxRunCommand))
                        {
                            if (stub.IsAdobeReaderSfx)
                            {
                                info.InstallArgs = "-sfx_nu /sAll /rs /msi EULA_ACCEPT=YES";
                                if (unknownNote != null) { info.Notes.Remove(unknownNote); unknownNote = null; }
                            }
                            info.Notes.Add(T("Analysis_SfxRuns", stub.SfxRunCommand));
                        }
                        info.UninstallPattern = Names.NamePattern(name, info.AppVersion);
                        if (info.Technology == "Squirrel" || info.Technology == "Velopack") info.InstallBehavior = "User";
                        break;
                    }
                default:
                    throw new NotSupportedException(T("Err_UnsupportedFile", ext));
            }
            info.DetectionVersion = info.AppVersion;

            // Catalog match: identical hash > MSI product code > name.
            var catalog = CatalogService.Instance;
            if (catalog.IsLoaded)
            {
                try { info.Sha256 = Hashing.Sha256File(fi.FullName); } catch { }
                var (app, inst) = catalog.FindByHash(info.Sha256);
                string match = app != null ? "hash" : null;
                if (app == null && !string.IsNullOrEmpty(info.ProductCode))
                {
                    (app, inst) = catalog.FindByProductCode(info.ProductCode);
                    if (app != null) match = "productcode";
                }
                if (app != null)
                {
                    CatalogService.Apply(info, app, inst, match);
                    if (unknownNote != null) info.Notes.Remove(unknownNote);
                    info.Notes.Insert(0, match == "hash" ? T("Analysis_MatchHash", app.Name, app.Id) : T("Analysis_MatchProductCode", app.Name, app.Id));
                }
                else
                {
                    var similar = catalog.FindByName(info.AppName, info.AppVendor, 1).FirstOrDefault();
                    if (similar != null) ApplySimilar(info, similar, unknownNote);
                }
            }

            info.Notes.Add(string.IsNullOrEmpty(info.Signer) ? T("Analysis_NotSigned") : T("Analysis_SignedBy", info.Signer));
            return info;
        }

        /// <summary>A catalog entry with the same name: only fills what the file itself could not tell.</summary>
        private static void ApplySimilar(InstallerInfo info, CatalogApp similar, string unknownNote)
        {
            info.CatalogId = similar.Id;
            info.CatalogMatch = "name";
            var x = similar.Extra;
            if (x?.Processes != null && info.Processes.Count == 0) info.Processes = new List<string>(x.Processes);
            // The pattern of a look-alike is only taken when it really matches this product: an installer of Python 3.12
            // must not inherit "Python 3.13*" from the entry of 3.13 (Intune would never detect it, and 3.13 would be removed).
            if (!string.IsNullOrEmpty(x?.NamePattern))
            {
                var rx = WildcardToRegex(x.NamePattern);
                if (new[] { info.MsiProductName, info.AppName }.Any(n => !string.IsNullOrEmpty(n) && rx.IsMatch(n))) info.UninstallPattern = x.NamePattern;
            }
            if (!string.IsNullOrEmpty(x?.UninstallArgs) && info.Type == "EXE") info.UninstallExeArgs = x.UninstallArgs;
            if (info.Technology == TechUnknown && info.Type == "EXE")
            {
                var ci = CatalogService.PickInstaller(similar, string.IsNullOrEmpty(info.AppArch) ? "x64" : info.AppArch, preferMsi: false, downloadable: false);
                if (ci != null && !ci.IsMsi)
                {
                    info.InstallArgs = CatalogService.SilentArgsFor(ci);
                    info.Technology = CatalogService.TechnologyFor(ci) ?? TechVendor;
                    if (unknownNote != null) info.Notes.Remove(unknownNote);
                }
            }
            if (string.IsNullOrEmpty(info.Description)) info.Description = similar.LocalizedDescription;
            if (string.IsNullOrEmpty(info.Homepage)) info.Homepage = similar.Homepage;
            info.Notes.Insert(0, T("Analysis_MatchName", similar.Name, similar.Id));
            if (!string.IsNullOrEmpty(x?.LocalizedNotes)) info.Notes.Add(x.LocalizedNotes);
        }

        private static string FirstNonEmpty(params string[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? "";

        private static string ArchitectureFromName(string fileName)
        {
            string fn = fileName.ToLowerInvariant();
            if (fn.Contains("arm64")) return "arm64";
            if (Regex.IsMatch(fn, @"x64|amd64|win64|64-?bit|x86_64")) return "x64";
            if (Regex.IsMatch(fn, @"x86|win32|32-?bit|ia32")) return "x86";
            return null;
        }

        internal sealed class ExeStubDetails
        {
            public string Technology { get; init; } = TechUnknown;
            /// <summary>"machine" (/allusers supported), "user" (/currentuser only), or "" (plain NSIS / other framework).</summary>
            public string ElectronScope { get; init; } = "";
            /// <summary>Command extracted from a 7-Zip SFX configuration header, if present.</summary>
            public string SfxRunCommand { get; init; } = "";
            public bool IsAdobeReaderSfx { get; init; }
            /// <summary><see cref="ConfidenceHigh"/> (the structure of the file), <see cref="ConfidenceMedium"/> (a text of the setup) or "".</summary>
            public string Confidence { get; init; } = "";
            /// <summary>What the technology was recognised by.</summary>
            public List<string> Evidence { get; init; } = new List<string>();
            /// <summary>Version of the setup engine, when the file states it.</summary>
            public string EngineVersion { get; init; } = "";
        }

        public const string ConfidenceHigh = "High";
        public const string ConfidenceMedium = "Medium";

        /// <summary>
        /// Identifies the installer framework by scanning the first 16 MB (and last 512 KB) of the file for known ASCII/UTF-16
        /// markers (vectorised byte search, no string conversion of the binary).
        /// </summary>
        public static string DetectTechnology(string path, FileVersionInfo vi) => InspectExeStub(path, vi).Technology;

        internal static ExeStubDetails InspectExeStub(string path, FileVersionInfo vi)
        {
            byte[] head;
            int headRead = 0;
            byte[] tail = Array.Empty<byte>();
            int tailRead = 0;
            byte[] overlay = Array.Empty<byte>();
            PeLayout layout;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                int len = (int)Math.Min(fs.Length, 16 * 1024 * 1024);
                head = new byte[len];
                int n;
                while (headRead < len && (n = fs.Read(head, headRead, len - headRead)) > 0) headRead += n;
                // The first bytes of the overlay (the data after the last section): where NSIS writes its header and
                // self-extracting archives start their archive.
                layout = PeInspector.Read(head, headRead, fs.Length);
                if (layout.OverlayOffset >= 0)
                {
                    overlay = new byte[(int)Math.Min(fs.Length - layout.OverlayOffset, 4096)];
                    fs.Seek(layout.OverlayOffset, SeekOrigin.Begin);
                    int got = 0;
                    while (got < overlay.Length && (n = fs.Read(overlay, got, overlay.Length - got)) > 0) got += n;
                    if (got < overlay.Length) Array.Resize(ref overlay, got);
                }
                if (fs.Length > len)
                {
                    int tLen = (int)Math.Min(fs.Length - len, 512 * 1024);
                    if (((fs.Length - tLen) % 2) != 0) tLen--;
                    tail = new byte[tLen];
                    fs.Seek(-tLen, SeekOrigin.End);
                    while (tailRead < tLen && (n = fs.Read(tail, tailRead, tLen - tailRead)) > 0) tailRead += n;
                }
            }
            string meta = $"{vi?.Comments} | {vi?.FileDescription} | {vi?.ProductName} | {vi?.LegalCopyright}";

            bool HasBinaryMarker(string marker)
            {
                var ascii = Encoding.ASCII.GetBytes(marker);
                var utf16 = Encoding.Unicode.GetBytes(marker);
                return ContainsBytes(head, headRead, ascii)
                    || ContainsBytes(head, headRead, utf16)
                    || (tailRead > 0 && (ContainsBytes(tail, tailRead, ascii) || ContainsBytes(tail, tailRead, utf16)));
            }

            bool HasMarker(string marker) => meta.Contains(marker, StringComparison.OrdinalIgnoreCase) || HasBinaryMarker(marker);

            // 1. The structure of the file, which a text inside the payload cannot imitate.
            string detected = TechUnknown, confidence = "", engine = "";
            var evidence = new List<string>();
            void Structural(string tech, string proof)
            {
                if (detected == TechUnknown) { detected = tech; confidence = ConfidenceHigh; }
                if (detected == tech) evidence.Add(proof);
            }
            if (layout.HasSection(".wixburn")) Structural("WiX Burn", "PE section .wixburn");
            if (overlay.Length > 0 && PeInspector.HasNsisHeader(overlay)) Structural("NSIS", "NSIS header in the overlay");
            // The manifest of the setup program itself is in its image, before the overlay: a manifest inside the payload
            // (another setup the package carries) says nothing about the program that runs.
            int imageLength = layout.OverlayOffset > 0 ? (int)Math.Min(layout.OverlayOffset, headRead) : headRead;
            bool InImage(string marker) => ContainsBytes(head, imageLength, Encoding.ASCII.GetBytes(marker));
            if (InImage("name=\"Nullsoft.NSIS.exehead\"")) Structural("NSIS", "manifest Nullsoft.NSIS.exehead");
            if (InImage("name=\"JR.Inno.Setup\"")) Structural("Inno Setup", "manifest JR.Inno.Setup");
            string innoData = InnoSetupDataVersion(head, headRead);
            // The header of the data is in the overlay, where a setup of another technology may carry an Inno Setup package:
            // it confirms the manifest of the program (and gives the version of the engine), it does not decide alone.
            if (innoData.Length > 0 && detected == "Inno Setup") { evidence.Add("Inno Setup data " + innoData); engine = innoData; }
            // The installer of 7-Zip is a 7-Zip archive too, behind a setup program of its own: named before the archive is.
            if (InImage("name=\"7-Zip.7-Zip.7zipInstall\"")) Structural("7-Zip Installer", "manifest 7-Zip.7-Zip.7zipInstall");
            if (overlay.Length > 0 && PeInspector.Starts7Zip(overlay)) Structural("7-Zip SFX", "7-Zip archive in the overlay");
            if (overlay.Length > 0 && PeInspector.StartsRar(overlay)) Structural("WinRAR SFX", "RAR archive in the overlay");

            // 2. Texts of the setup, in its version resource or in its code (first match wins).
            if (detected == TechUnknown)
            {
                string burn = new[] { ".wixburn", "WixBurnManifest", "WixBundleProviderKey" }.FirstOrDefault(HasMarker);
                if (burn != null) { detected = "WiX Burn"; confidence = ConfidenceMedium; evidence.Add("text " + burn); }
            }
            // The program that runs is asked first (its version resource and its image): what a setup carries in its
            // payload, another setup included, says which technology was packaged, not which one is packaging.
            if (detected == TechUnknown && layout.OverlayOffset > 0 && imageLength < headRead)
            {
                bool InProgram(string marker) => meta.Contains(marker, StringComparison.OrdinalIgnoreCase)
                    || ContainsBytes(head, imageLength, Encoding.ASCII.GetBytes(marker)) || ContainsBytes(head, imageLength, Encoding.Unicode.GetBytes(marker));
                foreach (var (tech, markers) in TechSignatures)
                {
                    string hit = markers.FirstOrDefault(InProgram);
                    if (hit == null) continue;
                    detected = tech; confidence = ConfidenceMedium; evidence.Add("text " + hit);
                    break;
                }
            }
            if (detected == TechUnknown)
            {
                foreach (var (tech, markers) in TechSignatures)
                {
                    string hit = markers.FirstOrDefault(HasMarker);
                    if (hit == null) continue;
                    detected = tech; confidence = ConfidenceMedium; evidence.Add("text " + hit);
                    break;
                }
            }
            if (detected == "Inno Setup" && engine.Length == 0 && innoData.Length > 0) { evidence.Add("Inno Setup data " + innoData); engine = innoData; }
            ExeStubDetails Details(string tech, string electronScope = "", string sfxCommand = "", bool adobe = false)
                => new ExeStubDetails { Technology = tech, ElectronScope = electronScope, SfxRunCommand = sfxCommand, IsAdobeReaderSfx = adobe, Confidence = confidence, Evidence = evidence, EngineVersion = engine };

            if (detected == "WiX Burn") return Details("WiX Burn");

            if (detected == "NSIS")
            {
                // Electron Builder NSIS installers carry --updated / app-64.7z / elevate.exe and multiUser.nsh flags.
                bool isElectron = HasBinaryMarker("--updated") || HasBinaryMarker("electron-builder") || HasBinaryMarker("elevate.exe");
                if (isElectron)
                {
                    bool hasAllUsers = HasBinaryMarker("/allusers");
                    bool hasCurrentUser = HasBinaryMarker("/currentuser") || HasBinaryMarker("onlyCurrentUser");
                    if (hasAllUsers || hasCurrentUser) evidence.Add("Electron Builder");
                    if (hasAllUsers) return Details("NSIS", "machine");
                    if (hasCurrentUser) return Details("NSIS", "user");
                }
                return Details("NSIS");
            }

            if (detected == "InstallShield")
            {
                // Pure InstallScript setups (setup.inx / ISSetupStream without MSI engine markers) reject /v"/qn" unless an .iss response file is used.
                bool hasInstallScript = HasBinaryMarker("setup.inx") || HasBinaryMarker("ISSetupStream");
                bool hasMsiWrapper = HasBinaryMarker("ISSetupPrerequisites") || HasBinaryMarker("msiexec") || HasBinaryMarker("REBOOT=ReallySuppress") || HasBinaryMarker(".msi");
                if (hasInstallScript && !hasMsiWrapper) return Details("InstallShield (InstallScript)");
                return Details("InstallShield");
            }

            if (detected == "7-Zip SFX")
            {
                string sfxCmd = Read7ZipSfxRunCommand(head, headRead);
                bool adobe = (meta.Contains("Adobe", StringComparison.OrdinalIgnoreCase) || HasBinaryMarker("Adobe Acrobat"))
                    && (HasBinaryMarker("AcroRead.msi") || HasBinaryMarker("-sfx_nu") || HasBinaryMarker("Adobe Acrobat"));
                return Details("7-Zip SFX", sfxCommand: sfxCmd, adobe: adobe);
            }

            return Details(detected);
        }

        /// <summary>
        /// The version of Inno Setup that built the file, from the header of its data ("Inno Setup Setup Data (6.2.2) (u)").
        /// Empty when the file carries no such header.
        /// </summary>
        internal static string InnoSetupDataVersion(byte[] data, int length)
        {
            var marker = Encoding.ASCII.GetBytes("Inno Setup Setup Data (");
            int at = data.AsSpan(0, length).IndexOf(marker);
            if (at < 0) return "";
            int from = at + marker.Length, end = from;
            while (end < length && end - from < 24 && data[end] != (byte)')') end++;
            if (end >= length || data[end] != (byte)')') return "";   // a header cut by the end of what was read
            string version = Encoding.ASCII.GetString(data, from, end - from).Trim();
            return Regex.IsMatch(version, @"^\d+(\.\d+){1,3}[a-z]?$") ? version : "";
        }

        /// <summary>Extracts RunProgram or ExecuteFile from an embedded 7-Zip SFX UTF-8 configuration block.</summary>
        internal static string Read7ZipSfxRunCommand(byte[] data, int length)
        {
            var startPat = Encoding.ASCII.GetBytes(";!@Install@!UTF-8!");
            var endPat = Encoding.ASCII.GetBytes(";!@InstallEnd@!");
            int s = data.AsSpan(0, length).IndexOf(startPat);
            if (s < 0) return "";
            int from = s + startPat.Length;
            int relEnd = data.AsSpan(from, Math.Min(length - from, 8192)).IndexOf(endPat);
            if (relEnd <= 0) return "";
            string cfg = Encoding.UTF8.GetString(data, from, relEnd);
            var m = Regex.Match(cfg, @"(?m)^\s*(?:RunProgram|ExecuteFile)\s*=\s*""([^""]+)""");
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        private static bool ContainsBytes(byte[] data, int length, byte[] pattern) => data.AsSpan(0, length).IndexOf(pattern) >= 0;

        public static string PeArchitecture(string path)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var br = new BinaryReader(fs);
                fs.Seek(0x3C, SeekOrigin.Begin);
                int pe = br.ReadInt32();
                fs.Seek(pe + 4, SeekOrigin.Begin);
                ushort machine = br.ReadUInt16();
                return machine switch { 0x8664 => "x64", 0x014C => "x86", 0xAA64 => "arm64", _ => "" };
            }
            catch { return ""; }
        }

        /// <summary>Extracts the executable file path from an ARP UninstallString or DisplayIcon value.</summary>
        public static string ExtractExecutablePath(string rawCommand)
        {
            string s = (rawCommand ?? "").Trim().TrimStart('@');
            if (s.Length == 0) return "";
            if (s.StartsWith('"'))
            {
                int close = s.IndexOf('"', 1);
                if (close > 1) return s.Substring(1, close - 1).Trim();
            }
            // DisplayIcon often ends with ",0" or ",-101".
            var comma = Regex.Match(s, @"^([A-Za-z]:\\[^,]+?\.(?:exe|ico|dll))\s*,\s*-?\d+$", RegexOptions.IgnoreCase);
            if (comma.Success) return comma.Groups[1].Value.Trim();
            var exe = Regex.Match(s, @"^([A-Za-z]:\\[^\r\n]*?\.exe)(?:\s|$)", RegexOptions.IgnoreCase);
            if (exe.Success) return exe.Groups[1].Value.Trim();
            return s;
        }

        /// <summary>Converts a concrete local file path into a portable environment-variable path for Intune detection.</summary>
        public static string GeneralizePath(string path)
        {
            string p = (path ?? "").Trim().Trim('"');
            if (p.Length == 0 || p.Contains('%')) return p;
            var mappings = new (string Folder, string Variable)[]
            {
                (Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFilesX86), "%CommonProgramFiles(x86)%"),
                (Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles), "%CommonProgramFiles%"),
                (Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "%ProgramFiles(x86)%"),
                (Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "%ProgramFiles%"),
                (Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "%LocalAppData%"),
                (Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "%AppData%"),
                (Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "%ProgramData%"),
                (Environment.GetFolderPath(Environment.SpecialFolder.Windows), "%SystemRoot%"),
            };
            foreach (var (folder, variable) in mappings)
            {
                if (string.IsNullOrWhiteSpace(folder)) continue;
                string prefix = folder.TrimEnd('\\') + "\\";
                if (p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return variable + "\\" + p.Substring(prefix.Length);
            }
            return p;
        }

        /// <summary>Fast check of an installed uninstaller stub to tell how J365 will remove it silently.</summary>
        internal static string DetectSilentRemovalMethod(bool windowsInstaller, string keyName, string quietUninstall, string uninstallString)
        {
            if (windowsInstaller) return "MSI";
            if (!string.IsNullOrWhiteSpace(uninstallString) && Regex.IsMatch(uninstallString, @"(?i)\bmsiexec(?:\.exe)?\b[^\r\n]*\{[0-9A-Fa-f\-]{36}\}"))
                return "MSI";
            if (!string.IsNullOrWhiteSpace(quietUninstall)) return "";
            if ((keyName ?? "").EndsWith("_is1", StringComparison.OrdinalIgnoreCase)) return "Inno Setup";
            string exe = ExtractExecutablePath(uninstallString);
            if (exe.Length == 0 || !File.Exists(exe)) return "";
            try
            {
                string tech = DetectTechnology(exe, FileVersionInfo.GetVersionInfo(exe));
                if (!string.IsNullOrEmpty(DefaultUninstallSwitches(tech))) return tech;
            }
            catch { }
            return "";
        }

        /// <summary>Programs installed on this computer whose display name matches the wildcard pattern.</summary>
        public static List<InstalledProgram> FindInstalled(string pattern)
        {
            var result = new List<InstalledProgram>();
            var targets = new (RegistryHive Hive, RegistryView View, string ScopeKey)[]
            {
                (RegistryHive.LocalMachine, RegistryView.Registry64, "Installed_ScopeMachine64"),
                (RegistryHive.LocalMachine, RegistryView.Registry32, "Installed_ScopeMachine32"),
                (RegistryHive.CurrentUser, RegistryView.Default, "Installed_ScopeUser")
            };
            var rx = WildcardToRegex(pattern);
            foreach (var t in targets)
            {
                try
                {
                    using var b = RegistryKey.OpenBaseKey(t.Hive, t.View);
                    using var key = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
                    if (key == null) continue;
                    foreach (var sub in key.GetSubKeyNames())
                    {
                        using var k = key.OpenSubKey(sub);
                        var dn = k?.GetValue("DisplayName") as string;
                        if (string.IsNullOrEmpty(dn) || !rx.IsMatch(dn)) continue;
                        bool isMsi = Convert.ToString(k.GetValue("WindowsInstaller")) == "1";
                        string quiet = k.GetValue("QuietUninstallString") as string ?? "";
                        string uninst = k.GetValue("UninstallString") as string ?? "";
                        string method = DetectSilentRemovalMethod(isMsi, sub, quiet, uninst);
                        result.Add(new InstalledProgram
                        {
                            Name = dn,
                            Version = k.GetValue("DisplayVersion") as string ?? "",
                            Publisher = k.GetValue("Publisher") as string ?? "",
                            Type = isMsi || method == "MSI" ? "MSI" : "EXE",
                            QuietUninstall = !string.IsNullOrWhiteSpace(quiet),
                            SilentMethod = method,
                            Scope = T(t.ScopeKey),
                            KeyName = sub,
                            DisplayIcon = k.GetValue("DisplayIcon") as string ?? "",
                            InstallLocation = k.GetValue("InstallLocation") as string ?? ""
                        });
                    }
                }
                catch { }
            }
            return result.GroupBy(r => r.Name + "|" + r.Version + "|" + r.KeyName).Select(g => g.First()).OrderBy(r => r.Name).ToList();
        }

        /// <summary>
        /// Suggests an environment-variable path to the application's main executable from a copy already installed on this PC
        /// (DisplayIcon or InstallLocation), skipping uninstallers and Windows Installer stubs.
        /// </summary>
        public static string SuggestDetectionFileFromInstalled(string pattern)
        {
            if (string.IsNullOrWhiteSpace(pattern)) return "";
            foreach (var p in FindInstalled(pattern))
            {
                string iconExe = ExtractExecutablePath(p.DisplayIcon);
                if (iconExe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !MsiReader.IsHelperProgram(iconExe) && File.Exists(iconExe))
                    return GeneralizePath(iconExe);
                if (!string.IsNullOrWhiteSpace(p.InstallLocation) && Directory.Exists(p.InstallLocation))
                {
                    try
                    {
                        var mainExe = Directory.GetFiles(p.InstallLocation, "*.exe", SearchOption.TopDirectoryOnly)
                            .Where(f => !MsiReader.IsHelperProgram(f))
                            .OrderByDescending(f => new FileInfo(f).Length)
                            .FirstOrDefault();
                        if (mainExe != null) return GeneralizePath(mainExe);
                    }
                    catch { }
                }
            }
            return "";
        }

        /// <summary>Same semantics as PowerShell's -like: * and ? wildcards, `[ and `] as literal brackets.</summary>
        public static Regex WildcardToRegex(string pattern)
        {
            var sb = new StringBuilder("^");
            string p = (pattern ?? "").Replace("`[", "\u0001").Replace("`]", "\u0002");
            for (int i = 0; i < p.Length; i++)
            {
                char c = p[i];
                // A set, as in the -like operator of PowerShell: "ELAN_[0-9]*".
                int close = c == '[' ? p.IndexOf(']', i + 1) : -1;
                if (close > i + 1)
                {
                    sb.Append('[').Append(Regex.Replace(p.Substring(i + 1, close - i - 1), @"[\\\^\[]", @"\$0")).Append(']');
                    i = close;
                    continue;
                }
                switch (c)
                {
                    case '*': sb.Append(".*"); break;
                    case '?': sb.Append('.'); break;
                    case '\u0001': sb.Append("\\["); break;
                    case '\u0002': sb.Append("\\]"); break;
                    default: sb.Append(Regex.Escape(c.ToString())); break;
                }
            }
            sb.Append('$');
            return new Regex(sb.ToString(), RegexOptions.IgnoreCase);
        }

        /// <summary>Copies an analysis into package settings (company defaults already in <paramref name="s"/> are kept).</summary>
        public static void ApplyTo(PackageSettings s, InstallerInfo info)
        {
            s.InstallerPath = info.Path;
            s.InstallerType = info.Type;
            s.InstallerTechnology = KnownTechnology(info.Technology);
            s.InstallerCompanions = new List<string>(info.Companions ?? new List<string>());
            s.MsiUpgradeCode = info.UpgradeCode ?? "";
            s.MsiMajorUpgrade = info.MsiMajorUpgrade;
            s.CatalogId = info.IsCatalogExact ? info.CatalogId ?? "" : "";
            s.CatalogVersion = info.IsCatalogExact ? info.CatalogVersion ?? "" : "";
            s.AppName = info.AppName ?? "";
            s.AppVendor = info.AppVendor ?? "";
            s.AppVersion = info.AppVersion ?? "";
            s.AppArch = info.AppArch ?? "";
            s.InstallArgs = info.InstallArgs ?? "";
            s.ExtraSuccessCodes = info.SuccessCodes ?? "";
            s.MsiProductCode = info.ProductCode ?? "";
            s.UninstallPattern = info.UninstallPattern ?? "";
            s.UninstallExeArgs = info.UninstallExeArgs ?? "";
            s.ProcessesToClose = new List<string>(info.Processes ?? new List<string>());
            s.InstallBehavior = info.InstallBehavior ?? "System";
            s.DetectionMethod = info.DetectionMethod ?? "Registry";
            s.DetectionNamePattern = info.UninstallPattern ?? "";
            s.DetectionVersion = string.IsNullOrEmpty(info.DetectionVersion) ? info.AppVersion : info.DetectionVersion;
            s.DetectionCheckVersion = info.DetectionCheckVersion;
            s.DetectionFilePath = info.DetectionFilePath ?? "";
            s.Description = info.Description ?? "";
            s.Homepage = info.Homepage ?? "";
            s.PrivacyUrl = info.PrivacyUrl ?? "";
            // The database over the choice of the company (or of the batch): shared components never removed, "remove any
            // version" kept even for an application the database advises not to remove.
            ExistingVersions.FromDatabase(s, info);
        }

        /// <summary>
        /// The same for a package that had no installer yet: what was typed before choosing it stays wherever the installer
        /// and the database say nothing.
        /// </summary>
        public static void ApplyToDraft(PackageSettings draft, InstallerInfo info)
        {
            var typed = draft.Clone();
            ApplyTo(draft, info);
            string Or(string found, string before) => string.IsNullOrWhiteSpace(found) ? before ?? "" : found;
            draft.AppVendor = Or(draft.AppVendor, typed.AppVendor);
            draft.Description = Or(draft.Description, typed.Description);
            draft.Homepage = Or(draft.Homepage, typed.Homepage);
            draft.PrivacyUrl = Or(draft.PrivacyUrl, typed.PrivacyUrl);
            draft.InstallArgs = Or(draft.InstallArgs, typed.InstallArgs);
            draft.UninstallExeArgs = Or(draft.UninstallExeArgs, typed.UninstallExeArgs);
            draft.ExtraSuccessCodes = Or(draft.ExtraSuccessCodes, typed.ExtraSuccessCodes);
            foreach (var p in typed.ProcessesToClose ?? new List<string>())
                if (!draft.ProcessesToClose.Contains(p, StringComparer.OrdinalIgnoreCase)) draft.ProcessesToClose.Add(p);
        }

        /// <summary>
        /// What the script takes from the installer file itself (technology of an .exe; upgrade code, major upgrade and
        /// external cabinets of an .msi), read for a project saved before 3.1, which does not have it. What the project
        /// already says is kept. Never throws: a file that is missing or cannot be read changes nothing.
        /// </summary>
        public static void FillInstallerFacts(PackageSettings s)
        {
            try
            {
                if (s == null || string.IsNullOrWhiteSpace(s.InstallerPath) || !File.Exists(s.InstallerPath)) return;
                if (string.Equals(s.InstallerType, "MSI", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(s.MsiUpgradeCode) || !string.IsNullOrEmpty(s.InstallerTechnology)) return;
                    var msi = MsiReader.Inspect(s.InstallerPath);
                    s.InstallerTechnology = TechMsi;
                    if (msi.Properties.TryGetValue("UpgradeCode", out var upgrade)) s.MsiUpgradeCode = MsiReader.NormalizeGuid(upgrade);
                    s.MsiMajorUpgrade = msi.MajorUpgrade;
                    if (s.InstallerCompanions.Count == 0) s.InstallerCompanions = new List<string>(msi.ExternalCabinets);
                }
                else if (string.Equals(s.InstallerType, "EXE", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(s.InstallerTechnology))
                {
                    s.InstallerTechnology = KnownTechnology(InspectExeStub(s.InstallerPath, FileVersionInfo.GetVersionInfo(s.InstallerPath)).Technology);
                }
            }
            catch { }
        }

        /// <summary>The technology a package keeps: nothing for an installer nobody recognised.</summary>
        internal static string KnownTechnology(string technology) => technology is null or TechUnknown or TechVendor ? "" : technology;

        /// <summary>
        /// Replaces only the installer-specific fields of an existing project (new version of the same app),
        /// keeping every customisation: messages, actions, branding, processes and detection method.
        /// </summary>
        public static void ApplyNewVersion(PackageSettings s, InstallerInfo info)
        {
            // The new version comes in another format (an .exe became an .msi, or the reverse): the switches of the old
            // installer mean nothing to the new one (msiexec fails with 1639 on "/VERYSILENT") and the product code is stale.
            if (!string.IsNullOrEmpty(s.InstallerType) && !string.Equals(s.InstallerType, info.Type, StringComparison.OrdinalIgnoreCase))
            {
                s.InstallArgs = info.InstallArgs ?? "";
                s.UninstallExeArgs = info.UninstallExeArgs ?? "";
                s.MsiProductCode = info.ProductCode ?? "";
                if (s.DetectionMethod == "ProductCode" && string.IsNullOrEmpty(s.MsiProductCode)) s.DetectionMethod = "Registry";
            }
            s.InstallerPath = info.Path;
            s.InstallerType = info.Type;
            // What the script takes from the file itself always follows the new file.
            s.InstallerTechnology = KnownTechnology(info.Technology);
            s.InstallerCompanions = new List<string>(info.Companions ?? new List<string>());
            if (!string.IsNullOrEmpty(info.UpgradeCode)) s.MsiUpgradeCode = info.UpgradeCode;
            s.MsiMajorUpgrade = info.MsiMajorUpgrade;
            if (info.IsCatalogExact) { s.CatalogId = info.CatalogId ?? s.CatalogId; s.CatalogVersion = info.CatalogVersion ?? ""; }
            else s.CatalogVersion = "";
            string before = s.AppVersion;
            s.UninstallPattern = NameOfNewVersion(s.UninstallPattern, before, info);
            s.DetectionNamePattern = NameOfNewVersion(s.DetectionNamePattern, before, info);
            s.AppVersion = info.AppVersion ?? s.AppVersion;
            if (!string.IsNullOrEmpty(info.AppArch)) s.AppArch = info.AppArch;
            if (!string.IsNullOrEmpty(info.ProductCode)) s.MsiProductCode = info.ProductCode;
            if (string.IsNullOrWhiteSpace(s.InstallArgs)) s.InstallArgs = info.InstallArgs ?? "";
            if (string.IsNullOrWhiteSpace(s.UninstallExeArgs) && !string.IsNullOrWhiteSpace(info.UninstallExeArgs)) s.UninstallExeArgs = info.UninstallExeArgs;
            if (string.IsNullOrWhiteSpace(s.DetectionFilePath) && !string.IsNullOrWhiteSpace(info.DetectionFilePath)) s.DetectionFilePath = info.DetectionFilePath;
            if (!string.IsNullOrWhiteSpace(info.SuccessCodes)) s.ExtraSuccessCodes = info.SuccessCodes;
            s.DetectionVersion = string.IsNullOrEmpty(info.DetectionVersion) ? info.AppVersion : info.DetectionVersion;
        }

        /// <summary>
        /// The packages made until 3.1 may look for the old version by name ("HeavyLoad V4.0*") and would never find the new one:
        /// the name follows it. A number somebody wrote ("QGIS 3.44*") stays, because the wider name would also remove the
        /// versions that live side by side. Either way the person is told.
        /// </summary>
        private static string NameOfNewVersion(string pattern, string oldVersion, InstallerInfo info)
        {
            if (!Names.PatternIsOfVersion(pattern, oldVersion, info.AppVersion)) return pattern;
            bool stays = Names.PatternVersionIsWritten(pattern, oldVersion) || string.IsNullOrWhiteSpace(info.UninstallPattern);
            string told = stays ? T("Analysis_PatternOfOld", pattern.Trim(), oldVersion) : T("Analysis_PatternReplaced", pattern.Trim(), info.UninstallPattern);
            if (!info.Notes.Contains(told)) info.Notes.Insert(0, told);
            if (stays) return pattern;
            info.ReplacedPattern = pattern.Trim();
            return info.UninstallPattern;
        }
    }
}
