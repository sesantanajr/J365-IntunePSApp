using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>
/// 3.0.10: Core accuracy overhaul across installation, uninstallation, detection, installer inspection, catalog switch
/// synthesis, validation, CLI (--analyze and --build flags), Intune diagnostics, and 335+ verified curated applications.
/// </summary>
public class Release3010Tests
{
    private static string RunPowerShell(string code)
    {
        string file = Path.Combine(Path.GetTempPath(), "j365-3010-" + Guid.NewGuid().ToString("N") + ".ps1");
        File.WriteAllText(file, code, new UTF8Encoding(true));
        try
        {
            var run = ToolsService.RunPowerShell(ToolsService.PowerShellStartInfo($"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{file}\""), 60000);
            Assert.False(run.TimedOut);
            return (run.Output ?? "").Trim();
        }
        finally { File.Delete(file); }
    }

    // ------------------------------------------------------------------ 1. VersionUtil & PowerShell version comparisons

    [Theory]
    [InlineData("2, 5, 1, 0", "2.5.1", 0)]
    [InlineData("2, 5, 1, 0", "2.5.0", 1)]
    [InlineData("1.2.3+20261206.sha123", "1.2.3", 0)]
    [InlineData("1.2.3-rc1+build99", "1.2.3", -1)]
    [InlineData("21.0.5_11", "21.0.5_9", 1)]
    [InlineData("1.0-rc10", "1.0-rc2", 1)]
    [InlineData("1.0-beta2", "1.0-alpha10", 1)]
    [InlineData("v4.2.0", "4.2.0.0", 0)]
    public void VersionUtil_handles_comma_Win32_versions_SemVer_build_metadata_Java_underscores_and_natural_prereleases(string a, string b, int expectedSign)
    {
        Assert.Equal(expectedSign, Math.Sign(VersionUtil.Compare(a, b)));
        Assert.Equal(-expectedSign, Math.Sign(VersionUtil.Compare(b, a)));
    }

    [Theory]
    [InlineData("2, 5, 1, 0", "2.5.1", true)]
    [InlineData("2, 5, 0, 0", "2.5.1", false)]
    [InlineData("1.2.3+20261206", "1.2.3", true)]
    [InlineData("1.2.3-rc1+2026", "1.2.3", false)]
    [InlineData("21.0.5_11", "21.0.5_9", true)]
    [InlineData("21.0.5_9", "21.0.5_11", false)]
    [InlineData("1.0-rc10", "1.0-rc2", true)]
    [InlineData("1.0-rc2", "1.0-rc10", false)]
    public void Detection_TestVersionOk_and_Deploy_TestNewerVersion_agree_with_VersionUtil_in_PowerShell(string installed, string minimum, bool meetsMinimum)
    {
        var s = Fakes.Settings();
        s.AppVersion = minimum;
        s.DetectionVersion = minimum;

        string det = ScriptGenerator.DetectionScript(s);
        Ps.AssertParses(det);
        Assert.True(Ps.IsAscii(det));

        string deploy = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Ps.AssertParses(deploy);

        string publish = PackageBuilder.EmbeddedText("Publish-ToIntune.ps1");
        Ps.AssertParses(publish);
        Assert.True(Ps.IsAscii(publish));

        if (!OperatingSystem.IsWindows()) return;

        int detStart = det.IndexOf("function Test-VersionOk", StringComparison.Ordinal);
        int detEnd = det.IndexOf("function Test-PackageMark", detStart, StringComparison.Ordinal);
        string detFn = det.Substring(detStart, detEnd - detStart);
        Assert.Equal(meetsMinimum ? "True" : "False", RunPowerShell($"$CheckVersion = $true\r\n$MinimumVersion = '{minimum}'\r\n" + detFn + $"\r\nTest-VersionOk -Installed '{installed}'"));

        int depStart = deploy.IndexOf("    function Test-J365NewerVersion", StringComparison.Ordinal);
        int depEnd = deploy.IndexOf("    $keptApps", depStart, StringComparison.Ordinal);
        string depFn = deploy.Substring(depStart, depEnd - depStart);
        bool strictlyNewer = VersionUtil.Compare(installed, minimum) > 0;
        Assert.Equal(strictlyNewer ? "True" : "False", RunPowerShell(depFn + $"\r\nTest-J365NewerVersion -Installed '{installed}' -Package '{minimum}'"));
    }

    // ------------------------------------------------------------------ 2. InstallerAnalyzer & MsiReader

