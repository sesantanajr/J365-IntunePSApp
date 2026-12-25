using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Views;
using Xunit;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: what Intune asks before it installs (time, free disk, "only where it is already installed").</summary>
[Collection("Environment")]
public class Release320RequirementTests
{
    private const string Old = "11111111-0000-4000-8000-000000000001";
    private const string Apps = "/deviceAppManagement/mobileApps";

    // ------------------------------------------------------------------ the package

    [Fact]
    public void A_package_that_uses_none_of_it_is_the_package_of_before()
    {
        // The fingerprint of a package is the text of its settings: a new name in it would call every package of 3.1.0 outdated.
        string json = JsonSerializer.Serialize(new PackageSettings(), Json.Options);
        foreach (string name in new[] { nameof(PackageSettings.MaxInstallMinutes), nameof(PackageSettings.MinimumFreeDiskMB), nameof(PackageSettings.UpdateOnly) })
            Assert.DoesNotContain(name, json);
        var s = new PackageSettings { MaxInstallMinutes = 120, MinimumFreeDiskMB = 4096, UpdateOnly = true }.Clone();
        Assert.Equal((120, 4096, true), (s.MaxInstallMinutes, s.MinimumFreeDiskMB, s.UpdateOnly));
    }

    private static (JsonObject Metadata, List<(string Group, string Field, string Value)> Rows) Files(PackageSettings s, TempFolder tmp, string requirement = null)
    {
        var r = new BuildResult
        {
            PackageFolder = tmp.Path, IntuneFolder = Directory.CreateDirectory(Path.Combine(tmp.Path, PackageLayout.IntuneDir)).FullName,
            IntuneWinFile = "App.intunewin", DetectionScript = "Detection_App.ps1", RequirementScript = requirement, PsadtVersion = "4.1.8", InstallCommand = "i", UninstallCommand = "u"
        };
        typeof(PackageBuilder).GetMethod("WriteCompanions", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { s, r });
        return (JsonNode.Parse(File.ReadAllText(r.MetadataFile))!.AsObject(), SummaryWriter.Rows(s, r));
    }

    [Fact]
    public void The_time_and_the_disk_of_the_package_are_what_Intune_is_told() => Lang.With("en", () =>
    {
        using var tmp = new TempFolder();
        var s = Fakes.Settings();
        var (plain, rows) = Files(s, tmp);
        Assert.Equal(60, (int)plain["maximumInstallationTimeInMinutes"]);
        Assert.False(plain.ContainsKey("minimumFreeDiskSpaceInMB"));
        Assert.False(plain.ContainsKey("requirementScript"));
        Assert.Contains(rows, r => r.Field == T("Sum_F_InstallTime") && r.Value == "60");
        Assert.DoesNotContain(rows, r => r.Field == T("Sum_F_FreeDisk"));

        s.MaxInstallMinutes = 180;
        s.MinimumFreeDiskMB = 20480;
        s.UpdateOnly = true;
        var (asked, wizard) = Files(s, tmp, "Requirement_App.ps1");
        Assert.Equal(180, (int)asked["maximumInstallationTimeInMinutes"]);
        Assert.Equal(20480, (int)asked["minimumFreeDiskSpaceInMB"]);
        Assert.Equal("Requirement_App.ps1", (string)asked["requirementScript"]);
        Assert.Contains(wizard, r => r.Field == T("Sum_F_InstallTime") && r.Value == "180");
        Assert.Contains(wizard, r => r.Field == T("Sum_F_FreeDisk") && r.Value == "20480");
        // Whoever creates the app by hand finds the rule field by field.
        Assert.Contains(wizard, r => r.Group == T("Sum_G4") && r.Value.Contains("Requirement_App.ps1"));
        Assert.Contains(wizard, r => r.Group == T("Sum_G4") && r.Value.Contains(ScriptGenerator.RequirementMet));
    });

    [Fact]
    public void What_Intune_does_not_accept_is_said_before_the_package_is_made() => Lang.With("en", () =>
    {
        var s = Fakes.Settings();
        s.MaxInstallMinutes = 1441;
        Assert.Contains(T("Val_InstallTime"), PackageBuilder.Validate(s).Errors);
        s.MaxInstallMinutes = -5;
        Assert.Contains(T("Val_InstallTime"), PackageBuilder.Validate(s).Errors);
        s.MaxInstallMinutes = 1440;
        s.MinimumFreeDiskMB = -1;
        var v = PackageBuilder.Validate(s);
        Assert.DoesNotContain(T("Val_InstallTime"), v.Errors);
        Assert.Contains(T("Val_FreeDisk"), v.Errors);

        // The countdown that waits for the person runs on the clock of Intune: 50 of the 60 minutes would be gone.
        s = Fakes.Settings();
        s.CloseAppsCountdown = 3000;
        string late = T("Val_Warn_InstallTime", 50, 60);
        Assert.Contains(late, PackageBuilder.Validate(s).Warnings);
        s.MaxInstallMinutes = 120;
        Assert.DoesNotContain(PackageBuilder.Validate(s).Warnings, w => w.StartsWith(late[..20], StringComparison.Ordinal));
        s.MaxInstallMinutes = 0;
        s.DeployMode = DeployModes.Silent;   // nobody is asked: no countdown
        Assert.DoesNotContain(late, PackageBuilder.Validate(s).Warnings);
    });

