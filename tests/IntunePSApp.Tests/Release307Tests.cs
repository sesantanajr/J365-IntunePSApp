using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using J365.IntunePSApp.Views;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>
/// 3.0.7: enterprise actions (all-users HKCU, service startup, archive extraction), custom Intune &amp; Sandbox return codes,
/// pre-release version comparison, WiX Burn &amp; Install4j detection, Graph pagination &amp; CSV reports, reusable batch kits
/// (.j365batch.json), saved Entra group presets, catalog search/ranking/merge fixes, and 175 curated applications.
/// </summary>
public class Release307Tests
{
    private static string RunPowerShell(string code)
    {
        string file = Path.Combine(Path.GetTempPath(), "j365-test307-" + Guid.NewGuid().ToString("N") + ".ps1");
        File.WriteAllText(file, code, new UTF8Encoding(true));
        try
        {
            var run = ToolsService.RunPowerShell(ToolsService.PowerShellStartInfo($"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{file}\""), 60000);
            Assert.False(run.TimedOut);
            return (run.Output ?? "").Trim();
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void New_enterprise_actions_generate_valid_PSADT_v4_PowerShell_and_validate_cleanly()
    {
        var s = Fakes.Settings();
        s.ExtraFiles.Add(@"C:\Src\plugins.zip");
        s.Actions.Add(new PackageAction
        {
            Type = "SetUserRegistry",
            Phase = "PostInstall",
            Params = { ["SubKey"] = @"HKCU:\Software\Contoso\App", ["Name"] = "AutoUpdate", ["Value"] = "0", ["Type"] = "DWord" }
        });
        s.Actions.Add(new PackageAction
        {
            Type = "StartService",
            Phase = "PostInstall",
            Params = { ["Name"] = "Zabbix Agent 2", ["Mode"] = "StartAuto" }
        });
        s.Actions.Add(new PackageAction
        {
            Type = "ExtractArchive",
            Phase = "PostInstall",
            Params = { ["Source"] = "plugins.zip", ["Destination"] = @"%ProgramFiles%\Contoso\Plugins" }
        });

        foreach (var action in s.Actions) Assert.Empty(ActionCatalog.Validate(action));

        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Ps.AssertParses(script);
        Assert.Contains("Invoke-ADTAllUsersRegistryAction", script);
        Assert.Contains("Set-ADTRegistryKey -LiteralPath 'HKCU:\\Software\\Contoso\\App' -Name 'AutoUpdate' -Value 0 -Type DWord -SID $_.SID", script);
        Assert.Contains("Set-Service -Name 'Zabbix Agent 2' -StartupType Automatic", script);
        Assert.Contains("Start-Service -Name 'Zabbix Agent 2'", script);
        Assert.Contains("Expand-Archive -LiteralPath (Join-Path -Path $adtSession.DirSupportFiles -ChildPath 'plugins.zip')", script);

        // ExtractArchive participates in ExtraFiles validation just like CopyFile and InstallDependency.
        var missingFile = Fakes.Settings();
        missingFile.Actions.Add(new PackageAction { Type = "ExtractArchive", Phase = "PostInstall", Params = { ["Source"] = "missing.zip", ["Destination"] = @"C:\Temp" } });
        Assert.Contains(PackageBuilder.Validate(missingFile).Errors, e => e.Contains("missing.zip"));

        // Wait action validates 1..3600 seconds.
        Assert.NotEmpty(ActionCatalog.Validate(new PackageAction { Type = "Wait", Params = { ["Seconds"] = "0" } }));
        Assert.NotEmpty(ActionCatalog.Validate(new PackageAction { Type = "Wait", Params = { ["Seconds"] = "7200" } }));
        Assert.Empty(ActionCatalog.Validate(new PackageAction { Type = "Wait", Params = { ["Seconds"] = "15" } }));
    }

    [Fact]
    public void CopyFile_creates_parent_directory_instead_of_a_directory_named_after_a_destination_file()
    {
        var copyToFile = new PackageAction { Type = "CopyFile", Params = { ["Source"] = "rarreg.key", ["Destination"] = @"%ProgramFiles%\WinRAR\rarreg.key" } };
        string code = string.Join("\r\n", ActionCatalog.Generate(copyToFile));
        Assert.Contains("$j365Dest = ([Environment]::ExpandEnvironmentVariables('%ProgramFiles%\\WinRAR\\rarreg.key'))", code);
        Assert.Contains("[System.IO.Path]::GetExtension($j365Dest)", code);
        Assert.Contains("Split-Path -Path $j365Dest -Parent", code);

        // Execute the exact logic in a temporary folder to verify rarreg.key lands as a file, not a directory.
        using var tmp = new TempFolder();
        string support = Path.Combine(tmp.Path, "SupportFiles");
        Directory.CreateDirectory(support);
        File.WriteAllText(Path.Combine(support, "rarreg.key"), "LICENSE-DATA");
        string destFile = Path.Combine(tmp.Path, "Dest", "WinRAR", "rarreg.key");
        var action = new PackageAction { Type = "CopyFile", Params = { ["Source"] = "rarreg.key", ["Destination"] = destFile } };
        string harness = $"$adtSession = [pscustomobject]@{{ DirSupportFiles = '{support.Replace("'", "''")}' }}\r\n"
            + "function Copy-ADTFile { param($Path, $Destination) Copy-Item -Path $Path -Destination $Destination -Recurse -Force }\r\n"
            + string.Join("\r\n", ActionCatalog.Generate(action));
        RunPowerShell(harness);
        Assert.True(File.Exists(destFile));
        Assert.False(Directory.Exists(destFile));
        Assert.Equal("LICENSE-DATA", File.ReadAllText(destFile));
    }

