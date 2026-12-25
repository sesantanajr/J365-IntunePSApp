using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using J365.IntunePSApp.Core;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: the ready-made actions, run in Windows PowerShell 5.1 as the devices do.</summary>
public class Release320ActionTests
{
    /// <summary>
    /// What the actions use of PSAppDeployToolkit, with its behaviour: the exit code of a process becomes the one of the
    /// session before a failure is thrown, and Copy-ADTFile reads -Path as a wildcard and says nothing when it finds no file.
    /// </summary>
    internal const string Toolkit = """
$ErrorActionPreference = 'Stop'
$script:exitCode = 0
$script:codes = @{}
$script:log = New-Object System.Collections.ArrayList
$script:seen = New-Object System.Collections.ArrayList
$adtSession = New-Object psobject -Property @{ DirFiles = 'Files'; DirSupportFiles = 'SupportFiles'; DeploymentType = 'Install'; InstallPhase = ''; LogPath = 'Logs'; InstallName = 'Contoso'; AppProcessesToClose = @() }
$adtSession | Add-Member -MemberType ScriptMethod -Name GetExitCode -Value { $script:exitCode }
$adtSession | Add-Member -MemberType ScriptMethod -Name SetExitCode -Value { param($code) $script:exitCode = $code }
function Write-ADTLogEntry { param($Message, $Severity) $null = $script:log.Add([System.String]$Message) }
function Start-ADTProcess
{
    param($FilePath, $ArgumentList, $SuccessExitCodes = @(0, 1641, 3010), $IgnoreExitCodes, [switch]$WaitForMsiExec, [switch]$WaitForChildProcesses)
    if ($IgnoreExitCodes) { return }
    $script:exitCode = $script:codes[[System.IO.Path]::GetFileName($FilePath)]
    if ($SuccessExitCodes -notcontains $script:exitCode) { throw "$FilePath returned $($script:exitCode)" }
}
function Start-ADTMsiProcess { param($Action, $FilePath, $AdditionalArgumentList, $SuccessExitCodes = @(0, 1641, 3010)) Start-ADTProcess -FilePath $FilePath -SuccessExitCodes $SuccessExitCodes }
function Uninstall-ADTApplication { param($Name, $NameMatch, $ApplicationType, $ArgumentList, $FilterScript, [switch]$WaitForChildProcesses) if ($ApplicationType -eq 'MSI') { Start-ADTProcess -FilePath 'uninstall' } }
function Copy-ADTFile { param($Path, $Destination, [switch]$Recurse, $FileCopyMode) if (-not (Test-Path -LiteralPath $Destination)) { $null = New-Item -Path $Destination -ItemType Directory -Force }; Copy-Item -Path $Path -Destination $Destination -Recurse:$Recurse -Force }
function Show-ADTInstallationWelcome { param([switch]$CheckDiskSpace) }
function Show-ADTInstallationProgress { param($StatusMessage) }

""";

    private static PackageAction Action(string type, bool goOn, params (string Key, string Value)[] values)
    {
        var a = new PackageAction { Type = type, Phase = "PostInstall", ContinueOnError = goOn };
        foreach (var (key, value) in values) a.Params[key] = value;
        return a;
    }

    private static string Code(PackageAction a, bool userContext = false) => string.Join("\r\n", ActionCatalog.Generate(a, userContext));

    private static PackageAction Script(string code, string phase = "PostInstall")
    {
        var a = Action("RunPowerShell", true, ("Code", code));
        a.Phase = phase;
        return a;
    }

    private static string[] Lines(string output) => output.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();

    // ------------------------------------------------------------------ the exit code of the package

