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
}