    [Fact]
    public void InstallDependency_waits_for_MsiExec_and_accepts_reboot_and_superseded_codes()
    {
        var dep = new PackageAction { Type = "InstallDependency", Params = { ["Source"] = "VC_redist.x64.exe", ["Arguments"] = "/install /quiet /norestart" } };
        string code = string.Join("\r\n", ActionCatalog.Generate(dep));
        Assert.Contains("-WaitForMsiExec", code);
        Assert.Contains("-SuccessExitCodes @(0, 1638, 3010, 1641)", code);
    }

    [Fact]
    public void Custom_success_codes_reach_Intune_publishing_Sandbox_test_and_HTML_instructions()
    {
        string publish = PackageBuilder.EmbeddedText("Publish-ToIntune.ps1");
        string sandbox = PackageBuilder.EmbeddedText("Sandbox-Test.ps1");
        Ps.AssertParses(publish);
        Ps.AssertParses(sandbox);
        Assert.True(Ps.IsAscii(publish));
        Assert.True(Ps.IsAscii(sandbox));
        Assert.Contains("$app.extraSuccessCodes", publish);
        Assert.Contains("$app.extraSuccessCodes", sandbox);
        Assert.Contains("W11_24H2", publish);
        Assert.Contains("69001", sandbox);
        Assert.Contains("69002", sandbox);

        var s = Fakes.Settings();
        s.ExtraSuccessCodes = "3010, 1641, 42";
        var br = new BuildResult
        {
            IntuneWinFile = @"C:\Out\Intune\setup.intunewin",
            IntuneWinSize = 1048576,
            DetectionScript = @"C:\Out\Intune\Detect-Contoso.ps1",
            PsadtFolder = @"C:\Out\Package",
            InstallCommand = "Invoke-AppDeployToolkit.exe -DeploymentType Install",
            UninstallCommand = "Invoke-AppDeployToolkit.exe -DeploymentType Uninstall",
            PsadtVersion = "4.1.8"
        };
        Assert.Contains(SummaryWriter.Rows(s, br), r => r.Value.Contains("42"));
    }

    [Fact]
    public void Pre_release_versions_compare_older_than_final_releases_across_CSharp_and_PowerShell()
    {
        Assert.True(VersionUtil.Compare("1.0-beta1", "1.0") < 0);
        Assert.True(VersionUtil.Compare("2.4.0", "2.4.0-rc2") > 0);

        string deploy = ScriptGenerator.DeployScript(Fakes.Template, Fakes.Settings(), "setup.exe");
        int s1 = deploy.IndexOf("function Test-J365NewerVersion", StringComparison.Ordinal);
        int e1 = deploy.IndexOf("$keptApps =", s1, StringComparison.Ordinal);
        string fnNewer = deploy.Substring(s1, e1 - s1);

        var detSettings = Fakes.Settings();
        detSettings.DetectionCheckVersion = true;
        detSettings.DetectionVersion = "1.0";
        string detect = ScriptGenerator.DetectionScript(detSettings);
        Ps.AssertParses(detect);
        int s2 = detect.IndexOf("function Test-VersionOk", StringComparison.Ordinal);
        int e2 = detect.IndexOf("function Test-PackageMark", s2, StringComparison.Ordinal);
        string fnOk = detect.Substring(s2, e2 - s2);

        string output = RunPowerShell("$CheckVersion = $true; $MinimumVersion = '1.0'\r\n" + fnNewer + "\r\n" + fnOk + "\r\n"
            + "(Test-J365NewerVersion -Installed '1.0-beta1' -Package '1.0')\r\n"
            + "(Test-J365NewerVersion -Installed '1.0' -Package '1.0-beta1')\r\n"
            + "(Test-VersionOk -Installed '1.0-beta1')\r\n"
            + "(Test-VersionOk -Installed '1.0')");
        var lines = output.Split('\n').Select(l => l.Trim()).ToArray();
        Assert.Equal(new[] { "False", "True", "False", "True" }, lines);
    }

