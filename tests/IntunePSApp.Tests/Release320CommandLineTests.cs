using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: a command line (and a kit) does what it says or stops with the reason; nothing is ignored in silence.</summary>
public class Release320CommandLineTests
{
    private const string Pilot = "11111111-2222-3333-4444-555555555555";
    private const string Excluded = "99999999-8888-7777-6666-555555555555";

    private static string Problem(params string[] args) => CommandLine.Problem(CommandLine.Normalize(args));

    [Theory]
    [InlineData("--batch", "7zip.7zip", "--asign-to", "Group")]          // a typing mistake
    [InlineData("--batch", "7zip.7zip", "--quiet")]                      // exists, and this command does not use it
    [InlineData("--build", "app.msi", "--publish")]
    [InlineData("--batch", "7zip.7zip", "--company", "--mode", "Silent")] // the value is missing
    [InlineData("--build", "app.msi", "--out")]
    [InlineData("--build", "app.msi", "extra.msi")]
    [InlineData("--audit", "C:\\Pkg", "--mode", "Silent")]
    public void What_a_command_does_not_know_is_refused_with_its_name(params string[] args) => Lang.With("en", () =>
    {
        string problem = Problem(args);
        Assert.NotNull(problem);
        string culprit = args.Contains("extra.msi") ? "extra.msi" : args.Contains("--company") ? "--company" : args[2];
        Assert.Contains(culprit, problem);
    });

    [Theory]
    [InlineData("--batch", "7zip.7zip", "--mode", "Silent", "--company", "Contoso", "--existing", "RemoveAll", "--peruser", "AllUsers", "--reinstall", "--out", "C:\\Out", "--native", "--publish",
        "--if-exists", "Supersede", "--supersedence", "Replace", "--assign", "required", "--assign-to", "Group", "--group", Pilot, "--exclude-group", Excluded, "--lang", "en")]
    [InlineData("--build", "project.json", "--mode", "Notify", "--reinstall", "--out", "C:\\Out", "--native")]
    [InlineData("--analyze", "app.exe", "--out", "a.json")]
    [InlineData("--audit", "C:\\Pkg", "--user", "--out", "a.json")]
    [InlineData("--catalog-search", "notepad++", "--out", "a.json")]
    [InlineData("--sandbox", "C:\\Pkg")]
    [InlineData("--install", "--desktop-shortcut", "--quiet")]
    [InlineData("--uninstall", "--purge", "--quiet")]
    [InlineData("--update", "--check")]
    [InlineData("--update-catalog", "--force")]
    [InlineData("--setup")]
    [InlineData("--version")]
    [InlineData("--help")]
    [InlineData("/?")]
    public void Every_documented_command_is_accepted(params string[] args)
    {
        Assert.Null(Problem(args));
        Assert.Equal(args[0], CommandLine.Command(CommandLine.Normalize(args)));
    }

    [Theory]
    [InlineData("--group", "--batch", "7zip.7zip", "--publish", "--assign", "required", "--group", Pilot, "--group", Excluded)]
    [InlineData("--out", "--build", "app.msi", "--output", "C:\\A", "--out", "C:\\B")]   // the same option under two names
    [InlineData("--company", "--batch", "7zip.7zip", "--company", "Contoso", "--COMPANY=Fabrikam")]
    public void An_option_given_twice_is_refused_instead_of_keeping_one_of_its_values(string option, params string[] args) => Lang.With("en", () =>
        Assert.Equal(Loc.T("Cli_OptionTwice", option), Problem(args)));

    [Fact]
    public void A_mistyped_command_stops_with_the_right_one_instead_of_opening_the_window() => Lang.With("en", () =>
    {
        // In a scheduled task or a pipeline the window opened and nothing was packaged, without an error.
        Assert.Equal(Loc.T("Cli_UnknownOptionSimilar", "--bacth", "--batch"), Problem("--bacth", "7zip.7zip", "--publish"));
        Assert.Equal(Loc.T("Cli_UnknownOptionSimilar", "--update-package", "--update-packages"), Problem("--update-package", "all"));
        Assert.Equal(Loc.T("Cli_UnknownOption", "--silent-mode"), Problem("app.msi", "--silent-mode"));
        Assert.Equal(Loc.T("Cli_UnknownOptionSimilar", "-batch", "--batch"), Problem("-batch", "7zip.7zip"));
        // The command itself was forgotten: its options have nobody to tell.
        Assert.Equal(Loc.T("Cli_NeedsCommand", "--publish"), Problem("7zip.7zip", "--publish"));
        // What opens the window keeps opening it.
        Assert.Null(Problem());
        Assert.Null(Problem("C:\\Apps\\project.json"));
        Assert.Null(Problem("C:\\Apps\\project.json", "--no-update", "--lang", "en", "--theme", "Dark"));
        Assert.Null(Problem("--updated", "3.1.0", "--no-setup"));
        Assert.Null(Problem("--snapshot", "C:\\Out", "--snapshot-size", "1440x900", "--snapshot-search", "7-Zip"));
    });