    [Fact]
    public void A_package_that_only_updates_must_know_the_installed_versions() => Lang.With("en", () =>
    {
        // A script with nothing to look for answers "not installed" everywhere: the package would never reach anyone.
        var s = Fakes.Settings();
        s.UpdateOnly = true;
        s.RemovePreviousVersions = false;
        s.UninstallPattern = "";
        s.MsiProductCode = "";
        s.DetectionNamePattern = "";
        Assert.Contains(T("Val_UpdateOnly"), PackageBuilder.Validate(s).Errors);
        foreach (Action<PackageSettings> known in new Action<PackageSettings>[]
        {
            x => x.UninstallPattern = "Contoso App*",
            x => x.DetectionNamePattern = "Contoso App*",
            x => { x.DetectionMethod = "File"; x.DetectionFilePath = @"%ProgramFiles%\Contoso\App.exe"; },
            x => { x.DetectionMethod = "ProductCode"; x.MsiProductCode = "{11111111-2222-3333-4444-555555555555}"; }
        })
        {
            var one = s.Clone();
            known(one);
            Assert.DoesNotContain(T("Val_UpdateOnly"), PackageBuilder.Validate(one).Errors);
        }
        s.UpdateOnly = false;
        Assert.DoesNotContain(T("Val_UpdateOnly"), PackageBuilder.Validate(s).Errors);
    });

    [Fact]
    public void A_package_opened_again_knows_its_requirement()
    {
        using var tmp = new TempFolder();
        Assert.Null(PackageLayout.FindRequirement(tmp.Path));
        tmp.File(@"Intune\Detection_App.ps1", "");
        Assert.Null(PackageLayout.FindRequirement(tmp.Path));
        string file = tmp.File(@"Intune\Requirement_App.ps1", "");
        Assert.Equal(file, PackageLayout.FindRequirement(tmp.Path));
    }

    // ------------------------------------------------------------------ the script of the requirement

    private static string Q(string s) => "'" + s.Replace("'", "''") + "'";

    /// <summary>The marks and the notes of a package that runs as SYSTEM, in the registry of the user who runs the tests.</summary>
    private static string HereInstead(string script) => script.Replace("[Microsoft.Win32.RegistryHive]::LocalMachine, [Microsoft.Win32.RegistryView]::Registry64", "[Microsoft.Win32.RegistryHive]::CurrentUser, [Microsoft.Win32.RegistryView]::Default");

    /// <summary>What the requirement of a package answers, in the registry of the user who runs the tests, after each step.</summary>
    private static string[] Answers(PackageSettings s, params string[] steps)
    {
        using var tmp = new TempFolder();
        string script = ScriptGenerator.RequirementScript(s);
        Ps.AssertParses(script);
        Assert.True(Ps.IsAscii(script));
        string file = Path.Combine(tmp.Path, "requirement.ps1");
        File.WriteAllText(file, HereInstead(script), Encoding.ASCII);
        string ask = $"$out = & powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File {Q(file)} 2>$null; \"$out#$LASTEXITCODE\"";
        return Ps.Run("$ErrorActionPreference = 'Stop'\r\ntry\r\n{\r\n" + ask + "\r\n" + string.Join("\r\n", steps.Select(x => x + "\r\n" + ask)) + "\r\n}\r\nfinally { " + Clean + " }")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private const string Uninstall = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\J365RequirementTest";
    private static readonly string Upgrade = Guid.NewGuid().ToString("B").ToUpperInvariant();
    private static string Family => @"HKCU:\Software\Microsoft\Installer\UpgradeCodes\" + MsiReader.PackedGuid(Upgrade);
    private static string Clean => $"Remove-Item -Path {Q(Uninstall)}, {Q(Family)} -Recurse -Force -ErrorAction SilentlyContinue";
    private static string Entry(string name, string version) => $"$null = New-Item -Path {Q(Uninstall)} -Force; $null = New-ItemProperty -Path {Q(Uninstall)} -Name DisplayName -Value {Q(name)} -Force; $null = New-ItemProperty -Path {Q(Uninstall)} -Name DisplayVersion -Value {Q(version)} -Force";

    private static PackageSettings OfUser(string type = "EXE")
    {
        var s = Fakes.Settings(type);
        s.InstallBehavior = "User";
        s.UpdateOnly = true;
        s.UninstallPattern = "J365 Requirement*";
        s.DetectionNamePattern = "J365 Requirement*";
        return s;
    }

    [Fact]
    public void Only_a_device_that_already_has_some_version_meets_the_requirement()
    {
        if (!OperatingSystem.IsWindows()) return;
        // Any version, the older ones above all: they are the reason of the package.
        Assert.Equal(new[] { "NotInstalled#0", "NotInstalled#0", "Installed#0", "Installed#0", "NotInstalled#0" }, Answers(OfUser(),
            Entry("Another program", "1.0"), Entry("J365 Requirement 0.9", "0.9"), Entry("J365 Requirement", "9.0"), Clean));
    }

    [Fact]
    public void A_version_of_the_same_MSI_under_another_name_meets_the_requirement()
    {
        if (!OperatingSystem.IsWindows()) return;
        var s = OfUser("MSI");
        s.MsiUpgradeCode = Upgrade;
        s.MsiMajorUpgrade = true;
        Assert.Equal(new[] { "NotInstalled#0", "NotInstalled#0", "Installed#0" }, Answers(s,
            $"$null = New-Item -Path {Q(Family)} -Force", $"$null = New-ItemProperty -Path {Q(Family)} -Name ('A' * 32) -Value '' -Force"));
    }

    [Fact]
    public void An_application_found_by_its_file_meets_the_requirement_by_its_file()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var tmp = new TempFolder();
        var s = OfUser();
        s.DetectionMethod = "File";
        s.DetectionFilePath = Path.Combine(tmp.Path, "Contábil.exe");
        Assert.Equal(new[] { "NotInstalled#0", "Installed#0" }, Answers(s, $"[System.IO.File]::WriteAllText({Q(s.DetectionFilePath)}, 'x')"));
    }

