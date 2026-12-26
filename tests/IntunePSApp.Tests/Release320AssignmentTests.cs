using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Views;
using Xunit;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: when an assignment starts and ends, which devices it reaches, and what it does with the version before it.</summary>
[Collection("Environment")]
public class Release320AssignmentTests
{
    private const string Pilot = "3f2b9c1e-7a4d-4e8b-b6c5-0d9e1f2a3b4c";
    private const string Excluded = "99999999-8888-7777-6666-555555555555";
    private const string Filter = "12121212-3434-5656-7878-909090909090";
    private const string Old = "11111111-0000-4000-8000-000000000001";
    private const string Apps = "/deviceAppManagement/mobileApps";

    private static JsonArray Assigned(IntuneGraphMock mock)
        => JsonNode.Parse(Assert.Single(mock.Requests("POST", "/assign")).Body)!["mobileAppAssignments"]!.AsArray();

    // ------------------------------------------------------------------ the script

    [Fact]
    public void An_assignment_starts_and_ends_when_it_was_told_and_reaches_the_devices_of_the_filter()
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock,
            $"-AssignIntent required -AssignTo AllDevices -ExcludeGroupId {Excluded} -AvailableTime \"2090-01-10 08:00\" -DeadlineTime \"2090-01-12 22:30\" -FilterId {Filter} -FilterMode exclude");
        Assert.True(exit == 0, output);
        var sent = Assigned(mock);
        var times = sent[0]!["settings"]!["installTimeSettings"]!;
        // The hour as it was typed, on the clock of each device.
        Assert.Equal((true, "2090-01-10T08:00:00.000Z", "2090-01-12T22:30:00.000Z"), ((bool)times["useLocalTime"]!, (string)times["startDateTime"], (string)times["deadlineDateTime"]));
        Assert.Equal((Filter, "exclude"), ((string)sent[0]!["target"]!["deviceAndAppManagementAssignmentFilterId"], (string)sent[0]!["target"]!["deviceAndAppManagementAssignmentFilterType"]));
        Assert.Null(sent[1]!["target"]!["deviceAndAppManagementAssignmentFilterId"]);
        foreach (string said in new[] { "2090-01-10 08:00", "2090-01-12 22:30", Filter }) Assert.Contains(said, r.Assignment);
    }

    [Fact]
    public void An_available_app_may_start_later_on_the_clock_of_UTC()
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        var (exit, output, _) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, $"-AssignIntent available -GroupId {Pilot} -AvailableTime 2090-01-10T08:00 -UtcTime -FilterId {Filter}");
        Assert.True(exit == 0, output);
        var sent = Assigned(mock)[0]!;
        var times = sent["settings"]!["installTimeSettings"]!;
        Assert.Equal((false, "2090-01-10T08:00:00.000Z"), ((bool)times["useLocalTime"]!, (string)times["startDateTime"]));
        Assert.Null(times["deadlineDateTime"]);
        Assert.Equal("include", (string)sent["target"]!["deviceAndAppManagementAssignmentFilterType"]);
    }

    [Fact]
    public void An_assignment_that_asks_for_none_of_it_is_the_one_of_before()
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        var (exit, output, _) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-AssignIntent required -AssignTo AllDevices");
        Assert.True(exit == 0, output);
        var sent = Assert.Single(Assigned(mock))!;
        Assert.Null(sent["settings"]!["installTimeSettings"]);
        Assert.False(sent["settings"]!.AsObject().ContainsKey("autoUpdateSettings"));
        Assert.Single(sent["target"]!.AsObject());
    }

    [Theory]
    [InlineData("-AssignIntent required -DeadlineTime \"12/01/2090 22:00\"", "yyyy-MM-dd HH:mm")]
    [InlineData("-AssignIntent required -AvailableTime \"2090-01-12 08:00\" -DeadlineTime \"2090-01-10 08:00\"", "-DeadlineTime")]
    [InlineData("-AssignIntent required -DeadlineTime \"2020-01-10 08:00\"", "has passed")]
    [InlineData("-AssignIntent available -DeadlineTime \"2090-01-10 08:00\"", "available")]
    [InlineData("-DeadlineTime \"2090-01-10 08:00\"", "-AssignIntent")]
    [InlineData("-FilterId " + Filter, "-AssignIntent")]
    [InlineData("-AssignIntent required -FilterId everyone", "-FilterId")]
    [InlineData("-AssignIntent required -IfExists Supersede -AutoUpdate", "available")]
    [InlineData("-AssignIntent available -IfExists Update -AutoUpdate", "Supersede")]
    public void What_Intune_would_not_do_is_said_before_the_sign_in(string arguments, string said)
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, arguments);
        Assert.Equal(1, exit);
        Assert.NotNull(r);
        Assert.Contains(said, r.Error);
        Assert.True(mock.Calls.Count == 0, output);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Who_installed_the_earlier_version_from_the_Company_Portal_gets_the_new_one(bool earlier, bool refused)
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock { RefuseRelationships = refused };
        if (earlier) mock.Existing.Add(IntuneGraphMock.Win32App(Old, "Contoso Tool", "1.9.0", "2026-01-10T10:00:00Z"));
        var (exit, output, _) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Supersede -AssignIntent available -AssignTo AllUsers -AutoUpdate");
        Assert.True(exit == 0, output);
        var settings = Assert.Single(Assigned(mock))!["settings"]!.AsObject();
        // Without the supersedence there is nothing to update from: said, not sent.
        Assert.Equal(earlier && !refused, settings.ContainsKey("autoUpdateSettings"));
        if (earlier && !refused) Assert.Equal("enabled", (string)settings["autoUpdateSettings"]!["autoUpdateSupersededAppsState"]);
        else Assert.Contains("-AutoUpdate", output);
    }

    [Fact]
    public void A_full_chain_of_versions_is_said_before_an_app_is_created() => Lang.With("en", () =>
    {
        // Intune keeps 10 apps in a chain. The new app was created, its supersedence refused, and it was assigned without it.
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        var last = IntuneGraphMock.Win32App(Old, "Contoso Tool", "1.9.0", "2026-01-10T10:00:00Z");
        last["supersedingAppCount"] = 2;
        last["supersededAppCount"] = 7;
        mock.Existing.Add(last);
        string script = Release28Tests.Package(tmp);
        var (exit, output, r) = Release28Tests.Publish(script, mock, "-IfExists Supersede -AssignIntent available -AssignTo AllUsers");
        Assert.Equal(1, exit);
        Assert.True(mock.Requests("POST", Apps).Count() == 0, output);
        Assert.Equal(T("Ed_PublishChainFull", "Contoso Tool 1.9.0"), PublishTexts.Summary(r));

        last["supersededAppCount"] = 6;   // the new app is the tenth
        (exit, output, _) = Release28Tests.Publish(script, mock, "-IfExists Supersede -AssignIntent available -AssignTo AllUsers");
        Assert.True(exit == 0, output);
    });

    // ------------------------------------------------------------------ the application

    private static PublishOptions Options(Action<PublishOptions> change = null)
    {
        var o = new PublishOptions { TenantId = "contoso.onmicrosoft.com", ClientId = Pilot, AssignIntent = "required", AssignTo = "AllDevices" };
        change?.Invoke(o);
        return o;
    }

    [Fact]
    public void The_application_refuses_the_same_and_asks_the_script_for_the_rest()
    {
        Assert.Null(IntunePublisher.Check(Options(o => { o.AvailableTime = "2090-01-10 08:00"; o.DeadlineTime = "2090-01-12 22:30"; o.FilterId = Filter; o.FilterMode = "exclude"; })));
        Assert.Equal("Publish_InvalidTime", IntunePublisher.Check(Options(o => o.DeadlineTime = "10/01/2090")));
        Assert.Equal("Publish_DeadlineBeforeStart", IntunePublisher.Check(Options(o => { o.AvailableTime = "2090-01-12 08:00"; o.DeadlineTime = "2090-01-10 08:00"; })));
        Assert.Equal("Publish_DeadlinePassed", IntunePublisher.Check(Options(o => o.DeadlineTime = "2020-01-10 08:00")));
        Assert.Equal("Publish_DeadlineAvailable", IntunePublisher.Check(Options(o => { o.AssignIntent = "available"; o.AssignTo = "AllUsers"; o.DeadlineTime = "2090-01-10 08:00"; })));
        Assert.Equal("Publish_InvalidFilter", IntunePublisher.Check(Options(o => o.FilterId = "my filter")));
        Assert.Equal("Publish_InvalidFilter", IntunePublisher.Check(Options(o => { o.FilterId = Filter; o.FilterMode = "only"; })));
        Assert.Equal("Publish_AutoUpdateNeeds", IntunePublisher.Check(Options(o => { o.IfExists = "Supersede"; o.AutoUpdate = true; })));
        Assert.Equal("Publish_AutoUpdateNeeds", IntunePublisher.Check(Options(o => { o.AssignIntent = "available"; o.AssignTo = "AllUsers"; o.IfExists = "Update"; o.AutoUpdate = true; })));

        string line = IntunePublisher.Arguments("p.ps1", Options(o => { o.AvailableTime = "2090-01-10T08:00"; o.DeadlineTime = " 2090-01-12 22:30 "; o.UtcTime = true; o.FilterId = Filter; }));
        Assert.Contains(" -AvailableTime \"2090-01-10 08:00\" -DeadlineTime \"2090-01-12 22:30\" -UtcTime", line);
        Assert.Contains(" -FilterId " + Filter + " -FilterMode include", line);
        Assert.Contains(" -AutoUpdate", IntunePublisher.Arguments("p.ps1", Options(o => { o.AssignIntent = "available"; o.AssignTo = "AllUsers"; o.IfExists = "Supersede"; o.AutoUpdate = true; })));
        // Nothing of it without an assignment, which is what it belongs to.
        string none = IntunePublisher.Arguments("p.ps1", Options(o => { o.AssignIntent = "none"; o.DeadlineTime = "2090-01-12 22:30"; o.FilterId = Filter; o.AutoUpdate = true; o.UtcTime = true; }));
        foreach (string option in new[] { "Time", "Filter", "AutoUpdate" }) Assert.DoesNotContain(option, none);
    }

    [Fact]
    public void What_is_confirmed_says_when_and_which_devices() => Lang.With("en", () =>
    {
        string text = PublishTexts.AssignmentLabel(Options(o => { o.AvailableTime = "2090-01-10 08:00"; o.DeadlineTime = "2090-01-12 22:30"; o.FilterId = Filter; o.FilterMode = "exclude"; o.UtcTime = true; }));
        Assert.StartsWith(T("Publish_AssignRequiredDevices"), text);
        Assert.Contains(T("Publish_From", "2090-01-10 08:00"), text);
        Assert.Contains(T("Publish_Until", "2090-01-12 22:30"), text);
        Assert.Contains("UTC", text);
        Assert.Contains(T("Publish_FilterExcluded", Filter), text);
        Assert.Equal(T("Publish_AssignRequiredDevices"), PublishTexts.AssignmentLabel(Options()));
    });

    [Fact]
    public void The_batch_the_kit_and_the_command_line_ask_for_the_same()
    {
        var o = new BatchOptions();
        Assert.Null(CommandLine.Apply(o, new[] { "--batch", "a", "--publish", "--assign", "required", "--assign-to", "AllDevices", "--available-time", "2090-01-10 08:00", "--deadline", "2090-01-12 22:30", "--utc", "--filter", Filter, "--filter-mode", "Exclude" }));
        var p = o.PublishOptions(false);
        Assert.Equal(("2090-01-10 08:00", "2090-01-12 22:30", true, Filter, "exclude", false), (p.AvailableTime, p.DeadlineTime, p.UtcTime, p.FilterId, p.FilterMode, p.AutoUpdate));
        o = new BatchOptions();
        Assert.Null(CommandLine.Apply(o, new[] { "--batch", "a", "--publish", "--if-exists", "supersede", "--assign", "available", "--auto-update" }));
        Assert.True(o.PublishOptions(false).AutoUpdate);
        Assert.Null(CommandLine.Problem(new[] { "--batch", "a", "--publish", "--assign", "required", "--deadline", "2090-01-12 22:30", "--utc", "--auto-update", "--filter", Filter }));

        foreach (var (wrong, text) in new[]
        {
            (new[] { "--publish", "--assign", "required", "--deadline", "tomorrow" }, T("Publish_InvalidTime")),
            (new[] { "--publish", "--assign", "required", "--deadline", "2020-01-01 10:00" }, T("Publish_DeadlinePassed")),
            (new[] { "--publish", "--assign", "available", "--deadline", "2090-01-01 10:00" }, T("Publish_DeadlineAvailable")),
            (new[] { "--publish", "--deadline", "2090-01-01 10:00" }, T("Cli_NeedsAssign", "--deadline")),
            (new[] { "--publish", "--assign", "required", "--filter", "x" }, T("Publish_InvalidFilter")),
            (new[] { "--publish", "--assign", "required", "--auto-update" }, T("Publish_AutoUpdateNeeds")),
            (new[] { "--deadline", "2090-01-01 10:00" }, T("Cli_NeedsPublish", "--deadline"))
        })
            Assert.Equal(text, CommandLine.Apply(new BatchOptions(), new[] { "--batch", "a" }.Concat(wrong).ToArray()));

        // A kit is used again and again: the filter and the update belong in it, a date does not.
        using var tmp = new TempFolder();
        string kit = Path.Combine(tmp.Path, "team.j365batch.json");
        o.FilterId = Filter;
        o.FilterMode = "exclude";
        o.AvailableTime = "2090-01-10 08:00";
        BatchPackager.SaveManifest(kit, Array.Empty<BatchItem>(), o);
        Assert.DoesNotContain("2090", File.ReadAllText(kit));
        var read = new BatchOptions();
        read.Apply(BatchPackager.LoadManifest(kit));
        Assert.Equal((Filter, "exclude", true), (read.FilterId, read.FilterMode, read.AutoUpdate));
        BatchPackager.SaveManifest(kit, Array.Empty<BatchItem>(), new BatchOptions());
        foreach (string name in new[] { "Filter", "AutoUpdate" }) Assert.DoesNotContain(name, File.ReadAllText(kit));
        File.WriteAllText(kit, "{ \"Apps\": [ \"a\" ], \"FilterId\": \"" + Filter + "\", \"FilterMode\": \"only\" }");
        Assert.Contains("FilterMode", Assert.Throws<InvalidDataException>(() => BatchPackager.LoadManifest(kit)).Message);
    }

    [Fact]
    public async Task An_application_of_the_Store_takes_the_deadline_and_the_filter_but_no_start()
    {
        var sent = StorePublisher.AssignmentBody(Options(o => { o.DeadlineTime = "2090-01-12 22:30"; o.FilterId = Filter; o.FilterMode = "include"; }), "showAll")["mobileAppAssignments"]![0]!;
        var times = sent["settings"]!["installTimeSettings"]!.AsObject();
        Assert.Equal((true, "2090-01-12T22:30:00.000Z"), ((bool)times["useLocalTime"]!, (string)times["deadlineDateTime"]));
        Assert.False(times.ContainsKey("startDateTime"));
        Assert.Equal((Filter, "include"), ((string)sent["target"]!["deviceAndAppManagementAssignmentFilterId"], (string)sent["target"]!["deviceAndAppManagementAssignmentFilterType"]));
        Assert.Null(StorePublisher.AssignmentBody(Options(), "showAll")["mobileAppAssignments"]![0]!["settings"]!["installTimeSettings"]);

        // Intune has no start for them: created now, it would be offered now.
        var item = Assert.Single(BatchPackager.Plan(new[] { new CatalogApp { Id = "9PM860492SZD", Name = "Store App", IsStore = true } }, new AppConfig()));
        await BatchPackager.RunAsync(new[] { item }, new BatchOptions { Publish = true, AssignIntent = "available", AvailableTime = "2090-01-10 08:00" }, CancellationToken.None);
        Assert.Equal((BatchState.Skipped, T("Batch_StoreNoStart")), (item.State, item.Message));
    }

    // ------------------------------------------------------------------ the dialog

    [Fact]
    public void The_dialog_shows_what_the_assignment_can_have() => Screen.Run(async () =>
    {
        using var folder = new TempFolder();
        Screen.SignIn();
        var d = new PublishDialog(folder.File(@"Intune\Publish-ToIntune.ps1", "# not run"), "Contoso App 2.0", "Contoso App", "Contoso App", "2.0");
        d.Show();
        var assign = Screen.Field<ComboBox>(d, "_assign");
        var fields = Screen.Field<AssignmentFields>(d, "_fields");
        var auto = fields.AutoUpdate;
        PublishOptions Chosen() => (PublishOptions)typeof(PublishDialog).GetMethod("Options", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(d, null);

        Assert.Equal(Visibility.Collapsed, fields.Times.Visibility);   // nobody gets it: nothing to schedule
        Screen.Choose(assign, "required|AllDevices");
        Assert.Equal(Visibility.Visible, fields.Times.Visibility);
        Assert.True(fields.DeadlineTime.IsEnabled);
        fields.AvailableTime.Text = "2090-01-10 08:00";
        fields.DeadlineTime.Text = "2090-01-12 22:30";
        // What was understood is written out: 01-10 is another day in another order.
        Assert.Contains(fields.Times.Children.OfType<TextBlock>(), t => t.Text.Contains("January 10, 2090") && t.Text.Contains("January 12, 2090"));
        fields.Filter.Text = "https://intune.microsoft.com/#view/Microsoft_Intune_DeviceSettings/AssignmentFilterSummaryBlade/assignmentFilterId/" + Filter;
        Screen.Choose(fields.FilterMode, "exclude");
        Assert.Equal(("2090-01-10 08:00", "2090-01-12 22:30", Filter, "exclude", false), (Chosen().AvailableTime, Chosen().DeadlineTime, Chosen().FilterId, Chosen().FilterMode, Chosen().AutoUpdate));
        Assert.Contains("-DeadlineTime \"2090-01-12 22:30\"", Screen.Field<TextBox>(d, "_command").Text);

        // An app offered in the Company Portal has no deadline; one that supersedes may update who installed the earlier one.
        Screen.Choose(assign, "available|AllUsers");
        Assert.False(fields.DeadlineTime.IsEnabled);
        Assert.Equal("", Chosen().DeadlineTime);
        Assert.Equal(Visibility.Collapsed, auto.Visibility);
        Screen.Choose(Screen.Field<ComboBox>(d, "_ifExists"), "Supersede");
        auto.IsChecked = true;
        Assert.Equal((Visibility.Visible, true), (auto.Visibility, Chosen().AutoUpdate));
        Screen.Choose(assign, "required|AllUsers");
        Assert.False(Chosen().AutoUpdate);
        d.Close();
        await Screen.Idle();
    });

    [Fact]
    public void The_batch_has_the_same_fields_with_what_the_kit_brought() => Screen.Run(async () =>
    {
        var kit = new BatchManifest { Publish = true, IfExists = "Supersede", AssignIntent = "available", AssignTo = "AllUsers", FilterId = Filter, FilterMode = "exclude", AutoUpdate = true };
        var app = new CatalogApp { Id = "Contoso.App", Name = "Contoso App", Version = "2.0", Installers = { new CatalogInstaller { Arch = "x64", Type = "msi", Url = "https://example.com/a.msi", Sha256 = new string('a', 64) } } };
        var w = new BatchWindow(new[] { app }, kit);
        w.Show();
        var fields = Screen.Field<AssignmentFields>(w, "_fields");
        BatchOptions Chosen() => (BatchOptions)typeof(BatchWindow).GetMethod("Options", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(w, null);
        Assert.Equal(Visibility.Visible, fields.AutoUpdate.Visibility);
        fields.AvailableTime.Text = "2090-01-10 08:00";
        var o = Chosen();
        Assert.Equal((Filter, "exclude", true, "2090-01-10 08:00"), (o.FilterId, o.FilterMode, o.AutoUpdate, o.AvailableTime));
        // Nobody gets them: nothing of it is asked for.
        Screen.Choose(Screen.All<ComboBox>(w).First(c => c.Name == "CmbAssign"), "none|AllUsers");
        o = Chosen();
        Assert.Equal((Visibility.Collapsed, "", "", false), (fields.Times.Visibility, o.FilterId, o.AvailableTime, o.AutoUpdate));
        w.Close();
        await Screen.Idle();
    });
}
