using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: the publication keeps what is in Intune and survives a line that fails (Publish-ToIntune.ps1 in Windows PowerShell 5.1).</summary>
public class Release320PublishTests
{
    private const string Old1 = "11111111-0000-4000-8000-000000000001";
    private const string Old2 = "22222222-0000-4000-8000-000000000002";
    private const string Apps = "/deviceAppManagement/mobileApps";
    private const string Pilot = "3f2b9c1e-7a4d-4e8b-b6c5-0d9e1f2a3b4c";

    private static IntuneGraphMock Tenant(params (string Id, string Version)[] apps)
    {
        var mock = new IntuneGraphMock();
        for (int i = 0; i < apps.Length; i++) mock.Existing.Add(IntuneGraphMock.Win32App(apps[i].Id, "Contoso Tool", apps[i].Version, $"2026-0{i + 1}-10T10:00:00Z"));
        return mock;
    }

    private static int Created(IntuneGraphMock mock) => mock.Requests("POST", Apps).Count(c => c.Path.EndsWith(Apps, StringComparison.Ordinal));

    // ------------------------------------------------------------------ supersedence

    [Fact]
    public void The_only_earlier_app_is_superseded_and_not_overwritten()
    {
        // Windows PowerShell 5.1 turned a list of one app into the app itself, which has no Count: the earlier version was
        // updated in place, and a rollout group by group became an update of everyone.
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Supersede");

        Assert.True(exit == 0, output);
        Assert.Equal("created", r.Action);
        Assert.Equal(IntuneGraphMock.NewAppId, r.AppId);
        Assert.Equal(Old1, r.SupersededAppId);
        Assert.Empty(mock.Requests("PATCH", Apps + "/" + Old1));
        Assert.Single(mock.Requests("POST", "/updateRelationships"));
    }

    [Fact]
    public void The_same_version_published_again_updates_its_app_instead_of_adding_another()
    {
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.8.0"), (Old2, "1.9.0"), ("33333333-0000-4000-8000-000000000003", "2.0"));
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Supersede");

        Assert.True(exit == 0, output);
        Assert.Equal("updated", r.Action);
        Assert.Equal("33333333-0000-4000-8000-000000000003", r.AppId);
        Assert.Equal(0, Created(mock));
        Assert.Empty(mock.Requests("POST", "/updateRelationships"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("-AppId " + Old2)]
    public void An_older_package_does_not_supersede_a_newer_app(string appId)
    {
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"), (Old2, "2.1.0"));
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Supersede " + appId);

        Assert.True(exit == 1, output);
        Assert.Equal("failed", r.Status);
        Assert.Contains("2.1.0", r.Error);
        Assert.Contains("newer", r.Error);
        Assert.Equal(0, Created(mock));
        Assert.Empty(mock.Requests("PATCH", Apps));
    }

    [Fact]
    public void An_update_that_goes_back_to_an_older_version_says_so()
    {
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "2.1.0"));
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Update");
        Assert.True(exit == 0, output);
        Assert.Equal("updated", r.Action);
        Assert.Contains("goes back from 2.1.0 to 2.0.0", output);
    }

    // ------------------------------------------------------------------ x64 and ARM64, the computer and the user

    /// <summary>An app of the same name, with the devices and the user it is for.</summary>
    private static System.Text.Json.Nodes.JsonObject Variant(IntuneGraphMock mock, string id, string version, string architecture, string account = "system", bool sameName = true)
    {
        var app = IntuneGraphMock.Win32App(id, sameName ? "Contoso Tool" : "Contoso Tool of the team", version, "2026-01-10T10:00:00Z");
        // The apps made by hand before Intune knew ARM64 say it in the older property.
        if (architecture.StartsWith("old:", StringComparison.Ordinal)) app["applicableArchitectures"] = architecture.Substring(4);
        else { app["allowedArchitectures"] = architecture; app["applicableArchitectures"] = "none"; }
        app["installExperience"] = new JsonObject { ["runAsAccount"] = account };
        app["notes"] = "Packaged with J365 IntunePSApp\n" + Mark;
        mock.Existing.Add(app);
        return app;
    }

    private const string Mark = @"J365 package mark: HKLM\SOFTWARE\J365\IntunePSApp\Apps\Contoso.Tool";
    private static string MarkedPackage(TempFolder tmp) => Release28Tests.Package(tmp, "Packaged with J365 IntunePSApp\n" + Mark);   // x64, for the computer

    [Theory]
    [InlineData("Supersede", "arm64", "system", true)]
    [InlineData("Update", "arm64", "system", true)]
    [InlineData("Supersede", "arm64", "system", false)]   // found by the mark of the product
    [InlineData("Update", "old:x86", "system", true)]
    [InlineData("Update", "x64", "user", true)]
    [InlineData("Supersede", "x64", "user", false)]
    public void An_app_for_other_devices_or_for_another_user_is_not_the_earlier_version(string ifExists, string architecture, string account, bool sameName)
    {
        // The x64 package superseded the ARM64 app, or was written over it: the ARM64 devices lost theirs.
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock { FilterByName = true };
        Variant(mock, Old1, "1.9.0", architecture, account, sameName);
        var (exit, output, r) = Release28Tests.Publish(MarkedPackage(tmp), mock, "-IfExists " + ifExists);

        Assert.True(exit == 0, output);
        Assert.Equal(("created", IntuneGraphMock.NewAppId), (r.Action, r.AppId));
        Assert.True(string.IsNullOrEmpty(r.SupersededAppId));
        Assert.Empty(mock.Requests("PATCH", Apps + "/" + Old1));
        Assert.Empty(mock.Requests("POST", "/updateRelationships"));
        Assert.Contains($"other devices or for another kind of user, and that app is left as it is: \"{(sameName ? "Contoso Tool" : "Contoso Tool of the team")}\" 1.9.0 ({architecture.Replace("old:", "")}, {account}).", output);
    }