    [Fact]
    public void InstallerAnalyzer_detects_Electron_NSIS_scope_InstallScript_BitRock_Qt_and_7z_SFX_headers()
    {
        using var tmp = new TempFolder();

        // Electron Builder NSIS with /allusers -> System context + /S /allusers
        string electronMachine = tmp.File("CursorSetup-x64.exe", "MZ" + new string('A', 2048) + "Nullsoft.NSIS.exehead --updated electron-builder /allusers /currentuser");
        var em = InstallerAnalyzer.Analyze(electronMachine);
        Assert.Equal("NSIS", em.Technology);
        Assert.Equal("System", em.InstallBehavior);
        Assert.Equal("/S /allusers", em.InstallArgs);
        Assert.Equal("/S", em.UninstallExeArgs);

        // Per-user-only Electron Builder NSIS -> User context + /S /currentuser
        string electronUser = tmp.File("UserAppSetup.exe", "MZ" + new string('A', 2048) + "Nullsoft.NSIS.exehead --updated onlyCurrentUser /currentuser");
        var eu = InstallerAnalyzer.Analyze(electronUser);
        Assert.Equal("NSIS", eu.Technology);
        Assert.Equal("User", eu.InstallBehavior);
        Assert.Equal("/S /currentuser", eu.InstallArgs);

        // InstallShield MSI wrapper vs pure InstallScript setup
        string isMsi = tmp.File("VendorMsiSetup.exe", "MZ" + new string('B', 2048) + "InstallShield ISSetupPrerequisites /v\"/qn\"");
        var im = InstallerAnalyzer.Analyze(isMsi);
        Assert.Equal("InstallShield", im.Technology);
        Assert.Equal("/s /v\"/qn REBOOT=ReallySuppress\"", im.InstallArgs);

        string isScript = tmp.File("LegacyInstallScript.exe", "MZ" + new string('B', 2048) + "InstallShield setup.inx InstallScript");
        var iss = InstallerAnalyzer.Analyze(isScript);
        Assert.Equal("InstallShield (InstallScript)", iss.Technology);
        Assert.Equal("", iss.InstallArgs);
        Assert.Contains(iss.Notes, n => n.Contains("setup.iss", StringComparison.OrdinalIgnoreCase));

        // BitRock InstallBuilder
        string bitrock = tmp.File("postgresql-17-windows-x64.exe", "MZ" + new string('C', 2048) + "BitRock InstallBuilder --unattendedmodeui");
        var br = InstallerAnalyzer.Analyze(bitrock);
        Assert.Equal("BitRock InstallBuilder", br.Technology);
        Assert.Equal("--mode unattended --unattendedmodeui none", br.InstallArgs);
        Assert.Equal("--mode unattended --unattendedmodeui none", br.UninstallExeArgs);

        // 7-Zip SFX with Adobe Reader header vs generic SFX RunProgram
        string adobeSfx = tmp.File("AcroRdrDC.exe", "MZ" + new string('D', 1024) + ";!@Install@!UTF-8!\r\nTitle=\"Adobe Acrobat\"\r\nExecuteFile=\"setup.exe\"\r\n;!@InstallEnd@!7z\xBC\xAF\x27\x1C");
        var ad = InstallerAnalyzer.Analyze(adobeSfx);
        Assert.Equal("7-Zip SFX", ad.Technology);
        Assert.Contains("-sfx_nu /sAll /rs", ad.InstallArgs);

        string customSfx = tmp.File("WrapperSfx.exe", "MZ" + new string('E', 1024) + ";!@Install@!UTF-8!\r\nRunProgram=\"deploy.exe /quiet\"\r\n;!@InstallEnd@!");
        var cs = InstallerAnalyzer.Analyze(customSfx);
        Assert.Equal("7-Zip SFX", cs.Technology);
        Assert.Contains(cs.Notes, n => n.Contains("deploy.exe /quiet"));
    }