    [Fact]
    public void The_window_opens_with_its_own_options_and_never_stops_at_one()
    {
        Assert.Null(CommandLine.Command(new[] { "C:\\Apps\\project.json", "--no-update" }));
        Assert.Null(CommandLine.Command(new[] { "--snapshot", "C:\\Out", "--theme", "Dark" }));
        Assert.Null(CommandLine.Command(Array.Empty<string>()));
        // A value that looks like a command is not one.
        Assert.Equal("--catalog-search", CommandLine.Command(new[] { "--catalog-search", "setup" }));
    }

    [Fact]
    public void The_options_of_the_first_README_keep_working()
    {
        // The README of 3.0.10 and 3.1.0 documented these names, which the application never read: the packages went to the
        // default folder and nothing was reinstalled.
        Assert.Equal(new[] { "--build", "a.exe", "--out", "C:\\Out", "--existing", "RemoveAll", "--reinstall" },
            CommandLine.Normalize(new[] { "--build", "a.exe", "--output", "C:\\Out", "--remove-previous", "any", "--reinstall-mark" }));
        Assert.Equal(new[] { "--build", "a.exe", "--existing", "KeepNewer" }, CommandLine.Normalize(new[] { "--build", "a.exe", "--remove-previous", "older" }));
        Assert.Equal(new[] { "--build", "a.exe", "--out", "C:\\Out" }, CommandLine.Normalize(new[] { "--build", "a.exe", "--OUT=C:\\Out" }));
        // Only an option is split at the "=": a value keeps it.
        Assert.Equal(new[] { "--build", "a.exe", "--company", "a=b" }, CommandLine.Normalize(new[] { "--build", "a.exe", "--company", "a=b" }));
    }

    [Fact]
    public void A_list_written_without_quotes_in_PowerShell_keeps_every_application()
    {
        // PowerShell passes 7zip.7zip,Google.Chrome without quotes as two arguments: only the first was packaged.
        Assert.Equal(new[] { "--batch", "7zip.7zip,Google.Chrome,Mozilla.Firefox", "--native" },
            CommandLine.Normalize(new[] { "--batch", "7zip.7zip", "Google.Chrome,", "Mozilla.Firefox", "--native" }));
    }

    // ------------------------------------------------------------------ who gets the app

    private static (BatchOptions O, string Problem) Batch(params string[] args)
    {
        var o = new BatchOptions();
        string problem = CommandLine.Apply(o, CommandLine.Normalize(new[] { "--batch", "7zip.7zip", "--publish" }.Concat(args)));
        return (o, problem);
    }

    [Theory]
    [InlineData("group")]
    [InlineData("GROUP")]
    [InlineData("Group")]
    public void An_assignment_to_a_group_in_any_case_never_reaches_everyone(string assignTo)
    {
        var (o, problem) = Batch("--assign", "Required", "--assign-to", assignTo, "--group", Pilot);
        Assert.Null(problem);
        var po = o.PublishOptions(certificate: false);
        Assert.Equal("required", po.AssignIntent);
        Assert.Equal("Group", po.AssignTo);
        Assert.Equal(Pilot, po.GroupId);
    }

    [Fact]
    public void A_group_without_a_target_is_the_target_and_with_another_one_is_a_mistake()
    {
        var (o, problem) = Batch("--assign", "required", "--group", Pilot);
        Assert.Null(problem);
        Assert.Equal("Group", o.PublishOptions(false).AssignTo);
        Assert.NotNull(Batch("--assign", "required", "--assign-to", "AllUsers", "--group", Pilot).Problem);
        Assert.NotNull(Batch("--assign", "required", "--assign-to", "Group").Problem);
        Assert.NotNull(Batch("--assign", "required", "--group", "pilots").Problem);
        // A group and nobody to assign to it: the assignment was forgotten.
        Assert.NotNull(Batch("--group", Pilot).Problem);
    }

