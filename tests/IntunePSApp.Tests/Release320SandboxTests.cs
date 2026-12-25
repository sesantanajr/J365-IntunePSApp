using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using J365.IntunePSApp.Core;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: Sandbox-Test.ps1 run for real, with cmd.exe in the place of Invoke-AppDeployToolkit.exe.</summary>
public class Release320SandboxTests
{
    private const string FlagDetection = "if (Test-Path -LiteralPath '{flag}') { 'Detected: Contoso App 1.2.3' }";

    /// <summary>
    /// A package whose installation creates a file and whose uninstallation deletes it, and the test of the sandbox run on it.
    /// The text it wrote and result.json come back.
    /// </summary>
    private static (string Output, SandboxResult Result) Test(string detection, int installCode = 0, int uninstallCode = 0, int[] extraCodes = null, string then = "", bool installedBefore = false)
    {
        using var tmp = new TempFolder();
        string flag = Path.Combine(tmp.Path, "installed.txt");
        if (installedBefore) File.WriteAllText(flag, "x");
        string exe = tmp.File(@"pkg\Package\Invoke-AppDeployToolkit.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), exe, true);
        tmp.File(@"pkg\Intune\Detect.ps1", detection.Replace("{flag}", flag));
        tmp.File(@"pkg\Intune\intune-app.json", JsonSerializer.Serialize(new
        {
            displayName = "Contoso App",
            psadtVersion = "4.1.8",
            detectionScript = "Detect.ps1",
            installExperience = "system",
            installCommandLine = $"Invoke-AppDeployToolkit.exe /d /c \"echo x> \"{flag}\" & exit {installCode}\"",
            uninstallCommandLine = $"Invoke-AppDeployToolkit.exe /d /c \"del \"{flag}\" & exit {uninstallCode}\"",
            extraSuccessCodes = extraCodes ?? Array.Empty<int>()
        }));
        Directory.CreateDirectory(Path.Combine(tmp.Path, "results"));
        string script = tmp.File("Sandbox-Test.ps1", PackageBuilder.EmbeddedText("Sandbox-Test.ps1"));
        string In(string name) => ScriptGenerator.Lit(Path.Combine(tmp.Path, name));
        // The logs of this computer are not copied: the test looks for them under folders of its own.
        string output = Ps.Run($"$env:ProgramData = {In("pd")}; $env:windir = {In("win")}\r\n"
            + $"& {ScriptGenerator.Lit(script)} -PackageRoot {In("pkg")} -WorkRoot {In("work")} -ResultsRoot {In("results")} -AsUser\r\n" + then);
        string file = Path.Combine(tmp.Path, "results", "result.json");
        return (output, File.Exists(file) ? JsonSerializer.Deserialize<SandboxResult>(File.ReadAllText(file), Json.Options) : null);
    }

    [Fact]
    public void A_package_that_installs_and_uninstalls_passes()
    {
        var (output, result) = Test(FlagDetection, installCode: 3010, uninstallCode: 0, then: "Test-Uninstall -AsUser; Test-Install -AsUser; Test-Install -AsUser");
        Assert.True(result != null, output);
        // The last installation runs over the one before it: the rule finds what this test installed.
        Assert.Equal("install:True:False, uninstall:True:False, install:True:False, install:True:False",
            string.Join(", ", result.Steps.Select(s => $"{s.Step}:{s.Passed}:{s.DetectedBefore}")));
        Assert.True(result.Passed);
        Assert.Contains("RESULT: the package installs and Intune will detect it.", output);
    }

    [Fact]
    public void A_rule_that_detects_before_the_installation_does_not_pass()
    {
        // Intune would find the application "installed" and never run the package.
        var (output, result) = Test("'Detected: something else of the computer'", then: "Test-Install -AsUser");
        Assert.True(result != null, output);
        Assert.Equal(2, result.Steps.Count);
        Assert.False(result.Steps[1].Passed);
        var step = result.Steps[0];
        Assert.False(step.Passed);
        Assert.True(step.Detected);
        Assert.True(step.DetectedBefore);
        Assert.False(result.Passed);
        Assert.DoesNotContain("the package installs and Intune will detect it", output);
        Assert.Contains("RESULT: the detection rule already answered \"installed\" before the installation", output);

        foreach (var language in new[] { "en", "pt-BR" })
            Lang.With(language, () => Assert.NotEqual(SandboxService.Summary(step), SandboxService.Summary(new SandboxStep { Step = "install", Passed = false, ExitCode = 0, Detected = false })));
    }

    [Fact]
    public void The_uninstallation_accepts_the_success_codes_of_the_package_too()
    {
        // Intune reads the exit code of both command lines with the same table of return codes.
        var (output, result) = Test(FlagDetection, installCode: 42, uninstallCode: 42, extraCodes: new[] { 42 }, then: "Test-Uninstall -AsUser");
        Assert.True(result != null, output);
        Assert.Equal(new[] { true, true }, result.Steps.Select(s => s.Passed));
        // A code that is not in the table is still a failure.
        (output, result) = Test(FlagDetection, uninstallCode: 43, extraCodes: new[] { 42 }, then: "Test-Uninstall -AsUser");
        Assert.Equal(new[] { true, false }, result.Steps.Select(s => s.Passed));
    }

    [Fact]
    public void A_detection_that_writes_an_error_is_read_the_way_Intune_reads_it()
    {
        // "If any data is written to STDERR, the detection result is evaluated as not installed, even if data is written to
        // STDOUT" (Microsoft Learn). The line of the error used to end the whole test.
        var (output, result) = Test(FlagDetection + "\r\n[Console]::Error.WriteLine('Access denied to a key')");
        Assert.True(result != null, output);
        var step = Assert.Single(result.Steps);
        Assert.False(step.Detected);
        Assert.False(step.Passed);
        Assert.Equal(0, step.ExitCode);
        Assert.Contains("Access denied to a key", output);
        Assert.Contains("Commands available in this window", output);
    }

    [Fact]
    public void Ending_a_package_that_is_already_gone_does_not_end_the_test()
    {
        // taskkill writes "process not found" as an error; in Windows PowerShell 5.1 that line became an exception.
        string script = PackageBuilder.EmbeddedText("Sandbox-Test.ps1");
        int start = script.IndexOf("function global:Stop-J365Tree", StringComparison.Ordinal);
        Assert.True(start > 0);
        string function = script.Substring(start, script.IndexOf("\n}", start, StringComparison.Ordinal) + 2 - start);
        Assert.Equal("still here", Ps.Run("$ErrorActionPreference = 'Stop'\r\n" + function + "\r\nStop-J365Tree -Id 999999\r\n'still here'"));
        // The only place where a program is ended.
        Assert.Equal(1, script.Split(new[] { "taskkill.exe" }, StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void The_result_of_a_package_tested_by_an_older_version_is_still_read()
    {
        var step = new SandboxStep { Step = "install", Passed = true, ExitCode = 0, Detected = true, Seconds = 3 };
        Assert.False(step.DetectedBefore);
        Lang.With("en", () => Assert.Contains("passed", SandboxService.Summary(step)));
    }
}