    [Fact]
    public void WiX_Burn_and_Install4j_installers_and_silent_uninstallers_are_recognised()
    {
        using var tmp = new TempFolder();
        string install4jExe = tmp.File("agent_setup.exe", "MZ... dummy header ... install4j.InstallerEngine ...");
        var info = InstallerAnalyzer.Analyze(install4jExe);
        Assert.Equal("Install4j", info.Technology);
        Assert.Equal("-q", info.InstallArgs);
        Assert.Equal("-q", info.UninstallExeArgs);

        string deploy = ScriptGenerator.DeployScript(Fakes.Template, Fakes.Settings(), "setup.exe");
        Assert.Contains(".wixburn", deploy);
        Assert.Contains("'/uninstall /quiet /norestart'", deploy);
        Assert.Contains("'install4j'", deploy);
    }

    [Fact]
    public void CatalogService_merges_all_curated_fields_normalises_unsigned_exit_codes_and_ranks_ARM64_and_prefixes()
    {
        var fromCatalog = new CuratedEntry { NamePattern = "App*" };
        var embedded = new CuratedEntry
        {
            NamePattern = "Old*",
            InstallArgs = "/quiet",
            DetectionFile = @"%ProgramFiles%\App\app.exe",
            CheckVersion = false,
            RemovePrevious = false,
            NeverRemove = true,
            Processes = new List<string> { "app" },
            Notes = "pt",
            NotesEn = "en"
        };
        var merged = CatalogService.Merge(fromCatalog, embedded);
        Assert.Equal("App*", merged.NamePattern);
        Assert.Equal("/quiet", merged.InstallArgs);
        Assert.Equal(@"%ProgramFiles%\App\app.exe", merged.DetectionFile);
        Assert.Equal(false, merged.CheckVersion);
        Assert.Equal(false, merged.RemovePrevious);
        Assert.Equal(true, merged.NeverRemove);

        // Unsigned 32-bit NTSTATUS/HRESULT codes in winget become signed 32-bit integers accepted by PSADT [int32[]].
        var app = new CatalogApp { Id = "Contoso.Agent", Name = "Contoso Agent", Version = "1.0" };
        var inst = new CatalogInstaller
        {
            Type = "exe",
            Arch = "x64",
            Elevation = "elevationProhibited",
            UpgradeBehavior = "deny",
            SuccessCodes = new List<long> { 0, 3010, 3221225477L }
        };
        var analyzed = new InstallerInfo { Type = "EXE", AppVersion = "1.0" };
        CatalogService.Apply(analyzed, app, inst, "download");
        Assert.Equal("User", analyzed.InstallBehavior);
        Assert.Equal(true, analyzed.RemovePrevious);
        Assert.Equal("3010, -1073741819", analyzed.SuccessCodes);
        Assert.True(ScriptGenerator.IsCodeList(analyzed.SuccessCodes));

        // On ARM64, x64 is preferred over x86 when no native ARM64 installer exists.
        var noArm = new CatalogApp
        {
            Installers =
            {
                new CatalogInstaller { Arch = "x86", Type = "msi", Url = "https://example.com/x86.msi" },
                new CatalogInstaller { Arch = "x64", Type = "msi", Url = "https://example.com/x64.msi" }
            }
        };
        Assert.Equal("x64", CatalogService.PickInstaller(noArm, "arm64", "en-US").Arch);

        // Switch-known EXE beats a bare EXE without silent switches.
        var mixedExe = new CatalogApp
        {
            Installers =
            {
                new CatalogInstaller { Arch = "x64", Type = "exe", Url = "https://example.com/raw.exe" },
                new CatalogInstaller { Arch = "x64", Type = "inno", Url = "https://example.com/inno.exe" }
            }
        };
        Assert.Equal("inno", CatalogService.PickInstaller(mixedExe, "x64", "en-US").Type);

        // Word-prefix match beats mid-word substring match.
        var vsCode = new CatalogApp { Id = "Microsoft.VisualStudioCode", Name = "Visual Studio Code", NameLower = "visual studio code", NameWords = new HashSet<string> { "visual", "studio", "code" } };
        var midWord = new CatalogApp { Id = "Other.Tool", Name = "Avisual Helper", NameLower = "avisual helper", NameWords = new HashSet<string> { "avisual", "helper" } };
        Assert.True(CatalogService.Score(vsCode, "visu", new[] { "visu" }) < CatalogService.Score(midWord, "visu", new[] { "visu" }));
    }