    [Fact]
    public void An_ARM64_package_does_not_take_the_place_of_the_app_of_the_x64_devices()
    {
        // The x64 app is also offered to the ARM64 devices: written over it, the ARM64 package left every x64 device without one.
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock { FilterByName = true };
        Variant(mock, Old1, "1.9.0", "x64,arm64");
        string script = MarkedPackage(tmp);
        Meta(script, m => m["architecture"] = "arm64");
        var (exit, output, r) = Release28Tests.Publish(script, mock, "-IfExists Update");
        Assert.True(exit == 0, output);
        Assert.Equal(("created", IntuneGraphMock.NewAppId), (r.Action, r.AppId));
        Variant(mock, Old2, "1.9.0", "arm64");
        (exit, output, r) = Release28Tests.Publish(script, mock, "-IfExists Update");
        Assert.True(exit == 0, output);
        Assert.Equal(("updated", Old2), (r.Action, r.AppId));
    }

    [Theory]
    [InlineData("Fail", 0)]
    [InlineData("Update", 0)]
    [InlineData("Supersede", 0)]
    [InlineData("CreateNew", 1)]
    public void Without_the_list_of_the_apps_a_second_app_of_the_product_is_not_created(string ifExists, int created)
    {
        // The search by the mark of the product failed with a note, and the publication went on as if there were none.
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock { FilterByName = true };
        Variant(mock, Old1, "1.9.0", "x64", sameName: false);
        mock.RefuseWholeList = true;
        var (exit, output, r) = Release28Tests.Publish(MarkedPackage(tmp), mock, "-IfExists " + ifExists);
        Assert.True(exit == 1 - created, output);
        Assert.Equal(created, Created(mock));
        if (created == 0) Assert.StartsWith("The apps of Intune could not be listed", r.Error);
    }

