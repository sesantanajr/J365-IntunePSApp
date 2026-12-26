using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using J365.IntunePSApp.Core;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>
/// 3.2.0: one order of versions everywhere. Until 3.1 any text after the number made a version older, so an application
/// that registers "1.2.3 (64-bit)" was never detected by a package of the version 1.2.3 (0x87D1041C at every check).
/// The pairs come from the versions of the application database.
/// </summary>
public class Release320VersionTests
{
    // ------------------------------------------------------------------ the order (the database, the updates offered)

    [Theory]
    // The architecture or the edition of a version does not make it older or newer.
    [InlineData("1.2.3 (64-bit)", "1.2.3", 0)]
    [InlineData("1.2.3 (x64)", "1.2.3", 0)]
    [InlineData("24.09 (x64 edition)", "24.09", 0)]
    [InlineData("1.3.1arm64", "1.3.1", 0)]
    [InlineData("3.4.2_x64", "3.4.2", 0)]
    [InlineData("v1.1.4-x86_64", "1.1.4", 0)]
    [InlineData("1.26.3-64bit", "1.26.3", 0)]
    [InlineData("26.2.0-win64", "26.2.0", 0)]
    [InlineData("7.2.0 Win32", "7.2.0 Win64", 0)]
    [InlineData("2026.2 x64 (RELEASE)", "2026.2", 0)]
    [InlineData("RootsMagic 10.0.9.0 (32-bit)", "10.0.9.0", 0)]
    [InlineData("10.9.0.492 Personal Edition", "10.9.0.492", 0)]
    [InlineData("17.60 release", "17.60", 0)]
    [InlineData("8.0-stable", "8.0", 0)]
    // What comes after a release: a service pack, a patch letter, a build, a revision.
    [InlineData("1.2.3 SP1", "1.2.3", 1)]
    [InlineData("1.2.3 SP2", "1.2.3 SP1", 1)]
    [InlineData("3.0.7a", "3.0.7", 1)]
    [InlineData("1.1.1b", "1.1.1a", 1)]
    [InlineData("9.0.0p1", "9.0.0", 1)]
    [InlineData("5.0 build 1234", "5.0", 1)]
    [InlineData("5.0 (Build 1300)", "5.0 build 1234", 1)]
    [InlineData("2024.1.0 Update 10", "2024.1.0 Update 2", 1)]
    [InlineData("2023.2.22f1", "2023.2.20f1", 1)]
    [InlineData("8u401", "8u391", 1)]
    [InlineData("0.H", "0.G", 1)]
    // ...but a higher number still wins over any of them.
    [InlineData("5.0.1", "5.0 build 1234", 1)]
    [InlineData("1.2.4 (64-bit)", "1.2.3 SP9", 1)]
    [InlineData("1.1.2", "1.1.1w", 1)]
    // A number after a dash is a revision of the release; a date is the same date with dots.
    [InlineData("7.1.1-47", "7.1.1-9", 1)]
    [InlineData("2.0.0-7", "2.0.0", 1)]
    [InlineData("2.0.1", "2.0.0-7", 1)]
    [InlineData("2026-12-23", "2026.12.23", 0)]
    [InlineData("2026-12-23", "2026-9-30", 1)]
    [InlineData("12.65_64", "12.65", 1)]
    // Previews stay older than the release they announce.
    [InlineData("1.2.3-rc1", "1.2.3", -1)]
    [InlineData("1.2.3 beta 2 (x64)", "1.2.3", -1)]
    [InlineData("1.0.0-beta.11", "1.0.0-beta.2", 1)]
    [InlineData("1.0.0-alpha", "1.0.0-alpha.1", -1)]
    [InlineData("1.0.0-rc.1", "1.0.0-beta.11", 1)]
    [InlineData("147.0b1", "147.0", -1)]
    [InlineData("3.13.0rc2", "3.13.0b4", 1)]
    [InlineData("4.30M3", "4.30", -1)]
    [InlineData("2.0.0-M17", "2.0.0-M9", 1)]
    [InlineData("2021.2 EAP 8", "2021.2", -1)]
    [InlineData("3.2.0-preview.13", "3.2.0-preview.2", 1)]
    [InlineData("0.6.84-beta.20261221.2", "0.6.84", -1)]
    [InlineData("1.0.1-beta", "1.0", 1)]
    // "b" with three digits or after a dash is a build, a hash is not a preview.
    [InlineData("1.6.1b1046", "1.6.1", 1)]
    [InlineData("8.39.3-b1", "8.39.3", 1)]
    [InlineData("1.5.3-a1b7c5", "1.5.3", 1)]
    // Words that are not versions sort first and never offer an update of themselves.
    [InlineData("master", "1.0", -1)]
    [InlineData("latest", "nightly", 0)]
    [InlineData("16.2.0-23.1.3-14.0.0-r4", "16.2.0-23.1.3-14.0.0-r3", 1)]
    public void Versions_are_ordered_by_number_then_by_what_the_suffix_means(string a, string b, int expected)
    {
        Assert.Equal(expected, Math.Sign(VersionUtil.Compare(a, b)));
        Assert.Equal(-expected, Math.Sign(VersionUtil.Compare(b, a)));
        Assert.Equal(0, VersionUtil.Compare(a, a));
    }

    // ------------------------------------------------------------------ the devices

