using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>
/// 3.1.0: the package knows more about what it installs and removes. The setup technology is read from the structure
/// of the file; an MSI tells its upgrade family, its external cabinets and its launch conditions; the removal reaches the
/// copies installed for one user, the MSI entries the toolkit skips and the entries a broken uninstallation left behind;
/// the installation asks the setup for a log of its own and updates an MSI that keeps its product code; the detection by
/// product code accepts a newer version of the same product.
/// </summary>
public class Release310Tests
{
    private static string RunPowerShell(string code)
    {
        string file = Path.Combine(Path.GetTempPath(), "j365-310-" + Guid.NewGuid().ToString("N") + ".ps1");
        File.WriteAllText(file, code, new UTF8Encoding(true));
        try
        {
            var run = ToolsService.RunPowerShell(ToolsService.PowerShellStartInfo($"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{file}\""), 120000);
            Assert.False(run.TimedOut);
            return (run.Output ?? "").Trim();
        }
        finally { File.Delete(file); }
    }

    /// <summary>A PowerShell literal.</summary>
    private static string Q(string text) => "'" + (text ?? "").Replace("'", "''") + "'";

    /// <summary>Everything the script defines before its installation: the removal of installed copies and what 3.1 added to it.</summary>
    private static string Helpers(string script)
    {
        int start = script.IndexOf("## MARK: Removal of installed copies", StringComparison.Ordinal);
        int end = script.IndexOf("function Install-ADTDeployment", StringComparison.Ordinal);
        Assert.True(start > 0 && end > start, "The removal functions come before the installation.");
        return script.Substring(start, end - start).Replace($"AddSeconds({ScriptGenerator.RemovalWaitSeconds})", "AddSeconds(0)");
    }

    private static string Block(string script, string from, string to)
    {
        int start = script.IndexOf(from, StringComparison.Ordinal);
        Assert.True(start > 0, "Block not found: " + from);
        int end = script.IndexOf(to, start, StringComparison.Ordinal);
        Assert.True(end > start, "End of block not found: " + to);
        return script.Substring(start, end - start);
    }

    /// <summary>Stand-ins of the toolkit: what is "installed", commands that record how they were called, the log, the session.</summary>
    private const string FakeToolkit = """
$ErrorActionPreference = 'Stop'
if (-not $env:SystemRoot) { $env:SystemRoot = [System.IO.Path]::GetTempPath() }
$script:calls = New-Object System.Collections.ArrayList
$script:log = New-Object System.Collections.ArrayList
$script:installed = @()
$script:exitCode = 0
function Get-ADTApplication
{
    param($Name, $NameMatch, $ProductCode, $ApplicationType)
    if ($ProductCode) { @($script:installed | Where-Object { $_.ProductCode -and ([System.Guid]$_.ProductCode -eq [System.Guid]$ProductCode) }) }
    elseif ($null -eq $Name) { @($script:installed) }
    else { @($script:installed | Where-Object { $_.DisplayName -like $Name }) }
}
function Uninstall-ADTApplication
{
    param($InstalledApplication, $ArgumentList, [switch]$WaitForChildProcesses)
    $null = $script:calls.Add("UNINSTALL|$($InstalledApplication.DisplayName)|$($ArgumentList -join ' ')")
    if ($InstalledApplication.PSObject.Properties['Fails'] -and $InstalledApplication.Fails) { $script:exitCode = 1603; throw 'The uninstaller returned 1603.' }
    if (-not ($InstalledApplication.PSObject.Properties['Stays'] -and $InstalledApplication.Stays)) { $script:installed = @($script:installed | Where-Object { $_.DisplayName -ne $InstalledApplication.DisplayName }) }
}
function Write-ADTLogEntry { param($Message, $Severity) $null = $script:log.Add([System.String]$Message) }
function Test-ADTMutexAvailability { param($MutexName, $MutexWaitTime) $true }
function Close-ADTSession { param($ExitCode) $script:exitCode = $ExitCode; throw ('EXIT ' + $ExitCode) }
$adtSession = New-Object psobject -Property @{ InstallPhase = ''; DeploymentType = 'Install'; DirFiles = 'Files'; DirSupportFiles = 'SupportFiles'; LogPath = 'Logs'; InstallName = 'Contoso_App_1.2.3' }
$adtSession | Add-Member -MemberType ScriptMethod -Name GetExitCode -Value { $script:exitCode }
$adtSession | Add-Member -MemberType ScriptMethod -Name SetExitCode -Value { param($code) $script:exitCode = $code }

""";

    // ------------------------------------------------------------------ 1. the technology, from the structure of the file

    /// <summary>
    /// A minimal PE file: the DOS and PE headers, a section table with the given names (512 bytes of data each, the text
    /// written in the first one), and what follows the last section (the overlay, where a setup keeps its payload).
    /// </summary>
    private static byte[] Pe(string[] sections, string imageText = "", byte[] overlay = null)
    {
        const int headers = 0x400, raw = 0x200, pe = 0x80;
        var data = new byte[headers + sections.Length * raw];
        data[0] = (byte)'M'; data[1] = (byte)'Z';
        BitConverter.GetBytes(pe).CopyTo(data, 0x3C);
        data[pe] = (byte)'P'; data[pe + 1] = (byte)'E';
        BitConverter.GetBytes((ushort)0x8664).CopyTo(data, pe + 4);
        BitConverter.GetBytes((ushort)sections.Length).CopyTo(data, pe + 6);
        int table = pe + 24;   // no optional header
        for (int i = 0; i < sections.Length; i++)
        {
            int row = table + i * 40;
            Encoding.ASCII.GetBytes(sections[i]).CopyTo(data, row);
            BitConverter.GetBytes((uint)raw).CopyTo(data, row + 16);
            BitConverter.GetBytes((uint)(headers + i * raw)).CopyTo(data, row + 20);
        }
        Encoding.ASCII.GetBytes(imageText ?? "").CopyTo(data, headers + 16);
        return overlay == null ? data : data.Concat(overlay).ToArray();
    }

    private static byte[] Bytes(params object[] parts)
    {
        var all = new List<byte>();
        foreach (var part in parts)
        {
            if (part is byte[] b) all.AddRange(b);
            else if (part is string text) all.AddRange(Encoding.ASCII.GetBytes(text));
            else throw new ArgumentException(part?.GetType().Name);
        }
        return all.ToArray();
    }

    private static readonly byte[] NsisHeader = { 0, 0, 0, 0, 0xEF, 0xBE, 0xAD, 0xDE, (byte)'N', (byte)'u', (byte)'l', (byte)'l', (byte)'s', (byte)'o', (byte)'f', (byte)'t', (byte)'I', (byte)'n', (byte)'s', (byte)'t' };
    private static readonly byte[] SevenZip = { (byte)'7', (byte)'z', 0xBC, 0xAF, 0x27, 0x1C, 0, 4 };
    private static readonly byte[] Rar = { (byte)'R', (byte)'a', (byte)'r', (byte)'!', 0x1A, 0x07, 0x01, 0 };

    private static InstallerAnalyzer.ExeStubDetails Inspect(byte[] file)
    {
        using var tmp = new TempFolder();
        string path = Path.Combine(tmp.Path, "setup.exe");
        File.WriteAllBytes(path, file);
        return InstallerAnalyzer.InspectExeStub(path, null);
    }

    [Fact]
    public void The_layout_of_a_PE_file_gives_its_sections_and_where_its_overlay_starts()
    {
        byte[] file = Pe(new[] { ".text", ".rsrc", ".wixburn" }, overlay: new byte[100]);
        var layout = PeInspector.Read(file, file.Length, file.Length);
        Assert.True(layout.IsPe);
        Assert.Equal(new[] { ".text", ".rsrc", ".wixburn" }, layout.Sections);
        Assert.True(layout.HasSection(".WIXBURN"));
        Assert.False(layout.HasSection(".ndata"));
        Assert.Equal(0x400 + 3 * 0x200, layout.OverlayOffset);

        // Nothing after the last section: no overlay.
        byte[] plain = Pe(new[] { ".text" });
        Assert.Equal(-1, PeInspector.Read(plain, plain.Length, plain.Length).OverlayOffset);

        // Anything that is not a PE file (a text renamed to .exe, a truncated header) is read without an error.
        Assert.False(PeInspector.Read(Encoding.ASCII.GetBytes("MZ this is only a text"), 22, 22).IsPe);
        Assert.False(PeInspector.Read(new byte[10], 10, 10).IsPe);
        Assert.False(PeInspector.Read(null, 0, 0).IsPe);
        byte[] cut = file.Take(0x90).ToArray();
        Assert.False(PeInspector.Read(cut, cut.Length, file.Length).IsPe);

        Assert.True(PeInspector.HasNsisHeader(NsisHeader));
        Assert.False(PeInspector.HasNsisHeader(Encoding.ASCII.GetBytes("NullsoftInst without its signature")));
        Assert.True(PeInspector.Starts7Zip(SevenZip));
        Assert.True(PeInspector.Starts7Zip(Encoding.ASCII.GetBytes(";!@Install@!UTF-8!\nRunProgram=\"setup.exe\"")));
        Assert.True(PeInspector.StartsRar(Rar));
        Assert.False(PeInspector.StartsRar(SevenZip));
    }

    [Fact]
    public void The_structure_of_the_file_names_the_technology_whatever_its_payload_says()
    {
        // WiX Burn: a section of its own. The payload carries an NSIS setup and the name of Inno Setup: they say nothing.
        var burn = Inspect(Pe(new[] { ".text", ".rsrc", ".wixburn" }, overlay: Bytes("Nullsoft.NSIS Inno Setup ", new byte[64])));
        Assert.Equal("WiX Burn", burn.Technology);
        Assert.Equal(InstallerAnalyzer.ConfidenceHigh, burn.Confidence);
        Assert.Contains("PE section .wixburn", burn.Evidence);

        // NSIS: its header where the overlay starts.
        var nsis = Inspect(Pe(new[] { ".text", ".ndata", ".rsrc" }, overlay: Bytes(NsisHeader, new byte[32], "Inno Setup")));
        Assert.Equal("NSIS", nsis.Technology);
        Assert.Equal(InstallerAnalyzer.ConfidenceHigh, nsis.Confidence);
        Assert.Contains("NSIS header in the overlay", nsis.Evidence);

        // Inno Setup: the manifest of the setup program and the header of its data, which gives the version of the engine.
        var inno = Inspect(Pe(new[] { ".text", ".rsrc" }, "<assemblyIdentity name=\"JR.Inno.Setup\" type=\"win32\"/>", Bytes("zlb\x1a", "Inno Setup Setup Data (6.2.2) (u)", new byte[32])));
        Assert.Equal("Inno Setup", inno.Technology);
        Assert.Equal(InstallerAnalyzer.ConfidenceHigh, inno.Confidence);
        Assert.Equal("6.2.2", inno.EngineVersion);
        Assert.Contains("manifest JR.Inno.Setup", inno.Evidence);

        // Another setup that carries an Inno Setup package: the header of that data is in the payload and decides nothing,
        // and the text of the program itself is heard before the text of what it carries.
        var wrapper = Inspect(Pe(new[] { ".text", ".rsrc" }, "InstallShield", Bytes(new byte[16], "Inno Setup Setup Data (6.2.2) (u)", new byte[32])));
        Assert.Equal("InstallShield", wrapper.Technology);
        Assert.Equal(InstallerAnalyzer.ConfidenceMedium, wrapper.Confidence);
        Assert.Equal("", wrapper.EngineVersion);
        // Without a manifest the text still names Inno Setup, with less certainty, and its data gives the version.
        var oldInno = Inspect(Pe(new[] { ".text", ".rsrc" }, "", Bytes(new byte[16], "Inno Setup Setup Data (5.1.14)", new byte[32])));
        Assert.Equal("Inno Setup", oldInno.Technology);
        Assert.Equal(InstallerAnalyzer.ConfidenceMedium, oldInno.Confidence);
        Assert.Equal("5.1.14", oldInno.EngineVersion);

        // An Inno Setup that carries an NSIS setup inside: the manifest of the payload is not the manifest of the program.
        var carrier = Inspect(Pe(new[] { ".text", ".rsrc" }, "<assemblyIdentity name=\"JR.Inno.Setup\"/>", Bytes(new byte[16], "<assemblyIdentity name=\"Nullsoft.NSIS.exehead\"/>")));
        Assert.Equal("Inno Setup", carrier.Technology);

        // Self-extracting archives: the signature of the archive where the overlay starts.
        var sevenZip = Inspect(Pe(new[] { ".text", ".rsrc" }, overlay: Bytes(SevenZip, new byte[64])));
        Assert.Equal("7-Zip SFX", sevenZip.Technology);
        Assert.Equal(InstallerAnalyzer.ConfidenceHigh, sevenZip.Confidence);
        // The installer of 7-Zip itself is a 7-Zip archive behind a setup program of its own, silent with /S.
        var sevenZipSetup = Inspect(Pe(new[] { ".text", ".rsrc" }, "<assemblyIdentity name=\"7-Zip.7-Zip.7zipInstall\" type=\"win32\"/>", Bytes(SevenZip, new byte[64])));
        Assert.Equal("7-Zip Installer", sevenZipSetup.Technology);
        Assert.Equal("/S", InstallerAnalyzer.DefaultInstallSwitches("7-Zip Installer"));
        Assert.Equal("/S", InstallerAnalyzer.DefaultUninstallSwitches("7-Zip Installer"));
        var rar = Inspect(Pe(new[] { ".text", ".rsrc" }, overlay: Bytes(Rar, new byte[64])));
        Assert.Equal("WinRAR SFX", rar.Technology);
        Assert.Contains("RAR archive in the overlay", rar.Evidence);
    }