    [Fact]
    public void A_name_that_is_taken_stops_who_asked_to_stop_whatever_devices_it_is_for()
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock { FilterByName = true };
        Variant(mock, Old1, "1.9.0", "arm64");
        var (exit, output, r) = Release28Tests.Publish(MarkedPackage(tmp), mock, "-IfExists Fail");
        Assert.True(exit == 1, output);
        Assert.Contains("already exists, for other devices or for another kind of user", r.Error);
        Assert.Equal(0, Created(mock));
    }

    [Theory]
    [InlineData("x64")]
    [InlineData("x64,x86")]   // one app for both
    [InlineData("old:x86,x64")]
    [InlineData("none")]      // made by hand, without a choice
    public void The_earlier_version_is_the_one_for_the_same_devices(string architecture)
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock { FilterByName = true };
        Variant(mock, Old1, "1.9.5", "arm64");
        Variant(mock, Old2, "1.9.0", architecture);
        string script = MarkedPackage(tmp);
        var (exit, output, r) = Release28Tests.Publish(script, mock, "-IfExists Supersede");
        Assert.True(exit == 0, output);
        Assert.Equal(("created", Old2), (r.Action, r.SupersededAppId));
        // Two apps have the name, and only one of them is for these devices: it is the one that is updated.
        (exit, output, r) = Release28Tests.Publish(script, mock, "-IfExists Update");
        Assert.True(exit == 0, output);
        Assert.Equal(("updated", Old2), (r.Action, r.AppId));
    }

    [Fact]
    public void A_full_chain_is_told_before_anything_is_created_also_for_an_app_found_by_its_mark()
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock { FilterByName = true };
        var last = Variant(mock, Old1, "1.9.0", "x64", sameName: false);
        last["supersededAppCount"] = 9;
        last["supersedingAppCount"] = 0;
        var (exit, output, r) = Release28Tests.Publish(MarkedPackage(tmp), mock, "-IfExists Supersede");
        Assert.True(exit == 1, output);
        Assert.Contains("at most 10 apps", r.Error);
        Assert.Equal(0, Created(mock));
    }

    [Fact]
    public void An_app_on_the_second_page_of_the_answer_is_found()
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock { FilterByName = true, PageSize = 1 };
        Variant(mock, Old1, "1.8.0", "x64");
        Variant(mock, Old2, "1.9.0", "x64");
        var (exit, output, r) = Release28Tests.Publish(MarkedPackage(tmp), mock, "-IfExists Supersede");
        Assert.True(exit == 0, output);
        Assert.Equal(Old2, r.SupersededAppId);
    }

    // ------------------------------------------------------------------ the tenant

    [Fact]
    public void The_result_says_the_id_of_the_tenant_when_a_domain_was_typed()
    {
        static string Part(string json) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        using var tmp = new TempFolder();
        string script = Release28Tests.Package(tmp);
        using (var mock = new IntuneGraphMock { AccessToken = Part("{\"alg\":\"none\"}") + "." + Part("{\"name\":\"São João\",\"tid\":\"" + Pilot + "\"}") + ".x" })
        {
            var (exit, output, r) = Release28Tests.Publish(script, mock, "-IfExists Fail", tenant: "contoso.onmicrosoft.com");
            Assert.True(exit == 0, output);
            Assert.Equal(("contoso.onmicrosoft.com", Pilot), (r.TenantId, r.TenantGuid));
        }
        // The id itself was typed, or the token says nothing.
        using (var mock = new IntuneGraphMock()) Assert.Equal("bbbbbbbb-1111-2222-3333-444444444444", Release28Tests.Publish(script, mock, "-IfExists CreateNew").Result.TenantGuid);
        using (var mock = new IntuneGraphMock()) Assert.Equal("", Release28Tests.Publish(script, mock, "-IfExists CreateNew", tenant: "contoso.onmicrosoft.com").Result.TenantGuid);
    }

    // ------------------------------------------------------------------ the line fails after the upload

    [Fact]
    public void A_line_that_falls_after_the_upload_does_not_throw_the_upload_away()
    {
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        mock.TokenSeconds = 240;   // less than the five minutes in which a token is renewed: every request asks for another
        mock.Interfere = (method, path, before) =>
            // The renewals fail for a while (the current access is still good), and so do the last calls of the publication.
            path.EndsWith("/token", StringComparison.Ordinal) ? (before is 3 or 4 ? 503 : 0)
            : before > 0 ? 0
            : method == "PATCH" ? IntuneGraphMock.Drop
            : path.EndsWith("/commit", StringComparison.Ordinal) ? IntuneGraphMock.DropAnswer
            : path.EndsWith("/updateRelationships", StringComparison.Ordinal) ? IntuneGraphMock.Drop
            : path.EndsWith("/assign", StringComparison.Ordinal) ? IntuneGraphMock.DropAnswer
            : 0;
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Supersede -AssignIntent required -AssignTo Group -GroupId " + Pilot);

        Assert.True(exit == 0, output);
        Assert.True(r.IsPublished, r.Error);
        Assert.False(r.SupersedenceFailed, r.Supersedence);
        Assert.Equal("required for Group " + Pilot, r.Assignment);
        Assert.Empty(mock.Requests("DELETE", Apps));
        Assert.Equal(1, Created(mock));
        // Intune had taken the content: it is not told twice.
        Assert.Single(mock.Requests("POST", "/commit"));
        Assert.Equal(2, mock.Requests("PATCH", Apps + "/" + IntuneGraphMock.NewAppId).Count);
        Assert.Equal(2, mock.Requests("POST", "/assign").Count);
    }

    [Fact]
    public void An_update_whose_answer_never_arrives_is_checked_in_the_app()
    {
        // The change was made and every answer about it was lost: the application said "the existing app was not changed".
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        mock.RetryAfter = 1;
        mock.Interfere = (method, path, before) => method == "PATCH" ? (before == 0 ? IntuneGraphMock.DropAnswer : 503) : 0;
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Update");

        Assert.True(exit == 0, output);
        Assert.Equal("updated", r.Action);
        Assert.DoesNotContain("The existing app was not changed", output);
    }

    [Fact]
    public void An_app_created_with_an_answer_that_arrived_cut_is_removed()
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock { FilterByName = true };
        string script = Release28Tests.Package(tmp);
        mock.Interfere = (method, path, before) =>
        {
            if (method != "POST" || !path.EndsWith(Apps, StringComparison.Ordinal)) return 0;
            mock.Existing.Add(IntuneGraphMock.Win32App(Old1, "Contoso Tool", "2.0.0", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")));
            return IntuneGraphMock.CutAnswer;
        };
        var (exit, output, r) = Release28Tests.Publish(script, mock, "-IfExists Fail");

        Assert.True(exit == 1, output);
        Assert.Equal("failed", r.Status);
        Assert.Single(mock.Requests("DELETE", Apps + "/" + Old1));
        Assert.Contains("Nothing was left behind", output);
    }

    [Theory]
    [InlineData(false)]   // published a minute before, by this package or by a colleague
    [InlineData(true)]    // it appears meanwhile, with its content
    public void A_creation_without_an_answer_never_removes_an_app_that_is_not_its_own(bool meanwhile)
    {
        // Every app of this name created in the last two minutes was taken for the one of the failed creation, and deleted.
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock { FilterByName = true };
        string script = Release28Tests.Package(tmp);
        var live = IntuneGraphMock.Win32App(Old1, "Contoso Tool", "2.0.0", DateTime.UtcNow.AddSeconds(-60).ToString("yyyy-MM-ddTHH:mm:ssZ"));
        live["committedContentVersion"] = "1";
        if (!meanwhile) mock.Existing.Add(live);
        mock.Interfere = (method, path, before) =>
        {
            if (method != "POST" || !path.EndsWith(Apps, StringComparison.Ordinal)) return 0;
            if (meanwhile) mock.Existing.Add(live);
            return 503;
        };
        var (exit, output, r) = Release28Tests.Publish(script, mock, "-IfExists CreateNew");

        Assert.True(exit == 1, output);
        Assert.Equal("failed", r.Status);
        Assert.Empty(mock.Requests("DELETE", Apps));
        Assert.DoesNotContain("Nothing was left behind", output);
    }

    // ------------------------------------------------------------------ cancelling

    [Fact]
    public void A_cancelled_publication_removes_its_app_even_when_Intune_asks_to_wait()
    {
        // The clean-up stopped at the same cancel flag as the publication: the app stayed in Intune, without content.
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        string flag = Path.Combine(tmp.Path, "cancel.flag");
        mock.Interfere = (method, path, before) =>
        {
            if (path.StartsWith("/blob/", StringComparison.Ordinal)) File.WriteAllText(flag, "");
            return method == "DELETE" && before == 0 ? 503 : 0;
        };
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, $"-CancelFile \"{flag}\"");

        Assert.True(exit == 2, output);
        Assert.Equal("cancelled", r.Status);
        Assert.Equal("", r.AppId);
        Assert.Equal(2, mock.Requests("DELETE", Apps + "/" + IntuneGraphMock.NewAppId).Count);
        Assert.Contains("Nothing was left behind", output);
    }

    [Fact]
    public void An_app_that_could_not_be_removed_is_named_in_the_result()
    {
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        mock.Interfere = (method, path, before) => method == "DELETE" ? 403 : path.EndsWith("/commit", StringComparison.Ordinal) ? 400 : 0;
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Fail");

        Assert.True(exit == 1, output);
        Assert.Equal("failed", r.Status);
        Assert.Equal(IntuneGraphMock.NewAppId, r.AppId);
        Assert.Contains(IntuneGraphMock.NewAppId, r.PortalUrl);
        Assert.True(r.LeftApp);
        Lang.With("en", () =>
        {
            string left = Loc.T("Ed_PublishLeftApp", IntuneGraphMock.NewAppId);
            Assert.Contains(IntuneGraphMock.NewAppId, left);
            Assert.EndsWith(left, PublishTexts.Summary(r));
            // Cancelled with something left: it does not say that nothing was sent.
            r.Status = "cancelled";
            Assert.EndsWith(left, PublishTexts.Summary(r));
            Assert.DoesNotContain(Loc.T("Ed_PublishCancelled"), PublishTexts.Summary(r));
        });
    }

    [Fact]
    public void A_later_attempt_that_fails_does_not_forget_the_app_of_the_package()
    {
        using var tmp = new TempFolder();
        string script = Release28Tests.Package(tmp);
        string intune = Path.GetDirectoryName(script);
        using (var mock = new IntuneGraphMock()) Assert.Equal(0, Release28Tests.Publish(script, mock, "-IfExists Fail").ExitCode);
        for (int i = 0; i < 2; i++)
        {
            // Twice: the second failure reads the result of the first.
            using var refused = new IntuneGraphMock { Interfere = (method, path, before) => path.EndsWith("/token", StringComparison.Ordinal) ? 400 : 0 };
            Assert.Equal(1, Release28Tests.Publish(script, refused, "-IfExists Update").ExitCode);
            Assert.False(IntunePublisher.ReadResult(intune).IsPublished);
            Assert.False(IntunePublisher.ReadResult(intune).LeftApp);
            Assert.Equal(IntuneGraphMock.NewAppId, IntunePublisher.LastPublished(intune)?.AppId);
        }
        // Published again: the last one counts, and nothing older is carried along.
        using var again = Tenant((Old1, "1.0"));
        Assert.Equal(0, Release28Tests.Publish(script, again, "-IfExists Update").ExitCode);
        Assert.Equal(Old1, IntunePublisher.LastPublished(intune).AppId);
        Assert.Null(IntunePublisher.ReadResult(intune).Published);
    }

    [Fact]
    public void The_outcome_of_a_publication_is_never_silent_nor_greener_than_it_was() => Lang.With("en", () =>
    {
        // The script ended without a result (blocked by a policy, ended by an antivirus): nothing was shown.
        Assert.Equal((Loc.T("Batch_PublishNoResult"), "error"), PublishTexts.Outcome(null, cancelled: false));
        Assert.Equal((Loc.T("Publish_InAppCancelled"), "warn"), PublishTexts.Outcome(null, cancelled: true));
        var r = new PublishResult { Status = "published", Action = "created", DisplayName = "7-Zip", TenantId = "contoso.com", AppId = Old1, Assignment = "required for AllDevices" };
        Assert.Equal((PublishTexts.Summary(r), "ok"), PublishTexts.Outcome(r, false));
        r.Assignment = "failed: Microsoft Graph answered HTTP 400 (BadRequest) to POST /assign: no";
        Assert.Equal("warn", PublishTexts.Outcome(r, false).Kind);
        Assert.Contains(Loc.T("Ed_PublishAssignFailed", "Microsoft Graph answered HTTP 400 (BadRequest) to POST /assign: no"), PublishTexts.Summary(r));
        r.Assignment = "";
        r.SupersededAppId = Old2;
        r.Supersedence = "failed: too many nodes";
        Assert.Equal("warn", PublishTexts.Outcome(r, false).Kind);
        Assert.Equal("error", PublishTexts.Outcome(new PublishResult { Status = "failed", Error = "x" }, false).Kind);
        Assert.Equal("warn", PublishTexts.Outcome(new PublishResult { Status = "cancelled" }, true).Kind);
        // An app updated and not finished stays as it was: nothing is left to delete.
        Assert.False(new PublishResult { Status = "failed", Action = "updated", AppId = Old1 }.LeftApp);
    });

    // ------------------------------------------------------------------ who gets the app

    [Fact]
    public void A_group_given_to_the_script_is_the_group_that_gets_the_app()
    {
        // Without -AssignTo the script assigned the app to all users, and the group was ignored without a word.
        const string pilot = "11111111-2222-3333-4444-555555555555";
        using var tmp = new TempFolder();
        string script = Release28Tests.Package(tmp);
        using (var mock = new IntuneGraphMock())
        {
            var (exit, output, r) = Release28Tests.Publish(script, mock, $"-IfExists Fail -AssignIntent required -GroupId {pilot}");
            Assert.True(exit == 0, output);
            string assigned = Assert.Single(mock.Requests("POST", "/assign")).Body;
            Assert.Contains("groupAssignmentTarget", assigned);
            Assert.Contains(pilot, assigned);
            Assert.DoesNotContain("allLicensedUsersAssignmentTarget", assigned);
            Assert.Contains(pilot, r.Assignment);
        }
        foreach (var wrong in new[] { $"-AssignIntent required -AssignTo AllUsers -GroupId {pilot}", $"-GroupId {pilot}", $"-ExcludeGroupId {pilot}", $"-AssignIntent required -GroupId {pilot} -ExcludeGroupId {pilot}" })
        {
            using var mock = new IntuneGraphMock();
            var (exit, output, _) = Release28Tests.Publish(script, mock, "-IfExists Fail " + wrong);
            Assert.True(exit == 1, wrong + "\n" + output);
            Assert.Equal(0, Created(mock));
        }
    }

    [Fact]
    public void An_app_that_nobody_gets_after_an_update_is_told()
    {
        using var tmp = new TempFolder();
        string script = Release28Tests.Package(tmp);
        const string assign = "-IfExists Update -AssignIntent required -GroupId 11111111-2222-3333-4444-555555555555";
        using (var mock = Tenant((Old1, "1.0")))
        {
            var (exit, output, r) = Release28Tests.Publish(script, mock, assign);
            Assert.True(exit == 0, output);
            Assert.True(r.Unassigned);
            Assert.Empty(mock.Requests("POST", "/assign"));
        }
        using (var mock = Tenant((Old1, "1.0")))
        {
            mock.Assignments = new JsonArray(new JsonObject { ["id"] = "a1", ["intent"] = "available" });
            var (exit, output, r) = Release28Tests.Publish(script, mock, assign);
            Assert.True(exit == 0, output);
            Assert.False(r.IsPartial);
            Assert.Contains("keeps its assignments", output);
        }
    }

    [Theory]
    [InlineData("assigned", "", "It keeps its assignments")]
    [InlineData("assigned", " -AssignIntent available", "It keeps its assignments")]
    [InlineData("nobody", "", "It has no assignment")]
    [InlineData("unknown", "", "check who has it")]
    public void The_advice_after_an_update_says_who_gets_the_new_version(string there, string assign, string advice)
    {
        // "Assign it to a pilot group before a broad deployment" was said of every app, also of one its devices were already getting.
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.0"));
        if (there == "assigned") mock.Assignments = new JsonArray(new JsonObject { ["id"] = "a1", ["intent"] = "required" });
        if (there == "unknown") mock.Interfere = (method, path, before) => path.EndsWith("/assignments", StringComparison.Ordinal) ? 403 : 0;
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Update" + assign);
        Assert.True(exit == 0, output);
        Assert.False(r.IsPartial, output);      // nobody asked for an assignment, or the app has one
        string steps = output.Substring(output.IndexOf("Next steps", StringComparison.Ordinal));
        Assert.Contains(advice, steps);
        Assert.Equal(there == "nobody", steps.Contains("pilot group"));
    }

    // ------------------------------------------------------------------ what the update leaves in the app

    [Fact]
    public void An_app_installed_by_scripts_of_the_admin_center_gets_the_commands_of_the_package()
    {
        // Intune can hold an install and an uninstall script, which win over the command lines: the update of such an app
        // published the package and the devices kept running the old scripts.
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        mock.Existing[0]["activeInstallScript"] = new JsonObject { ["targetId"] = "script-1", ["state"] = "commitSuccess" };
        mock.Existing[0]["activeUninstallScript"] = null;
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Update");

        Assert.True(exit == 0, output);
        var body = JsonNode.Parse(Assert.Single(mock.Requests("PATCH", Apps + "/" + Old1)).Body)!.AsObject();
        Assert.True(body.ContainsKey("activeInstallScript"));
        Assert.Null(body["activeInstallScript"]);
        Assert.False(body.ContainsKey("activeUninstallScript"));
        Assert.Contains("install script", output);
    }

    /// <summary>Changes the values a package asks for.</summary>
    private static void Meta(string script, Action<JsonObject> change)
    {
        string file = Path.Combine(Path.GetDirectoryName(script), PackageLayout.MetadataFile);
        var meta = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        change(meta);
        File.WriteAllText(file, meta.ToJsonString());
    }

    private static JsonObject Changed(IntuneGraphMock mock, string id) => JsonNode.Parse(mock.Requests("PATCH", Apps + "/" + id).Last().Body)!.AsObject();

    [Fact]
    public void An_update_keeps_what_was_chosen_in_the_admin_center()
    {
        // Each update put back the minimum Windows, the restart, the return codes and the notes of the app.
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        var app = mock.Existing[0];
        app["minimumSupportedWindowsRelease"] = "Windows11_23H2";
        app["installExperience"] = new JsonObject { ["runAsAccount"] = "system", ["deviceRestartBehavior"] = "suppress", ["maxRunTimeInMinutes"] = 60 };
        app["returnCodes"] = new JsonArray(new JsonObject { ["returnCode"] = 0, ["type"] = "success" }, new JsonObject { ["returnCode"] = 3010, ["type"] = "success" }, new JsonObject { ["returnCode"] = 42, ["type"] = "retry" });
        app["notes"] = "Packaged with J365 IntunePSApp 3.1.0\n" + Mark + "\nOwner of the license: IT, ticket 4711";
        string script = MarkedPackage(tmp);
        var (exit, output, _) = Release28Tests.Publish(script, mock, "-IfExists Update");
        Assert.True(exit == 0, output);
        var body = Changed(mock, Old1);
        Assert.Equal("Windows11_23H2", (string)body["minimumSupportedWindowsRelease"]);
        Assert.Equal("suppress", (string)body["installExperience"]!["deviceRestartBehavior"]);
        Assert.Equal("0 success, 1618 retry, 1641 hardReboot, 1707 success, 3010 success, 42 retry",
            string.Join(", ", body["returnCodes"]!.AsArray().Select(c => $"{c!["returnCode"]} {c["type"]}").OrderBy(c => c, StringComparer.Ordinal)));
        Assert.Equal("Packaged with J365 IntunePSApp\n" + Mark + "\nOwner of the license: IT, ticket 4711", (string)body["notes"]);
        foreach (string kept in new[] { "Windows11_23H2", "suppress", "3010", "42" }) Assert.Contains(kept, output);

        // What the package itself asks for is what it gets.
        Meta(script, m => { m["minimumSupportedWindowsRelease"] = "W11_24H2"; m["restartBehavior"] = "force"; m["extraSuccessCodes"] = new JsonArray(42); });
        (exit, output, _) = Release28Tests.Publish(script, mock, "-IfExists Update");
        Assert.True(exit == 0, output);
        body = Changed(mock, Old1);
        Assert.Equal(("Windows11_24H2", "force"), ((string)body["minimumSupportedWindowsRelease"], (string)body["installExperience"]!["deviceRestartBehavior"]));
        Assert.Equal("success", (string)body["returnCodes"]!.AsArray().Single(c => (int)c!["returnCode"] == 42)!["type"]);
    }

    [Theory]
    [InlineData("Contoso Tool (IT)", "Contoso Tool (IT)")]   // renamed in the admin center
    [InlineData("Contoso Tool 1.9.0", "Contoso Tool")]       // the name of the earlier version
    [InlineData("Contoso Tool", "Contoso Tool")]
    public void The_name_and_the_description_written_in_the_admin_center_stay(string there, string expected)
    {
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.8.0"));
        mock.Existing[0]["displayName"] = "Contoso Tool";
        string script = Release28Tests.Package(tmp), intune = Path.GetDirectoryName(script);
        // Published once, and changed in the admin center since.
        Assert.Equal(0, Release28Tests.Publish(script, mock, "-AppId " + Old1).ExitCode);
        Assert.Equal("Line-of-business tool.", (string)Changed(mock, Old1)["description"]);
        var app = mock.Existing[0];
        app["displayName"] = there;
        app["displayVersion"] = "1.9.0";
        app["description"] = "Ask the service desk before installing it.";
        // The next version is another package: what was published comes with it, as an update leaves it there.
        var published = IntunePublisher.LastPublished(intune);
        File.Delete(IntunePublisher.ResultFile(intune));
        IntunePublisher.KeepOrigin(intune, published, publish: true);
        Meta(script, m => m["description"] = "Line-of-business tool, now faster.");
        var (exit, output, r) = Release28Tests.Publish(script, mock, "-AppId " + Old1);
        Assert.True(exit == 0, output);
        Assert.Equal((expected, "Ask the service desk before installing it."), ((string)Changed(mock, Old1)["displayName"], (string)Changed(mock, Old1)["description"]));
        Assert.Equal(expected, r.DisplayName);
        // And the update after that one, from its own result.
        (exit, output, r) = Release28Tests.Publish(script, mock, "-AppId " + Old1);
        Assert.True(exit == 0, output);
        Assert.Equal((expected, "Ask the service desk before installing it."), ((string)Changed(mock, Old1)["displayName"], (string)Changed(mock, Old1)["description"]));
    }

    [Fact]
    public void An_app_nobody_changed_gets_the_new_name_and_description_of_the_package()
    {
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.8.0"));
        string script = Release28Tests.Package(tmp);
        Assert.Equal(0, Release28Tests.Publish(script, mock, "-AppId " + Old1).ExitCode);
        Meta(script, m => { m["displayName"] = "Contoso Tool Pro"; m["description"] = "Line-of-business tool, now faster."; });
        var (exit, output, r) = Release28Tests.Publish(script, mock, "-AppId " + Old1);
        Assert.True(exit == 0, output);
        Assert.Equal(("Contoso Tool Pro", "Line-of-business tool, now faster."), ((string)Changed(mock, Old1)["displayName"], (string)Changed(mock, Old1)["description"]));
        // An app this package never published, chosen by its id: it is renamed, and that is said.
        using var other = Tenant((Old2, "1.8.0"));
        other.Existing[0]["displayName"] = "Tool of Contoso";
        (exit, output, r) = Release28Tests.Publish(script, other, "-AppId " + Old2);
        Assert.True(exit == 0, output);
        Assert.Equal("Contoso Tool Pro", (string)Changed(other, Old2)["displayName"]);
        Assert.Contains("\"Tool of Contoso\" is renamed to \"Contoso Tool Pro\"", output);
    }

    [Theory]
    [InlineData("x64,arm64", "x64", "x64,arm64")]           // ARM64 runs the x64 application, and only the admin center can say so
    [InlineData("x86,x64,arm64", "x64x86", "x64,x86,arm64")]
    [InlineData("x64,x86", "x64", "x64")]                  // the earlier package was for both
    [InlineData("none", "x64", "x64")]
    public void ARM64_devices_added_in_the_admin_center_stay(string there, string package, string sent)
    {
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        mock.Existing[0]["allowedArchitectures"] = there;
        string script = Release28Tests.Package(tmp);
        Meta(script, m => m["architecture"] = package);
        var (exit, output, _) = Release28Tests.Publish(script, mock, "-IfExists Update");
        Assert.True(exit == 0, output);
        Assert.Equal(sent, (string)Changed(mock, Old1)["allowedArchitectures"]);
    }

    [Fact]
    public void An_uninstallation_turned_off_in_the_admin_center_stays_off()
    {
        // Every package turns on "Allow available uninstall": the update gave the users back the button that was taken away.
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        string script = Release28Tests.Package(tmp);
        Meta(script, m => m["allowAvailableUninstall"] = true);
        mock.Existing[0]["allowAvailableUninstall"] = false;
        Assert.Equal(0, Release28Tests.Publish(script, mock, "-IfExists Update").ExitCode);
        Assert.False((bool)Changed(mock, Old1)["allowAvailableUninstall"]);
        mock.Existing[0]["allowAvailableUninstall"] = true;
        Assert.Equal(0, Release28Tests.Publish(script, mock, "-IfExists Update").ExitCode);
        Assert.True((bool)Changed(mock, Old1)["allowAvailableUninstall"]);
    }

    [Fact]
    public void What_another_package_here_published_tells_what_was_changed_since()
    {
        // The version before is another folder of the same place, published by 3.1.0: its metadata says what was asked for.
        using var output = new TempFolder();
        using var made = new TempFolder();
        string earlier = Path.Combine(output.Path, "Contoso_Tool_1.9.0", PackageLayout.IntuneDir), folder = Path.Combine(output.Path, "Contoso_Tool_2.0.0", PackageLayout.IntuneDir);
        Directory.CreateDirectory(earlier);
        Directory.CreateDirectory(Path.GetDirectoryName(folder));
        File.WriteAllText(Path.Combine(earlier, PackageLayout.MetadataFile), "{\"displayName\":\"Contoso Tool\",\"description\":\"The tool.\",\"publisher\":\"Contoso\",\"owner\":\"IT\",\"restartBehavior\":\"suppress\",\"minimumSupportedWindowsRelease\":\"W10_22H2\",\"extraSuccessCodes\":[42,43]}");
        File.WriteAllText(IntunePublisher.ResultFile(earlier), "{\"status\":\"published\",\"action\":\"created\",\"appId\":\"" + Old1 + "\",\"displayName\":\"Contoso Tool\",\"utc\":\"2026-05-01T10:00:00Z\"}");
        Release28Tests.Package(made);
        Directory.Move(Path.Combine(made.Path, PackageLayout.IntuneDir), folder);
        File.WriteAllText(Path.Combine(output.Path, "Contoso_Tool_2.0.0", PackageLayout.ProjectFile), "{}");
        string script = Path.Combine(folder, PackageLayout.PublishScript);
        Meta(script, m => { m["description"] = "The tool, now faster."; m["owner"] = "Workplace"; m["restartBehavior"] = "suppress"; m["minimumSupportedWindowsRelease"] = "W10_22H2"; m["extraSuccessCodes"] = new JsonArray(43); });

        using var mock = Tenant((Old1, "1.9.0"));
        var app = mock.Existing[0];
        app["description"] = "The tool.";                              // as it was published: the package changes it
        app["publisher"] = "Contoso Ltd.";                             // changed there
        app["owner"] = "IT";
        app["minimumSupportedWindowsRelease"] = "Windows11_23H2";      // raised there, and the package asks for what it always did
        app["installExperience"] = new JsonObject { ["runAsAccount"] = "system", ["deviceRestartBehavior"] = "force" };
        app["returnCodes"] = new JsonArray(new JsonObject { ["returnCode"] = 42, ["type"] = "success" }, new JsonObject { ["returnCode"] = 43, ["type"] = "success" }, new JsonObject { ["returnCode"] = 44, ["type"] = "success" });
        var (exit, text, _) = Release28Tests.Publish(script, mock, "-IfExists Update");
        Assert.True(exit == 0, text);
        var body = Changed(mock, Old1);
        Assert.Equal(("The tool, now faster.", "Contoso Ltd.", "Workplace"), ((string)body["description"], (string)body["publisher"], (string)body["owner"]));
        Assert.Equal(("Windows11_23H2", "force"), ((string)body["minimumSupportedWindowsRelease"], (string)body["installExperience"]!["deviceRestartBehavior"]));
        // 42 was a code of the earlier package, and this one does not have it any more; 44 was added there.
        Assert.Equal(new[] { 0, 43, 44, 1618, 1641, 1707, 3010 }, body["returnCodes"]!.AsArray().Select(c => (int)c!["returnCode"]).OrderBy(c => c));
    }

    [Fact]
    public void The_return_codes_of_an_app_made_by_hand_are_replaced()
    {
        // They belong to its own commands: 1 may be a success of that setup, and is a failure of this package.
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        mock.Existing[0]["notes"] = "Made by hand";
        mock.Existing[0]["returnCodes"] = new JsonArray(new JsonObject { ["returnCode"] = 1, ["type"] = "success" }, new JsonObject { ["returnCode"] = 3010, ["type"] = "success" });
        var (exit, output, _) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Update");
        Assert.True(exit == 0, output);
        Assert.Equal("0 success, 1618 retry, 1641 hardReboot, 1707 success, 3010 softReboot",
            string.Join(", ", Changed(mock, Old1)["returnCodes"]!.AsArray().Select(c => $"{c!["returnCode"]} {c["type"]}").OrderBy(c => c, StringComparer.Ordinal)));
        Assert.Equal("Packaged with J365 IntunePSApp\nMade by hand", (string)Changed(mock, Old1)["notes"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_signature_check_stays_on_only_for_a_signed_script(bool signed)
    {
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        mock.Existing[0]["detectionRules"] = new JsonArray(new JsonObject { ["@odata.type"] = "#microsoft.graph.win32LobAppPowerShellScriptDetection", ["enforceSignatureCheck"] = true });
        string script = Release28Tests.Package(tmp);
        if (signed) File.AppendAllText(Path.Combine(Path.GetDirectoryName(script), "Detection_Contoso_Tool.ps1"), "\r\n# SIG # Begin signature block\r\n# MII\r\n# SIG # End signature block\r\n");
        var (exit, output, _) = Release28Tests.Publish(script, mock, "-IfExists Update");
        Assert.True(exit == 0, output);
        Assert.Equal(signed, (bool)Changed(mock, Old1)["detectionRules"]![0]!["enforceSignatureCheck"]);
        // Kept on for a script without a signature, no device would detect the application.
        Assert.Equal(!signed, output.Contains("the detection script of this package is not signed"));
    }

    [Fact]
    public void An_app_whose_settings_cannot_be_read_is_not_written_over()
    {
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        mock.Interfere = (method, path, before) => method == "GET" && path.EndsWith("/" + Old1, StringComparison.Ordinal) ? 403 : 0;
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Update");
        Assert.True(exit == 1, output);
        Assert.Contains("nothing was changed", r.Error);
        Assert.Empty(mock.Requests("PATCH", Apps));
        Assert.Empty(mock.Requests("PUT", "/blob/"));
    }

    // ------------------------------------------------------------------ what the result says

    [Theory]
    [InlineData(403)]
    [InlineData(409)]
    [InlineData(412)]
    public void A_change_that_was_made_is_not_told_as_refused(int second)
    {
        // Its first answer was lost, and the request sent again met a refusal: "the existing app was not changed".
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        mock.Interfere = (method, path, before) => method == "PATCH" ? (before == 0 ? IntuneGraphMock.DropAnswer : second) : 0;
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Update");
        Assert.True(exit == 0, output);
        Assert.Equal((true, "updated", ""), (r.IsPublished, r.Action, r.Unsure ?? ""));
    }

    [Fact]
    public void A_refusal_of_the_first_request_changed_nothing_and_is_said_so()
    {
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        mock.Interfere = (method, path, before) => method == "PATCH" ? 403 : 0;
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Update");
        Assert.True(exit == 1, output);
        Assert.Contains("The existing app was not changed", output);
        Assert.True(string.IsNullOrEmpty(r.Unsure));
    }

    [Fact]
    public void What_Intune_did_not_say_is_in_the_result() => Lang.With("en", () =>
    {
        // The change of an app: its answer was lost, and the app cannot be read any more.
        using (var tmp = new TempFolder())
        using (var mock = Tenant((Old1, "1.9.0")))
        {
            bool lost = false;
            mock.Interfere = (method, path, before) =>
            {
                if (method == "PATCH") { lost = true; return before == 0 ? IntuneGraphMock.DropAnswer : 403; }
                return lost && method == "GET" ? 403 : 0;
            };
            var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Update");
            Assert.True(exit == 1, output);
            Assert.Equal(("failed", "updated", Old1), (r.Status, r.Unsure, r.AppId));
            Assert.DoesNotContain("was not changed", output);
            Assert.EndsWith(Loc.T("Ed_PublishUnsureUpdated", "Contoso Tool"), PublishTexts.Summary(r));
        }
        // The creation: no answer, and the apps cannot be listed any more.
        using (var tmp = new TempFolder())
        using (var mock = new IntuneGraphMock { FilterByName = true })
        {
            bool lost = false;
            mock.Interfere = (method, path, before) =>
            {
                if (method == "POST" && path.EndsWith(Apps, StringComparison.Ordinal)) { lost = true; return IntuneGraphMock.DropAnswer; }
                return lost && method == "GET" ? 403 : 0;
            };
            var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, "-IfExists Fail");
            Assert.True(exit == 1, output);
            Assert.Equal(("failed", "created"), (r.Status, r.Unsure));
            Assert.EndsWith(Loc.T("Ed_PublishUnsureCreated", "Contoso Tool"), PublishTexts.Summary(r));
        }
    });

    [Fact]
    public void A_run_that_is_cut_in_its_last_steps_leaves_a_result_that_says_the_app_is_there()
    {
        // The result on the disk said "interrupted", and the application told to delete an app that was complete.
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        string script = Release28Tests.Package(tmp), folder = Path.GetDirectoryName(script);
        var cut = new System.Collections.Generic.Dictionary<string, PublishResult>();
        mock.Interfere = (method, path, before) => { cut[method + " " + path.Split('/').Last()] = IntunePublisher.ReadResult(folder); return 0; };
        var (exit, output, r) = Release28Tests.Publish(script, mock, "-IfExists Supersede -AssignIntent required -GroupId " + Pilot);
        Assert.True(exit == 0, output);
        Assert.True(cut["POST commit"].LeftApp);
        foreach (string last in new[] { "POST updateRelationships", "POST assign" })
        {
            Assert.Equal((true, true, false), (cut[last].IsPublished, cut[last].Finishing, cut[last].LeftApp));
            Assert.True(cut[last].AssignmentFailed);
        }
        Assert.True(cut["POST updateRelationships"].SupersedenceFailed);
        Assert.False(cut["POST assign"].SupersedenceFailed);   // done by then
        Assert.Equal((true, false, false), (r.IsPublished, r.Finishing, r.IsPartial));
    }

    [Fact]
    public void A_cancel_in_the_last_steps_does_not_end_the_publication() => Screen.Run(async () =>
    {
        // The script no longer stops there, and the application ended it 90 seconds after the cancel: the app was complete, and
        // was left without its supersedence and its assignment.
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        using var cancel = new System.Threading.CancellationTokenSource();
        mock.Interfere = (method, path, before) =>
        {
            if (!path.EndsWith("/updateRelationships", StringComparison.Ordinal)) return 0;
            cancel.Cancel();
            System.Threading.Thread.Sleep(4000);
            return 0;
        };
        string folder = Path.GetDirectoryName(Release28Tests.Package(tmp));
        string graph = Environment.GetEnvironmentVariable("J365_GRAPH_URL"), login = Environment.GetEnvironmentVariable("J365_LOGIN_URL");
        var patience = IntunePublisher.CancelPatience;
        try
        {
            Environment.SetEnvironmentVariable("J365_GRAPH_URL", mock.Base);
            Environment.SetEnvironmentVariable("J365_LOGIN_URL", mock.Base + "/login");
            IntunePublisher.CancelPatience = TimeSpan.FromSeconds(1);
            var o = new PublishOptions { TenantId = Pilot, ClientId = Pilot, IfExists = "Supersede", AssignIntent = "required", AssignTo = "Group", GroupId = Pilot };
            var r = await IntunePublisher.RunInAppAsync(folder, o, "mock-refresh", _ => { }, cancel.Token);
            Assert.True(cancel.IsCancellationRequested);
            Assert.Equal((true, false, false), (r.IsPublished, r.Finishing, r.IsPartial));
            Assert.Single(mock.Requests("POST", "/assign"));
        }
        finally
        {
            IntunePublisher.CancelPatience = patience;
            Environment.SetEnvironmentVariable("J365_GRAPH_URL", graph);
            Environment.SetEnvironmentVariable("J365_LOGIN_URL", login);
        }
    });

    [Theory]
    [InlineData("-IfExists CreateNew -AppId " + Old1, "-AppId")]
    [InlineData("-IfExists Fail -AppId " + Old1, "-AppId")]
    [InlineData("-IfExists Update -SupersedenceType Replace", "-SupersedenceType")]
    [InlineData("-IfExists Fail -AssignIntent required -AssignTo AllDevices -FilterMode exclude", "-FilterMode")]
    public void An_option_that_would_do_nothing_is_refused(string arguments, string named)
    {
        // A filter without its id sent the app to every device; an app chosen by its id was updated although a new one was asked for.
        using var tmp = new TempFolder();
        using var mock = Tenant((Old1, "1.9.0"));
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), mock, arguments);
        Assert.True(exit == 1, output);
        Assert.StartsWith(named, r.Error);
        Assert.Empty(mock.Calls);
    }

    // ------------------------------------------------------------------ the upload

    [Theory]
    [InlineData("powershell.exe")]
    [InlineData("pwsh.exe")]
    public void A_large_package_is_uploaded_in_blocks_at_the_same_time(string shell)
    {
        // Run by the application in Windows PowerShell 5.1, and by hand also in PowerShell 7 (when this computer has it).
        string host = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Where(p => p.Trim().Length > 0).Select(p => Path.Combine(p.Trim(), shell)).FirstOrDefault(File.Exists);
        if (host == null) return;
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock { BlockMilliseconds = 250 };
        string script = Release28Tests.Package(tmp, contentBytes: 40 * 1024 * 1024 + 7);
        // Two blocks are refused once: they are sent again, and the list of blocks keeps the order of the file.
        int refused = 0;
        mock.Interfere = (method, path, before) => path.StartsWith("/blob/", StringComparison.Ordinal) && before is 1 or 3 && System.Threading.Interlocked.Increment(ref refused) <= 2 ? 503 : 0;
        var (exit, output, r) = Release28Tests.Publish(script, mock, "-IfExists Fail", host);

        Assert.True(exit == 0, output);
        Assert.True(r.IsPublished, r.Error);
        Assert.InRange(mock.MostBlocksAtOnce, 2, 4);
        var list = Assert.Single(mock.Requests("PUT", "comp=blocklist"));
        var ids = System.Text.RegularExpressions.Regex.Matches(list.Body, "<Latest>([^<]+)</Latest>").Select(m => System.Text.Encoding.ASCII.GetString(Convert.FromBase64String(m.Groups[1].Value))).ToList();
        Assert.Equal(Enumerable.Range(0, 7).Select(i => "block-" + i.ToString("000000")), ids);
        // Every block arrived, the two refused ones twice.
        Assert.Equal(9, mock.Requests("PUT", "comp=block&").Count);
    }

    /// <summary>The size of a package of more than 2 GB does not fit in 32 bits: its upload stopped after the first block.</summary>
    [Fact]
    public void A_package_of_more_than_2_GB_is_uploaded_whole()
    {
        const long size = 2L * 1024 * 1024 * 1024 + 7;
        using var tmp = new TempFolder();
        using var mock = new IntuneGraphMock();
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp, contentBytes: size), mock, "-IfExists Fail");

        Assert.True(exit == 0, output);
        Assert.True(r.IsPublished, r.Error);
        Assert.Equal(size, mock.Requests("PUT", "comp=block&").Sum(c => long.Parse(c.Body, System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal(size, (long)System.Text.Json.Nodes.JsonNode.Parse(Assert.Single(mock.Requests("POST", "/contentVersions/1/files"), c => c.Path.EndsWith("/files", StringComparison.Ordinal)).Body)!["sizeEncrypted"]!);
        var shown = System.Text.RegularExpressions.Regex.Matches(output, @"(\d+) %").Select(m => int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(shown.Order(), shown);
        Assert.Equal(100, shown[^1]);
    }
}