    [Fact]
    public void An_action_that_ran_does_not_change_the_exit_code_the_installer_left()
    {
        var dependency = new[] { ("Source", "dep.exe"), ("Arguments", "/quiet"), ("SuccessCodes", "0, 1638, 3010, 1641") };
        var program = new[] { ("Source", "Package"), ("FilePath", "tool.exe"), ("IgnoreExitCode", "false") };
        var cases = new List<(string Name, PackageAction Action, int Before, string File, int Code, string Expected)>
        {
            // The restart the installer asked for is not lost.
            ("reg after 3010", Action("ImportRegFile", true, ("Source", "a.reg")), 3010, "reg.exe", 0, "3010"),
            ("reg after 3010, strict", Action("ImportRegFile", false, ("Source", "a.reg")), 3010, "reg.exe", 0, "3010"),
            ("dependency after 3010", Action("InstallDependency", true, dependency), 3010, "dep.exe", 0, "3010"),
            ("dependency after 1641, strict", Action("InstallDependency", false, dependency), 1641, "dep.exe", 0, "1641"),
            ("program after 3010", Action("RunProgram", true, program), 3010, "tool.exe", 0, "3010"),
            ("uninstall after 3010", Action("UninstallApp", true, ("NamePattern", "Old App*")), 3010, "uninstall", 0, "3010"),
            // "Another version is already installed" is fine for the dependency and says nothing about the package.
            ("dependency 1638", Action("InstallDependency", true, dependency), 0, "dep.exe", 1638, "0"),
            ("dependency 1638, strict", Action("InstallDependency", false, dependency), 0, "dep.exe", 1638, "0"),
            // A restart the action itself needs is reported.
            ("dependency 3010", Action("InstallDependency", true, dependency), 0, "dep.exe", 3010, "3010"),
            ("dependency 1641, strict", Action("InstallDependency", false, dependency), 0, "dep.exe", 1641, "1641"),
            // A failure: logged and forgotten, or the failure of the package.
            ("dependency fails", Action("InstallDependency", true, dependency), 3010, "dep.exe", 1603, "3010"),
            ("dependency fails, strict", Action("InstallDependency", false, dependency), 0, "dep.exe", 1603, "failed 1603"),
        };
        var run = new StringBuilder(Toolkit);
        foreach (var c in cases)
            run.Append($"$script:exitCode = {c.Before}; $script:codes = @{{ '{c.File}' = {c.Code} }}\r\ntry\r\n{{\r\n{Code(c.Action)}\r\n    \"$($script:exitCode)\"\r\n}}\r\ncatch {{ \"failed $($script:exitCode)\" }}\r\n");
        string text = run.ToString();
        Ps.AssertParses(text);
        var got = Lines(Ps.Run(text));
        Assert.Equal(cases.Select(c => c.Name + ": " + c.Expected), cases.Select((c, i) => c.Name + ": " + (i < got.Length ? got[i] : "nothing")));
    }

    [Fact]
    public void A_script_of_the_user_may_still_choose_the_exit_code()
    {
        string run = Toolkit + "$script:exitCode = 0\r\n" + Code(Script("$adtSession.SetExitCode(3010)")) + "\r\n\"$($script:exitCode)\"";
        Assert.Equal("3010", Ps.Run(run));
    }

    /// <summary>The installation of a package, run with the stand-ins of the toolkit; what is "installed" comes from <paramref name="copies"/>.</summary>
    private static string Install(PackageSettings s, string setup, string after = "\"$($script:exitCode)\"")
    {
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Ps.AssertParses(script);
        int start = script.IndexOf("function Install-ADTDeployment", StringComparison.Ordinal);
        int end = script.IndexOf("function Uninstall-ADTDeployment", start, StringComparison.Ordinal);
        return Ps.Run(Toolkit + """
function Test-J365InstallerBusy { param($SetupName) $false }
function Get-J365InstalledCopies { $script:copies }
function Format-J365Copies { param($Application) 'copies' }
function Wait-J365CopiesRemoved { }
function Remove-J365InstalledCopy { param($Application) $script:exitCode = 0 }
function Invoke-J365UserCleanup { }
$script:copies = @()

""" + setup + "\r\n" + script.Substring(start, end - start) + "\r\ntry { Install-ADTDeployment; " + after + " } catch { \"failed $($script:exitCode): $($_.Exception.Message)\" }");
    }

    /// <summary>The uninstallation of a package with one copy installed for each code, which its removal leaves in the session.</summary>
    private static string Uninstall(PackageSettings s, string removals, string setup = "")
    {
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        int start = script.IndexOf("function Uninstall-ADTDeployment", StringComparison.Ordinal);
        int end = script.IndexOf("function Repair-ADTDeployment", start, StringComparison.Ordinal);
        return Ps.Run(Toolkit + $$"""
function Test-J365InstallerBusy { param($SetupName) $false }
function Get-J365InstalledCopies { {{removals}} }
function Remove-J365InstalledCopy { param($Application) $script:exitCode = $Application }
function Wait-J365CopiesRemoved { }
function Invoke-J365UserCleanup { }

""" + setup + "\r\n" + script.Substring(start, end - start) + "\r\ntry { Uninstall-ADTDeployment; \"$($script:exitCode)\" } catch { \"failed $($script:exitCode): $($_.Exception.Message)\" }");
    }

    private static PackageSettings Plain(string type = "EXE")
    {
        var s = Fakes.Settings(type);
        s.ProcessesToClose.Clear();
        s.KeepNewerVersion = false;
        s.DetectionRequireMark = false;
        s.RemovePreviousVersions = false;
        return s;
    }