    [Theory]
    [InlineData("--assign", "obrigatorio")]
    [InlineData("--assign-to", "Grupo")]
    [InlineData("--if-exists", "replace")]
    [InlineData("--supersedence", "x")]
    [InlineData("--mode", "Loud")]
    [InlineData("--existing", "x")]
    [InlineData("--peruser", "x")]
    public void A_choice_that_does_not_exist_is_refused_with_the_ones_that_do(string option, string value) => Lang.With("en", () =>
    {
        string problem = Batch(option, value).Problem;
        Assert.Contains(option, problem);
        Assert.Contains(value, problem);
        Assert.Matches(option switch { "--assign" => "uninstall", "--assign-to" => "AllDevices", "--if-exists" => "Supersede", "--supersedence" => "Replace", "--mode" => "Notify", "--existing" => "KeepNewer", _ => "ActiveUser" }, problem);
    });

    [Fact]
    public void An_unknown_target_is_never_everyone()
    {
        foreach (var target in new[] { "Grupo", "", null, "all users " })
        {
            var po = new BatchOptions { AssignIntent = "required", AssignTo = target, GroupId = "" }.PublishOptions(false);
            po.TenantId = "contoso.onmicrosoft.com";
            po.ClientId = Pilot;
            Assert.NotNull(IntunePublisher.Check(po));
        }
        var unknown = new BatchOptions { AssignIntent = "mandatory" }.PublishOptions(false);
        unknown.TenantId = "contoso.onmicrosoft.com";
        unknown.ClientId = Pilot;
        Assert.NotNull(IntunePublisher.Check(unknown));
    }

    [Fact]
    public void The_excluded_group_of_the_command_line_reaches_the_publication()
    {
        var (o, problem) = Batch("--assign", "available", "--exclude-group", Excluded);
        Assert.Null(problem);
        Assert.Equal(Excluded, o.PublishOptions(false).ExcludeGroupId);
        Assert.NotNull(Batch("--assign", "available", "--exclude-group", "interns").Problem);
    }

    [Fact]
    public void An_option_that_only_means_something_with_another_one_asks_for_it() => Lang.With("en", () =>
    {
        // The filter was forgotten: "every device but those of the filter" became every device.
        Assert.Equal(Loc.T("Cli_FilterModeAlone"), Batch("--assign", "required", "--filter-mode", "exclude").Problem);
        Assert.Null(Batch("--assign", "required", "--filter-mode", "exclude", "--filter", Pilot).Problem);
        // The app of the tenant would be updated, and nothing superseded.
        Assert.Equal(Loc.T("Cli_SupersedenceAlone"), Batch("--supersedence", "Replace").Problem);
        Assert.Equal(Loc.T("Cli_SupersedenceAlone"), Batch("--supersedence", "Replace", "--if-exists", "CreateNew").Problem);
        Assert.Null(Batch("--supersedence", "Replace", "--if-exists", "Supersede").Problem);
    });

    [Fact]
    public void The_command_line_over_a_kit_says_the_filter_and_how_it_is_used()
    {
        using var tmp = new TempFolder();
        (BatchOptions O, string Problem) Over(params string[] args)
        {
            var o = new BatchOptions();
            o.Apply(Kit(tmp, $"\"AssignIntent\": \"required\", \"FilterId\": \"{Pilot}\", \"FilterMode\": \"exclude\", \"IfExists\": \"Supersede\""));
            return (o, CommandLine.Apply(o, CommandLine.Normalize(new[] { "--batch", "@kit.json" }.Concat(args))));
        }
        Assert.Equal((Pilot, "exclude"), (Over().O.FilterId, Over().O.FilterMode));
        // The mode was of the filter of the kit: another filter is, as documented, of the devices that get the app.
        var other = Over("--filter", Excluded);
        Assert.Null(other.Problem);
        Assert.Equal((Excluded, "include"), (other.O.FilterId, other.O.FilterMode));
        // The filter, or the supersedence, may be the one of the kit.
        var mode = Over("--filter-mode", "include", "--supersedence", "Replace");
        Assert.Null(mode.Problem);
        Assert.Equal((Pilot, "include", "Replace"), (mode.O.FilterId, mode.O.FilterMode, mode.O.SupersedenceType));
    }