    /// <summary>
    /// The functions of the generated script, with stand-ins of the toolkit: an uninstaller takes the entry of the tests away and
    /// the setup puts it back, or ends with the code in $script:setup.
    /// </summary>
    private static string Functions(PackageSettings s, TempFolder tmp)
    {
        string file = Path.Combine(tmp.Path, "deploy.ps1");
        File.WriteAllText(file, HereInstead(ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe")), new UTF8Encoding(true));
        return Release320ActionTests.Toolkit + $$"""
$ast = [System.Management.Automation.Language.Parser]::ParseFile({{Q(file)}}, [ref]$null, [ref]$null)
foreach ($f in $ast.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.FunctionDefinitionAst] }) { . ([scriptblock]::Create($f.Extent.Text)) }
$script:j365NotStarted = @()
$script:j365UsersServed = $false
$script:setup = 0
function Start-ADTProcess
{
    $script:exitCode = $script:setup
    if ($script:setup -ne 0) { throw "the setup returned $($script:setup)" }
    {{Entry("J365 Requirement", "2.0")}}
}
function Get-ADTApplication
{
    if (-not (Test-Path -Path {{Q(Uninstall)}})) { return }
    $entry = Get-ItemProperty -Path {{Q(Uninstall)}}
    New-Object psobject -Property @{ DisplayName = $entry.DisplayName; DisplayVersion = $entry.DisplayVersion; WindowsInstaller = $false; ProductCode = $null; UninstallString = 'C:\x\unins.exe'; QuietUninstallString = 'C:\x\unins.exe /S'; UninstallStringFilePath = 'C:\x\unins.exe'; PSChildName = 'J365RequirementTest'; PSPath = $entry.PSPath }
}
function Uninstall-ADTApplication { Remove-Item -Path {{Q(Uninstall)}} -Recurse -Force }
function Test-ADTMutexAvailability { $true }
function Close-ADTSession { param($ExitCode) $script:exitCode = $ExitCode; throw "ended with $ExitCode" }
function Update-Application([int]$Setup) { $script:setup = $Setup; try { $null = Install-ADTDeployment; 'updated' } catch { 'failed' } }
""";
    }

    /// <summary>
    /// The old version is removed before the new one is installed. A setup that fails in between leaves the device without the
    /// application: Intune must not take it for one that never had it, or the application is gone for good.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_device_left_without_the_application_by_a_failed_update_is_tried_again(bool mark)
    {
        if (!OperatingSystem.IsWindows()) return;
        using var tmp = new TempFolder();
        var s = OfUser();
        s.AppName = "J365 Requirement " + Guid.NewGuid().ToString("N");
        s.AppVersion = s.DetectionVersion = "2.0";
        s.DetectionRequireMark = mark;
        string old = Entry("J365 Requirement", "1.0");
        try
        {
            Assert.Equal(new[]
            {
                "NotInstalled#0",
                "Installed#0",
                "failed", "Installed#0",         // 1603 after the old version was removed: tried again
                "failed", "Installed#0",         // and again
                "updated", "Installed#0",
                "NotInstalled#0",                // the person removed the application: it does not come back
                "Installed#0",
                "failed", "Installed#0",
                "NotInstalled#0"                 // uninstalled from Intune while the update was pending
            }, Answers(s, Functions(s, tmp) + "\r\n" + old, "Update-Application 1603", "Update-Application 1603", "Update-Application 0", Clean, old, "Update-Application 1603", "$null = Uninstall-ADTDeployment"));
        }
        finally { Forget(s); }
    }

    /// <summary>
    /// What is pending does not hang on the clock of the device: it may have been ahead when the version before was installed (a
    /// new computer whose time was not set yet), and what ends and what starts next may fall in the same second.
    /// </summary>
    [Fact]
    public void A_failed_update_is_tried_again_whatever_the_clock_said()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var tmp = new TempFolder();
        var s = OfUser();
        s.AppName = "J365 Requirement " + Guid.NewGuid().ToString("N");
        s.AppVersion = s.DetectionVersion = "2.0";
        s.DetectionRequireMark = true;
        string old = Entry("J365 Requirement", "1.0");
        string Finished(int minutes) => $"Set-ItemProperty -Path {Q(@"HKCU:\" + ScriptGenerator.MarkKey(s))} -Name InstalledUtc -Value ([System.DateTime]::UtcNow.AddMinutes({minutes}).ToString('yyyy-MM-ddTHH:mm:ssZ'))";
        try
        {
            Assert.Equal(new[]
            {
                "NotInstalled#0",
                "Installed#0",
                "updated", "Installed#0",
                "Installed#0",                   // the clock was an hour ahead when it was installed
                "failed", "Installed#0",         // 1603 after the old version was removed: tried again
                "Installed#0",                   // a package that knows nothing of the note installs the application
                "NotInstalled#0"                 // the person removed it: it does not come back
            }, Answers(s, Functions(s, tmp) + "\r\n" + old, "Update-Application 0", Finished(60), "Update-Application 1603", old + "; " + Finished(0), Clean));
        }
        finally { Forget(s); }
    }

    /// <summary>
    /// An update that stops with the earlier version still installed leaves nothing pending: the application answers for itself,
    /// and it does not come back when the person removes it later.
    /// </summary>
    [Theory]
    [InlineData("action")]
    [InlineData("removal")]
    [InlineData("busy")]
    [InlineData("setup")]
    public void An_update_that_stops_with_the_earlier_version_installed_leaves_nothing_pending(string stopsAt)
    {
        if (!OperatingSystem.IsWindows()) return;
        using var tmp = new TempFolder();
        var s = OfUser();
        s.AppName = "J365 Requirement " + Guid.NewGuid().ToString("N");
        s.AppVersion = s.DetectionVersion = "2.0";
        const string stuck = "function Uninstall-ADTApplication { throw 'the uninstaller returned 5' }; function Wait-J365CopiesRemoved { Get-J365InstalledCopies }; ";
        string update = stopsAt switch
        {
            "removal" => stuck + "Update-Application 0",
            "busy" => stuck + "function Test-ADTMutexAvailability { $false }; Update-Application 0",
            "setup" => "Update-Application 1603",
            _ => "Update-Application 0"
        };
        // Installed over the earlier version, which is still there when the setup gives up.
        if (stopsAt == "setup") s.RemovePreviousVersions = false;
        if (stopsAt == "action") s.Actions.Add(new PackageAction { Type = "RunPowerShell", Phase = "PreInstall", ContinueOnError = false, Params = { ["Code"] = "throw 'not today'" } });
        try
        {
            Assert.Equal(new[] { "NotInstalled#0", "Installed#0", "failed", "Installed#0", "NotInstalled#0" },
                Answers(s, Functions(s, tmp) + "\r\n" + Entry("J365 Requirement", "1.0"), update, Clean));
        }
        finally { Forget(s); }
    }

    /// <summary>The requirement also counts the file of the detection, for an application that is in no list of programs.</summary>
    [Fact]
    public void An_update_that_stops_with_the_file_of_the_application_there_leaves_nothing_pending()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var tmp = new TempFolder();
        var s = OfUser();
        s.AppName = "J365 Requirement " + Guid.NewGuid().ToString("N");
        s.AppVersion = s.DetectionVersion = "2.0";
        s.RemovePreviousVersions = false;
        s.DetectionMethod = "File";
        s.DetectionFilePath = Path.Combine(tmp.Path, "Contábil.exe");
        try
        {
            Assert.Equal(new[] { "NotInstalled#0", "Installed#0", "failed", "Installed#0", "NotInstalled#0" }, Answers(s,
                Functions(s, tmp) + $"\r\n[System.IO.File]::WriteAllText({Q(s.DetectionFilePath)}, 'x')", "Update-Application 1603", $"[System.IO.File]::Delete({Q(s.DetectionFilePath)})"));
        }
        finally { Forget(s); }
    }