    [Theory]
    [InlineData(3010, 0, "3010")]     // the runtime needs a restart, the application does not
    [InlineData(1641, 0, "3010")]
    [InlineData(3010, 1641, "1641")]
    [InlineData(0, 3010, "3010")]
    [InlineData(1638, 0, "0")]
    [InlineData(0, 0, "0")]
    public void A_restart_a_dependency_needs_is_still_reported_after_the_installation(int dependency, int installer, string expected)
    {
        foreach (bool removes in new[] { false, true })
        {
            var s = Plain();
            s.RemovePreviousVersions = removes;
            var dep = Action("InstallDependency", true, ("Source", "vc.exe"), ("SuccessCodes", "0, 1638, 3010, 1641"));
            dep.Phase = "PreInstall";
            s.Actions.Add(dep);
            Assert.Equal(expected, Install(s, $"$script:codes = @{{ 'vc.exe' = {dependency}; 'setup.exe' = {installer} }}; $script:copies = @('old')"));
        }
    }

    [Fact]
    public void A_restart_a_dependency_needs_does_not_hide_an_installation_that_failed()
    {
        var s = Plain();
        var dep = Action("InstallDependency", true, ("Source", "vc.exe"));
        dep.Phase = "PreInstall";
        s.Actions.Add(dep);
        Assert.StartsWith("failed 1603", Install(s, "$script:codes = @{ 'vc.exe' = 3010; 'setup.exe' = 1603 }"));
        // Nothing is added to the installation of a package whose pre-install actions start no process.
        string plain = ScriptGenerator.DeployScript(Fakes.Template, Plain(), "setup.exe");
        Assert.DoesNotContain("j365RestartNeeded", plain.Substring(0, plain.IndexOf("function Uninstall-ADTDeployment", StringComparison.Ordinal)));
    }

    // The next copy, or the application itself, replaced the restart that the removal before it had asked for.
    [Theory]
    [InlineData("3010, 0", 0, "3010")]
    [InlineData("0, 3010", 0, "3010")]
    [InlineData("1641, 0", 0, "3010")]
    [InlineData("0, 1641", 0, "1641")]
    [InlineData("0", 3010, "3010")]      // an action before the removal
    [InlineData("", 3010, "3010")]
    [InlineData("0, 0", 0, "0")]
    public void A_restart_asked_for_while_uninstalling_is_reported(string removals, int before, string expected)
    {
        var s = Plain();
        var tool = Action("RunProgram", true, ("Source", "Package"), ("FilePath", "tool.exe"), ("IgnoreExitCode", "false"));
        tool.Phase = "PreUninstall";
        s.Actions.Add(tool);
        Assert.Equal(expected, Uninstall(s, removals, $"$script:codes = @{{ 'tool.exe' = {before} }}"));
    }

    // The toolkit keeps the code of the uninstallers it starts for an MSI, and not of an .exe (a WiX bundle that needs a restart).
    [Theory]
    [InlineData("/S", 3010, "3010")]
    [InlineData("/S", 1641, "3010")]
    [InlineData("/S", 0, "0")]
    [InlineData("", 3010, "3010")]
    [InlineData("", 0, "0")]
    public void The_restart_an_exe_uninstaller_asks_for_is_reported(string switches, int code, string expected)
    {
        var s = Plain();
        s.UninstallExeArgs = switches;
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        int start = script.IndexOf("function Get-J365InstalledCopies", StringComparison.Ordinal);
        int end = script.IndexOf("function Install-ADTDeployment", StringComparison.Ordinal);
        Assert.Equal(expected, Ps.Run(Toolkit + script.Substring(start, end - start) + $$"""

function Uninstall-ADTApplication { param($InstalledApplication, $ArgumentList, [switch]$WaitForChildProcesses, [switch]$PassThru) if ($PassThru) { [pscustomobject]@{ ExitCode = {{code}} } } }
Remove-J365InstalledCopy -Application ([pscustomobject]@{ DisplayName = 'Contoso'; DisplayVersion = '1.0'; WindowsInstaller = $false; UninstallString = 'C:\x\u.exe'; QuietUninstallString = 'C:\x\u.exe /quiet'; PSChildName = 'Contoso' })
"$($script:exitCode)"
"""));
    }

    // ------------------------------------------------------------------ Windows Installer busy with another installation

    /// <summary>What PSAppDeployToolkit 4.1.8 throws when its wait for Windows Installer is over: an exception without an exit code.</summary>
    private const string Busy = """
function Start-ADTProcess { param($FilePath, $ArgumentList, $SuccessExitCodes, [switch]$WaitForMsiExec, [switch]$WaitForChildProcesses) throw (New-Object System.Threading.SynchronizationLockException 'Another MSI installation is already in progress') }
function Start-ADTMsiProcess { param($Action, $FilePath, $AdditionalArgumentList, $SuccessExitCodes) Start-ADTProcess -FilePath $FilePath }
function Exit-J365Deployment { param($ExitCode, $Message) $script:exitCode = $ExitCode; throw $Message }

""";