    [Theory]
    [InlineData("InstallAnywhere by Flexera", "InstallAnywhere")]
    [InlineData("LaunchAnywhere", "InstallAnywhere")]
    [InlineData("Win32 Cabinet Self-Extractor", "IExpress")]
    [InlineData("WEXTRACT.EXE", "IExpress")]
    [InlineData("WinRAR SFX module", "WinRAR SFX")]
    public void A_text_of_the_setup_names_the_technology_with_less_certainty(string text, string technology)
    {
        var found = Inspect(Bytes("MZ", new byte[256], text, new byte[64]));
        Assert.Equal(technology, found.Technology);
        Assert.Equal(InstallerAnalyzer.ConfidenceMedium, found.Confidence);
        Assert.Contains(found.Evidence, e => e.StartsWith("text ", StringComparison.Ordinal));
    }

    [Fact]
    public void A_file_nobody_recognises_stays_unknown_and_keeps_no_technology()
    {
        var unknown = Inspect(Bytes("MZ", new byte[512]));
        Assert.Equal(InstallerAnalyzer.TechUnknown, unknown.Technology);
        Assert.Equal("", unknown.Confidence);
        Assert.Empty(unknown.Evidence);
        Assert.Equal("", InstallerAnalyzer.KnownTechnology(InstallerAnalyzer.TechUnknown));
        Assert.Equal("", InstallerAnalyzer.KnownTechnology(InstallerAnalyzer.TechVendor));
        Assert.Equal("", InstallerAnalyzer.KnownTechnology(null));
        Assert.Equal("NSIS", InstallerAnalyzer.KnownTechnology("NSIS"));
    }

    [Theory]
    [InlineData("Inno Setup Setup Data (6.2.2) (u)", "6.2.2")]
    [InlineData("Inno Setup Setup Data (5.5.7)", "5.5.7")]
    [InlineData("Inno Setup Setup Data (6.4.0.1)", "6.4.0.1")]
    [InlineData("Inno Setup Setup Data (5.1.2a)", "5.1.2a")]
    [InlineData("Inno Setup Setup Data (not a version)", "")]
    [InlineData("Inno Setup Setup Data (6.2.2", "")]
    [InlineData("nothing here", "")]
    public void The_version_of_Inno_Setup_is_read_from_the_header_of_its_data(string text, string version)
    {
        byte[] data = Bytes(new byte[8], text);
        Assert.Equal(version, InstallerAnalyzer.InnoSetupDataVersion(data, data.Length));
    }

    [Fact]
    public void The_new_technologies_have_their_silent_switches_and_a_note_in_both_languages()
    {
        Assert.Equal("/Q:A /R:N", InstallerAnalyzer.DefaultInstallSwitches("IExpress"));
        Assert.Equal("-i silent", InstallerAnalyzer.DefaultInstallSwitches("InstallAnywhere"));
        Assert.Equal("-i silent", InstallerAnalyzer.DefaultUninstallSwitches("InstallAnywhere"));
        Assert.Equal("", InstallerAnalyzer.DefaultInstallSwitches("WinRAR SFX"));   // it has none: the note says what to do
        foreach (var code in new[] { Loc.EnglishCode, Loc.PortugueseCode })
            Lang.With(code, () =>
            {
                foreach (var key in new[] { "Tech_Note_IExpress", "Tech_Note_WinRarSfx", "Tech_Note_InstallAnywhere", "Tech_Note_7zInstaller", "Analysis_MsiMajorUpgrade", "Analysis_MsiExternalCab",
                             "Analysis_MsiLaunchConditions", "Analysis_MsiSetupDriven", "Analysis_TechEvidence", "Conf_High", "Conf_Medium", "Val_Warn_CompanionMissing",
                             "Val_CompanionNeedsFolder", "Log_UserCleanupScript", "Ed_PerUserLabel", "Opt_PerUserActive", "Opt_PerUserAll", "Opt_PerUserIgnore",
                             "Ed_PerUserHintActive", "Ed_PerUserHintAll", "Ed_PerUserHintIgnore", "Ed_PerUserHintUserPackage" })
                    Assert.False(string.Equals(Loc.Instance[key], key, StringComparison.Ordinal) || string.IsNullOrWhiteSpace(Loc.Instance[key]), key + " (" + code + ")");
                Assert.Contains("--peruser Ignore|ActiveUser|AllUsers", Loc.Instance["Cli_Help"]);
                Assert.Contains("--peruser Ignore|ActiveUser|AllUsers", Loc.Instance["Cli_BuildUsage"]);
                Assert.Contains("--peruser Ignore|ActiveUser|AllUsers", Loc.Instance["Cli_BatchUsage"]);
            });
    }

    // ------------------------------------------------------------------ 2. what an MSI says about itself

    [Fact]
    public void A_GUID_is_written_the_way_Windows_Installer_keeps_it_in_the_registry()
    {
        // The product code of Adobe Acrobat Reader and its key under Installer\Products, known to every packager.
        Assert.Equal("68AB67CA7DA73301B744CAF070E41400", MsiReader.PackedGuid("{AC76BA86-7AD7-1033-7B44-AC0F074E4100}"));
        Assert.Equal("68AB67CA7DA73301B744CAF070E41400", MsiReader.PackedGuid("ac76ba86-7ad7-1033-7b44-ac0f074e4100"));
        Assert.Equal("", MsiReader.PackedGuid("not a guid"));
        Assert.Equal("", MsiReader.PackedGuid(null));
        Assert.Equal("{AC76BA86-7AD7-1033-7B44-AC0F074E4100}", MsiReader.NormalizeGuid(" ac76ba86-7ad7-1033-7b44-ac0f074e4100 "));
        Assert.Equal("", MsiReader.NormalizeGuid("{00000000-0000-0000-0000-000000000000}"));
        Assert.Equal("", MsiReader.NormalizeGuid("Contoso"));
    }

    [Fact]
    public void The_tables_of_an_MSI_say_how_it_upgrades_what_it_needs_next_to_it_and_when_it_refuses()
    {
        const string own = "{11111111-2222-3333-4444-555555555555}", other = "{99999999-2222-3333-4444-555555555555}";
        // A row of the Upgrade table with the code of the product itself removes the earlier versions, unless it only detects.
        Assert.True(MsiReader.IsMajorUpgrade(own, new[] { (own.ToLowerInvariant(), 0x001) }));
        Assert.True(MsiReader.IsMajorUpgrade(own, new[] { (other, 0x002), (own, 0x100) }));
        Assert.False(MsiReader.IsMajorUpgrade(own, new[] { (own, 0x002) }));           // only detects (a newer version blocks the installation)
        Assert.False(MsiReader.IsMajorUpgrade(own, new[] { (other, 0x001) }));         // removes another product
        Assert.False(MsiReader.IsMajorUpgrade("", new[] { (own, 0x001) }));
        Assert.False(MsiReader.IsMajorUpgrade(own, Array.Empty<(string, int)>()));

        // A cabinet named with # is a stream inside the .msi; any other name is a file expected next to it.
        Assert.Equal(new[] { "Data1.cab", "media2.cab" }, MsiReader.ExternalCabinetNames(new[] { "#product.cab", "", null, "Data1.cab", "data1.cab", " media2.cab " }));
        Assert.Empty(MsiReader.ExternalCabinetNames(new[] { "#cab1.cab" }));

        Assert.True(MsiReader.NeedsSetupDriven(new[] { "VersionNT >= 601", "ISSETUPDRIVEN" }));
        Assert.True(MsiReader.NeedsSetupDriven(new[] { "ISSETUPDRIVEN Or Installed" }));
        Assert.False(MsiReader.NeedsSetupDriven(new[] { "VersionNT >= 601", "Privileged" }));
    }

    [Fact]
    public void What_the_analysis_read_from_the_file_goes_into_the_package()
    {
        var info = new InstallerInfo
        {
            Path = @"C:\in\contoso.msi", Type = "MSI", Technology = InstallerAnalyzer.TechMsi, AppName = "Contoso App", AppVersion = "2.0.0",
            ProductCode = "{11111111-2222-3333-4444-555555555555}", UpgradeCode = "{AAAAAAAA-2222-3333-4444-555555555555}",
            MsiMajorUpgrade = true, Companions = new List<string> { "Data1.cab" }, UninstallPattern = "Contoso App*"
        };
        var s = new PackageSettings();
        InstallerAnalyzer.ApplyTo(s, info);
        Assert.Equal("MSI", s.InstallerTechnology);
        Assert.Equal("{AAAAAAAA-2222-3333-4444-555555555555}", s.MsiUpgradeCode);
        Assert.True(s.MsiMajorUpgrade);
        Assert.Equal(new[] { "Data1.cab" }, s.InstallerCompanions);
        Assert.Equal("{AAAAAAAA-2222-3333-4444-555555555555}", ScriptGenerator.RemovalFamily(s));

        // A new version of the same application, now an .exe nobody recognises: what came from the old file does not stay.
        var next = new InstallerInfo { Path = @"C:\in\contoso-setup.exe", Type = "EXE", Technology = InstallerAnalyzer.TechUnknown, AppVersion = "3.0.0" };
        InstallerAnalyzer.ApplyNewVersion(s, next);
        Assert.Equal("", s.InstallerTechnology);
        Assert.Empty(s.InstallerCompanions);
        Assert.False(s.MsiMajorUpgrade);
        Assert.Null(ScriptGenerator.RemovalFamily(s));

        // The upgrade code is only a removal family when the MSI itself removes its earlier versions.
        var sideBySide = Fakes.Settings("MSI");
        sideBySide.MsiUpgradeCode = "{AAAAAAAA-2222-3333-4444-555555555555}";
        Assert.Null(ScriptGenerator.RemovalFamily(sideBySide));
        Assert.DoesNotContain("Get-J365FamilyProductCodes", ScriptGenerator.DeployScript(Fakes.Template, sideBySide, "contoso.msi"));
    }

    // ------------------------------------------------------------------ 3. the removal of what is installed