    /// <summary>
    /// The requirement also counts the copies of the users, which a package that runs as SYSTEM replaces. Until the package gets to
    /// them they answer for the application. From then on the copy that is left may be of somebody else: who lost theirs still gets
    /// the new version.
    /// </summary>
    [Theory]
    [InlineData(false, "NotInstalled#0")]
    [InlineData(true, "Installed#0")]
    public void The_copies_of_the_users_answer_for_the_application_until_the_package_gets_to_them(bool gotToThem, string whenTheLastOneIsGone)
    {
        if (!OperatingSystem.IsWindows()) return;
        using var tmp = new TempFolder();
        var s = OfUser();
        s.InstallBehavior = "System";
        s.AppName = "J365 Requirement " + Guid.NewGuid().ToString("N");
        s.AppVersion = s.DetectionVersion = "2.0";
        if (!gotToThem) s.Actions.Add(new PackageAction { Type = "RunPowerShell", Phase = "PreInstall", ContinueOnError = false, Params = { ["Code"] = "throw 'not today'" } });
        Assert.True(ScriptGenerator.RemovesUserCopies(s));
        // What runs as SYSTEM does not see the entry of the user, and the one who is signed in now has no copy of their own.
        const string standIns = "\r\nfunction Get-ADTApplication { }\r\nfunction Get-ADTEnvironmentTable { @{ RunAsActiveUser = $null } }\r\n";
        try
        {
            Assert.Equal(new[] { "NotInstalled#0", "Installed#0", "failed", "Installed#0", whenTheLastOneIsGone },
                Answers(s, Functions(s, tmp) + standIns + Entry("J365 Requirement", "1.0"), "Update-Application 1603", Clean));
        }
        finally { Forget(s); }
    }