    // ------------------------------------------------------------------ the program itself

    /// <summary>Starts the program as a scheduled task does, with a data folder of its own.</summary>
    private static (int Code, string Output, string Error) Start(string data, params string[] args)
    {
        var psi = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "J365.IntunePSApp.exe")) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string arg in args) psi.ArgumentList.Add(arg);
        psi.Environment["J365_INTUNEPSAPP_DATA"] = data;
        using var program = Process.Start(psi);
        var output = program.StandardOutput.ReadToEndAsync();
        var error = program.StandardError.ReadToEndAsync();
        if (!program.WaitForExit(120000)) { program.Kill(true); Assert.Fail("The command did not end."); }
        return (program.ExitCode, output.Result, error.Result);
    }

    [Theory]
    [InlineData("--update-packages", "all", "--check")]
    [InlineData("--batch", "7zip.7zip")]
    public void Settings_that_cannot_be_read_stop_a_command_that_works_with_them(params string[] args)
    {
        // The default ones took their place without a word: the packages were looked for in another folder, there was none
        // to update, and the exit code was 0.
        using var tmp = new TempFolder();
        string settings = tmp.File("config.json", "{ \"CompanyName\": \"Contoso\", \"OutputFolder\": ");
        for (int night = 1; night <= 2; night++)
        {
            var (code, output, error) = Start(tmp.Path, args);
            Assert.Equal(2, code);
            Assert.Contains(settings, output + error);
        }
        Assert.Single(Directory.GetFiles(tmp.Path, "config.json.bad-*"));      // the same file is not kept again every night
    }

    [Fact]
    public void A_command_without_use_for_the_settings_says_that_they_were_not_read_and_works()
    {
        using var tmp = new TempFolder();
        string settings = tmp.File("config.json", "{ \"CompanyName\": \"Contoso\", \"OutputFolder\": ");
        var (code, output, error) = Start(tmp.Path, "--audit", tmp.File("script.ps1", "Get-Date"));
        Assert.Equal((0, ""), (code, error));
        (code, output, error) = Start(tmp.Path, "--analyze", SampleInstallers.Contoso1);
        Assert.Equal(0, code);
        Assert.Equal("Contoso App", JsonDocument.Parse(output).RootElement.GetProperty("appName").GetString());
        Assert.Contains(settings, error);
    }

    // ------------------------------------------------------------------ kits

    [Theory]
    [InlineData("ExcludeGroup", "ExcludeGroupId")]
    [InlineData("Group", "GroupId")]
    [InlineData("Deadline", null)]
    public void A_field_a_kit_does_not_have_is_refused_with_its_name(string field, string similar) => Lang.With("en", () =>
    {
        // The excluded group went unread, and its people received the application.
        using var tmp = new TempFolder();
        var ex = Assert.Throws<InvalidDataException>(() => Kit(tmp, $"\"AssignIntent\": \"required\", \"{field}\": \"{Excluded}\""));
        Assert.Equal(similar == null ? Loc.T("Batch_KitUnknown", field) : Loc.T("Batch_KitUnknownSimilar", field, similar), ex.Message);
    });

    [Fact]
    public void A_kit_of_any_version_and_a_note_left_in_it_are_read()
    {
        using var tmp = new TempFolder();
        var kit = Kit(tmp, $"\"schema\": 1, \"assignintent\": \"required\", \"GROUPID\": \"{Pilot}\", \"$schema\": \"kit\", \"_note\": \"asked by IT\" // and a comment\n");
        Assert.Equal(("required", Pilot), (kit.AssignIntent, kit.GroupId));
        string saved = Path.Combine(tmp.Path, "saved.j365batch.json");
        BatchPackager.SaveManifest(saved, new[] { new BatchItem(new CatalogApp { Id = "7zip.7zip", Name = "7-Zip" }, null) }, new BatchOptions { UpdateOnly = true, FilterId = Pilot, AutoUpdate = true, MaxInstallMinutes = 90, MinimumFreeDiskMB = 10 });
        Assert.Equal(90, BatchPackager.LoadManifest(saved).MaxInstallMinutes);
    }

    private static BatchManifest Kit(TempFolder tmp, string fields)
        => BatchPackager.LoadManifest(tmp.File("kit.j365batch.json", "{ \"Apps\": [\"7zip.7zip\"], \"Publish\": true, " + fields + " }"));

    [Fact]
    public void A_kit_written_by_hand_says_the_same_in_any_case()
    {
        using var tmp = new TempFolder();
        var o = new BatchOptions();
        o.Apply(Kit(tmp, $"\"AssignIntent\": \"Required\", \"AssignTo\": \"group\", \"GroupId\": \"{Pilot}\", \"IfExists\": \"supersede\", \"SupersedenceType\": \"replace\", \"PerUserCopies\": \"allusers\", \"ExcludeGroupId\": \"{Excluded}\""));
        var po = o.PublishOptions(false);
        Assert.Equal(("required", "Group", Pilot, "Supersede", "Replace", Excluded), (po.AssignIntent, po.AssignTo, po.GroupId, po.IfExists, po.SupersedenceType, po.ExcludeGroupId));
        Assert.Equal("AllUsers", o.PerUserCopies);
        // A group and no target: the group.
        o = new BatchOptions();
        o.Apply(Kit(tmp, $"\"AssignIntent\": \"required\", \"GroupId\": \"{Pilot}\""));
        Assert.Equal("Group", o.PublishOptions(false).AssignTo);
    }

    [Theory]
    [InlineData("\"AssignTo\": \"Grupo\"", "AssignTo")]
    [InlineData("\"AssignIntent\": \"obrigatorio\"", "AssignIntent")]
    [InlineData("\"IfExists\": \"Overwrite\"", "IfExists")]
    [InlineData("\"DeployMode\": \"Loud\"", "DeployMode")]
    [InlineData("\"ExistingVersions\": \"x\"", "ExistingVersions")]
    public void A_kit_with_a_value_that_does_not_exist_is_refused_with_its_name(string field, string name)
    {
        using var tmp = new TempFolder();
        var ex = Assert.Throws<InvalidDataException>(() => Kit(tmp, field));
        Assert.Contains(name, ex.Message);
    }

    [Fact]
    public void A_kit_opened_in_the_window_keeps_everything_it_says()
    {
        // The window has no control for some choices of a kit (the copies of each user were lost there).
        using var tmp = new TempFolder();
        var o = new BatchOptions();
        o.Apply(Kit(tmp, $"\"PerUserCopies\": \"AllUsers\", \"SignScripts\": true, \"SupersedenceType\": \"Replace\", \"AssignIntent\": \"uninstall\", \"AssignTo\": \"AllUsers\", \"ExcludeGroupId\": \"{Excluded}\", \"Owner\": \"IT\""));
        o.OutputRoot = "C:\\Out";
        o.NativePackager = true;
        o.ReinstallRound = "r1";
        var copy = o.Copy();
        Assert.NotSame(o, copy);
        foreach (var p in typeof(BatchOptions).GetProperties().Where(p => p.CanWrite)) Assert.Equal(p.GetValue(o), p.GetValue(copy));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("pt-BR")]
    public void The_confirmation_says_who_gets_the_app_and_who_does_not(string language) => Lang.With(language, () =>
    {
        var labels = (from intent in CommandLine.Intents
                      from target in CommandLine.Targets
                      where intent != "none" && !(intent == "available" && target == "AllDevices")
                      select PublishTexts.AssignmentLabel(new PublishOptions { AssignIntent = intent, AssignTo = target, GroupId = Pilot, ExcludeGroupId = Excluded })).ToList();
        Assert.Equal(8, labels.Distinct().Count());
        Assert.All(labels, l => Assert.Contains(Excluded, l));
        Assert.Equal(3, labels.Count(l => l.Contains(Pilot)));
        string none = PublishTexts.AssignmentLabel(new PublishOptions { AssignIntent = "none", ExcludeGroupId = Excluded });
        Assert.Equal(Loc.T("Publish_AssignNone"), none);
    });

    [Fact]
    public void A_group_cannot_be_included_and_excluded_at_once()
    {
        var o = new PublishOptions { TenantId = "contoso.onmicrosoft.com", ClientId = Pilot, AssignIntent = "required", AssignTo = "Group", GroupId = Pilot, ExcludeGroupId = Pilot.ToUpperInvariant() };
        Assert.Equal("Publish_SameGroup", IntunePublisher.Check(o));
        o.ExcludeGroupId = Excluded;
        Assert.Null(IntunePublisher.Check(o));
    }

    // ------------------------------------------------------------------ --status

    [Fact]
    public void Status_finds_the_app_of_a_package_or_takes_its_id()
    {
        using var tmp = new TempFolder();
        string package = Path.Combine(tmp.Path, "App_1.0");
        Directory.CreateDirectory(Path.Combine(package, PackageLayout.IntuneDir));
        Assert.Null(IntuneAppStatus.AppIdOf(package));   // never published
        Assert.Null(IntuneAppStatus.AppIdOf(Path.Combine(tmp.Path, "nothing here")));
        Assert.Null(IntuneAppStatus.AppIdOf(null));
        File.WriteAllText(Path.Combine(package, PackageLayout.IntuneDir, IntunePublisher.ResultFileName), "{ \"status\": \"published\", \"appId\": \"" + Pilot + "\" }");
        File.WriteAllText(Path.Combine(package, "project.json"), "{}");
        Assert.Equal(Pilot, IntuneAppStatus.AppIdOf(package));
        Assert.Equal(Pilot, IntuneAppStatus.AppIdOf(Path.Combine(package, "project.json")));
        Assert.Equal(Pilot, IntuneAppStatus.AppIdOf(" " + Pilot.ToUpperInvariant() + " "));
        Assert.Null(Problem("--status", package, "--out", "status.json"));
    }

    [Fact]
    public void Status_says_which_devices_an_assignment_reaches_and_when() => Lang.With("en", () =>
    {
        static string Label(string json) => IntuneAppStatus.AssignmentLabel(System.Text.Json.Nodes.JsonNode.Parse(json));
        const string Everyone = "\"@odata.type\": \"#microsoft.graph.allLicensedUsersAssignmentTarget\"";
        Assert.Equal("Required for all users", Label("{ \"intent\": \"required\", \"target\": { " + Everyone + ", \"deviceAndAppManagementAssignmentFilterType\": \"none\" }, \"settings\": { \"installTimeSettings\": null } }"));
        // Shown without its filter, an assignment to the devices of a pilot read as one to everybody.
        Assert.Equal("Required for all users · only the devices of the filter " + Pilot + " · from 2026-12-28 08:00 · installed by 2026-12-31 18:30 (time of each device)",
            Label("{ \"intent\": \"required\", \"target\": { " + Everyone + ", \"deviceAndAppManagementAssignmentFilterId\": \"" + Pilot + "\", \"deviceAndAppManagementAssignmentFilterType\": \"include\" }, "
                + "\"settings\": { \"installTimeSettings\": { \"useLocalTime\": true, \"startDateTime\": \"2026-12-28T08:00:00Z\", \"deadlineDateTime\": \"2026-12-31T18:30:00Z\" } } }"));
        Assert.Equal("Available for all users · every device but those of the filter " + Pilot + " · from 2026-12-28 08:00 (UTC) · replaces the earlier version by itself",
            Label("{ \"intent\": \"available\", \"target\": { " + Everyone + ", \"deviceAndAppManagementAssignmentFilterId\": \"" + Pilot + "\", \"deviceAndAppManagementAssignmentFilterType\": \"exclude\" }, "
                + "\"settings\": { \"installTimeSettings\": { \"useLocalTime\": false, \"startDateTime\": \"2026-12-28T08:00:00Z\" }, \"autoUpdateSettings\": { \"autoUpdateSupersededAppsState\": \"enabled\" } } }"));
    });

    [Fact]
    public void Status_is_a_report_a_pipeline_can_read()
    {
        var d = new AppDeployment { AppId = Pilot, Name = "7-Zip", Version = "26.00", PublishingState = "published", AssignmentsRead = true, ReportRead = true, Total = 4 };
        d.Assignments.Add("Required: pilot");
        d.Relations.Add(new AppRelation { Id = Excluded, Name = "7-Zip", Version = "25.01", Supersedes = true, Type = "update" });
        d.Devices.Add(new DeviceInstallStatus { Device = "PC-1", Outcome = InstallOutcome.Installed });
        d.Devices.Add(new DeviceInstallStatus { Device = "PC-2", Outcome = InstallOutcome.Installed });
        d.Devices.Add(new DeviceInstallStatus { Device = "PC-3", Outcome = InstallOutcome.Pending });
        d.Devices.Add(new DeviceInstallStatus { Device = "PC-4", User = "ana@contoso.com", Outcome = InstallOutcome.Failed, ErrorCode = "0x87D1041C" });
        var json = System.Text.Json.Nodes.JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(IntuneAppStatus.Report(d), Json.Options))!;
        Assert.Equal(Pilot, (string)json["appId"]);
        Assert.Equal("7-Zip", (string)json["name"]);
        Assert.Equal((4, 2, 1, 1, 0), ((int)json["devices"]!["total"], (int)json["devices"]!["installed"], (int)json["devices"]!["pending"], (int)json["devices"]!["failed"], (int)json["devices"]!["notApplicable"]));
        Assert.Equal("25.01", (string)json["supersedes"]![0]!["version"]);
        Assert.Empty(json["supersededBy"]!.AsArray());
        var failure = json["failures"]!.AsArray().Single()!;
        Assert.Equal(("PC-4", "0x87D1041C"), ((string)failure["device"], (string)failure["errorCode"]));
        Assert.NotEmpty((string)failure["hint"]);
        // A report Intune did not give is null, not a count of zero devices.
        d.ReportRead = false;
        d.ReportProblem = "HTTP 403";
        json = System.Text.Json.Nodes.JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(IntuneAppStatus.Report(d), Json.Options))!;
        Assert.Null(json["devices"]);
        Assert.Equal("HTTP 403", (string)json["reportProblem"]);
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://x\",\"y\")", "\"'=HYPERLINK(\"\"http://x\"\",\"\"y\"\")\"")]
    [InlineData("@SUM(1)", "'@SUM(1)")]
    [InlineData("+1", "'+1")]
    [InlineData("-cmd", "'-cmd")]
    [InlineData("PC-01", "PC-01")]
    [InlineData("a;b", "\"a;b\"")]
    [InlineData("two\r\nlines", "two lines")]
    [InlineData(null, "")]
    public void A_report_opened_in_a_spreadsheet_runs_no_formula(string value, string field)
    {
        // The names of devices and users come from the tenant: a spreadsheet runs a cell that starts with = + - or @.
        Assert.Equal(field, TextFiles.CsvField(value));
    }

    // ------------------------------------------------------------------ the help tells the truth

    [Theory]
    [InlineData("en")]
    [InlineData("pt-BR")]
    public void The_help_and_the_documents_only_name_options_that_exist(string language) => Lang.With(language, () =>
    {
        string help = Loc.Instance["Cli_Help"];
        foreach (var command in CommandLine.Commands.Keys.Where(c => c.StartsWith("--", StringComparison.Ordinal)))
        {
            Assert.Contains(command, help);
            foreach (var option in CommandLine.Commands[command]) Assert.Contains(option, help + Loc.Instance["Cli_BatchUsage"]);
        }
        var known = CommandLine.Commands.Keys.Concat(CommandLine.Commands.Values.SelectMany(o => o)).Concat(CommandLine.Global).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var texts = new[] { ("the help", help), ("the usage", Loc.Instance["Cli_BatchUsage"] + Loc.Instance["Cli_BuildUsage"]) }.ToList();
        foreach (var file in Directory.GetFiles(Path.Combine(Repo.Root, "docs"), "*.md", SearchOption.AllDirectories).Concat(Directory.GetFiles(Repo.Root, "README*.md")))
            texts.Add((Path.GetFileName(file), string.Join("\n", File.ReadAllLines(file).Where(l => l.Contains("IntunePSApp.exe", StringComparison.Ordinal) || l.Contains("<code>--", StringComparison.Ordinal) || Regex.IsMatch(l, @"^\s*- `--|^\s+--")))));
        foreach (var (name, text) in texts)
            foreach (Match m in Regex.Matches(text, @"(?<![\w-])--[a-z][a-z-]+"))
                Assert.True(known.Contains(m.Value), $"{name} names {m.Value}, which does not exist.");
    });
}