    [Fact]
    public void An_MSI_entry_the_toolkit_skips_is_removed_by_the_code_in_its_command()
    {
        var s = Fakes.Settings();
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Ps.AssertParses(script);
        // What Get-ADTApplication really returns for a custom key whose command runs msiexec: Windows Installer, no product code.
        string run = FakeToolkit + """
function Start-Process { param($FilePath, $ArgumentList, [switch]$Wait, [switch]$PassThru, [switch]$NoNewWindow) $null = $script:calls.Add("MSIEXEC|$ArgumentList"); [pscustomobject]@{ ExitCode = 0 } }

""" + Helpers(script) + """

$hidden = [pscustomobject]@{ DisplayName = 'Hidden MSI'; DisplayVersion = '1.0'; WindowsInstaller = $true; ProductCode = $null; UninstallString = 'MsiExec.exe /I{11111111-2222-3333-4444-555555555555}'; QuietUninstallString = ''; PSChildName = 'CustomKey'; UninstallStringFilePath = '' }
$quiet = [pscustomobject]@{ DisplayName = 'Quiet MSI'; DisplayVersion = '1.0'; WindowsInstaller = $true; ProductCode = $null; UninstallString = ''; QuietUninstallString = '"C:\Windows\System32\msiexec.exe" /x {aaaaaaaa-2222-3333-4444-555555555555} /qn'; PSChildName = 'Other'; UninstallStringFilePath = '' }
$real = [pscustomobject]@{ DisplayName = 'Real MSI'; DisplayVersion = '2.0'; WindowsInstaller = $true; ProductCode = [System.Guid]'{22222222-2222-3333-4444-555555555555}'; UninstallString = 'MsiExec.exe /X{22222222-2222-3333-4444-555555555555}'; QuietUninstallString = ''; PSChildName = '{22222222-2222-3333-4444-555555555555}'; UninstallStringFilePath = '' }
$noCode = [pscustomobject]@{ DisplayName = 'Odd MSI'; DisplayVersion = '3.0'; WindowsInstaller = $true; ProductCode = $null; UninstallString = 'MsiExec.exe /X'; QuietUninstallString = ''; PSChildName = 'Odd'; UninstallStringFilePath = '' }
# Two commands with two codes: the product is the one msiexec is asked to remove, not the last code in the text.
$two = [pscustomobject]@{ DisplayName = 'Two codes'; DisplayVersion = '1.0'; WindowsInstaller = $true; ProductCode = $null; UninstallString = 'MsiExec.exe /X{33333333-2222-3333-4444-555555555555}'; QuietUninstallString = '"C:\ProgramData\Package Cache\{99999999-2222-3333-4444-555555555555}\setup.exe" /uninstall /quiet'; PSChildName = 'Two'; UninstallStringFilePath = '' }
foreach ($app in @($hidden, $quiet, $two, $real, $noCode)) { Remove-J365InstalledCopy -Application $app }
($script:calls -join ';') + ' ## ' + @($script:j365NotStarted).Count + ' ## ' + $script:exitCode
""";
        // The entry without a code is left to the toolkit and remembered as not started (it gets no second removal).
        Assert.Equal("MSIEXEC|/x {11111111-2222-3333-4444-555555555555} /qn REBOOT=ReallySuppress;MSIEXEC|/x {AAAAAAAA-2222-3333-4444-555555555555} /qn REBOOT=ReallySuppress;"
            + "MSIEXEC|/x {33333333-2222-3333-4444-555555555555} /qn REBOOT=ReallySuppress;UNINSTALL|Real MSI|;UNINSTALL|Odd MSI| ## 1 ## 0",
            RunPowerShell(run));

        // A restart Windows Installer asks for is not lost: the package ends with 3010, as it does for the removals of the toolkit.
        string restart = FakeToolkit + """
function Start-Process { param($FilePath, $ArgumentList, [switch]$Wait, [switch]$PassThru, [switch]$NoNewWindow) [pscustomobject]@{ ExitCode = 3010 } }

""" + Helpers(script) + """

$hidden = [pscustomobject]@{ DisplayName = 'Hidden MSI'; DisplayVersion = '1.0'; WindowsInstaller = $true; ProductCode = $null; UninstallString = 'MsiExec.exe /X{11111111-2222-3333-4444-555555555555}'; QuietUninstallString = ''; PSChildName = 'CustomKey'; UninstallStringFilePath = '' }
Remove-J365InstalledCopy -Application $hidden
$script:exitCode
""";
        Assert.Equal("3010", RunPowerShell(restart));
    }

    [Fact]
    public void A_command_that_runs_msiexec_for_another_product_is_never_started()
    {
        if (!OperatingSystem.IsWindows()) return;
        string suite = Guid.NewGuid().ToString("B").ToUpperInvariant();
        string key = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\" + suite;
        string script = ScriptGenerator.DeployScript(Fakes.Template, Fakes.Settings(), "setup.exe");
        string run = FakeToolkit + """
function Start-Process { param($FilePath, $ArgumentList, [switch]$Wait, [switch]$PassThru, [switch]$NoNewWindow) $null = $script:calls.Add("MSIEXEC|$ArgumentList"); [pscustomobject]@{ ExitCode = 0 } }

""" + Helpers(script) + $@"
$null = New-Item -Path {Q(key)} -Force
try
{{
    $null = New-ItemProperty -Path {Q(key)} -Name DisplayName -Value 'Fabrikam Suite' -PropertyType String
    # An add-in of a suite: an entry of its own, whose command changes the suite it belongs to.
    $addin = [pscustomobject]@{{ DisplayName = 'Contoso App Add-in'; DisplayVersion = '1.0'; WindowsInstaller = $true; ProductCode = $null; UninstallString = 'MsiExec.exe /I{suite}'; QuietUninstallString = ''; PSChildName = 'ContosoAddin'; UninstallStringFilePath = ''; InstallLocation = '' }}
    Remove-J365InstalledCopy -Application $addin
    $second = Invoke-J365SecondRemoval -Application $addin
    $started = $script:calls.Count
    # The same command when that product is this application, registered under one more key: removed by its code.
    Set-ItemProperty -Path {Q(key)} -Name DisplayName -Value 'Contoso App Core'
    $script:j365NotStarted = @()
    Remove-J365InstalledCopy -Application $addin
    ""$second|$started|$($script:calls -join ';')|$(@($script:log | Where-Object {{ $_ -like '*another product*' }}).Count)""
}}
finally {{ Remove-Item -Path {Q(key)} -Recurse -Force -ErrorAction SilentlyContinue }}";
        Assert.Equal($"False|0|MSIEXEC|/x {suite} /qn REBOOT=ReallySuppress|1", RunPowerShell(run));
    }

    [Fact]
    public void A_package_installed_for_the_user_leaves_the_copies_of_the_computer_alone()
    {
        var s = Fakes.Settings();
        s.InstallBehavior = "User";
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Ps.AssertParses(script);
        // The toolkit names the key of an entry in PSPath: that is what tells a copy of the computer from a copy of the user.
        string run = FakeToolkit + Helpers(script) + """

$script:installed = @(
    [pscustomobject]@{ DisplayName = 'Contoso App (machine)'; PSPath = 'Microsoft.PowerShell.Core\Registry::HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Contoso' },
    [pscustomobject]@{ DisplayName = 'Contoso App (machine, 32-bit)'; PSPath = 'Microsoft.PowerShell.Core\Registry::HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Contoso' },
    [pscustomobject]@{ DisplayName = 'Contoso App (user)'; PSPath = 'Microsoft.PowerShell.Core\Registry::HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\Contoso' },
    [pscustomobject]@{ DisplayName = 'Contoso App (drive)'; PSPath = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Contoso2' }
)
(@(Get-J365InstalledCopies) | ForEach-Object { $_.DisplayName }) -join ';'
""";
        Assert.Equal("Contoso App (user)", RunPowerShell(run));
        // It already sees the copies of its user: nothing is added for them.
        Assert.False(ScriptGenerator.RemovesUserCopies(s));
        Assert.DoesNotContain("Invoke-J365UserCleanup", script);
    }

    [Fact]
    public void The_products_of_the_upgrade_code_are_removed_with_the_copies_found_by_name()
    {
        var s = Fakes.Settings("MSI");
        s.MsiProductCode = "{11111111-2222-3333-4444-555555555555}";
        s.MsiUpgradeCode = "{AC76BA86-7AD7-1033-7B44-AC0F074E4100}";
        s.MsiMajorUpgrade = true;
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "contoso.msi");
        Ps.AssertParses(script);
        Assert.Contains("function Get-J365FamilyProductCodes", script);
        Assert.Contains("$family = '68AB67CA7DA73301B744CAF070E41400'", script);
        Assert.Contains("foreach ($familyCode in @(Get-J365FamilyProductCodes))", script);
        // A package that runs as SYSTEM names no hive of a user: the family is read through the registry classes.
        Assert.Empty(SecurityAuditor.AuditScriptText(script, "System").Findings);

        // A product of the family whose name the pattern does not match is found, once.
        string helpers = Helpers(script);
        string run = FakeToolkit + helpers + """

function Get-J365FamilyProductCodes { @([System.Guid]'{33333333-2222-3333-4444-555555555555}', [System.Guid]'{44444444-2222-3333-4444-555555555555}') }
$script:installed = @(
    [pscustomobject]@{ DisplayName = 'Contoso App 2.0'; DisplayVersion = '2.0'; WindowsInstaller = $true; ProductCode = [System.Guid]'{33333333-2222-3333-4444-555555555555}' },
    [pscustomobject]@{ DisplayName = 'Fabrikam Tools (the old name of the product)'; DisplayVersion = '1.0'; WindowsInstaller = $true; ProductCode = [System.Guid]'{44444444-2222-3333-4444-555555555555}' },
    [pscustomobject]@{ DisplayName = 'Something else'; DisplayVersion = '9.0'; WindowsInstaller = $true; ProductCode = [System.Guid]'{55555555-2222-3333-4444-555555555555}' }
)
(@(Get-J365InstalledCopies) | ForEach-Object { $_.DisplayName }) -join ';'
""";
        Assert.Equal("Contoso App 2.0;Fabrikam Tools (the old name of the product)", RunPowerShell(run));
    }

    [Fact]
    public void The_family_of_an_MSI_is_read_from_the_registry_of_Windows_Installer()
    {
        if (!OperatingSystem.IsWindows()) return;
        string upgrade = Guid.NewGuid().ToString("B").ToUpperInvariant(), product = Guid.NewGuid().ToString("B").ToUpperInvariant();
        var s = Fakes.Settings("MSI");
        s.MsiUpgradeCode = upgrade;
        s.MsiMajorUpgrade = true;
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "contoso.msi");
        string function = Block(script, "function Get-J365FamilyProductCodes", "function Get-J365InstalledCopies");
        string key = @"HKCU:\Software\Microsoft\Installer\UpgradeCodes\" + MsiReader.PackedGuid(upgrade);
        string run = "$ErrorActionPreference = 'Stop'\r\n" + function + $@"
