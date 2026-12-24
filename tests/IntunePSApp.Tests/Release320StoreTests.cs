using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: an application of the Microsoft Store reaches who was chosen, and nobody else, or the result says it did not.</summary>
public class Release320StoreTests
{
    private const string Pilot = "11111111-2222-3333-4444-555555555555";
    private const string Excluded = "99999999-8888-7777-6666-555555555555";
    private const string Earlier = "eeeeeeee-0000-4000-8000-000000000009";
    private static readonly StoreApp App = new StoreApp { Id = "9PM860492SZD", Name = "Microsoft PC Manager", Publisher = "Microsoft Corporation" };

    private static PublishResult Publish(IntuneGraphMock mock, BatchOptions o, CancellationToken ct = default)
    {
        string before = Environment.GetEnvironmentVariable("J365_GRAPH_URL");
        var pause = Graph.RetryStep;
        Environment.SetEnvironmentVariable("J365_GRAPH_URL", mock.Base);
        Graph.RetryStep = TimeSpan.FromMilliseconds(10);
        try { return Task.Run(() => StorePublisher.PublishAsync(new Graph("mock-access"), App, o, _ => { }, ct)).GetAwaiter().GetResult(); }
        finally { Graph.RetryStep = pause; Environment.SetEnvironmentVariable("J365_GRAPH_URL", before); }
    }

    private static JsonObject InTenant() => new JsonObject { ["@odata.type"] = "#microsoft.graph.winGetApp", ["id"] = Earlier, ["displayName"] = App.Name, ["packageIdentifier"] = App.Id, ["createdDateTime"] = "2026-01-01T00:00:00Z" };

    [Theory]
    [InlineData("available", "Group")]
    [InlineData("required", "AllDevices")]
    [InlineData("required", "AllUsers")]
    [InlineData("uninstall", "Group")]
    public void The_assignment_of_a_Store_app_is_the_one_that_was_chosen(string intent, string target)
    {
        // "uninstall" was dropped without a word, and the excluded group got the app like everyone else.
        using var mock = new IntuneGraphMock();
        var r = Publish(mock, new BatchOptions { Publish = true, AssignIntent = intent, AssignTo = target, GroupId = Pilot, ExcludeGroupId = Excluded });
        Assert.True(r.IsPublished, r.Error);
        Assert.False(r.IsPartial, r.Assignment);
        var sent = JsonNode.Parse(Assert.Single(mock.Requests("POST", "/assign")).Body)!["mobileAppAssignments"]!.AsArray();
        Assert.Equal(2, sent.Count);
        Assert.All(sent, a => Assert.Equal(intent, (string)a["intent"]));
        Assert.Equal(target switch { "Group" => "#microsoft.graph.groupAssignmentTarget", "AllDevices" => "#microsoft.graph.allDevicesAssignmentTarget", _ => "#microsoft.graph.allLicensedUsersAssignmentTarget" },
            (string)sent[0]["target"]["@odata.type"]);
        Assert.Equal("#microsoft.graph.exclusionGroupAssignmentTarget", (string)sent[1]["target"]["@odata.type"]);
        Assert.Equal(Excluded, (string)sent[1]["target"]["groupId"]);
        Assert.Null(sent[1]["settings"]);
        Assert.Contains(Excluded, r.Assignment);
    }

    [Fact]
    public void An_unknown_target_is_never_everyone()
        => Assert.Throws<ArgumentException>(() => StorePublisher.AssignmentBody(new PublishOptions { AssignIntent = "required", AssignTo = "group" }, "showAll"));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Store_app_that_could_not_be_assigned_says_so(bool cancelled)
    {
        // Created, and the assignment never sent: the result said "published" and nobody got the app.
        using var mock = new IntuneGraphMock();
        using var cts = new CancellationTokenSource();
        if (cancelled)
        {
            mock.PublishingState = "processing";
            mock.Interfere = (method, path, before) => { if (path.EndsWith(IntuneGraphMock.NewAppId, StringComparison.Ordinal)) cts.CancelAfter(50); return 0; };
        }
        else mock.Interfere = (method, path, before) => path.EndsWith("/assign", StringComparison.Ordinal) ? IntuneGraphMock.Drop : 0;
        var r = Publish(mock, new BatchOptions { Publish = true, AssignIntent = "required", AssignTo = "Group", GroupId = Pilot }, cts.Token);
        Assert.True(r.IsPublished);
        Assert.Equal(IntuneGraphMock.NewAppId, r.AppId);
        Assert.True(r.AssignmentFailed);
        Assert.Equal("warn", PublishTexts.Outcome(r, cancelled).Kind);
        // The creation itself is sent once, whatever happens after it.
        Assert.Single(mock.Requests("POST", "/mobileApps"), c => c.Path.EndsWith("/mobileApps", StringComparison.Ordinal));
    }