    // The package ended with 60001 (a failure, tried again hours later) when nothing had been started.
    [Theory]
    [InlineData("MSI")]
    [InlineData("EXE")]
    public void An_installation_that_only_waited_for_Windows_Installer_is_tried_again(string type)
    {
        Assert.StartsWith("failed 1618", Install(Plain(type), Busy));
        // A minor update of the MSI (same product code) is another command.
        if (type == "MSI")
        {
            var s = Plain(type);
            s.MsiProductCode = "{11111111-2222-3333-4444-555555555555}";
            foreach (string installed in new[] { "1.0", "9.0" })
                Assert.StartsWith("failed 1618", Install(s, Busy + $"function Get-ADTApplication {{ [pscustomobject]@{{ DisplayName = 'Contoso'; DisplayVersion = '{installed}'; ProductCode = 'x' }} }}"));
        }
        // What the installer answered is still the answer.
        Assert.StartsWith("failed 1603", Install(Plain(type), "$script:codes = @{ 'setup.exe' = 1603 }"));
        Assert.Equal("3010", Install(Plain(type), "$script:codes = @{ 'setup.exe' = 3010 }"));
    }

    [Theory]
    [InlineData("vc.exe")]
    [InlineData("runtime.msi")]
    public void A_dependency_that_only_waited_for_Windows_Installer_is_tried_again(string file)
    {
        var s = Plain();
        var dep = Action("InstallDependency", false, ("Source", file));
        dep.Phase = "PreInstall";
        s.Actions.Add(dep);
        Assert.StartsWith("failed 1618", Install(s, Busy));
        // It may be missing: the installation goes on, and its own wait decides.
        dep.ContinueOnError = true;
        Assert.StartsWith("failed 1618", Install(s, Busy));
    }

    // ------------------------------------------------------------------ scripts of the user

    // Outside a loop, "break" looks for one in whoever called it: it ended the installation there, with the code 0 and no mark.
    [Theory]
    [InlineData("break")]
    [InlineData("continue")]
    [InlineData("if ($true) { break }\n$null = $script:seen.Add('not reached')")]
    [InlineData("foreach ($n in 1..3) { if ($n -eq 2) { break } }\nbreak")]
    public void Break_ends_the_script_of_the_action_and_not_the_installation(string code)
    {
        foreach (bool goOn in new[] { true, false })
        {
            var s = Plain();
            var first = Script(code);
            first.ContinueOnError = goOn;
            s.Actions.Add(first);
            s.Actions.Add(Script("$null = $script:seen.Add('next')"));
            Assert.Equal("next, 3010", Install(s, "$script:codes = @{ 'setup.exe' = 3010 }", "\"$($script:seen -join '|'), $($script:exitCode)\""));
        }
    }


    [Fact]
    public void Return_ends_the_script_of_the_action_and_not_the_installation()
    {
        var s = Plain();
        s.Actions.Add(Script("$null = $script:seen.Add('first')\n$fromTheFirst = 'kept'\nif ($true) { return }\n$null = $script:seen.Add('not reached')"));
        var strict = Script("$null = $script:seen.Add(\"second, $fromTheFirst\")\nreturn");
        strict.ContinueOnError = false;
        s.Actions.Add(strict);
        s.CompletionMessage = "Done";
        Assert.Equal("first|second, kept|message", Install(s, "$script:codes = @{ 'setup.exe' = 0 }\nfunction Show-ADTInstallationPrompt { param($Message, $ButtonRightText, $Icon, [switch]$NoWait) $null = $script:seen.Add('message') }", "$script:seen -join '|'"));
    }

    [Theory]
    [InlineData("if (-not (Test-Path 'C:\\x')) { exit 0 }")]
    [InlineData("Write-Host 'done'; exit")]
    [InlineData("Exit 1618")]
    [InlineData("# exit is not here\nexit $LASTEXITCODE")]
    [InlineData("if ($a) { 'x' } else { EXIT 5 }")]
    public void Exit_in_a_script_of_the_user_is_told_before_it_ends_the_package(string code)
    {
        Assert.Empty(ActionCatalog.Validate(Script(code)));
        Assert.Single(ActionCatalog.Warnings(Script(code), false));
    }

    [Theory]
    [InlineData("return")]
    [InlineData("# exit 1")]
    [InlineData("<#\nexit 1\n#>\nGet-Date")]
    [InlineData("Write-Host 'exit 1'")]
    [InlineData("$text = @'\nexit 1\n'@")]
    [InlineData("$exit = 1; $adtSession.SetExitCode($exit)")]
    [InlineData("Start-Process cmd.exe -ArgumentList '/c exit 3'")]
    [InlineData("Write-Output exit")]
    [InlineData("$process.WaitForExit()")]
    [InlineData("Exit-PSSession")]
    [InlineData("function Exit-Mine { }")]
    [InlineData("@{ exit = 1 }")]
    public void Code_that_only_mentions_exit_is_not_warned_about(string code) => Assert.Empty(ActionCatalog.Warnings(Script(code), false));