$null = New-Item -Path {Q(key)} -Force
try
{{
    $null = New-ItemProperty -Path {Q(key)} -Name {Q(MsiReader.PackedGuid(product))} -Value '' -PropertyType String
    $null = New-ItemProperty -Path {Q(key)} -Name 'not a product' -Value '' -PropertyType String
    (@(Get-J365FamilyProductCodes) | ForEach-Object {{ $_.ToString('B').ToUpperInvariant() }}) -join ';'
}}
finally {{ Remove-Item -Path {Q(key)} -Recurse -Force }}";
        Assert.Equal(product, RunPowerShell(run));
    }

    [Fact]
    public void A_copy_that_stays_gets_a_second_chance_and_an_orphan_entry_stops_nothing()
    {
        var s = Fakes.Settings();
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Assert.Contains("function Invoke-J365RemovalRecovery", script);
        Assert.Contains("$remaining = @(Invoke-J365RemovalRecovery -Application $remaining)", script);
        Assert.Contains("if (-not (Invoke-J365SecondRemoval -Application $installedCopy -KeepFailure)) { throw }", script);

        // The second chance can be turned off in the project: the script is the one of 3.0 again.
        s.SmartRemoval = false;
        string plain = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Ps.AssertParses(plain);
        Assert.DoesNotContain("Invoke-J365RemovalRecovery", plain);
        Assert.DoesNotContain("Invoke-J365SecondRemoval", plain);
        Assert.DoesNotContain("Stop-J365CopyProcesses", plain);

        // Nothing running from the folder of the copy: nothing is closed, the uninstaller does not run twice.
        s.SmartRemoval = true;
        string run = FakeToolkit + Helpers(script) + """

$stays = [pscustomobject]@{ DisplayName = 'Contoso App'; DisplayVersion = '1.0'; WindowsInstaller = $false; QuietUninstallString = ''; PSChildName = 'Contoso'; UninstallStringFilePath = ''; InstallLocation = ''; Stays = $true }
$script:installed = @($stays)
Remove-J365InstalledCopy -Application $stays
$left = @(Wait-J365CopiesRemoved)
"$($left.Count)|$($script:calls.Count)|$(Test-J365OrphanEntry -Application $stays)|$(Invoke-J365SecondRemoval -Application $stays)"
""";
        Assert.Equal("1|1|False|False", RunPowerShell(run));
    }

    [Fact]
    public void Nothing_is_closed_for_a_copy_whose_uninstaller_was_never_started()
    {
        var s = Fakes.Settings();
        s.UninstallExeArgs = "";
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Ps.AssertParses(script);
        // Closing its programs would help nobody: the second removal would not start its uninstaller either.
        string run = FakeToolkit + Helpers(script) + """

function Stop-J365CopyProcesses { param($Application) $null = $script:calls.Add("CLOSE|$($Application.DisplayName)"); 1 }
$unknown = [pscustomobject]@{ DisplayName = 'Contoso App (no silent command)'; DisplayVersion = '1.0'; WindowsInstaller = $false; UninstallString = 'C:\Contoso\remove.exe'; QuietUninstallString = ''; PSChildName = 'ContosoA'; UninstallStringFilePath = 'C:\Contoso\remove.exe'; InstallLocation = 'C:\Contoso'; Stays = $true }
$noCode = [pscustomobject]@{ DisplayName = 'Contoso App (odd MSI)'; DisplayVersion = '2.0'; WindowsInstaller = $true; ProductCode = $null; UninstallString = 'MsiExec.exe /X'; QuietUninstallString = ''; PSChildName = 'ContosoB'; UninstallStringFilePath = ''; InstallLocation = 'C:\Contoso'; Stays = $true }
$quiet = [pscustomobject]@{ DisplayName = 'Contoso App (quiet)'; DisplayVersion = '3.0'; WindowsInstaller = $false; UninstallString = 'C:\Contoso\unins.exe'; QuietUninstallString = 'C:\Contoso\unins.exe /quiet'; PSChildName = 'ContosoC'; UninstallStringFilePath = 'C:\Contoso\unins.exe'; InstallLocation = 'C:\Contoso'; Stays = $true }
$script:installed = @($unknown, $noCode, $quiet)
foreach ($app in $script:installed) { Remove-J365InstalledCopy -Application $app }
$second = ($script:installed | ForEach-Object { [System.String](Invoke-J365SecondRemoval -Application $_) }) -join ','
"$second ## $($script:calls -join ';')"
""";
        Assert.Equal("False,False,True ## UNINSTALL|Contoso App (odd MSI)|;UNINSTALL|Contoso App (quiet)|;CLOSE|Contoso App (quiet);UNINSTALL|Contoso App (quiet)|", RunPowerShell(run));
    }

    [Fact]
    public void The_programs_of_a_folder_other_applications_are_installed_in_are_not_closed()
    {
        string script = ScriptGenerator.DeployScript(Fakes.Template, Fakes.Settings(), "setup.exe");
        // The check of the folder itself needs a Windows folder (it has a test of its own): here only "who else is installed there".
        string run = FakeToolkit + Helpers(script) + """

function Test-J365AppFolder { param($Path) $true }
$visio = [pscustomobject]@{ DisplayName = 'Contoso App Visio'; DisplayVersion = '16.0'; PSChildName = 'Visio'; InstallLocation = 'C:\Program Files\Contoso Office'; UninstallStringFilePath = '' }
$word = [pscustomobject]@{ DisplayName = 'Fabrikam Word'; DisplayVersion = '16.0'; PSChildName = 'Word'; InstallLocation = '"C:\Program Files\Contoso Office\root\"' }
$else = [pscustomobject]@{ DisplayName = 'Something else'; DisplayVersion = '1.0'; PSChildName = 'Else'; InstallLocation = 'C:\Program Files\Contoso Office 2' }
$script:installed = @($visio, $word, $else)
$shared = Stop-J365CopyProcesses -Application $visio
$said = @($script:log | Where-Object { $_.Contains('is also the folder of [Fabrikam Word]') }).Count
$script:log.Clear()
# Alone in its folder (the neighbour only has a name that starts alike): its programs may be closed.
$script:installed = @($visio, $else)
$own = Stop-J365CopyProcesses -Application $visio
"$shared|$said|$own|$(@($script:log | Where-Object { $_.Contains('is also the folder of') }).Count)"
""";
        Assert.Equal("0|1|0|0", RunPowerShell(run));
    }

    [Fact]
    public void A_component_of_a_suite_does_not_close_the_programs_of_the_suite()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var tmp = new TempFolder();
        string suite = Directory.CreateDirectory(Path.Combine(tmp.Path, "Contoso", "Office")).FullName;
        string word = Path.Combine(suite, "contoso-word.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), word);
        string script = ScriptGenerator.DeployScript(Fakes.Template, Fakes.Settings(), "setup.exe");
        string run = FakeToolkit + Helpers(script) + $@"
$word = Start-Process -FilePath {Q(word)} -ArgumentList '/c ping -n 60 127.0.0.1 > nul' -WindowStyle Hidden -PassThru
Start-Sleep -Seconds 2
try
{{
    # A component and the suite it belongs to register the same folder; the uninstaller of the component leaves it installed.
    $visio = [pscustomobject]@{{ DisplayName = 'Contoso App Visio'; DisplayVersion = '16.0'; WindowsInstaller = $false; QuietUninstallString = 'x'; PSChildName = 'Visio'; UninstallStringFilePath = ''; InstallLocation = {Q(suite)}; Stays = $true }}
    $office = [pscustomobject]@{{ DisplayName = 'Fabrikam Office'; DisplayVersion = '16.0'; WindowsInstaller = $false; PSChildName = 'Office'; InstallLocation = {Q(suite)} }}
    $script:installed = @($visio, $office)
    Remove-J365InstalledCopy -Application $visio
    $left = @(Wait-J365CopiesRemoved)
    $word.Refresh()
    $running = -not $word.HasExited
    $uninstallers = $script:calls.Count
    # Alone in the folder, the same copy has its programs closed.
    $script:installed = @($visio)
    $closed = Stop-J365CopyProcesses -Application $visio
    $word.Refresh()
    ""$($left.Count)|$running|$uninstallers|$closed|$($word.HasExited)""
}}
finally
{{
    if (-not $word.HasExited) {{ Stop-Process -Id $word.Id -Force -ErrorAction SilentlyContinue }}
}}";
        // Still installed; the program of the suite kept running; the uninstaller ran once; alone: one program closed.
        Assert.Equal("1|True|1|1|True", RunPowerShell(run));
    }

    [Fact]
    public void The_second_chance_closes_what_runs_from_the_folder_of_the_copy_and_removes_an_orphan_entry()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var tmp = new TempFolder();
        string appFolder = Directory.CreateDirectory(Path.Combine(tmp.Path, "Contoso", "App")).FullName;
        string agent = Path.Combine(appFolder, "contoso-agent.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), agent);
        string id = Guid.NewGuid().ToString("N");
        string orphanKey = @"HKCU:\Software\J365-Tests\" + id;
        string gone = Path.Combine(tmp.Path, "Gone", "App");
        string script = ScriptGenerator.DeployScript(Fakes.Template, Fakes.Settings(), "setup.exe");
        string run = FakeToolkit + Helpers(script) + $@"
$null = New-Item -Path {Q(orphanKey)} -Force
$agent = Start-Process -FilePath {Q(agent)} -ArgumentList '/c ping -n 60 127.0.0.1 > nul' -WindowStyle Hidden -PassThru
Start-Sleep -Seconds 2
try
{{
    # 1. Its uninstaller fails while its agent runs; with the agent closed, the second removal works.
    $busy = [pscustomobject]@{{ DisplayName = 'Contoso App'; DisplayVersion = '1.0'; WindowsInstaller = $false; QuietUninstallString = 'x'; PSChildName = 'Contoso'; UninstallStringFilePath = {Q(Path.Combine(appFolder, "unins000.exe"))}; InstallLocation = {Q(appFolder)}; Fails = $true }}
    # 2. An entry whose uninstaller and folder are gone: an orphan, taken out of the list.
    $orphan = [pscustomobject]@{{ DisplayName = 'Contoso App (old)'; DisplayVersion = '0.5'; WindowsInstaller = $false; QuietUninstallString = ''; PSChildName = 'ContosoOld'; UninstallStringFilePath = {Q(Path.Combine(gone, "unins000.exe"))}; InstallLocation = {Q(gone)}; PSPath = {Q(orphanKey)}; Stays = $true }}
    function Get-ADTApplication {{ param($Name, $NameMatch, $ProductCode, $ApplicationType) @($script:installed | Where-Object {{ -not $_.PSObject.Properties['PSPath'] -or (Test-Path -LiteralPath $_.PSPath) }}) }}
    $script:installed = @($busy, $orphan)
    $isOrphan = ""$(Test-J365OrphanEntry -Application $busy)/$(Test-J365OrphanEntry -Application $orphan)""
    try {{ Remove-J365InstalledCopy -Application $busy }} catch {{ $busy.Fails = $false; $script:exitCode = 0 }}
    $left = @(Wait-J365CopiesRemoved)
    $agent.Refresh()
    ""$isOrphan|$($left.Count)|$($agent.HasExited)|$(Test-Path -LiteralPath {Q(orphanKey)})|$($script:calls.Count)|$($script:exitCode)|$(($script:log | Where-Object {{ $_ -like '*orphan entry*' -or $_ -like '*runs once more*' }}).Count)""
}}
finally
{{
    if (-not $agent.HasExited) {{ Stop-Process -Id $agent.Id -Force -ErrorAction SilentlyContinue }}
    Remove-Item -Path {Q(orphanKey)} -Recurse -Force -ErrorAction SilentlyContinue
}}";
        // Not an orphan / an orphan; nothing left; the agent was closed; the orphan key is gone; the uninstaller ran twice;
        // the exit code of the first failure did not stay; both recoveries are in the log.
        Assert.Equal("False/True|0|True|False|2|0|2", RunPowerShell(run));
    }

    [Fact]
    public void A_shared_folder_is_never_taken_for_the_folder_of_an_application()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var tmp = new TempFolder();
        string app = Directory.CreateDirectory(Path.Combine(tmp.Path, "Contoso", "App")).FullName;
        string packaged = Directory.CreateDirectory(Path.Combine(tmp.Path, "WindowsApps", "Contoso.App_1.0")).FullName;
        string script = ScriptGenerator.DeployScript(Fakes.Template, Fakes.Settings(), "setup.exe");
        string run = FakeToolkit + Helpers(script) + $@"