    [Fact]
    public void A_Store_app_already_there_keeps_its_assignments_and_having_none_is_said()
    {
        using var mock = new IntuneGraphMock();
        mock.Existing.Add(InTenant());
        mock.Assignments = new JsonArray(new JsonObject { ["intent"] = "available" });
        var o = new BatchOptions { Publish = true, AssignIntent = "required", AssignTo = "Group", GroupId = Pilot };
        var r = Publish(mock, o);
        Assert.Equal(("updated", Earlier), (r.Action, r.AppId));
        Assert.False(r.IsPartial);
        Assert.Empty(mock.Requests("POST", "/assign"));

        mock.Assignments = new JsonArray();
        r = Publish(mock, o);
        Assert.True(r.Unassigned);
        Assert.True(r.IsPartial);
        Assert.Contains(Loc.T("Ed_PublishUnassigned"), PublishTexts.Summary(r));
        Assert.Empty(mock.Requests("POST", "/assign"));   // an update never assigns: the administrator may have removed it on purpose
        // Not asked to assign: nothing to say.
        Assert.False(Publish(mock, new BatchOptions { Publish = true }).IsPartial);
    }

    // ------------------------------------------------------------------ the search

    [Fact]
    public async Task The_Store_that_did_not_answer_is_asked_again()
    {
        // An id searched while the Store was unreachable stayed "not found" until the application was closed.
        int port;
        using (var probe = new TcpListener(IPAddress.Loopback, 0)) { probe.Start(); port = ((IPEndPoint)probe.LocalEndpoint).Port; probe.Stop(); }
        using var store = new HttpListener();
        store.Prefixes.Add($"http://127.0.0.1:{port}/");
        store.Start();
        bool down = true;
        _ = Task.Run(async () =>
        {
            while (store.IsListening)
            {
                HttpListenerContext c;
                try { c = await store.GetContextAsync(); } catch { return; }
                bool manifest = c.Request.Url.AbsolutePath.Contains("/packageManifests/", StringComparison.Ordinal);
                bool known = manifest && c.Request.Url.AbsolutePath.EndsWith("9TESTRETRY01", StringComparison.Ordinal);
                c.Response.StatusCode = !manifest ? 200 : down ? 503 : known ? 200 : 404;
                byte[] body = Encoding.UTF8.GetBytes(!manifest ? "{\"Data\":[]}" : known ? "{\"Data\":{\"PackageIdentifier\":\"9TESTRETRY01\",\"Versions\":[{\"PackageVersion\":\"1\",\"DefaultLocale\":{\"PackageName\":\"Retry App\"}}]}}" : "{}");
                c.Response.OutputStream.Write(body, 0, body.Length);
                c.Response.Close();
            }
        });
        string before = Environment.GetEnvironmentVariable("J365_STORE_API");
        Environment.SetEnvironmentVariable("J365_STORE_API", $"http://127.0.0.1:{port}");
        try
        {
            await Assert.ThrowsAnyAsync<IOException>(() => StoreCatalog.SearchAsync("9TESTRETRY01", 10, CancellationToken.None));
            down = false;
            Assert.Equal("Retry App", Assert.Single(await StoreCatalog.SearchAsync("9TESTRETRY01", 10, CancellationToken.None)).Name);
            // An id the Store does not have is an answer: an empty list.
            Assert.Empty(await StoreCatalog.SearchAsync("9TESTNOTHERE", 10, CancellationToken.None));
        }
        finally { Environment.SetEnvironmentVariable("J365_STORE_API", before); store.Stop(); }
    }
}