    [Fact]
    public void Embedded_curated_database_contains_over_150_valid_bilingual_entries()
    {
        using var s = typeof(CatalogService).Assembly.GetManifestResourceStream("curated.json");
        Assert.NotNull(s);
        var curated = JsonSerializer.Deserialize<CuratedFile>(s, Json.Options);
        Assert.NotNull(curated?.Apps);
        Assert.True(curated.Apps.Count >= 150, $"Expected 150+ curated apps, found {curated.Apps.Count}");
        foreach (var (id, entry) in curated.Apps)
        {
            Assert.Contains(".", id);
            Assert.Equal(!string.IsNullOrEmpty(entry.Notes), !string.IsNullOrEmpty(entry.NotesEn));
        }
    }

    [Fact]
    public void IntuneAppStatus_parses_case_insensitive_schemas_exports_RFC4180_CSV_and_explains_new_codes()
    {
        var report = JsonNode.Parse(@"{
            ""schema"": [
                { ""column"": ""devicename"" },
                { ""column"": ""userprincipalname"" },
                { ""column"": ""appinstallstate"" },
                { ""column"": ""hexerrorcode"" },
                { ""column"": ""displayversion"" }
            ],
            ""values"": [
                [ ""LT-01"", ""ana@contoso.com"", ""Failed"", ""0x87D30067"", ""26.06"" ],
                [ ""LT-02"", ""bob@contoso.com"", ""Installed"", ""0x0"", ""26.06"" ]
            ]
        }");
        var rows = IntuneAppStatus.ParseReport(report, out int total, out bool hasTotal);
        Assert.False(hasTotal);
        Assert.Equal(2, rows.Count);
        var deployment = new AppDeployment { Total = rows.Count };
        foreach (var (_, st) in rows) deployment.Devices.Add(st);
        Assert.Equal(InstallOutcome.Failed, deployment.Devices[0].Outcome);
        Assert.Equal(Loc.T("AppStatus_Err87D30067"), IntuneAppStatus.ErrorHint(deployment.Devices[0].ErrorCode));
        Assert.Equal(Loc.T("AppStatus_Err1638"), IntuneAppStatus.ErrorHint("0x80070666"));
        Assert.Equal(Loc.T("AppStatus_Err3010"), IntuneAppStatus.ErrorHint("0x80070BC2"));
        Assert.Equal(Loc.T("AppStatus_Err60008"), IntuneAppStatus.ErrorHint("0x8007EA68"));
        Assert.Equal(Loc.T("AppStatus_Err60012"), IntuneAppStatus.ErrorHint("0x8007EA6C"));

        string csv = IntuneAppStatus.FormatCsv(deployment, o => o.ToString());
        Assert.Contains("LT-01,ana@contoso.com,Failed,26.06,0x87D30067,", csv);
        Assert.Contains("LT-02,bob@contoso.com,Installed,26.06,,", csv);
    }

    [Fact]
    public void Batch_kits_and_CSV_reports_round_trip_cleanly_and_group_presets_extract_GUIDs()
    {
        using var tmp = new TempFolder();
        string kitPath = Path.Combine(tmp.Path, "workstation.j365batch.json");
        var apps = new[]
        {
            new CatalogApp { Id = "7zip.7zip", Name = "7-Zip", Version = "26.00", Installers = { new CatalogInstaller { Type = "msi", Arch = "x64", Url = "https://example.com/7z.msi" } } },
            new CatalogApp { Id = "Git.Git", Name = "Git", Version = "2.49.0", Installers = { new CatalogInstaller { Type = "inno", Arch = "x64", Url = "https://example.com/git.exe" } } }
        };
        var opts = new BatchOptions { CompanyName = "Contoso", Owner = "IT Ops", DeployMode = DeployModes.Silent, ExistingVersions = ExistingVersions.RemoveAll, ForceReinstall = true };
        var planned = BatchPackager.Plan(apps, new AppConfig());
        BatchPackager.SaveManifest(kitPath, planned, opts, "Workstation Standard");
        var loaded = BatchPackager.LoadManifest(kitPath);
        Assert.Equal(new[] { "7zip.7zip", "Git.Git" }, loaded.Apps);
        Assert.Equal("Contoso", loaded.CompanyName);
        Assert.Equal("IT Ops", loaded.Owner);
        Assert.Equal(DeployModes.Silent, loaded.DeployMode);
        Assert.Equal(ExistingVersions.RemoveAll, loaded.ExistingVersions);
        Assert.True(loaded.ForceReinstall);

        planned[0].Finish(BatchState.Done, "Built, with a comma");
        string csv = BatchPackager.CsvReport(planned);
        Assert.Contains("7-Zip,26.00,", csv);
        Assert.Contains("\"Built, with a comma\"", csv);

        string gid = "3f2b9c1e-7a4d-4e8b-b6c5-0d9e1f2a3b4c";
        Assert.Equal(gid, Ui.ExtractGroupId($"IT Pilot ({gid})"));
        Assert.Equal(gid, Ui.ExtractGroupId($"  {gid.ToUpperInvariant()}  "));
    }
}