    /// <summary>Installed version, version of the package, and whether the installed one is older (-1), the same release (0) or newer (1).</summary>
    public static readonly (string Installed, string Package, int Sign)[] OnDevices =
    {
        ("1.2.3 (64-bit)", "1.2.3", 0), ("1.2.3 (x64)", "1.2.3", 0), ("24.09 (x64 edition)", "24.09", 0),
        ("10.9.0.492 Personal Edition", "10.9.0.492", 0), ("V1.5.0 - Rev. 56519", "1.5.0", 0), ("1.5.0", "1.5.0 SP1", 0),
        ("10.0.26100.1 (WinBuild.160101.0800)", "10.0.26100.1", 0), ("5.0 build 1234", "5.0", 0), ("3.98", "3.98y", 0),
        // Both say which build or patch they are: compared.
        ("5.0 build 1234", "5.0 build 1300", -1), ("1.1.1b", "1.1.1a", 1), ("2.151 (Build 606-64bit)", "2.151 (Build 606)", 0),
        // The packages of the database with a revision after a dash register the release only (GnuWin32, VirtIO, QPrompt...).
        ("2.0.1", "2.0.1-1", 0), ("0.0.153", "0.0.153-129", 0), ("1.4.0", "1.4.0-1.2.0_2.0.0", 0), ("2.0.0-7", "2.0.0-8", -1),
        ("2026.12.23.171648703", "2026-12-23", 1), ("5.0.1", "5.0 build 1234", 1),
        ("1.2.3-rc1", "1.2.3", -1), ("1.2.3", "1.2.3-rc1", 1), ("1.0-rc10", "1.0-rc2", 1), ("147.0b1", "147.0", -1),
        ("2, 5, 1, 0", "2.5.1", 0), ("1.2.3+20261206", "1.2.3", 0), ("21.0.5_11", "21.0.5_9", 1), ("1.10", "1.9", 1),
        ("26.02-v1.5.7-R2", "26.01", 1), ("9.9.9.9", "10", -1), ("2024.2.", "2024.2", 0), ("20240101123456789", "20240101123456788", 1),
        ("unknown", "1.0", -1), ("1.0", "latest", 0)
    };

    private static string Q(string text) => "'" + text.Replace("'", "''") + "'";

    /// <summary>The text of a function of a script, from its name to the closing brace in the same column.</summary>
    internal static string Function(string script, string name)
    {
        var m = Regex.Match(script.Replace("\r\n", "\n"), @"(?ms)^([ \t]*)function " + Regex.Escape(name) + @"\b.*?^\1\}");
        Assert.True(m.Success, name + " is not in the script.");
        return m.Value;
    }

    [Fact]
    public void The_application_says_the_same_as_the_devices()
    {
        foreach (var (installed, package, sign) in OnDevices)
            Assert.True(sign == VersionUtil.CompareInstalled(installed, package), $"{installed} / {package}: {VersionUtil.CompareInstalled(installed, package)}");
    }

    [Fact]
    public void The_scripts_of_the_package_and_the_detection_order_versions_like_the_application()
    {
        var s = Fakes.Settings();
        s.InstallBehavior = "System";
        s.PerUserCopies = PerUserCopies.ActiveUser;
        string deploy = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        string detect = ScriptGenerator.DetectionScript(s);
        string cleanup = ScriptGenerator.UserCleanupScript(s);
        foreach (string script in new[] { deploy, detect, cleanup }) Ps.AssertParses(script);

        // One process for every script and every pair.
        var code = new StringBuilder();
        foreach (var (name, script) in new[] { ("deploy", deploy), ("cleanup", cleanup), ("detect", detect) })
        {
            bool detection = name == "detect";
            code.AppendLine("& {");
            code.AppendLine(Function(script, "Get-J365VersionKey"));
            code.AppendLine(Function(script, "Compare-J365Version"));
            code.AppendLine(Function(script, detection ? "Test-VersionOk" : "Test-J365NewerVersion"));
            code.AppendLine("$CheckVersion = $true");
            foreach (var (installed, package, _) in OnDevices)
            {
                string call = detection
                    ? $"$MinimumVersion = {Q(package)}; $r = Test-VersionOk {Q(installed)}"
                    : $"$r = Test-J365NewerVersion -Installed {Q(installed)} -Package {Q(package)}";
                code.AppendLine($"{call}; '{name}|{installed}|{package}|' + (Compare-J365Version {Q(installed)} {Q(package)}) + '|' + $r");
            }
            code.AppendLine("}");
        }
        var lines = Ps.Run(code.ToString()).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
        var expected = new List<string>();
        foreach (string name in new[] { "deploy", "cleanup", "detect" })
            foreach (var (installed, package, sign) in OnDevices)
                expected.Add($"{name}|{installed}|{package}|{sign}|{(name == "detect" ? sign >= 0 : sign > 0)}");
        Assert.Equal(expected, lines);
    }

    [Fact]
    public void The_publishing_script_orders_the_versions_in_Intune_with_the_same_function()
    {
        string publish = PackageBuilder.EmbeddedText("Publish-ToIntune.ps1").Replace("\r\n", "\n");
        // The same text, so the two never drift apart.
        string shared = string.Join("\n", ScriptGenerator.VersionKeyFunction());
        Assert.Contains(shared, publish);

        string[] sorted = { "master", "1.0-alpha2", "1.0-beta1", "1.0-rc2", "1.0-rc10", "1.0 (64-bit)", "1.0a", "1.0.1", "1.9", "1.10", "25.01", "26.06" };
        string list = string.Join(",", sorted.Reverse().Select(Q));
        string output = Ps.Run(shared + $"\n(@({list}) | Sort-Object -Property @{{ Expression = {{ Get-J365VersionKey $_ }} }}) -join '|'");
        Assert.Equal(string.Join("|", sorted), output.Trim());
        // Sorted like this by the application too.
        for (int i = 1; i < sorted.Length; i++) Assert.True(VersionUtil.Compare(sorted[i], sorted[i - 1]) > 0, sorted[i]);
    }
}