    [Fact]
    public void MsiReader_resolves_standard_Directory_trees_into_portable_environment_paths()
    {
        var dirs = new Dictionary<string, (string Parent, string DefaultDir)>(StringComparer.OrdinalIgnoreCase)
        {
            ["TARGETDIR"] = ("", "SourceDir"),
            ["ProgramFiles64Folder"] = ("TARGETDIR", "."),
            ["VendorDir"] = ("ProgramFiles64Folder", "CONTOS~1|Contoso Corp:SourceVendor"),
            ["INSTALLFOLDER"] = ("VendorDir", "APPDIR~1|Contoso Studio:."),
            ["LocalAppDataFolder"] = ("TARGETDIR", "."),
            ["PerUserDir"] = ("LocalAppDataFolder", "Programs")
        };

        Assert.Equal(@"%ProgramFiles%\Contoso Corp\Contoso Studio\StudioApp.exe",
            MsiReader.ResolveInstallPath(dirs, "INSTALLFOLDER", "STUDIO~1.EXE|StudioApp.exe"));
        Assert.Equal(@"%LocalAppData%\Programs\helper.exe",
            MsiReader.ResolveInstallPath(dirs, "PerUserDir", "helper.exe"));
        Assert.Equal("", MsiReader.ResolveInstallPath(dirs, "UNKNOWN_ROOT", "app.exe"));
        Assert.Equal("Contoso Corp", MsiReader.TargetDirectoryName("CONTOS~1|Contoso Corp:SourceVendor"));
        Assert.Equal("", MsiReader.TargetDirectoryName(".:SourceDir"));
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\7-Zip\\7zFM.exe\",0", @"C:\Program Files\7-Zip\7zFM.exe")]
    [InlineData("C:\\Program Files (x86)\\App\\app.exe /uninstall", @"C:\Program Files (x86)\App\app.exe")]
    [InlineData("@C:\\Windows\\System32\\shell32.dll,-1", @"C:\Windows\System32\shell32.dll")]
    public void ExtractExecutablePath_parses_DisplayIcon_and_UninstallString_values(string raw, string expected)
        => Assert.Equal(expected, InstallerAnalyzer.ExtractExecutablePath(raw));

    // ------------------------------------------------------------------ 3. CatalogService switch synthesis

    [Fact]
    public void CatalogService_synthesizes_switches_from_NestedType_SilentWithProgress_and_strips_pasted_msiexec()
    {
        // EXE installer that wraps an Inno Setup nested installer and only declares SilentWithProgress
        var nestedInno = new CatalogInstaller { Type = "exe", NestedType = "inno", Scope = "machine" };
        Assert.Equal("/SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /ALLUSERS", CatalogService.SilentArgsFor(nestedInno));
        Assert.Equal("/VERYSILENT /SUPPRESSMSGBOXES /NORESTART", CatalogService.UninstallArgsFor(nestedInno));
        Assert.Equal("Inno Setup", CatalogService.TechnologyFor(nestedInno));

        var swpOnly = new CatalogInstaller { Type = "exe", Silent = "", SilentWithProgress = "/passive /norestart" };
        Assert.Equal("/passive /norestart", CatalogService.SilentArgsFor(swpOnly));

        // WiX Burn uninstallation switch
        var burn = new CatalogInstaller { Type = "burn" };
        Assert.Equal("/uninstall /quiet /norestart", CatalogService.UninstallArgsFor(burn));

        // MSI manifest with pasted msiexec /i foo.msi or silent flags
        var msi = new CatalogInstaller { Type = "msi", Silent = "msiexec.exe /i \"vendor.msi\" /qn /norestart ALLUSERS=1 TRANSFORMS=\"corp.mst\"", Custom = "/L*v install.log" };
        Assert.Equal("ALLUSERS=1 TRANSFORMS=\"corp.mst\"", CatalogService.SilentArgsFor(msi));
    }

    // ------------------------------------------------------------------ 4. ScriptGenerator (.mst transforms, hidden MSI, Electron scope, detection fallback)

    [Fact]
    public void ScriptGenerator_resolves_relative_MSI_transforms_and_preserves_remaining_properties()
    {
        var (msts, rest) = ScriptGenerator.SplitMsiTransforms("ALLUSERS=1 TRANSFORMS=\"corp.mst;region.mst\" REBOOT=ReallySuppress");
        Assert.Equal(new[] { "corp.mst", "region.mst" }, msts);
        Assert.Equal("ALLUSERS=1 REBOOT=ReallySuppress", rest);

        // Embedded transform (:1046.mst) stays untouched in AdditionalArgumentList
        var (embedded, embRest) = ScriptGenerator.SplitMsiTransforms("TRANSFORMS=:1046.mst ALLUSERS=1");
        Assert.Empty(embedded);
        Assert.Equal("TRANSFORMS=:1046.mst ALLUSERS=1", embRest);

        var s = Fakes.Settings("MSI");
        s.InstallArgs = "TRANSFORMS=\"corp.mst\" ALLUSERS=1";
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "vendor.msi");
        Ps.AssertParses(script);
        Assert.Contains("-Transforms @(", script);
        Assert.Contains("$adtSession.DirSupportFiles -ChildPath 'corp.mst'", script);
        Assert.Contains("-AdditionalArgumentList 'ALLUSERS=1'", script);
    }

    [Fact]
    public void RemovalHelpers_handle_hidden_MSI_entries_Electron_allusers_scope_BitRock_and_User_HKLM_filtering()
    {
        using var tmp = new TempFolder();
        string electronUninst = tmp.File("UninstallApp.exe", "MZ" + new string('X', 4096) + "Nullsoft.NSIS.exehead");
        string bitrockUninst = tmp.File("uninstall-pg.exe", "MZ" + new string('Y', 4096) + "BitRock InstallBuilder --unattendedmodeui");

        var s = Fakes.Settings();
        s.UninstallExeArgs = "";
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Ps.AssertParses(script);

        var userPkg = Fakes.Settings();
        userPkg.InstallBehavior = "User";
        string userScript = ScriptGenerator.DeployScript(Fakes.Template, userPkg, "setup.exe");
        Ps.AssertParses(userScript);
        Assert.Contains("HKEY_LOCAL_MACHINE|HKLM:", userScript);

        if (!OperatingSystem.IsWindows()) return;

        int start = script.IndexOf("function Get-J365InstalledCopies", StringComparison.Ordinal);
        int end = script.IndexOf("function Install-ADTDeployment", StringComparison.Ordinal);
        string helpers = script.Substring(start, end - start).Replace($"AddSeconds({ScriptGenerator.RemovalWaitSeconds})", "AddSeconds(0)");

        string testHarness = @"$ErrorActionPreference = 'Stop'
$script:calls = New-Object System.Collections.ArrayList
function Uninstall-ADTApplication { param($InstalledApplication, $ArgumentList, [switch]$WaitForChildProcesses) $null = $script:calls.Add(""EXE|$($InstalledApplication.DisplayName)|$($ArgumentList -join ' ')"") }
function Start-Process { param($FilePath, $ArgumentList, [switch]$Wait, [switch]$PassThru, [switch]$NoNewWindow) $null = $script:calls.Add(""MSI|$ArgumentList""); [pscustomobject]@{ ExitCode = 0 } }
function Write-ADTLogEntry { param($Message, $Severity) }
" + helpers + $@"
$hiddenMsi = [pscustomobject]@{{ DisplayName = 'Hidden MSI'; DisplayVersion = '1.0'; WindowsInstaller = $false; UninstallString = 'MsiExec.exe /I{{11111111-2222-3333-4444-555555555555}}'; QuietUninstallString = ''; PSChildName = 'CustomKey'; UninstallStringFilePath = '' }}
$electronMachine = [pscustomobject]@{{ DisplayName = 'Cursor'; DisplayVersion = '1.0'; WindowsInstaller = $false; UninstallString = '""{electronUninst}"" /allusers'; QuietUninstallString = ''; PSChildName = 'cursor'; UninstallStringFilePath = '{electronUninst}' }}
$bitrockApp = [pscustomobject]@{{ DisplayName = 'PostgreSQL 17'; DisplayVersion = '17.2'; WindowsInstaller = $false; UninstallString = '""{bitrockUninst}""'; QuietUninstallString = ''; PSChildName = 'pg17'; UninstallStringFilePath = '{bitrockUninst}' }}
Remove-J365InstalledCopy -Application $hiddenMsi
Remove-J365InstalledCopy -Application $electronMachine
Remove-J365InstalledCopy -Application $bitrockApp
$script:calls -join ';'";

        string output = RunPowerShell(testHarness);
        Assert.Equal("MSI|/x {11111111-2222-3333-4444-555555555555} /qn REBOOT=ReallySuppress;EXE|Cursor|/allusers /S;EXE|PostgreSQL 17|--mode unattended --unattendedmodeui none", output);
    }

    [Fact]
    public void DetectionScript_rescues_blank_DisplayVersion_via_DisplayIcon_and_FilePath()
    {
        foreach (var method in new[] { "Registry", "ProductCode", "RegistryAndFile", "File" })
        {
            var s = Fakes.Settings();
            s.DetectionMethod = method;
            s.MsiProductCode = "{11111111-2222-3333-4444-555555555555}";
            s.DetectionFilePath = @"%ProgramFiles%\Contoso\app.exe";
            string det = ScriptGenerator.DetectionScript(s);
            Ps.AssertParses(det);
            Assert.True(Ps.IsAscii(det));
            Assert.Contains("function Get-J365FileVersion", det);
            if (method != "File") Assert.Contains("Get-J365IconVersion", det);
        }
    }

    // ------------------------------------------------------------------ 5. PackageBuilder.Validate & IntuneAppStatus

    [Fact]
    public void Validate_catches_pasted_msiexec_missing_transforms_exe_name_in_args_and_ProgramFiles_arch_mismatch()
    {
        using var tmp = new TempFolder();

        // MSI with pasted msiexec /i and missing .mst transform
        var msi = Fakes.Settings("MSI");
        msi.InstallerPath = tmp.File(@"in\app.msi", "x");
        msi.InstallArgs = "msiexec /i app.msi /qn";
        Assert.Contains(Loc.T("Val_MsiFullCommand"), PackageBuilder.Validate(msi).Errors);

        msi.InstallArgs = "TRANSFORMS=\"missing.mst\" ALLUSERS=1";
        Assert.Contains(Loc.T("Val_MsiTransformMissing", "missing.mst"), PackageBuilder.Validate(msi).Errors);

        // Once missing.mst is added to ExtraFiles, validation succeeds!
        msi.ExtraFiles.Add(tmp.File(@"extra\missing.mst", "mst"));
        Assert.True(PackageBuilder.Validate(msi).IsValid, string.Join("; ", PackageBuilder.Validate(msi).Errors));

        // EXE repeating its own filename in InstallArgs -> warning
        var exe = Fakes.Settings("EXE");
        exe.InstallerPath = tmp.File(@"in\ContosoSetup.exe", "x");
        exe.InstallArgs = "ContosoSetup.exe /S";
        Assert.Contains(Loc.T("Val_Warn_ExeNameInArgs", "ContosoSetup.exe"), PackageBuilder.Validate(exe).Warnings);

        // x86 vs %ProgramFiles% and x64 vs %ProgramFiles(x86)% warnings
        exe.InstallArgs = "/S";
        exe.DetectionMethod = "File";
        exe.AppArch = "x86";
        exe.DetectionFilePath = @"%ProgramFiles%\Contoso\app.exe";
        Assert.Contains(Loc.T("Val_Warn_DetX86ProgramFiles"), PackageBuilder.Validate(exe).Warnings);

        exe.AppArch = "x64";
        exe.DetectionFilePath = @"%ProgramFiles(x86)%\Contoso\app.exe";
        Assert.Contains(Loc.T("Val_Warn_DetX64ProgramFilesX86"), PackageBuilder.Validate(exe).Warnings);

        // Invalid wildcard in ProductCode detection
        exe.DetectionMethod = "ProductCode";
        exe.MsiProductCode = "Contoso*";
        Assert.Contains(Loc.T("Val_DetCodeInvalid", "Contoso*"), PackageBuilder.Validate(exe).Errors);
    }

    [Theory]
    [InlineData("0x87D30065", "AppStatus_Err87D30065")]
    [InlineData("0x80070641", "AppStatus_Err1601")]
    [InlineData("1601", "AppStatus_Err1601")]
    [InlineData("0x80070658", "AppStatus_Err1624")]
    [InlineData("1624", "AppStatus_Err1624")]
    [InlineData("0x80070659", "AppStatus_Err1625")]
    [InlineData("0x80070667", "AppStatus_Err1639")]
    [InlineData("1639", "AppStatus_Err1639")]
    public void IntuneAppStatus_explains_additional_MSI_and_IME_staging_codes(string code, string key)
        => Assert.Equal(Loc.T(key), IntuneAppStatus.ErrorHint(IntuneAppStatus.HexCode(code)));

    // ------------------------------------------------------------------ 6. CLI --analyze & Curated catalog >= 330

    [Fact]
    public void Cli_documents_analyze_and_curated_database_exceeds_330_verified_entries()
    {
        string appCs = File.ReadAllText(Path.Combine(Repo.Root, "src", "IntunePSApp", "App.xaml.cs"));
        Assert.Contains("\"--analyze\"", appCs);
        foreach (var code in new[] { Loc.EnglishCode, Loc.PortugueseCode })
            Lang.With(code, () => Assert.Contains("--analyze <", Loc.Instance["Cli_Help"]));

        using var s = typeof(CatalogService).Assembly.GetManifestResourceStream("curated.json");
        Assert.NotNull(s);
        var curated = JsonSerializer.Deserialize<CuratedFile>(s, Json.Options);
        Assert.NotNull(curated?.Apps);
        Assert.True(curated.Apps.Count >= 330, $"Expected 330+ curated apps, got {curated.Apps.Count}");
        Assert.Contains("PostgreSQL.PostgreSQL.17", curated.Apps.Keys);
        Assert.Contains("Anysphere.Cursor", curated.Apps.Keys);
        Assert.Contains("GrafanaLabs.Alloy", curated.Apps.Keys);
        Assert.Contains("DigitalScholar.Zotero", curated.Apps.Keys);
    }
}