    [Fact]
    public void The_text_of_a_script_is_the_same_in_the_copy_that_is_kept()
    {
        const string code = "$text = @'\nline 1\n  line 2\n'@\n$more = 'a\nb'\n$null = $script:seen.Add($text + $more)";
        var s = Plain();
        s.KeepNewerVersion = true;
        s.Actions.Add(Script(code));
        s.Actions.Add(Action("SetEnvironment", true, ("Name", "CONTOSO"), ("Value", "1")));
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Ps.AssertParses(script);
        // Twice, as typed: for the copy that is kept and after the installation.
        string typed = "\n" + code + "\n";
        string all = script.Replace("\r\n", "\n");
        Assert.Equal(2, all.Split(new[] { typed }, StringSplitOptions.None).Length - 1);
        // The other lines keep the indentation of the block they are in.
        Assert.Contains("\n            [Environment]::SetEnvironmentVariable('CONTOSO', '1', 'Machine')\n", all);
        Assert.Contains("\n        [Environment]::SetEnvironmentVariable('CONTOSO', '1', 'Machine')\n", all);
    }

    // ------------------------------------------------------------------ files with [ ] in the name

    [Fact]
    public void Files_with_brackets_in_the_name_are_copied_and_extracted()
    {
        using var tmp = new TempFolder();
        string support = Path.Combine(tmp.Path, "SupportFiles"), target = Path.Combine(tmp.Path, "Target");
        tmp.File(@"SupportFiles\settings [prod].xml", "prod");
        tmp.File(@"SupportFiles\plain.xml", "plain");
        tmp.File(@"SupportFiles\one.dll", "1");
        tmp.File(@"SupportFiles\two.dll", "2");
        tmp.File(@"zip\inside.txt", "inside");
        ZipFile.CreateFromDirectory(Path.Combine(tmp.Path, "zip"), Path.Combine(support, "files [x64].zip"));

        var actions = new[]
        {
            Action("CopyFile", false, ("Source", "settings [prod].xml"), ("Destination", Path.Combine(target, "a"))),
            Action("CopyFile", false, ("Source", "plain.xml"), ("Destination", Path.Combine(target, "a"))),
            Action("CopyFile", false, ("Source", "*.dll"), ("Destination", Path.Combine(target, "b"))),
            Action("ExtractArchive", false, ("Source", "files [x64].zip"), ("Destination", Path.Combine(target, "zip [x64]"))),
            // Again, over what is there.
            Action("ExtractArchive", false, ("Source", "files [x64].zip"), ("Destination", Path.Combine(target, "zip [x64]"))),
        };
        string run = Toolkit + $"$adtSession.DirSupportFiles = {ScriptGenerator.Lit(support)}\r\n" + string.Join("\r\n", actions.Select(a => Code(a)));
        Ps.AssertParses(run);
        Assert.Equal("", Ps.Run(run));
        Assert.Equal(new[] { @"a\plain.xml", @"a\settings [prod].xml", @"b\one.dll", @"b\two.dll", @"zip [x64]\inside.txt" },
            Directory.GetFiles(target, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(target, f)).OrderBy(f => f, StringComparer.Ordinal));
    }

    [Fact]
    public void A_file_with_brackets_reaches_the_profile_of_every_user()
    {
        string withBrackets = Code(Action("CopyToUserProfiles", true, ("Source", "settings [prod].xml"), ("BasePath", "AppData"), ("Destination", "Contoso")));
        Assert.Contains("[System.Management.Automation.WildcardPattern]::Escape(", withBrackets);
        // Robocopy, the other way the toolkit copies, would look for a file with the escaped name and copy nothing.
        Assert.Contains(" -FileCopyMode Native", withBrackets);
        Ps.AssertParses(withBrackets);
        Assert.DoesNotContain("Escape(", Code(Action("CopyToUserProfiles", true, ("Source", "settings.xml"), ("BasePath", "AppData"), ("Destination", "Contoso"))));
        Assert.DoesNotContain("Escape(", Code(Action("CopyToUserProfiles", true, ("Source", "*.xml"), ("BasePath", "AppData"), ("Destination", "Contoso"))));
    }

    // ------------------------------------------------------------------ registry and environment