    /// <summary>
    /// A computer turned off in the middle of an update keeps the note, and the earlier version when it was not removed yet. When
    /// the package of that version uninstalls it (one of 3.1, or one for every device: it takes its mark away and knows nothing of
    /// the note), the application was asked to leave and does not come back.
    /// </summary>
    [Fact]
    public void An_application_that_its_earlier_package_uninstalled_does_not_come_back()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var tmp = new TempFolder();
        using var tmpBefore = new TempFolder();
        var s = OfUser();
        s.AppName = "J365 Requirement " + Guid.NewGuid().ToString("N");
        s.AppVersion = s.DetectionVersion = "2.0";
        s.DetectionRequireMark = true;
        var before = s.Clone();
        before.UpdateOnly = false;
        string notes = Q(@"HKCU:\" + ScriptGenerator.PendingRoot), mark = Q(@"HKCU:\" + ScriptGenerator.MarkKey(s));
        string turnedOff = $"if (-not (Test-Path -Path {notes})) {{ $null = New-Item -Path {notes} }}; Set-ItemProperty -Path {notes} -Name {Q(ScriptGenerator.MarkId(s))} -Value (Get-ItemProperty -Path {mark}).InstalledUtc";
        try
        {
            Assert.Equal(new[]
            {
                "NotInstalled#0",
                "installed", "Installed#0",      // the earlier package installs and leaves its mark
                "Installed#0",                   // the update started, and the computer was turned off
                "NotInstalled#0"                 // the earlier package uninstalls
            }, Answers(s, Functions(before, tmpBefore) + "\r\n$null = Install-ADTDeployment; 'installed'", turnedOff, "$null = Uninstall-ADTDeployment"));
            // The same, turned off when the earlier version was already gone: nobody asked it to leave, and the update is tried again.
            Assert.Equal(new[] { "NotInstalled#0", "installed", "Installed#0", "Installed#0", "Installed#0" },
                Answers(s, Functions(before, tmp) + "\r\n$null = Install-ADTDeployment; 'installed'", turnedOff, Clean));
        }
        finally { Forget(s); }
    }

