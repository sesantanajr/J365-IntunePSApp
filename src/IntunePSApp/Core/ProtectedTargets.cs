using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// What no package may delete. A "delete" action runs as SYSTEM on every device the package reaches, so a path cut short
    /// by a typo is refused when it names what holds every application (a drive, Windows, Program Files, the profiles,
    /// HKLM\SOFTWARE). The folder, the files or the key of one application are never in these lists.
    /// </summary>
    public static class ProtectedTargets
    {
        // The variables a path may start with, as the folders they stand for (any profile: the user "?").
        private static readonly (string Name, string Folder)[] Variables =
        {
            ("SystemDrive", "C:"), ("HOMEDRIVE%%HOMEPATH", @"C:\Users\?"), ("HOMEDRIVE", "C:"), ("SystemRoot", @"C:\Windows"), ("windir", @"C:\Windows"),
            ("ProgramFiles", @"C:\Program Files"), ("ProgramW6432", @"C:\Program Files"), ("ProgramFiles(x86)", @"C:\Program Files (x86)"),
            ("CommonProgramFiles", @"C:\Program Files\Common Files"), ("CommonProgramW6432", @"C:\Program Files\Common Files"),
            ("CommonProgramFiles(x86)", @"C:\Program Files (x86)\Common Files"),
            ("ProgramData", @"C:\ProgramData"), ("ALLUSERSPROFILE", @"C:\ProgramData"), ("PUBLIC", @"C:\Users\Public"),
            ("TEMP", @"C:\Windows\Temp"), ("TMP", @"C:\Windows\Temp"),
            ("USERPROFILE", @"C:\Users\?"), ("APPDATA", @"C:\Users\?\AppData\Roaming"), ("LOCALAPPDATA", @"C:\Users\?\AppData\Local"),
        };

        private static readonly Regex Folders = Any(
            @"[A-Z]:",
            @"[A-Z]:\\(Recovery|Boot|System Volume Information)",
            @"[A-Z]:\\Windows",
            @"[A-Z]:\\Windows\\(System32|SysWOW64|SysArm32|WinSxS|Installer|Fonts|INF|assembly|servicing|SystemApps|SystemResources|Boot|PolicyDefinitions)",
            @"[A-Z]:\\Windows\\System32\\(drivers|config|DriverStore|Tasks|wbem|WindowsPowerShell|spool|spool\\drivers|catroot2?|GroupPolicy)",
            @"[A-Z]:\\Windows\\Microsoft\.NET(\\Framework(64)?)?",
            @"[A-Z]:\\Program Files( \(x86\))?",
            @"[A-Z]:\\Program Files( \(x86\))?\\(Common Files|WindowsApps|ModifiableWindowsApps|Windows Defender|Windows Defender Advanced Threat Protection|Microsoft Intune Management Extension)",
            @"[A-Z]:\\Program Files( \(x86\))?\\WindowsPowerShell(\\(Modules|Scripts))?",
            @"[A-Z]:\\ProgramData",
            @"[A-Z]:\\ProgramData\\Package Cache",
            @"[A-Z]:\\ProgramData\\Microsoft",
            @"[A-Z]:\\ProgramData\\Microsoft\\(Windows|IntuneManagementExtension)",
            @"[A-Z]:\\ProgramData\\Microsoft\\Windows\\Start Menu(\\Programs)?",
            @"[A-Z]:\\Users",
            @"[A-Z]:\\Users\\[^\\]+",
            @"[A-Z]:\\Users\\(?!Public\\)[^\\]+\\(AppData|Desktop|Documents|Downloads|Pictures|Music|Videos|OneDrive[^\\]*)",
            @"[A-Z]:\\Users\\[^\\]+\\AppData\\(Local|LocalLow|Roaming)",
            @"[A-Z]:\\Users\\[^\\]+\\AppData\\(Local|Roaming)\\Microsoft",
            @"[A-Z]:\\Users\\[^\\]+\\AppData\\Local\\(Programs|Packages)");

        // Without "WOW6432Node", which is taken out of the key first.
        private static readonly Regex Keys = Any(
            @"HK(LM|CU|CR|U):",
            @"HK(LM|CU):\\[^\\]+",
            @"HK(LM|CU):\\SOFTWARE\\(Microsoft|Classes|Policies|Clients|RegisteredApplications)",
            @"HK(LM|CU):\\SOFTWARE\\Policies\\Microsoft",
            @"HK(LM|CU):\\SOFTWARE\\Microsoft\\(Enrollments|PolicyManager|IntuneManagementExtension|SystemCertificates|Cryptography|Windows Defender|Active Setup(\\Installed Components)?)",
            @"HK(LM|CU):\\SOFTWARE\\(Policies\\)?Microsoft\\Windows( NT)?",
            @"HK(LM|CU):\\SOFTWARE\\Microsoft\\Windows( NT)?\\CurrentVersion",
            @"HK(LM|CU):\\SOFTWARE\\Microsoft\\Windows( NT)?\\CurrentVersion\\(Uninstall|Run|RunOnce|App Paths|Explorer|Policies|Installer|Fonts|Winlogon|ProfileList|Image File Execution Options|Component Based Servicing|Shell Extensions|Authentication|Internet Settings|SideBySide|SharedDLLs|Svchost|Windows|Schedule|WINEVT)",
            @"HK(LM|CU):\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Explorer\\(Shell Folders|User Shell Folders|Advanced|FileExts|FolderDescriptions|ShellIconOverlayIdentifiers|Browser Helper Objects|MyComputer|Desktop)",
            @"HKLM:\\SYSTEM\\(CurrentControlSet|ControlSet\d+)",
            @"HKLM:\\SYSTEM\\(CurrentControlSet|ControlSet\d+)\\(Services|Enum|Hardware Profiles|Policies)",
            // What is directly under Control belongs to Windows, and so do the lists inside these keys.
            @"HKLM:\\SYSTEM\\(CurrentControlSet|ControlSet\d+)\\Control(\\[^\\]+)?",
            @"HKLM:\\SYSTEM\\(CurrentControlSet|ControlSet\d+)\\Control\\(Session Manager|Lsa|Class|Print|SafeBoot|Terminal Server)\\[^\\]+",
            @"HKLM:\\SYSTEM\\(CurrentControlSet|ControlSet\d+)\\Services\\EventLog(\\(Application|System|Security))?",
            @"HKU:\\[^\\]+(\\Software)?",
            @"(HKCR:|HK(LM|CU):\\SOFTWARE\\Classes)\\(\*|CLSID|Interface|TypeLib|AppID|Applications|Directory|Drive|Folder|AllFilesystemObjects|Installer|\.exe|exefile|\.lnk|lnkfile)");

        private static Regex Any(params string[] patterns) => new Regex("^(" + string.Join("|", patterns) + ")$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>True for a folder every application uses, everything inside it ("\*"), or a pattern in it that names nothing ("*.dll").</summary>
        public static bool IsFolder(string path)
        {
            string full = Canonical(path);
            if (full == null) return false;
            if (Folders.IsMatch(full)) return true;
            int cut = full.LastIndexOf('\\');
            if (cut < 0) return false;
            string name = full.Substring(cut + 1);
            return name.IndexOfAny(new[] { '*', '?' }) >= 0 && Names.PatternLetters(Path.GetFileNameWithoutExtension(name)) < 3 && IsFolder(full.Substring(0, cut));
        }

        /// <summary>True for a registry key that holds the settings of Windows or of every application. The key is written "HKLM:\...".</summary>
        public static bool IsRegistryKey(string key)
        {
            key = Regex.Replace((key ?? "").Trim(), @"\\+", @"\").TrimEnd('\\');
            key = Regex.Replace(key, @"\\WOW6432Node(?=\\|$)", "", RegexOptions.IgnoreCase);
            return Keys.IsMatch(key);
        }

        /// <summary>The folder a path names, written in one way; null when it does not start with a drive.</summary>
        private static string Canonical(string path)
        {
            string p = (path ?? "").Trim().Trim('"').Trim().Replace('/', '\\');
            if (p.StartsWith(@"\\?\", StringComparison.Ordinal)) p = p.Substring(4);
            foreach (var (name, folder) in Variables)
                if (p.StartsWith("%" + name + "%", StringComparison.OrdinalIgnoreCase)) { p = folder + p.Substring(name.Length + 2); break; }
            if (!Regex.IsMatch(p, @"^[A-Za-z]:(\\|$)")) return null;
            p = Regex.Replace(p, @"(?<=\\)PROGRA~1(?=\\|$)", "Program Files", RegexOptions.IgnoreCase);
            p = Regex.Replace(p, @"(?<=\\)PROGRA~2(?=\\|$)", "Program Files (x86)", RegexOptions.IgnoreCase);
            try { if (p.Length > 2) p = Path.GetFullPath(p); }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is NotSupportedException) { return null; }
            // Everything inside a folder is the folder.
            return Regex.Replace(p, @"(\\+\*(\.\*)?)+$", "").TrimEnd('\\');
        }
    }
}