$results = foreach ($path in @({Q(app)}, {Q(packaged)}, (Join-Path $env:CommonProgramFiles 'Microsoft Shared'), $env:SystemRoot, (Join-Path $env:SystemRoot 'System32'), $env:ProgramFiles, $env:ProgramData, $env:PUBLIC, (Join-Path $env:PUBLIC 'Documents'), ($env:SystemDrive + '\'), 'C:\Folder', '', 'relative\folder', '\\server\share\app'))
{{
    [System.String](Test-J365AppFolder -Path $path)
}}
$results -join ','";
        // The folder of the application; then packaged apps, Common Files, Windows, shared roots, the root of a profile, a drive,
        // and what is not a full local path.
        Assert.Equal("True,False,False,False,False,False,False,False,False,False,False,False,False,False", RunPowerShell(run));
    }

    // ------------------------------------------------------------------ 4. the copies installed for one user

    [Fact]
    public void A_package_that_runs_as_SYSTEM_removes_the_copies_installed_for_one_user()
    {
        var s = Fakes.Settings();
        Assert.Equal(PerUserCopies.ActiveUser, PerUserCopies.Of(s));   // the default
        Assert.True(ScriptGenerator.RemovesUserCopies(s));
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Ps.AssertParses(script);
        Assert.Contains("function Get-J365UserCopies", script);
        Assert.Contains("function Invoke-J365UserCleanup", script);
        Assert.Contains("    Invoke-J365UserCleanup\r\n", script);
        Assert.DoesNotContain("Set-ADTActiveSetup", script);     // only the user who is signed in
        // The script names no hive of a user by its drive: the rule of the audit about HKCU as SYSTEM stays clean.
        Assert.Empty(SecurityAuditor.AuditScriptText(script, "System").Findings);
        // After the copies of the computer, before the installation.
        Assert.True(script.IndexOf("$existingApps = @(Get-J365InstalledCopies)", StringComparison.Ordinal) < script.IndexOf("    Invoke-J365UserCleanup\r\n", StringComparison.Ordinal));
        Assert.True(script.IndexOf("    Invoke-J365UserCleanup\r\n", StringComparison.Ordinal) < script.IndexOf("Start-ADTProcess -FilePath", StringComparison.Ordinal));

        s.PerUserCopies = PerUserCopies.AllUsers;
        string all = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Ps.AssertParses(all);
        Assert.Contains("Set-ADTActiveSetup -StubExePath $target -Arguments '-Detach' -Key 'J365.UserCleanup.Contoso App' -Description 'Contoso App (per-user copies)' -ExecutionPolicy Bypass -NoExecuteForCurrentUser", all);
        Assert.Contains("Set-ADTActiveSetup -StubExePath $target -Arguments '-Detach -Uninstall' -Key 'J365.UserCleanup.Contoso App'", all);
        Assert.Contains("$target = Join-Path -Path $folder -ChildPath 'J365.UserCleanup.Contoso App.ps1'", all);
        Assert.Empty(SecurityAuditor.AuditScriptText(all, "System").Findings);

        s.PerUserCopies = PerUserCopies.Ignore;
        Assert.False(ScriptGenerator.RemovesUserCopies(s));
        Assert.DoesNotContain("J365UserC", ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe"));

        // A name too short to look for safely, and a package that removes nothing before it installs.
        s.PerUserCopies = PerUserCopies.ActiveUser;
        s.UninstallPattern = "*a*";
        Assert.False(ScriptGenerator.RemovesUserCopies(s));
        s.UninstallPattern = "Contoso App*";
        ExistingVersions.Set(s, ExistingVersions.InstallOver);
        string over = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Assert.DoesNotContain("    Invoke-J365UserCleanup\r\n", over);

        Assert.Equal("AllUsers", PerUserCopies.Normalize(" allusers "));
        Assert.Null(PerUserCopies.Normalize("everyone"));
        Assert.Equal(PerUserCopies.ActiveUser, PerUserCopies.Of(new PackageSettings { PerUserCopies = "everyone" }));
    }

    [Fact]
    public void The_copies_of_a_user_are_read_from_the_hive_of_that_user()
    {
        if (!OperatingSystem.IsWindows()) return;
        string id = Guid.NewGuid().ToString("N").Substring(0, 12);
        string name = "J365 Hive Test " + id;
        var s = Fakes.Settings();
        s.AppName = name;
        s.UninstallPattern = name + "*";
        string helpers = Helpers(ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe"));
        string key = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\J365Test-" + id;
        // The hive of the user who runs the tests is one of the hives the package reads as SYSTEM (HKEY_USERS\<SID>).
        string run = FakeToolkit + helpers + $@"
$null = New-Item -Path {Q(key)} -Force
try
{{
    $null = New-ItemProperty -Path {Q(key)} -Name DisplayName -Value {Q(name + " (user)")} -PropertyType String
    $null = New-ItemProperty -Path {Q(key)} -Name DisplayVersion -Value '1.0.0' -PropertyType String
    $me = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $found = @(Get-J365UserCopies)
    ""$($found.Count)|$($found[0].Sid -eq $me)|$($found[0].DisplayName)|$($found[0].DisplayVersion)|$($script:log.Count)""
}}
finally {{ Remove-Item -Path {Q(key)} -Recurse -Force -ErrorAction SilentlyContinue }}";
        Assert.Equal($"1|True|{name} (user)|1.0.0|0", RunPowerShell(run));
    }

    /// <summary>Runs Invoke-J365UserCleanup with two users who have a copy; the first one is signed in. Returns the lines the run wrote.</summary>
    private static string[] UserCleanup(string mode, string call, string activeSid = "S-1-5-21-1-2-3-1001", bool fails = false)
    {
        using var tmp = new TempFolder();
        string support = Directory.CreateDirectory(Path.Combine(tmp.Path, "SupportFiles")).FullName;
        File.WriteAllText(Path.Combine(support, ScriptGenerator.UserCleanupFile), "exit 0");
        string programs = Directory.CreateDirectory(Path.Combine(tmp.Path, "Programs")).FullName;
        var s = Fakes.Settings();
        s.PerUserCopies = mode;
        string helpers = Helpers(ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe"));
        const string programFiles = "([System.Environment]::GetFolderPath('ProgramFiles'))";
        Assert.Contains(programFiles, helpers);
        string run = FakeToolkit + helpers.Replace(programFiles, Q(programs)) + $@"
$adtSession.DirSupportFiles = {Q(support)}
$script:userCopies = @(
    [pscustomobject]@{{ Sid = 'S-1-5-21-1-2-3-1001'; DisplayName = 'Contoso App'; DisplayVersion = '1.0' }},
    [pscustomobject]@{{ Sid = 'S-1-5-21-1-2-3-1002'; DisplayName = 'Contoso App'; DisplayVersion = '0.9' }}
)
function Get-J365UserCopies {{ $script:userCopies }}
function Get-ADTEnvironmentTable {{ [pscustomobject]@{{ RunAsActiveUser = $(if ({Q(activeSid)}) {{ [pscustomobject]@{{ SID = {Q(activeSid)} }} }} else {{ $null }}) }} }}
function Start-ADTProcessAsUser
{{
    param($FilePath, $ArgumentList, [switch]$CreateNoWindow, $Timeout, $TimeoutAction, $IgnoreExitCodes)
    $null = $script:calls.Add(""ASUSER|$ArgumentList|script there: $(Test-Path -LiteralPath $target -PathType Leaf)|$([System.Int32]$Timeout.TotalMinutes)|$IgnoreExitCodes"")
    if ({(fails ? "$true" : "$false")}) {{ $script:exitCode = 60002; throw 'The process could not be started.' }}
    $script:userCopies = @($script:userCopies | Where-Object {{ $_.Sid -ne {Q(activeSid)} }})
}}
function Set-ADTActiveSetup
{{
    param($StubExePath, $Arguments, $Key, $Description, $ExecutionPolicy, [switch]$NoExecuteForCurrentUser, [switch]$PurgeActiveSetupKey)
    $null = $script:calls.Add(""ACTIVESETUP|$Key|$Arguments|$ExecutionPolicy|$([System.Boolean]$NoExecuteForCurrentUser)|script there: $(Test-Path -LiteralPath $StubExePath -PathType Leaf)"")
}}
{call}
$kept = @(Get-ChildItem -LiteralPath {Q(programs)} -Recurse -File -ErrorAction SilentlyContinue).Count
'CALLS=' + ($script:calls -join ' ## ')
'LOG=' + ($script:log -join ' ## ')
""STATE=$kept|$($script:exitCode)""";
        return RunPowerShell(run).Split('\n').Select(l => l.Trim()).ToArray();
    }

    [Fact]
    public void The_copies_of_the_user_who_is_signed_in_are_removed_by_a_script_that_runs_as_that_user()
    {
        var run = UserCleanup(PerUserCopies.ActiveUser, "Invoke-J365UserCleanup");
        string calls = run.Single(l => l.StartsWith("CALLS=", StringComparison.Ordinal));
        Assert.StartsWith("CALLS=ASUSER|-ExecutionPolicy Bypass -NoProfile -NoLogo -NonInteractive -WindowStyle Hidden -File \"", calls);
        Assert.EndsWith("Contoso App.ps1\"|script there: True|30|*", calls);
        Assert.DoesNotContain("ACTIVESETUP", calls);
        string log = run.Single(l => l.StartsWith("LOG=", StringComparison.Ordinal));
        Assert.Contains("Copies installed for one user: Contoso App 1.0; Contoso App 0.9", log);
        Assert.Contains("The copies installed for the user who is signed in were removed.", log);
        // The copy of the script was of this run only, and the exit code of the deployment did not change.
        Assert.Equal("STATE=0|0", run.Single(l => l.StartsWith("STATE=", StringComparison.Ordinal)));

        // The uninstallation says so to the script (a newer copy is removed too).
        var uninstall = UserCleanup(PerUserCopies.ActiveUser, "Invoke-J365UserCleanup -Uninstall");
        Assert.Contains("Contoso App.ps1\" -Uninstall|script there: True", uninstall.Single(l => l.StartsWith("CALLS=", StringComparison.Ordinal)));

        // Nobody signed in, or the copies belong to somebody else: nothing is started, the log says what stays.
        foreach (var sid in new[] { "", "S-1-5-21-9-9-9-500" })
        {
            var nobody = UserCleanup(PerUserCopies.ActiveUser, "Invoke-J365UserCleanup", sid);
            Assert.Equal("CALLS=", nobody.Single(l => l.StartsWith("CALLS=", StringComparison.Ordinal)));
            Assert.Contains("None of them belongs to the user who is signed in now: they stay installed.", nobody.Single(l => l.StartsWith("LOG=", StringComparison.Ordinal)));
            Assert.Equal("STATE=0|0", nobody.Single(l => l.StartsWith("STATE=", StringComparison.Ordinal)));
        }

        // The script could not be started as the user: said in the log, and the deployment goes on with its own exit code.
        var failed = UserCleanup(PerUserCopies.ActiveUser, "Invoke-J365UserCleanup", fails: true);
        Assert.Contains("The copies installed per user could not be removed now: The process could not be started.", failed.Single(l => l.StartsWith("LOG=", StringComparison.Ordinal)));
        Assert.Equal("STATE=0|0", failed.Single(l => l.StartsWith("STATE=", StringComparison.Ordinal)));
    }

    [Fact]
    public void Every_other_user_is_served_at_the_next_sign_in_when_the_package_removes_the_copies_of_all_users()
    {
        var run = UserCleanup(PerUserCopies.AllUsers, "Invoke-J365UserCleanup");
        string calls = run.Single(l => l.StartsWith("CALLS=", StringComparison.Ordinal));
        // Active Setup first (it serves the users who are not signed in), then the user who is signed in.
        Assert.StartsWith("CALLS=ACTIVESETUP|J365.UserCleanup.Contoso App|-Detach|Bypass|True|script there: True ## ASUSER|", calls);
        // Under a name no file of a package has: the toolkit copies a file of Files\ with the name of the stub over it.
        Assert.Contains("J365.UserCleanup.Contoso App.ps1\"|script there: True", calls);
        // The script stays where Active Setup finds it.
        Assert.Equal("STATE=1|0", run.Single(l => l.StartsWith("STATE=", StringComparison.Ordinal)));

        var uninstall = UserCleanup(PerUserCopies.AllUsers, "Invoke-J365UserCleanup -Uninstall");
        Assert.StartsWith("CALLS=ACTIVESETUP|J365.UserCleanup.Contoso App|-Detach -Uninstall|Bypass|True|script there: True ## ASUSER|", uninstall.Single(l => l.StartsWith("CALLS=", StringComparison.Ordinal)));

        // Nobody signed in: registered all the same, each user is served when they sign in.
        var nobody = UserCleanup(PerUserCopies.AllUsers, "Invoke-J365UserCleanup", "");
        Assert.Equal("CALLS=ACTIVESETUP|J365.UserCleanup.Contoso App|-Detach|Bypass|True|script there: True", nobody.Single(l => l.StartsWith("CALLS=", StringComparison.Ordinal)));
        Assert.Contains("each one is removed when its user signs in", nobody.Single(l => l.StartsWith("LOG=", StringComparison.Ordinal)));
    }

    [Fact]
    public void The_script_of_the_user_is_plain_ASCII_runs_without_the_toolkit_and_always_ends_with_zero()
    {
        var s = Fakes.Settings();
        s.AppName = "Aplicação Contoso";
        s.UninstallPattern = "Aplicação Contoso*";
        s.UninstallExeArgs = "/S";
        string script = ScriptGenerator.UserCleanupScript(s);
        Ps.AssertParses(script);
        Assert.True(Ps.IsAscii(script));
        Assert.Contains("$NamePattern = 'Aplica??o Contoso*'", script);   // a wildcard where ASCII cannot say the letter
        Assert.Contains("$PackageVersion = '1.2.3'", script);
        Assert.Contains("$KeepNewer = $true", script);
        Assert.Contains("$PackageSwitches = '/S'", script);
        Assert.Contains("param ([switch]$Uninstall, [switch]$Detach)", script);
        Assert.EndsWith("exit 0\r\n", script);
        // No command of the toolkit, nothing that needs elevation, nothing a security product looks twice at.
        Assert.DoesNotContain("-ADT", script);
        Assert.DoesNotContain("$Application", script);
        Assert.DoesNotContain("HKLM", script);
        Assert.DoesNotContain("-EncodedCommand", script);
        Assert.DoesNotContain("Invoke-Expression", script);
        Assert.Empty(SecurityAuditor.AuditScriptText(script, "User").Findings);
        // The same comparison of versions and the same switches by technology as the package itself.
        Assert.Contains("function Test-J365NewerVersion([string]$Installed, [string]$Package)", script);
        Assert.Contains("function Get-J365SilentSwitches", script);
        Assert.Contains("if ($KeyName -like '*_is1') { return '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' }", script);

        s.KeepNewerVersion = false;
        Assert.Contains("$KeepNewer = $false", ScriptGenerator.UserCleanupScript(s));

        // The functions shared with the package are the same text, in the form each script needs.
        string system = string.Join("\n", ScriptGenerator.SilentSwitchFunction(false)), user = string.Join("\n", ScriptGenerator.SilentSwitchFunction(true));
        Assert.Contains("param ($Application)", system);
        Assert.Contains("Write-ADTLogEntry", system);
        Assert.DoesNotContain("$Application", user);
        Assert.Equal(system.Split('\n').Length, user.Split('\n').Length);
        Assert.Contains("return '--mode unattended --unattendedmodeui none'", user);
    }

    [Fact]
    public void Started_by_Active_Setup_the_script_of_the_user_goes_on_in_the_background()
    {
        // Windows runs Active Setup before the desktop appears: the script starts itself again, hidden, and ends at once.
        string script = ScriptGenerator.UserCleanupScript(Fakes.Settings());
        using var tmp = new TempFolder();
        string file = tmp.File("cleanup.ps1", script);
        string run = $@"if (-not $env:SystemRoot) {{ $env:SystemRoot = [System.IO.Path]::GetTempPath() }}
function Start-Process {{ param($FilePath, $ArgumentList, $WindowStyle) $script:started = [System.IO.Path]::GetFileName(([System.String]$FilePath).Replace('\', '/')) + '|' + $ArgumentList + '|' + $WindowStyle }}
. {Q(file)} -Detach -Uninstall
""$($script:started) ## $LASTEXITCODE ## $([System.Boolean](Get-Command -Name Get-J365OwnCopies -ErrorAction Ignore))""";
        string result = RunPowerShell(run);
        Assert.StartsWith("powershell.exe|-ExecutionPolicy Bypass -NoProfile -NoLogo -NonInteractive -WindowStyle Hidden -File \"", result);
        // The same script, the same mode; nothing of the removal ran in the process Active Setup waits for.
        Assert.EndsWith("cleanup.ps1\" -Uninstall|Hidden ## 0 ## False", result);
    }

    [Fact]
    public void The_script_of_the_user_removes_the_copy_registered_for_that_user()
    {
        if (!OperatingSystem.IsWindows()) return;
        string id = Guid.NewGuid().ToString("N").Substring(0, 12);
        string name = "J365 Test App " + id;
        const string uninstall = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\";
        string older = uninstall + "J365Test-" + id + "-old", newer = uninstall + "J365Test-" + id + "-new", silent = uninstall + "J365Test-" + id + "_is1";
        var s = Fakes.Settings();
        s.AppName = name;
        s.UninstallPattern = name + "*";
        s.UninstallExeArgs = "";
        s.AppVersion = "2.0.0";
        s.DetectionVersion = "2.0.0";
        using var tmp = new TempFolder();
        string file = Path.Combine(tmp.Path, ScriptGenerator.UserCleanupFile);
        // The wait for an uninstaller that finishes in the background is shortened: one copy here never goes away.
        string wait = $"AddSeconds({ScriptGenerator.RemovalWaitSeconds})";
        string cleanup = ScriptGenerator.UserCleanupScript(s);
        Assert.Contains(wait, cleanup);
        File.WriteAllText(file, cleanup.Replace(wait, "AddSeconds(2)"), Encoding.ASCII);
        string cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        string RegKey(string psPath) => psPath.Replace("HKCU:", "HKCU");
        string run = $@"$ErrorActionPreference = 'Stop'
function New-Copy([string]$Key, [string]$Version, [string]$Quiet, [string]$Plain)
{{
    $null = New-Item -Path $Key -Force
    $null = New-ItemProperty -Path $Key -Name DisplayName -Value {Q(name)} -PropertyType String
    $null = New-ItemProperty -Path $Key -Name DisplayVersion -Value $Version -PropertyType String
    if ($Quiet) {{ $null = New-ItemProperty -Path $Key -Name QuietUninstallString -Value $Quiet -PropertyType String }}
    if ($Plain) {{ $null = New-ItemProperty -Path $Key -Name UninstallString -Value $Plain -PropertyType String }}
}}
try
{{
    # An older copy with a silent command, a newer copy, and one that registers no silent command (its setup is not recognised).
    New-Copy {Q(older)} '1.0.0' ('""{cmd}"" /c reg delete ""{RegKey(older)}"" /f') ''
    New-Copy {Q(newer)} '9.0.0' ('{cmd} /c reg delete ""{RegKey(newer)}"" /f') ''
    New-Copy {Q(silent)} '1.5.0' '' ('""{Path.Combine(tmp.Path, "missing", "unins000.exe")}""')
    $first = Start-Process -FilePath powershell.exe -ArgumentList ('-NoProfile -NonInteractive -ExecutionPolicy Bypass -File ""{file}""') -Wait -PassThru -WindowStyle Hidden
    $afterInstall = ""$(Test-Path -LiteralPath {Q(older)})/$(Test-Path -LiteralPath {Q(newer)})""
    $second = Start-Process -FilePath powershell.exe -ArgumentList ('-NoProfile -NonInteractive -ExecutionPolicy Bypass -File ""{file}"" -Uninstall') -Wait -PassThru -WindowStyle Hidden
    $afterUninstall = ""$(Test-Path -LiteralPath {Q(older)})/$(Test-Path -LiteralPath {Q(newer)})""
    $log = Join-Path -Path ([System.Environment]::GetFolderPath('LocalApplicationData')) -ChildPath ('J365\IntunePSApp\Logs\' + {Q(ScriptGenerator.MarkId(s))} + '_UserCleanup.log')
    $text = if (Test-Path -LiteralPath $log) {{ Get-Content -LiteralPath $log -Raw }} else {{ '' }}
    ""$($first.ExitCode)|$afterInstall|$($second.ExitCode)|$afterUninstall|$($text -like '*Kept:*is newer than the package (2.0.0)*')|$($text -like '*could not be removed*' -or $text -like '*Left installed*')""
    Remove-Item -LiteralPath $log -Force -ErrorAction SilentlyContinue
}}
finally
{{
    foreach ($key in @({Q(older)}, {Q(newer)}, {Q(silent)})) {{ Remove-Item -Path $key -Recurse -Force -ErrorAction SilentlyContinue }}
}}";
        // Installation: the older copy goes, the newer one is kept. Uninstallation: the newer one goes too. Always 0; the
        // copy that cannot be removed is said in the log and stops nothing.
        Assert.Equal("0|False/True|0|False/False|True|True", RunPowerShell(run));
    }

    // ------------------------------------------------------------------ 5. the installation

    [Theory]
    [InlineData("Inno Setup", "/SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART", "/SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /RESTARTEXITCODE=3010 /LOG=\"Logs{0}Contoso_App_1.2.3_Setup.log\"")]
    [InlineData("WiX Burn", "/quiet /norestart", "/quiet /norestart /log \"Logs{0}Contoso_App_1.2.3_Setup.log\"")]
    [InlineData("Advanced Installer", "/exenoui /qn /norestart", "/exenoui /qn /norestart /L*V \"Logs{0}Contoso_App_1.2.3_Setup.log\"")]
    [InlineData("BitRock InstallBuilder", "--mode unattended --unattendedmodeui none", "--mode unattended --unattendedmodeui none --debugtrace \"Logs{0}Contoso_App_1.2.3_Setup.log\"")]
    [InlineData("NSIS", "/S", "/S")]
    [InlineData("", "/S", "/S")]
    public void The_setup_is_asked_for_a_log_of_its_own_when_its_technology_has_one(string technology, string args, string expected)
    {
        var s = Fakes.Settings();
        s.InstallerTechnology = technology;
        s.InstallArgs = args;
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Ps.AssertParses(script);
        string block = Block(script, "    ## -WaitForMsiExec:", "    ## MARK: Post-Install");
        block = block.Substring(0, block.LastIndexOf("    ##====", StringComparison.Ordinal));
        string run = FakeToolkit + """
function Start-ADTProcess { param($FilePath, $ArgumentList, [switch]$WaitForMsiExec, [switch]$WaitForChildProcesses) $null = $script:calls.Add([System.String]$ArgumentList) }
function Test-J365InstallerBusy { param($SetupName) $false }

""" + block + "\r\n$script:calls -join ';'";
        Assert.Equal(string.Format(expected, Path.DirectorySeparatorChar), RunPowerShell(run));
        Assert.Equal(expected.Contains("_Setup.log"), script.Contains("$setupLog = Join-Path -Path $adtSession.LogPath -ChildPath ($adtSession.InstallName + '_Setup.log')"));
    }

    [Fact]
    public void What_the_package_adds_to_a_setup_respects_what_its_arguments_already_say()
    {
        var s = Fakes.Settings();
        s.InstallerTechnology = "Inno Setup";

        // The arguments already name a log and a restart code: nothing is added twice.
        var own = ScriptGenerator.NativeSetup(s, "/VERYSILENT /NORESTART /RESTARTEXITCODE=7 /LOG=\"C:\\Logs\\mine.log\"");
        Assert.Null(own.LogArgument);
        Assert.Equal("/VERYSILENT /NORESTART /RESTARTEXITCODE=7 /LOG=\"C:\\Logs\\mine.log\"", own.Arguments);
        Assert.Empty(own.Comments);

        // Without /NORESTART the setup restarts by itself: there is no restart to report.
        var restarts = ScriptGenerator.NativeSetup(s, "/VERYSILENT");
        Assert.Equal("/VERYSILENT", restarts.Arguments);
        Assert.NotNull(restarts.LogArgument);

        // No arguments at all (the setup is not silent): the package adds nothing to a command its author left empty.
        var empty = ScriptGenerator.NativeSetup(s, "");
        Assert.Null(empty.LogArgument);
        Assert.Equal("", empty.Arguments);

        // Turned off in the project: the command is the one of 3.0, the meaning of the exit codes stays in the log.
        s.NativeInstallerLog = false;
        var off = ScriptGenerator.NativeSetup(s, "/VERYSILENT /NORESTART");
        Assert.Null(off.LogArgument);
        Assert.Equal("/VERYSILENT /NORESTART", off.Arguments);
        Assert.NotEmpty(off.Hints);

        // An MSI has the log of Windows Installer, which the toolkit already asks for.
        var msi = Fakes.Settings("MSI");
        msi.InstallerTechnology = InstallerAnalyzer.TechMsi;
        Assert.Null(ScriptGenerator.NativeSetup(msi, "ALLUSERS=1").LogArgument);

        foreach (var (tech, args) in new[] { ("WiX Burn", "/quiet /log C:\\l.txt"), ("WiX Burn", "-quiet -l C:\\l.txt"), ("Advanced Installer", "/exenoui /qn /L*V \"C:\\l.txt\""), ("BitRock InstallBuilder", "--mode unattended --debugtrace C:\\l.txt") })
        {
            var t = Fakes.Settings();
            t.InstallerTechnology = tech;
            Assert.Null(ScriptGenerator.NativeSetup(t, args).LogArgument);
        }
    }

    [Fact]
    public void A_failed_setup_says_in_the_log_what_its_exit_code_means()
    {
        var s = Fakes.Settings();
        s.InstallerTechnology = "Inno Setup";
        s.InstallArgs = "/VERYSILENT /NORESTART";
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        string block = Block(script, "    ## -WaitForMsiExec:", "    ## MARK: Post-Install");
        block = block.Substring(0, block.LastIndexOf("    ##====", StringComparison.Ordinal));
        string Run(int code) => RunPowerShell(FakeToolkit + $@"
function Start-ADTProcess {{ param($FilePath, $ArgumentList, [switch]$WaitForMsiExec, [switch]$WaitForChildProcesses) $script:exitCode = {code}; throw 'The setup returned {code}.' }}
function Test-J365InstallerBusy {{ param($SetupName) $false }}
try
{{
" + block + @"
    'NO ERROR'
}
catch { 'FAILED: ' + $_.Exception.Message + ' ## ' + ($script:log -join ' ## ') }");
        Assert.Equal("FAILED: The setup returned 2. ## Inno Setup: the setup was cancelled before the installation started (it may be asking a question: check the silent arguments).", Run(2));
        Assert.Equal("FAILED: The setup returned 8. ## Inno Setup: the setup cannot go on until the computer is restarted.", Run(8));
        // A code the technology does not explain adds nothing: the failure is reported as it was.
        Assert.Equal("FAILED: The setup returned 99. ##", Run(99));

        // NSIS has two; a technology with codes of Windows Installer has none of its own.
        s.InstallerTechnology = "NSIS";
        s.InstallArgs = "/S";
        Assert.Contains("$setupHint = switch ($adtSession.GetExitCode()) { 1 {", ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe"));
        s.InstallerTechnology = "WiX Burn";
        Assert.DoesNotContain("$setupHint", ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe"));
        s.InstallerTechnology = "";
        Assert.DoesNotContain("$setupHint", ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe"));
    }

    /// <summary>Runs the installation of an MSI that is installed over what is there, with a copy of the given version installed (none when empty).</summary>
    private static string InstallOverMsi(string installedVersion, string installArgs = "ALLUSERS=1", bool keepNewer = false)
    {
        var s = Fakes.Settings("MSI");
        s.MsiProductCode = "{11111111-2222-3333-4444-555555555555}";
        s.AppVersion = "2.1.0";
        s.DetectionVersion = "2.1.0";
        s.InstallArgs = installArgs;
        s.KeepNewerVersion = keepNewer;
        s.RemovePreviousVersions = false;
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "contoso.msi");
        Ps.AssertParses(script);
        Assert.Single(Regex.Matches(script, Regex.Escape("function Test-J365NewerVersion(")));
        string block = Block(script, "    ## MARK: Install\r\n", "    ## MARK: Post-Install");
        block = block.Substring(block.IndexOf("\r\n", block.IndexOf("$adtSession.InstallPhase", StringComparison.Ordinal), StringComparison.Ordinal));
        block = block.Substring(0, block.LastIndexOf("    ##====", StringComparison.Ordinal));
        string function = block.Contains("function Test-J365NewerVersion(") ? "" : string.Join("\r\n", ScriptGenerator.NewerVersionFunction()) + "\r\n";
        string installed = installedVersion.Length == 0 ? "@()"
            : $"@([pscustomobject]@{{ DisplayName = 'Contoso App'; DisplayVersion = {Q(installedVersion)}; WindowsInstaller = $true; ProductCode = [System.Guid]'{{11111111-2222-3333-4444-555555555555}}' }})";
        return RunPowerShell(FakeToolkit + $@"
function Start-ADTMsiProcess {{ param($Action, $FilePath, $Transforms, $AdditionalArgumentList, [switch]$SkipMSIAlreadyInstalledCheck) $null = $script:calls.Add(""$Action|$AdditionalArgumentList|$([System.Boolean]$SkipMSIAlreadyInstalledCheck)|$(if ($Transforms) {{ @($Transforms).Count }} else {{ 0 }})"") }}
$script:installed = {installed}
" + function + block + "\r\n$script:calls -join ';'");
    }

    [Fact]
    public void An_MSI_that_keeps_its_product_code_is_updated_over_the_older_copy()
    {
        // The toolkit skips an MSI whose product code is installed: an older copy with the same code would never be updated.
        Assert.Equal("Install|REINSTALL=ALL REINSTALLMODE=vomus ALLUSERS=1|True|0", InstallOverMsi("2.0.5"));
        Assert.Equal("Install|REINSTALL=ALL REINSTALLMODE=vomus ALLUSERS=1|True|0", InstallOverMsi("2.0.5", keepNewer: true));
        // The same version, a newer one, or nothing installed: the installation of always.
        Assert.Equal("Install|ALLUSERS=1|False|0", InstallOverMsi("2.1.0"));
        Assert.Equal("Install|ALLUSERS=1|False|0", InstallOverMsi("3.0.0"));
        Assert.Equal("Install|ALLUSERS=1|False|0", InstallOverMsi(""));
        // The transforms of the package go with the update as well. (Up to 3.0 a package with a transform wrote
        // "(if ...)" where PowerShell wants "$(if ...)": the installation stopped with "the term 'if' is not recognized".)
        Assert.Equal("Install|REINSTALL=ALL REINSTALLMODE=vomus ALLUSERS=1|True|1", InstallOverMsi("1.0", "TRANSFORMS=\"corp.mst\" ALLUSERS=1"));
        Assert.Equal("Install|ALLUSERS=1|False|2", InstallOverMsi("", "TRANSFORMS=\"corp.mst;region.mst\" ALLUSERS=1"));
    }

    [Fact]
    public void The_minor_update_is_written_only_where_the_older_copy_can_still_be_there()
    {
        var s = Fakes.Settings("MSI");
        s.MsiProductCode = "{11111111-2222-3333-4444-555555555555}";
        // The copies are removed first and the installation stops when one stays: the product code is never installed.
        Assert.DoesNotContain("REINSTALLMODE=vomus", ScriptGenerator.DeployScript(Fakes.Template, s, "contoso.msi"));
        // The package installs over a copy that could not be removed: it can be the same product.
        s.InstallIfRemovalFails = true;
        string over = ScriptGenerator.DeployScript(Fakes.Template, s, "contoso.msi");
        Ps.AssertParses(over);
        Assert.Contains("-AdditionalArgumentList 'REINSTALL=ALL REINSTALLMODE=vomus' -SkipMSIAlreadyInstalledCheck", over);
        // The author of the package already says how to reinstall, or the package has no product code or no version.
        s.InstallArgs = "REINSTALL=ALL REINSTALLMODE=amus";
        Assert.DoesNotContain("REINSTALLMODE=vomus", ScriptGenerator.DeployScript(Fakes.Template, s, "contoso.msi"));
        s.InstallArgs = "";
        s.MsiProductCode = "";
        Assert.DoesNotContain("REINSTALLMODE=vomus", ScriptGenerator.DeployScript(Fakes.Template, s, "contoso.msi"));
        s.MsiProductCode = "{11111111-2222-3333-4444-555555555555}";
        s.AppVersion = "latest";
        Assert.DoesNotContain("REINSTALLMODE=vomus", ScriptGenerator.DeployScript(Fakes.Template, s, "contoso.msi"));
        // A repair is a repair.
        s.AppVersion = "1.2.3";
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "contoso.msi");
        Assert.Single(Regex.Matches(script, "REINSTALLMODE=vomus'"));
    }

    // ------------------------------------------------------------------ 6. the detection

    [Fact]
    public void The_detection_by_product_code_accepts_a_newer_version_of_the_same_product()
    {
        var s = Fakes.Settings("MSI");
        s.DetectionMethod = "ProductCode";
        s.MsiProductCode = "{11111111-2222-3333-4444-555555555555}";
        string plain = ScriptGenerator.DetectionScript(s);
        Assert.False(ScriptGenerator.DetectsFamily(s));
        Assert.DoesNotContain("Find-FamilyApplication", plain);
        Assert.Contains("$found = Find-Application\r\nif (-not $found) { exit 1 }", plain);   // the detection of 3.0, to the letter

        s.MsiUpgradeCode = "{AC76BA86-7AD7-1033-7B44-AC0F074E4100}";
        // Products that share an upgrade code to be installed side by side are not versions of each other: a newer one
        // next to it does not make the package "installed".
        Assert.False(ScriptGenerator.DetectsFamily(s));
        Assert.DoesNotContain("Find-FamilyApplication", ScriptGenerator.DetectionScript(s));
        s.MsiMajorUpgrade = true;
        Assert.True(ScriptGenerator.DetectsFamily(s));
        string family = ScriptGenerator.DetectionScript(s);
        Ps.AssertParses(family);
        Assert.True(Ps.IsAscii(family));
        Assert.Contains("$UpgradeCodePacked = '68AB67CA7DA73301B744CAF070E41400'", family);
        Assert.Contains("$FamilyVersion = '1.2.3'", family);
        Assert.Contains("function Find-FamilyApplication", family);
        Assert.Contains("$found = Find-Application\r\nif (-not $found) { $found = Find-FamilyApplication }\r\nif (-not $found) { exit 1 }", family);

        // The family is a matter of the detection by product code, of a package with a version to compare.
        s.DetectionMethod = "Registry";
        Assert.False(ScriptGenerator.DetectsFamily(s));
        s.DetectionMethod = "ProductCode";
        s.AppVersion = "";
        s.DetectionVersion = "";
        Assert.False(ScriptGenerator.DetectsFamily(s));
    }

    [Fact]
    public void A_member_of_the_family_counts_only_when_it_reaches_the_version_of_the_package()
    {
        if (!OperatingSystem.IsWindows()) return;
        string upgrade = Guid.NewGuid().ToString("B").ToUpperInvariant(), own = Guid.NewGuid().ToString("B").ToUpperInvariant(), other = Guid.NewGuid().ToString("B").ToUpperInvariant();
        var s = Fakes.Settings("MSI");
        s.InstallBehavior = "User";               // the registry of the user who runs the tests, nothing of the computer
        s.DetectionMethod = "ProductCode";
        s.DetectionRequireMark = false;
        s.DetectionCheckVersion = false;          // the family asks for the version of the package all the same
        s.MsiProductCode = own;
        s.MsiUpgradeCode = upgrade;
        s.MsiMajorUpgrade = true;
        s.AppVersion = "2.0.0";
        s.DetectionVersion = "2.0.0";
        using var tmp = new TempFolder();
        string file = Path.Combine(tmp.Path, "detect.ps1");
        File.WriteAllText(file, ScriptGenerator.DetectionScript(s), Encoding.ASCII);
        string familyKey = @"HKCU:\Software\Microsoft\Installer\UpgradeCodes\" + MsiReader.PackedGuid(upgrade);
        string entry = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\" + other;
        string run = $@"$ErrorActionPreference = 'Stop'
function Test-Detection
{{
    $p = Start-Process -FilePath powershell.exe -ArgumentList ('-NoProfile -NonInteractive -ExecutionPolicy Bypass -File ""{file}""') -Wait -PassThru -WindowStyle Hidden
    $p.ExitCode
}}
try
{{
    $nothing = Test-Detection
    $null = New-Item -Path {Q(familyKey)} -Force
    $null = New-ItemProperty -Path {Q(familyKey)} -Name {Q(MsiReader.PackedGuid(other))} -Value '' -PropertyType String
    $null = New-Item -Path {Q(entry)} -Force
    $null = New-ItemProperty -Path {Q(entry)} -Name DisplayName -Value 'J365 Family Test' -PropertyType String
    $null = New-ItemProperty -Path {Q(entry)} -Name DisplayVersion -Value '2.4.0' -PropertyType String
    $newer = Test-Detection
    Set-ItemProperty -Path {Q(entry)} -Name DisplayVersion -Value '1.9.0'
    $older = Test-Detection
    ""$nothing|$newer|$older""
}}
finally
{{
    Remove-Item -Path {Q(familyKey)} -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -Path {Q(entry)} -Recurse -Force -ErrorAction SilentlyContinue
}}";
        // Not installed; a newer version of the product (another product code): installed; an older one: not installed.
        Assert.Equal("1|0|1", RunPowerShell(run));
    }

    // ------------------------------------------------------------------ 7. validation, projects, command line

    [Fact]
    public void An_MSI_with_external_cabinets_is_not_packaged_without_them()
    {
        using var tmp = new TempFolder();
        var s = Fakes.Settings("MSI");
        s.InstallerPath = tmp.File("contoso.msi", "x");
        tmp.File("Data1.cab", "cab");
        s.InstallerCompanions = new List<string> { "Data1.cab" };
        string needsFolder = Loc.T("Val_CompanionNeedsFolder", "Data1.cab");
        Assert.Contains(needsFolder, PackageBuilder.Validate(s).Errors);
        s.IncludeInstallerFolder = true;
        Assert.DoesNotContain(needsFolder, PackageBuilder.Validate(s).Errors);
        Assert.DoesNotContain(PackageBuilder.Validate(s).Warnings, w => w.Contains("Data1.cab"));

        // A cabinet that is not next to the installer cannot be put in the package: a warning, with its name.
        s.InstallerCompanions.Add("Data2.cab");
        Assert.Contains(Loc.T("Val_Warn_CompanionMissing", "Data2.cab"), PackageBuilder.Validate(s).Warnings);

        // Nothing outside the .msi: nothing to say.
        s.InstallerCompanions.Clear();
        s.IncludeInstallerFolder = false;
        var clean = PackageBuilder.Validate(s);
        Assert.DoesNotContain(clean.Errors.Concat(clean.Warnings), m => m.Contains(".cab"));
    }

    [Fact]
    public void Keeping_a_newer_version_no_longer_fights_the_detection_by_product_code_of_an_MSI_family()
    {
        using var tmp = new TempFolder();
        var s = Fakes.Settings("MSI");
        s.InstallerPath = tmp.File("contoso.msi", "x");
        s.DetectionMethod = "ProductCode";
        s.MsiProductCode = "{11111111-2222-3333-4444-555555555555}";
        s.KeepNewerVersion = true;
        string warning = Loc.T("Val_Warn_KeepNewerProductCode");
        Assert.Contains(warning, PackageBuilder.Validate(s).Warnings);
        s.MsiUpgradeCode = "{AC76BA86-7AD7-1033-7B44-AC0F074E4100}";
        Assert.Contains(warning, PackageBuilder.Validate(s).Warnings);   // side by side: the detection knows no family
        s.MsiMajorUpgrade = true;
        Assert.DoesNotContain(warning, PackageBuilder.Validate(s).Warnings);
    }

    [Fact]
    public void A_newer_version_of_the_same_MSI_product_is_kept_whatever_name_it_registered()
    {
        var s = Fakes.Settings("MSI");
        s.MsiProductCode = "{11111111-2222-3333-4444-555555555555}";
        s.MsiUpgradeCode = "{AC76BA86-7AD7-1033-7B44-AC0F074E4100}";
        s.MsiMajorUpgrade = true;
        ExistingVersions.Set(s, ExistingVersions.KeepNewer);
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "contoso.msi");
        Ps.AssertParses(script);
        int start = script.IndexOf("    function Test-J365NewerVersion", StringComparison.Ordinal);
        int end = script.IndexOf("    if ($keptApps.Count -gt 0)", start, StringComparison.Ordinal);
        Assert.True(start > 0 && end > start, "The kept block is generated.");
        string kept = script.Substring(start, end - start);
        Assert.Contains("foreach ($familyCode in @(Get-J365FamilyProductCodes))", kept);

        // The removal that follows takes every product of the upgrade code: a newer one among them would be downgraded.
        string Kept(string name, string version) => RunPowerShell(FakeToolkit + $@"
function Get-J365FamilyProductCodes {{ @([System.Guid]'{{33333333-2222-3333-4444-555555555555}}') }}
$script:installed = @([pscustomobject]@{{ DisplayName = {Q(name)}; DisplayVersion = {Q(version)}; WindowsInstaller = $true; ProductCode = [System.Guid]'{{33333333-2222-3333-4444-555555555555}}' }})
" + kept + "\r\n($keptApps | ForEach-Object { $_.DisplayName + ' ' + $_.DisplayVersion }) -join ';'");
        Assert.Equal("Fabrikam Tools 9.0.0", Kept("Fabrikam Tools", "9.0.0"));   // another name, a newer version: kept
        Assert.Equal("", Kept("Fabrikam Tools", "1.0.0"));                       // an older one is removed by what follows
        Assert.Equal("Contoso App 9.0.0", Kept("Contoso App", "9.0.0"));         // found by name and by family: kept once

        // Side by side, or a package that removes every version: nothing of the family is asked here.
        s.MsiMajorUpgrade = false;
        Assert.DoesNotContain("Get-J365FamilyProductCodes", ScriptGenerator.DeployScript(Fakes.Template, s, "contoso.msi"));
        s.MsiMajorUpgrade = true;
        ExistingVersions.Set(s, ExistingVersions.RemoveAll);
        Assert.DoesNotContain("$keptApps", ScriptGenerator.DeployScript(Fakes.Template, s, "contoso.msi"));
    }

    [Fact]
    public void A_project_of_3_0_opens_with_the_defaults_of_3_1_and_what_its_installer_says()
    {
        using var tmp = new TempFolder();
        string installer = Path.Combine(tmp.Path, "setup.exe");
        File.WriteAllBytes(installer, Pe(new[] { ".text", ".ndata", ".rsrc" }, overlay: Bytes(NsisHeader, new byte[64])));
        string old = "{ \"SchemaVersion\": 3, \"AppName\": \"Contoso App\", \"AppVersion\": \"1.2.3\", \"InstallerType\": \"EXE\", \"InstallArgs\": \"/S\", \"InstallerPath\": "
            + JsonSerializer.Serialize(installer) + ", \"UninstallPattern\": \"Contoso App*\", \"RemovePreviousVersions\": true }";
        var s = PackageBuilder.LoadProject(tmp.File("project.json", old));
        Assert.Equal(4, PackageSettings.CurrentSchema);
        Assert.Equal(PackageSettings.CurrentSchema, s.SchemaVersion);
        Assert.Equal(PerUserCopies.ActiveUser, s.PerUserCopies);
        Assert.True(s.SmartRemoval);
        Assert.True(s.NativeInstallerLog);
        Assert.NotNull(s.InstallerCompanions);
        Assert.Equal("NSIS", s.InstallerTechnology);   // read from the file the project names

        // What a project already says is kept, and a value typed by hand is put in its form (or back to the default).
        string typed = "{ \"SchemaVersion\": 4, \"InstallerType\": \"EXE\", \"InstallerTechnology\": \"Inno Setup\", \"PerUserCopies\": \"allusers\", \"SmartRemoval\": false, \"InstallerPath\": "
            + JsonSerializer.Serialize(installer) + " }";
        var kept = PackageBuilder.LoadProject(tmp.File("typed.json", typed));
        Assert.Equal("Inno Setup", kept.InstallerTechnology);
        Assert.Equal(PerUserCopies.AllUsers, kept.PerUserCopies);
        Assert.False(kept.SmartRemoval);
        var odd = JsonSerializer.Deserialize<PackageSettings>("{ \"PerUserCopies\": \"everyone\", \"InstallerCompanions\": null }", Json.Options);
        PackageBuilder.Migrate(odd);
        Assert.Equal(PerUserCopies.ActiveUser, odd.PerUserCopies);
        Assert.NotNull(odd.InstallerCompanions);

        // A file that is missing or is not what its extension says changes nothing and stops nothing.
        var missing = new PackageSettings { InstallerType = "MSI", InstallerPath = Path.Combine(tmp.Path, "gone.msi") };
        InstallerAnalyzer.FillInstallerFacts(missing);
        Assert.Equal("", missing.InstallerTechnology);
        var fake = new PackageSettings { InstallerType = "MSI", InstallerPath = tmp.File("fake.msi", "not an msi") };
        InstallerAnalyzer.FillInstallerFacts(fake);
        Assert.Equal("", fake.MsiUpgradeCode);
        InstallerAnalyzer.FillInstallerFacts(null);
    }

    [Fact]
    public void The_command_line_and_the_kit_of_a_batch_choose_what_happens_to_the_copies_of_a_user()
    {
        string appCs = File.ReadAllText(Path.Combine(Repo.Root, "src", "IntunePSApp", "App.xaml.cs"));
        Assert.Contains("Arg(\"--peruser\")", appCs);
        foreach (var field in new[] { "technologyConfidence", "technologyEvidence", "engineVersion", "msiMajorUpgrade", "companionFiles", "launchConditions", "perUserCopies", "removesUpgradeFamily", "detectsUpgradeFamily", "setupLog" })
            Assert.Contains(field + " = ", appCs);

        var manifest = JsonSerializer.Deserialize<BatchManifest>("{ \"Apps\": [\"7zip.7zip\"], \"PerUserCopies\": \"AllUsers\" }", Json.Options);
        Assert.Equal("AllUsers", manifest.PerUserCopies);
        Assert.Null(JsonSerializer.Deserialize<BatchManifest>("{ \"Apps\": [\"7zip.7zip\"] }", Json.Options).PerUserCopies);   // a kit saved before 3.1

        // The editor shows the choice on the step of the uninstallation.
        string xaml = File.ReadAllText(Path.Combine(Repo.Root, "src", "IntunePSApp", "Views", "EditorView.xaml"));
        Assert.Contains("x:Name=\"CmbPerUser\"", xaml);
        foreach (var tag in PerUserCopies.All) Assert.Contains($"<ComboBoxItem Tag=\"{tag}\"", xaml);
        string editor = File.ReadAllText(Path.Combine(Repo.Root, "src", "IntunePSApp", "Views", "EditorView.xaml.cs"));
        Assert.Contains("SelectTag(CmbPerUser, PerUserCopies.Of(s));", editor);
        Assert.Contains("s.PerUserCopies = PerUserCopies.Normalize(TagOf(CmbPerUser)) ?? PerUserCopies.ActiveUser;", editor);
    }

    // ------------------------------------------------------------------ 8. the commands of the toolkit

    /// <summary>
    /// The parameters of PSAppDeployToolkit 4.1.8 the generated script may use, by command (read from the module). A
    /// parameter the toolkit does not have stops the deployment on the device, where no test sees it.
    /// </summary>
    private static readonly Dictionary<string, string[]> ToolkitParameters = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Get-ADTApplication"] = new[] { "Name", "NameMatch", "ProductCode", "ApplicationType", "IncludeUpdatesAndHotfixes", "FilterScript" },
        ["Uninstall-ADTApplication"] = new[] { "InstalledApplication", "Name", "NameMatch", "ProductCode", "ApplicationType", "FilterScript", "ArgumentList", "AdditionalArgumentList", "WaitForChildProcesses", "PassThru" },
        ["Start-ADTProcess"] = new[] { "FilePath", "ArgumentList", "WaitForMsiExec", "WaitForChildProcesses", "SuccessExitCodes", "RebootExitCodes", "IgnoreExitCodes", "Timeout", "TimeoutAction", "CreateNoWindow", "PassThru" },
        ["Start-ADTProcessAsUser"] = new[] { "Username", "FilePath", "ArgumentList", "CreateNoWindow", "Timeout", "TimeoutAction", "IgnoreExitCodes", "WaitForChildProcesses", "ExpandEnvironmentVariables" },
        ["Start-ADTMsiProcess"] = new[] { "Action", "FilePath", "ProductCode", "Transforms", "AdditionalArgumentList", "SkipMSIAlreadyInstalledCheck", "LogFileName" },
        ["Set-ADTActiveSetup"] = new[] { "StubExePath", "Arguments", "Key", "Description", "ExecutionPolicy", "Version", "NoExecuteForCurrentUser", "PurgeActiveSetupKey" },
        ["Get-ADTEnvironmentTable"] = Array.Empty<string>(),
        ["Write-ADTLogEntry"] = new[] { "Message", "Severity", "Source" },
        ["Close-ADTSession"] = new[] { "ExitCode" },
        ["Test-ADTMutexAvailability"] = new[] { "MutexName", "MutexWaitTime" },
        ["Show-ADTInstallationWelcome"] = new[] { "CloseProcesses", "CloseProcessesCountdown", "CheckDiskSpace", "PersistPrompt", "CustomText", "BlockExecution" },
        ["Show-ADTInstallationProgress"] = new[] { "StatusMessage" },
        ["Show-ADTInstallationPrompt"] = new[] { "Message", "ButtonRightText", "Icon", "NoWait" },
        ["Show-ADTInstallationRestartPrompt"] = new[] { "CountdownSeconds", "CountdownNoHideSeconds" },
    };

    [Fact]
    public void Every_command_of_the_toolkit_is_called_with_parameters_it_has()
    {
        var scripts = new List<string>();
        foreach (var type in new[] { "EXE", "MSI" })
            foreach (var mode in PerUserCopies.All)
            {
                var s = Fakes.Settings(type);
                s.PerUserCopies = mode;
                s.InstallerTechnology = type == "EXE" ? "Inno Setup" : InstallerAnalyzer.TechMsi;
                s.InstallArgs = type == "EXE" ? "/VERYSILENT /NORESTART" : "ALLUSERS=1";
                s.MsiProductCode = "{11111111-2222-3333-4444-555555555555}";
                s.MsiUpgradeCode = "{AC76BA86-7AD7-1033-7B44-AC0F074E4100}";
                s.MsiMajorUpgrade = true;
                s.InstallIfRemovalFails = true;
                s.DetectionRequireMark = false;
                scripts.Add(ScriptGenerator.DeployScript(Fakes.Template, s, type == "EXE" ? "setup.exe" : "contoso.msi"));
            }
        using var tmp = new TempFolder();
        var files = scripts.Select((text, i) => { string f = Path.Combine(tmp.Path, $"deploy{i}.ps1"); File.WriteAllText(f, text, new UTF8Encoding(true)); return f; }).ToList();
        string run = "$ErrorActionPreference = 'Stop'\r\n$used = foreach ($file in @(" + string.Join(", ", files.Select(Q)) + """
))
{
    $tokens = $null; $errors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($file, [ref]$tokens, [ref]$errors)
    foreach ($command in $ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.CommandAst] }, $true))
    {
        $name = $command.GetCommandName()
        if ($name -notlike '*-ADT*') { continue }
        $parameters = @($command.CommandElements | Where-Object { $_ -is [System.Management.Automation.Language.CommandParameterAst] } | ForEach-Object { $_.ParameterName })
        if ($parameters.Count -eq 0) { $name + '|' } else { $parameters | ForEach-Object { $name + '|' + $_ } }
    }
}
($used | Sort-Object -Unique) -join ';'
""";
        var used = RunPowerShell(run).Split(';', StringSplitOptions.RemoveEmptyEntries).Select(u => u.Split('|')).ToList();
        Assert.Contains(used, u => u[0] == "Start-ADTProcessAsUser");
        Assert.Contains(used, u => u[0] == "Set-ADTActiveSetup");
        foreach (var call in used)
        {
            Assert.True(ToolkitParameters.TryGetValue(call[0], out var known), "A command of the toolkit this test does not know: " + call[0]);
            if (call[1].Length > 0) Assert.True(known.Contains(call[1], StringComparer.OrdinalIgnoreCase), $"{call[0]} has no parameter -{call[1]}");
        }
    }
}