    /// <summary>Nothing stays on the computer that ran the tests.</summary>
    private static void Forget(PackageSettings s)
    {
        using var user = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"SOFTWARE\J365\IntunePSApp", true);
        user?.OpenSubKey("Apps", true)?.DeleteSubKeyTree(ScriptGenerator.MarkId(s), false);
        bool empty = false;
        using (var pending = user?.OpenSubKey("PendingUpdates", true))
        {
            pending?.DeleteValue(ScriptGenerator.MarkId(s), false);
            empty = pending is { ValueCount: 0, SubKeyCount: 0 };
        }
        if (empty) user.DeleteSubKey("PendingUpdates", false);
    }

    [Fact]
    public void A_package_that_moves_the_copies_of_the_users_counts_them()
    {
        var s = Fakes.Settings();
        s.UpdateOnly = true;
        Assert.True(ScriptGenerator.RemovesUserCopies(s));
        string script = ScriptGenerator.RequirementScript(s);
        Assert.Contains("[Microsoft.Win32.Registry]::Users", script);
        Ps.AssertParses(script);
        s.PerUserCopies = PerUserCopies.Ignore;
        script = ScriptGenerator.RequirementScript(s);
        Assert.DoesNotContain("[Microsoft.Win32.Registry]::Users", script);
        Ps.AssertParses(script);
        // Installed over the old version, without removing anything: a copy of one user would stay beside the new one.
        s = Fakes.Settings();
        s.UpdateOnly = true;
        s.RemovePreviousVersions = false;
        script = ScriptGenerator.RequirementScript(s);
        Assert.DoesNotContain("[Microsoft.Win32.Registry]::Users", script);
        Ps.AssertParses(script);
    }

    /// <summary>A program this computer has for everyone and not for the user who runs the tests; null when there is none.</summary>
    private static string InstalledForTheComputer()
    {
        static List<string> NamesIn(Microsoft.Win32.RegistryHive hive)
        {
            using var root = Microsoft.Win32.RegistryKey.OpenBaseKey(hive, Microsoft.Win32.RegistryView.Registry64);
            using var list = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            var names = new List<string>();
            foreach (string sub in list?.GetSubKeyNames() ?? Array.Empty<string>())
                using (var entry = list.OpenSubKey(sub))
                    if (entry?.GetValue("DisplayName") is string name) names.Add(name);
            return names;
        }
        var ofUser = NamesIn(Microsoft.Win32.RegistryHive.CurrentUser);
        return NamesIn(Microsoft.Win32.RegistryHive.LocalMachine).FirstOrDefault(n => System.Text.RegularExpressions.Regex.IsMatch(n, @"^[A-Za-z][A-Za-z0-9 .\-]{4,}$") && !ofUser.Contains(n, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// A package that runs as the user cannot replace the copy of the computer (it leaves it alone): where that is the only one,
    /// "update" would put a second copy beside it.
    /// </summary>
    [Fact]
    public void A_package_of_the_user_does_not_count_the_copy_of_the_computer()
    {
        if (!OperatingSystem.IsWindows() || InstalledForTheComputer() is not string name) return;
        var s = OfUser();
        s.UninstallPattern = s.DetectionNamePattern = name;
        Assert.Equal(new[] { "NotInstalled#0" }, Answers(s));
        s.InstallBehavior = "System";
        Assert.Equal(new[] { "Installed#0" }, Answers(s));
    }

    // ------------------------------------------------------------------ the publication

    private static string Package(TempFolder tmp, Action<JsonObject> change = null, string requirement = null)
    {
        string script = Release28Tests.Package(tmp);
        string file = Path.Combine(Path.GetDirectoryName(script)!, PackageLayout.MetadataFile);
        var meta = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        if (requirement != null)
        {
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(script)!, "Requirement_Contoso_Tool.ps1"), requirement, Encoding.ASCII);
            meta["requirementScript"] = "Requirement_Contoso_Tool.ps1";
        }
        change?.Invoke(meta);
        File.WriteAllText(file, meta.ToJsonString(), new UTF8Encoding(false));
        return script;
    }

    private static string Requirement()
    {
        var s = Fakes.Settings();
        s.UpdateOnly = true;
        return ScriptGenerator.RequirementScript(s);
    }

    private static string Decoded(JsonNode rule) => Encoding.UTF8.GetString(Convert.FromBase64String((string)rule["scriptContent"]!));

    [Fact]
    public void A_new_app_asks_for_what_the_package_asks()
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        string text = Requirement();
        string script = Package(tmp, m => { m["maximumInstallationTimeInMinutes"] = 180; m["minimumFreeDiskSpaceInMB"] = 20480; m["installExperience"] = "user"; }, text);
        var (exit, output, _) = Release28Tests.Publish(script, mock, "-EnforceSignatureCheck");
        Assert.True(exit == 0, output);
        Assert.Contains("20480 MB", output);
        var body = JsonNode.Parse(mock.Requests("POST", Apps).First(c => c.Path.EndsWith(Apps, StringComparison.Ordinal)).Body)!;
        Assert.Equal(180, (int)body["installExperience"]!["maxRunTimeInMinutes"]!);
        Assert.Equal(20480, (int)body["minimumFreeDiskSpaceInMB"]!);
        var rule = Assert.Single(body["requirementRules"]!.AsArray())!;
        Assert.Equal("#microsoft.graph.win32LobAppPowerShellScriptRequirement", (string)rule["@odata.type"]);
        Assert.Equal(("string", "equal", ScriptGenerator.RequirementMet), ((string)rule["detectionType"], (string)rule["operator"], (string)rule["detectionValue"]));
        Assert.Equal(("Requirement_Contoso_Tool.ps1", "user", false, true), ((string)rule["displayName"], (string)rule["runAsAccount"], (bool)rule["runAs32Bit"]!, (bool)rule["enforceSignatureCheck"]!));
        Assert.Equal(text, Decoded(rule));
    }

    /// <summary>
    /// With Replace, Intune uninstalls the earlier version before the package starts. Interrupted there, the device has no version
    /// left and no longer meets the requirement: who publishes such a package is told, and nobody else is.
    /// </summary>
    [Theory]
    [InlineData(true, "Replace", true)]
    [InlineData(true, "Update", false)]
    [InlineData(false, "Replace", false)]
    public void Intune_should_not_remove_the_version_a_package_only_updates(bool updateOnly, string type, bool told)
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        var (exit, output, _) = Release28Tests.Publish(Package(tmp, null, updateOnly ? Requirement() : null), mock, $"-IfExists Supersede -SupersedenceType {type} -ValidateOnly");
        Assert.True(exit == 0, output);
        Assert.Contains("(" + type.ToLowerInvariant() + ")", output);
        Assert.Equal(told, output.Contains("This package only updates", StringComparison.Ordinal));
    }

    [Fact]
    public void An_app_without_requirements_sends_none()
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        var (exit, output, _) = Release28Tests.Publish(Package(tmp), mock, "");
        Assert.True(exit == 0, output);
        var body = JsonNode.Parse(mock.Requests("POST", Apps).First(c => c.Path.EndsWith(Apps, StringComparison.Ordinal)).Body)!.AsObject();
        Assert.False(body.ContainsKey("requirementRules"));
        Assert.False(body.ContainsKey("minimumFreeDiskSpaceInMB"));
    }

    private static JsonObject Registry() => new JsonObject { ["@odata.type"] = "#microsoft.graph.win32LobAppRegistryRequirement", ["operator"] = "equal", ["detectionValue"] = "HQ", ["keyPath"] = @"HKLM\SOFTWARE\Contoso", ["valueName"] = "Site", ["detectionType"] = "string" };

    private static JsonObject Ours(string content) => new JsonObject
    {
        ["@odata.type"] = "#microsoft.graph.win32LobAppPowerShellScriptRequirement", ["displayName"] = "Requirement_Contoso_Tool_1.9.0.ps1", ["operator"] = "equal", ["detectionValue"] = "Installed",
        ["detectionType"] = "string", ["scriptContent"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(content))
    };

    private static JsonObject Updated(TempFolder tmp, IntuneGraphMock mock, string script, out string output)
    {
        var (exit, text, r) = Release28Tests.Publish(script, mock, "-IfExists Update");
        output = text;
        Assert.True(exit == 0, text);
        Assert.Equal("updated", r.Action);
        return JsonNode.Parse(mock.Requests("PATCH", Apps + "/" + Old).Last().Body)!.AsObject();
    }

    [Fact]
    public void An_update_replaces_its_own_requirement_and_keeps_those_of_the_admin_center()
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        var app = IntuneGraphMock.Win32App(Old, "Contoso Tool", "1.9.0", "2026-01-10T10:00:00Z");
        // Written once: the script says the minute it was generated.
        string requirement = Requirement();
        app["requirementRules"] = new JsonArray(Registry(), Ours(requirement.Replace("Contoso App", "Contoso Old")));
        app["minimumFreeDiskSpaceInMB"] = 500;
        app["installExperience"] = new JsonObject { ["maxRunTimeInMinutes"] = 240 };
        mock.Existing.Add(app);
        var body = Updated(tmp, mock, Package(tmp, null, requirement), out string output);

        var rules = body["requirementRules"]!.AsArray();
        Assert.Equal(2, rules.Count);
        Assert.Equal(@"HKLM\SOFTWARE\Contoso", (string)rules[0]!["keyPath"]);
        Assert.Equal(requirement, Decoded(rules[1]));
        // What the package does not ask for stays as the administrator left it, and it is said.
        Assert.False(body.ContainsKey("minimumFreeDiskSpaceInMB"));
        Assert.Contains("500 MB", output);
        Assert.Equal(240, (int)body["installExperience"]!["maxRunTimeInMinutes"]!);
        Assert.Contains("240 minutes", output);
    }

    [Fact]
    public void A_package_for_everyone_takes_the_requirement_of_the_previous_one_away()
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        var app = IntuneGraphMock.Win32App(Old, "Contoso Tool", "1.9.0", "2026-01-10T10:00:00Z");
        app["requirementRules"] = new JsonArray(Ours(Requirement()), Registry());
        mock.Existing.Add(app);
        var body = Updated(tmp, mock, Package(tmp, m => m["maximumInstallationTimeInMinutes"] = 90), out string output);
        Assert.Equal(@"HKLM\SOFTWARE\Contoso", (string)Assert.Single(body["requirementRules"]!.AsArray())!["keyPath"]);
        Assert.Contains("only where the application was already installed", output);
        Assert.Equal(90, (int)body["installExperience"]!["maxRunTimeInMinutes"]!);

        // Only rules of the administrator: they are not even sent.
        app["requirementRules"] = new JsonArray(Registry());
        Assert.False(Updated(tmp, mock, Package(new TempFolder()), out _).ContainsKey("requirementRules"));
    }

    [Fact]
    public void A_requirement_that_is_missing_or_not_a_script_stops_before_the_sign_in()
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        string script = Package(tmp, m => m["requirementScript"] = "Requirement_Missing.ps1");
        var (exit, output, r) = Release28Tests.Publish(script, mock, "");
        Assert.Equal(1, exit);
        Assert.Contains("Requirement_Missing.ps1", r.Error + output);
        Assert.Empty(mock.Calls);
    }

    // ------------------------------------------------------------------ the editor, the batch and the command line

    [Fact]
    public void The_editor_keeps_the_choices_and_refuses_what_is_not_a_number() => Screen.Run(async () =>
    {
        using var tmp = new TempFolder();
        var editor = new MainWindow().Editor;
        var s = Fakes.Settings();
        s.InstallerPath = SampleInstallers.Contoso1;
        s.MaxInstallMinutes = 180;
        s.MinimumFreeDiskMB = 20480;
        s.UpdateOnly = true;
        string file = tmp.File("project.json", JsonSerializer.Serialize(s, Json.Options));
        await editor.LoadProjectAsync(file);
        Assert.Equal(("180", "20480", true), (editor.TxtInstallTime.Text, editor.TxtFreeDisk.Text, editor.ChkUpdateOnly.IsChecked));
        Assert.False(editor.HasUnsavedChanges);

        editor.TxtInstallTime.Text = "";
        editor.TxtFreeDisk.Text = "";
        editor.ChkUpdateOnly.IsChecked = false;
        Assert.True(editor.HasUnsavedChanges);
        var plain = Screen.Collect(editor);
        Assert.Equal((0, 0, false), (plain.MaxInstallMinutes, plain.MinimumFreeDiskMB, plain.UpdateOnly));

        editor.TxtInstallTime.Text = "two hours";
        editor.TxtFreeDisk.Text = "a lot";
        var errors = Screen.InputErrors(editor);
        Assert.Contains(T("Val_InstallTime"), errors);
        Assert.Contains(T("Val_FreeDisk"), errors);
    });

    [Fact]
    public void A_batch_a_kit_and_the_command_line_ask_for_the_same()
    {
        var o = new BatchOptions();
        Assert.Null(CommandLine.Apply(o, new[] { "--batch", "7zip.7zip", "--update-only", "--install-time", "120", "--disk-space", "4096" }));
        Assert.Equal((true, 120, 4096), (o.UpdateOnly, o.MaxInstallMinutes, o.MinimumFreeDiskMB));
        Assert.Null(CommandLine.Problem(new[] { "--build", "project.json", "--update-only", "--install-time", "120", "--disk-space", "4096" }));
        foreach (string wrong in new[] { "0", "1441", "two" }) Assert.Contains("--install-time", CommandLine.Apply(new BatchOptions(), new[] { "--batch", "a", "--install-time", wrong }));
        Assert.Contains("--disk-space", CommandLine.Apply(new BatchOptions(), new[] { "--batch", "a", "--disk-space", "10GB" }));

        var s = Fakes.Settings();
        BatchPackager.ApplyOptions(s, o);
        Assert.Equal((true, 120, 4096), (s.UpdateOnly, s.MaxInstallMinutes, s.MinimumFreeDiskMB));
        // A batch that does not say it keeps what the package has.
        BatchPackager.ApplyOptions(s, new BatchOptions());
        Assert.Equal((true, 120, 4096), (s.UpdateOnly, s.MaxInstallMinutes, s.MinimumFreeDiskMB));

        using var tmp = new TempFolder();
        string kit = Path.Combine(tmp.Path, "team.j365batch.json");
        BatchPackager.SaveManifest(kit, Array.Empty<BatchItem>(), o);
        var read = new BatchOptions();
        read.Apply(BatchPackager.LoadManifest(kit));
        Assert.Equal((true, 120, 4096), (read.UpdateOnly, read.MaxInstallMinutes, read.MinimumFreeDiskMB));
        // A kit of 3.1.0 never heard of it, and one that uses none of it does not mention it.
        BatchPackager.SaveManifest(kit, Array.Empty<BatchItem>(), new BatchOptions());
        foreach (string name in new[] { "UpdateOnly", "MaxInstallMinutes", "MinimumFreeDiskMB" }) Assert.DoesNotContain(name, File.ReadAllText(kit));
        File.WriteAllText(kit, "{ \"Apps\": [ \"a\" ], \"MaxInstallMinutes\": 5000 }");
        Assert.Contains("MaxInstallMinutes", Assert.Throws<InvalidDataException>(() => BatchPackager.LoadManifest(kit)).Message);
    }

    private static CatalogApp StoreApp() => new CatalogApp { Id = "9PM860492SZD", Name = "Store App", Version = "1.0", IsStore = true };

    [Fact]
    public async System.Threading.Tasks.Task An_application_of_the_Store_is_never_sent_to_everyone_as_an_update()
    {
        // Intune has no requirement script for the Store: "only where it already is" would install it on every device.
        string before = Environment.GetEnvironmentVariable("J365_STORE_API");
        Environment.SetEnvironmentVariable("J365_STORE_API", "http://127.0.0.1:9");
        try
        {
            async System.Threading.Tasks.Task<BatchItem> Run(BatchOptions o)
            {
                var item = Assert.Single(BatchPackager.Plan(new[] { StoreApp() }, new AppConfig()));
                await BatchPackager.RunAsync(new[] { item }, o, System.Threading.CancellationToken.None);
                return item;
            }
            var left = await Run(new BatchOptions { Publish = true, UpdateOnly = true, AssignIntent = "required", AssignTo = "AllDevices" });
            Assert.Equal((BatchState.Skipped, T("Batch_StoreNoUpdateOnly")), (left.State, left.Message));
            // Removing it is another matter, and so is a batch for everyone: both go on to the Store (which does not answer here).
            Assert.Equal(BatchState.PublishFailed, (await Run(new BatchOptions { Publish = true, UpdateOnly = true, AssignIntent = "uninstall", AssignTo = "AllDevices" })).State);
            Assert.Equal(BatchState.PublishFailed, (await Run(new BatchOptions { Publish = true })).State);
        }
        finally { Environment.SetEnvironmentVariable("J365_STORE_API", before); }
    }

    [Fact]
    public void A_name_shared_with_other_applications_stops_a_package_that_only_updates() => Lang.With("en", () =>
    {
        var app = new CatalogApp { Id = "Contoso.App", Name = "Contoso", Version = "2.0" };
        using var catalog = TestCatalog.With(app, new CatalogApp { Id = "Contoso.Tools", Name = "Contoso Tools", Version = "1.0" });
        var s = Fakes.Settings();
        s.CatalogId = app.Id;
        s.UninstallPattern = "Contoso*";
        s.RemovePreviousVersions = false;
        Assert.DoesNotContain(BatchPackager.Blockers(s, null, app), b => b.Contains("Contoso Tools"));
        // Installed over the others, it does not remove them; but a device that only has them would receive the application.
        s.UpdateOnly = true;
        Assert.Contains(T("Batch_OthersMatchUpdate", "Contoso*", "Contoso Tools"), BatchPackager.Blockers(s, null, app));
    });

    [Fact]
    public void The_window_of_the_batch_shows_the_choice_and_keeps_what_it_does_not_show() => Screen.Run(async () =>
    {
        var kit = new BatchManifest { Apps = new List<string> { "9PM860492SZD" }, Publish = true, UpdateOnly = true, MaxInstallMinutes = 120, MinimumFreeDiskMB = 4096 };
        var w = new BatchWindow(new[] { StoreApp() }, kit);
        w.Show();
        Assert.True(w.ChkUpdateOnly.IsChecked);
        Assert.Contains(T("Batch_KitTime", 120), w.DefaultsHint.Text);
        Assert.Contains(T("Batch_KitDisk", 4096), w.DefaultsHint.Text);
        BatchOptions Options() => (BatchOptions)typeof(BatchWindow).GetMethod("Options", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(w, null);
        Assert.Equal((true, 120, 4096), (Options().UpdateOnly, Options().MaxInstallMinutes, Options().MinimumFreeDiskMB));
        w.ChkUpdateOnly.IsChecked = false;
        Assert.False(Options().UpdateOnly);
        w.Close();
        await Screen.Idle();
    });
}