    [Theory]
    [InlineData("DWord", "1", "1")]
    [InlineData("DWord", " 0x10 ", "16")]
    [InlineData("DWord", "0xFFFFFFFF", "4294967295")]
    [InlineData("DWord", "4294967295", "4294967295")]
    [InlineData("DWord", "-1", "-1")]
    // PowerShell reads 0xFFFFFFFF as -1: a QWord would become 0xFFFFFFFFFFFFFFFF.
    [InlineData("QWord", "0xFFFFFFFF", "4294967295")]
    [InlineData("QWord", "0x80000000", "2147483648")]
    [InlineData("QWord", "0xFFFFFFFFFFFFFFFF", "18446744073709551615")]
    [InlineData("QWord", "-9223372036854775808", "-9223372036854775808")]
    public void A_number_of_the_registry_is_written_with_its_value(string type, string typed, string written)
    {
        foreach (var a in new[] { Action("SetRegistry", false, ("Key", @"HKLM:\SOFTWARE\Contoso"), ("Name", "v"), ("Value", typed), ("Type", type)),
                                  Action("SetUserRegistry", false, ("SubKey", @"Software\Contoso"), ("Name", "v"), ("Value", typed), ("Type", type)) })
        {
            Assert.Empty(ActionCatalog.Validate(a));
            Assert.Contains($" -Value {written} -Type {type}", Code(a));
        }
    }

    [Theory]
    [InlineData("DWord", "4294967296")]
    [InlineData("DWord", "0x100000000")]
    [InlineData("DWord", "-2147483649")]
    [InlineData("QWord", "18446744073709551616")]
    [InlineData("QWord", "0x10000000000000000")]
    [InlineData("DWord", "0x")]
    [InlineData("DWord", "-0x1")]
    [InlineData("DWord", "1.5")]
    [InlineData("DWord", "")]
    public void A_number_that_does_not_fit_its_type_is_refused_before_a_device_refuses_it(string type, string typed)
        => Assert.Single(ActionCatalog.Validate(Action("SetRegistry", false, ("Key", @"HKLM:\SOFTWARE\Contoso"), ("Name", "v"), ("Value", typed), ("Type", type))));

    [Theory]
    [InlineData(@"HKEY_LOCAL_MACHINE\SOFTWARE\Contoso", @"HKLM:\SOFTWARE\Contoso")]
    [InlineData(@"HKEY_LOCAL_MACHINE:\SOFTWARE\Contoso", @"HKLM:\SOFTWARE\Contoso")]
    [InlineData(@"hkey_current_user:\Software\Contoso", @"HKCU:\Software\Contoso")]
    [InlineData(@"HKCR:\.contoso", @"HKCR:\.contoso")]
    [InlineData(@"HKLM\SOFTWARE\Contoso", @"HKLM:\SOFTWARE\Contoso")]
    [InlineData(@"HKEY_USERS:\.DEFAULT\Software\Contoso", @"HKU:\.DEFAULT\Software\Contoso")]
    public void A_registry_key_is_understood_however_its_hive_is_written(string typed, string written)
    {
        var a = Action("SetRegistry", false, ("Key", typed), ("Name", "v"), ("Value", "x"), ("Type", "String"));
        Assert.Empty(ActionCatalog.Validate(a));
        Assert.Contains($"-LiteralPath '{written}'", Code(a));
    }

    [Fact]
    public void An_environment_variable_that_names_another_one_is_expanded_by_Windows()
    {
        // A value of type REG_SZ is never expanded: %ProgramFiles% would stay in it as text.
        string key = "Software\\J365-Test-" + Guid.NewGuid().ToString("N");
        string code = Code(Action("SetEnvironment", false, ("Name", "CONTOSO_HOME"), ("Value", @"%ProgramFiles%\Contoso")), userContext: true);
        Assert.Contains("'Environment'", code);
        string run = Toolkit + "function Update-ADTEnvironmentPsProvider { }\r\nfunction Update-ADTDesktop { [CmdletBinding()] param() }\r\n"
            + $"$null = New-Item -Path 'HKCU:\\{key}'\r\ntry\r\n{{\r\n" + code.Replace("'Environment'", $"'{key}'") + $@"
    $k = Get-Item -Path 'HKCU:\{key}'
    '{{0}}|{{1}}' -f $k.GetValueKind('CONTOSO_HOME'), $k.GetValue('CONTOSO_HOME', '', 'DoNotExpandEnvironmentNames')
}}
finally {{ Remove-Item -Path 'HKCU:\{key}' -Recurse -Force }}";
        Assert.Equal(@"ExpandString|%ProgramFiles%\Contoso", Ps.Run(run));

        // For the computer: the same, in the key of its variables. Without a reference to a variable nothing changes.
        Assert.Contains("LocalMachine", Code(Action("SetEnvironment", false, ("Name", "CONTOSO_HOME"), ("Value", @"%ProgramFiles%\Contoso"))));
        Assert.Contains("SetEnvironmentVariable('DISCOUNT', '100%', 'Machine')", Code(Action("SetEnvironment", false, ("Name", "DISCOUNT"), ("Value", "100%"))));
    }

    [Fact]
    public void A_reg_file_for_the_user_is_told_when_the_package_installs_as_System()
    {
        using var tmp = new TempFolder();
        string ansi = tmp.File("user.reg", "Windows Registry Editor Version 5.00\r\n\r\n[HKEY_CURRENT_USER\\Software\\Contoso]\r\n\"a\"=\"b\"\r\n");
        // Regedit writes its files in UTF-16.
        string unicode = Path.Combine(tmp.Path, "unicode.reg");
        File.WriteAllText(unicode, "Windows Registry Editor Version 5.00\r\n\r\n[-HKEY_CURRENT_USER\\Software\\Contoso]\r\n", Encoding.Unicode);
        string machine = tmp.File("machine.reg", "Windows Registry Editor Version 5.00\r\n\r\n[HKEY_LOCAL_MACHINE\\SOFTWARE\\Contoso]\r\n\"key\"=\"[HKEY_CURRENT_USER]\"\r\n");

        int Warnings(string file, string context)
        {
            var s = Fakes.Settings();
            s.InstallBehavior = context;
            int before = PackageBuilder.Validate(s).Warnings.Count;
            s.ExtraFiles.Add(file);
            s.Actions.Add(Action("ImportRegFile", true, ("Source", Path.GetFileName(file))));
            return PackageBuilder.Validate(s).Warnings.Count - before;
        }
        Assert.Equal(1, Warnings(ansi, "System"));
        Assert.Equal(1, Warnings(unicode, "System"));
        Assert.Equal(0, Warnings(machine, "System"));
        // For the user, HKCU is the hive of who installs (the action itself needs an administrator: one warning, not this one).
        Assert.Equal(Warnings(machine, "User"), Warnings(ansi, "User"));
    }

    // ------------------------------------------------------------------ what no package may delete

    [Theory]
    [InlineData(@"C:\")]
    [InlineData(@"C:")]
    [InlineData(@"d:\*")]
    [InlineData(@"%SystemDrive%\")]
    [InlineData(@"C:\Windows")]
    [InlineData(@"%windir%\*")]
    [InlineData(@"%SystemRoot%\System32")]
    [InlineData(@"C:\Windows\System32\*.*")]
    [InlineData(@"c:/windows/syswow64/")]
    [InlineData(@"%ProgramFiles%")]
    [InlineData(@"%ProgramFiles(x86)%\*")]
    [InlineData(@"C:\Program Files\")]
    [InlineData(@"C:\Program Files\Contoso\..")]
    [InlineData(@"%CommonProgramFiles%")]
    [InlineData(@"%ProgramData%")]
    [InlineData(@"C:\Users")]
    [InlineData(@"%PUBLIC%")]
    [InlineData(@"%USERPROFILE%")]
    [InlineData(@"%APPDATA%")]
    [InlineData(@"%LOCALAPPDATA%\*")]
    [InlineData(@"%HOMEDRIVE%%HOMEPATH%")]
    [InlineData(@"%TEMP%\..")]
    [InlineData(@"C:\Program Files\*\*.exe")]                 // the programs of every application
    [InlineData(@"C:\ProgramData\Package Cache")]              // what repairs and removes every bundle
    [InlineData(@"C:\Program Files (x86)\Microsoft Intune Management Extension")]
    [InlineData(@"C:\Program Files\WindowsPowerShell\Modules")]
    [InlineData(@"C:\Program Files\Windows Defender")]
    [InlineData(@"C:\Windows\Microsoft.NET\Framework64")]
    [InlineData(@"C:\Windows\System32\spool\drivers")]
    [InlineData(@"C:\Recovery")]
    public void A_folder_of_Windows_or_of_every_program_is_never_deleted(string path)
    {
        Assert.Single(ActionCatalog.Validate(Action("DeleteFolder", true, ("Path", path))));
        Assert.Single(ActionCatalog.Validate(Action("DeleteFile", true, ("Path", path))));
    }

    [Theory]
    [InlineData(@"C:\Contoso")]
    [InlineData(@"%ProgramFiles%\Contoso")]
    [InlineData(@"%ProgramFiles%\Contoso\*")]
    [InlineData(@"%PUBLIC%\Desktop\Contoso.lnk")]
    [InlineData(@"%ProgramData%\Contoso")]
    [InlineData(@"C:\Windows\Temp\contoso*")]
    [InlineData(@"%SystemRoot%\System32\contoso.dll")]
    [InlineData(@"%LOCALAPPDATA%\Contoso")]
    [InlineData(@"%TEMP%\*")]
    [InlineData(@"C:\Program Files\*\contoso.exe")]
    [InlineData(@"C:\Program Files\Contoso\*\*.log")]
    [InlineData(@"C:\ProgramData\Package Cache\{11111111-2222-3333-4444-555555555555}")]
    [InlineData(@"C:\Program Files\WindowsPowerShell\Modules\Contoso")]
    [InlineData(@"C:\Program Files\Microsoft Office")]
    public void What_belongs_to_the_application_may_be_deleted(string path)
    {
        Assert.Empty(ActionCatalog.Validate(Action("DeleteFolder", true, ("Path", path))));
        Assert.Empty(ActionCatalog.Validate(Action("DeleteFile", true, ("Path", path))));
    }

    [Theory]
    [InlineData(@"HKLM:\SOFTWARE")]
    [InlineData(@"HKEY_LOCAL_MACHINE\SOFTWARE\")]
    [InlineData(@"HKLM:\SOFTWARE\Microsoft")]
    [InlineData(@"HKLM:\SOFTWARE\WOW6432Node\Microsoft")]
    [InlineData(@"HKLM\Software\Microsoft\Windows\CurrentVersion\Uninstall")]
    [InlineData(@"HKLM:\SYSTEM\CurrentControlSet\Services")]
    [InlineData(@"HKLM:\SOFTWARE\Policies")]
    [InlineData(@"HKCU:\Software")]
    [InlineData(@"HKCR:\CLSID")]
    [InlineData(@"HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager")]
    [InlineData(@"HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Environment")]
    [InlineData(@"HKLM:\SYSTEM\CurrentControlSet\Control\Lsa")]
    [InlineData(@"HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e96b-e325-11ce-bfc1-08002be10318}")]
    [InlineData(@"HKLM:\SYSTEM\CurrentControlSet\Services\EventLog\Application")]
    [InlineData(@"HKLM:\SOFTWARE\Microsoft\Enrollments")]
    [InlineData(@"HKLM:\SOFTWARE\Microsoft\IntuneManagementExtension")]
    [InlineData(@"HKLM:\SOFTWARE\Microsoft\Active Setup\Installed Components")]
    [InlineData(@"HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options")]
    [InlineData(@"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders")]
    public void A_registry_key_every_program_uses_is_never_removed(string key)
    {
        Assert.Single(ActionCatalog.Validate(Action("RemoveRegistry", true, ("Key", key))));
        // One value of it may be.
        Assert.Empty(ActionCatalog.Validate(Action("RemoveRegistry", true, ("Key", key), ("Name", "Contoso"))));
    }

    [Theory]
    [InlineData(@"HKLM:\SOFTWARE\Contoso")]
    [InlineData(@"HKLM:\SOFTWARE\Policies\Contoso")]
    [InlineData(@"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{11111111-2222-3333-4444-555555555555}")]
    [InlineData(@"HKLM:\SYSTEM\CurrentControlSet\Services\ContosoSvc")]
    [InlineData(@"HKCR:\.contoso")]
    [InlineData(@"HKLM:\SYSTEM\CurrentControlSet\Control\Print\Monitors\Contoso")]
    [InlineData(@"HKLM:\SYSTEM\CurrentControlSet\Services\EventLog\Application\Contoso")]
    [InlineData(@"HKLM:\SOFTWARE\Microsoft\Office")]
    [InlineData(@"HKLM:\SOFTWARE\Microsoft\Active Setup\Installed Components\{11111111-2222-3333-4444-555555555555}")]
    [InlineData(@"HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\contoso.exe")]
    [InlineData(@"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\ShellIconOverlayIdentifiers\Contoso")]
    public void The_registry_keys_of_the_application_may_be_removed(string key)
        => Assert.Empty(ActionCatalog.Validate(Action("RemoveRegistry", true, ("Key", key))));

    // ------------------------------------------------------------------ names and addresses

    [Theory]
    [InlineData("CON", "CON_")]
    [InlineData("nul", "nul_")]
    [InlineData("Aux.app", "Aux_.app")]
    [InlineData("COM1", "COM1_")]
    [InlineData("LPT9.1", "LPT9_.1")]
    [InlineData("Console", "Console")]
    [InlineData("COM10", "COM10")]
    [InlineData("Contoso App", "Contoso_App")]
    public void A_name_Windows_keeps_for_a_device_does_not_become_a_folder(string name, string expected) => Assert.Equal(expected, Names.Safe(name));

    [Theory]
    [InlineData("4.1.8", "zip")]
    [InlineData("4.0.6", "zip")]
    [InlineData("4.2.0", "7z")]
    [InlineData("v4.2.1", "7z")]
    [InlineData("4.10.0", "7z")]
    public void The_address_of_the_toolkit_ends_the_way_its_release_publishes_it(string tag, string extension)
        => Assert.EndsWith($"/releases/download/{tag}/PSAppDeployToolkit_Template_v4.{extension}", ToolsService.PsadtReleaseFromUrl("https://github.com/PSAppDeployToolkit/PSAppDeployToolkit/releases/tag/" + tag).Value.Url);
}
