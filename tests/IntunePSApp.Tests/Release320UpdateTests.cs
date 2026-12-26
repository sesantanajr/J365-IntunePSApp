using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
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

/// <summary>3.2.0: the packages that have a newer version in the database are updated together, each from its own project.</summary>
[Collection("Environment")]
public class Release320UpdateTests
{
    private const string Tenant = "11111111-2222-3333-4444-555555555555", OtherTenant = "66666666-7777-8888-9999-000000000000";
    private const string AppId = "aaaaaaaa-1111-4111-8111-000000000001";

    private static CatalogInstaller Setup(string type = "exe", string arch = "x64", string scope = "machine", string registers = "Contoso App 2.0") => new CatalogInstaller
    {
        Type = type, Arch = arch, Scope = scope, Silent = "/S", Sha256 = new string('0', 64),
        Url = $"https://example.invalid/{arch}-{scope}/ContosoApp.{(type is "msi" or "wix" ? "msi" : "exe")}",
        Arp = new List<ArpEntry> { new ArpEntry { DisplayName = registers, DisplayVersion = "2.0" } }
    };

    private static CatalogApp App(params CatalogInstaller[] installers)
        => new CatalogApp { Id = "Contoso.App", Name = "Contoso App", Publisher = "Contoso", Version = "2.0", NameLower = "contoso app", Installers = installers.ToList() };

    /// <summary>A package of version 1.0 made before, as "My packages" lists it.</summary>
    private static PackageHistoryItem Package(TempFolder tmp, Action<PackageSettings> change = null, string folder = "Contoso_App_1.0", PublishResult published = null)
    {
        var s = new PackageSettings
        {
            AppName = "Contoso App", AppVersion = "1.0", CatalogId = "Contoso.App", CatalogVersion = "1.0", AppArch = "x64", InstallerType = "EXE", InstallArgs = "/S /NOICONS",
            UninstallPattern = "Contoso App*", DetectionNamePattern = "Contoso App*", DetectionMethod = "Registry", InstallBehavior = "System"
        };
        change?.Invoke(s);
        tmp.File(Path.Combine(folder, "project.json"), JsonSerializer.Serialize(s, Json.Options));
        if (published != null) tmp.File(Path.Combine(folder, "Intune", IntunePublisher.ResultFileName), JsonSerializer.Serialize(published, Json.Options));
        return PackageBuilder.History(tmp.Path).Single(i => Path.GetFileName(i.Folder) == folder);
    }

    private static InstallerInfo Analysed(string path = @"C:\made-up\ContosoApp.exe", string type = "EXE", string args = "/S") => new InstallerInfo
    {
        Path = path, Type = type, AppName = "Contoso App", AppVersion = "2.0", CatalogId = "Contoso.App", CatalogVersion = "2.0", CatalogMatch = "download",
        AppArch = "x64", InstallArgs = args, UninstallPattern = "Contoso App*", DetectionVersion = "2.0"
    };

    private static PublishResult Published(string tenant = Tenant) => new PublishResult { Status = "published", Action = "created", AppId = AppId, TenantId = tenant, DisplayName = "Contoso App" };

    // ------------------------------------------------------------------ what is updated, and with which installer

    [Fact]
    public void The_new_version_comes_in_the_format_the_architecture_and_for_the_user_of_the_package()
    {
        using var tmp = new TempFolder();
        CatalogInstaller exe = Setup(), msi = Setup("msi"), arm = Setup(arch: "arm64"), user = Setup(scope: "user");
        using var catalog = TestCatalog.With(App(msi, exe, arm, user));
        CatalogInstaller For(Action<PackageSettings> change) => Assert.Single(PackageUpdater.Plan(new[] { Package(tmp, change) }, new AppConfig())).Installer;
        Assert.Same(exe, For(s => { }));
        Assert.Same(msi, For(s => s.InstallerType = "MSI"));
        Assert.Same(arm, For(s => s.AppArch = "arm64"));
        // A package that installs for the signed-in user got the installer of the whole computer, that asks for elevation.
        Assert.Same(user, For(s => s.InstallBehavior = "User"));
    }

    [Fact]
    public void Every_package_with_a_newer_version_is_one_item_with_both_versions_in_its_name()
    {
        using var tmp = new TempFolder();
        using var catalog = TestCatalog.With(App(Setup(), Setup(arch: "arm64")), new CatalogApp { Id = "Contoso.Done", Name = "Done", Version = "1.0" });
        Package(tmp);
        Package(tmp, s => { s.AppName = "Contoso App for the lab"; s.AppArch = "arm64"; }, "Lab_1.0");
        Package(tmp, s => s.CatalogId = "Contoso.Done", "Done_1.0");
        Package(tmp, s => s.CatalogId = "", "ByHand_1.0");
        var items = PackageUpdater.Plan(PackageBuilder.History(tmp.Path), new AppConfig());
        Assert.Equal(new[] { "Contoso App 1.0 → 2.0", "Contoso App for the lab 1.0 → 2.0" }, items.Select(i => i.Title).OrderBy(t => t, StringComparer.Ordinal));
        Assert.All(items, i => Assert.Equal("1.0", i.Earlier.AppVersion));
    }

    // ------------------------------------------------------------------ what the new package keeps

    [Fact]
    public void The_new_package_is_the_earlier_one_with_the_new_installer()
    {
        using var tmp = new TempFolder();
        var earlier = Package(tmp, s =>
        {
            s.WelcomeMessage = "Written by the team";
            s.CompanyName = "Contoso";
            s.DeployMode = DeployModes.Silent;
            s.UpdateOnly = true;
            s.Actions.Add(new PackageAction { Type = "ShowMessage" });
        });
        var s = PackageUpdater.Settings(earlier, Analysed(), new AppConfig { CompanyName = "Another company", OutputFolder = tmp.Path });
        Assert.Equal(("2.0", "2.0", @"C:\made-up\ContosoApp.exe", "2.0"), (s.AppVersion, s.CatalogVersion, s.InstallerPath, s.DetectionVersion));
        Assert.Equal(("Written by the team", "Contoso", DeployModes.Silent, true, "/S /NOICONS"), (s.WelcomeMessage, s.CompanyName, s.DeployMode, s.UpdateOnly, s.InstallArgs));
        Assert.Single(s.Actions);
    }

    [Fact]
    public void The_new_package_goes_beside_the_earlier_one()
    {
        using var tmp = new TempFolder();
        using var elsewhere = new TempFolder();
        // The packages were moved, and the folder their project names still exists: the list would offer the update for ever.
        var earlier = Package(tmp, s => s.OutputRoot = elsewhere.Path);
        Assert.Equal(tmp.Path, PackageUpdater.Settings(earlier, Analysed(), new AppConfig { OutputFolder = elsewhere.Path }).OutputRoot);
        // The folder of Settings stays unsaid, so the project works on another computer.
        Assert.Equal("", PackageUpdater.Settings(earlier, Analysed(), new AppConfig { OutputFolder = tmp.Path + @"\" }).OutputRoot);
    }

    // ------------------------------------------------------------------ what someone has to look at first

    [Fact]
    public void A_new_version_that_is_not_like_the_earlier_one_waits_for_a_decision() => Lang.With("en", () =>
    {
        using var tmp = new TempFolder();
        List<string> Reasons(Action<PackageSettings> change, CatalogInstaller installer, InstallerInfo info = null)
        {
            info ??= Analysed();
            var earlier = Package(tmp, change);
            var s = PackageUpdater.Settings(earlier, info, new AppConfig { OutputFolder = tmp.Path });
            return PackageUpdater.Blockers(earlier, s, null, info, installer);
        }
        Assert.Empty(Reasons(s => { }, Setup()));
        Assert.Equal(new[] { T("PkgUpdate_OtherFormat", "MSI", "EXE") }, Reasons(s => { }, Setup("msi"), Analysed(type: "MSI")));
        Assert.Equal(new[] { T("PkgUpdate_OnlyForUser") }, Reasons(s => { }, Setup(scope: "user")));
        Assert.Equal(new[] { T("PkgUpdate_OnlyForMachine") }, Reasons(s => s.InstallBehavior = "User", Setup()));
        // The switches already say for whom it installs, whatever the database says of the installer.
        Assert.Empty(Reasons(s => s.InstallArgs = "/VERYSILENT /ALLUSERS", Setup(scope: "user")));
        // Windows would list it under a name the detection does not look for: installed again and again.
        Assert.Equal(new[] { T("PkgUpdate_OtherName", "Fabrikam Studio 2.0", "Contoso App*") }, Reasons(s => { }, Setup(registers: "Fabrikam Studio 2.0")));
        Assert.Empty(Reasons(s => { s.DetectionMethod = "File"; s.DetectionFilePath = @"C:\Program Files\Contoso\app.exe"; s.UninstallPattern = "Fabrikam*"; }, Setup(registers: "Fabrikam Studio 2.0")));
        // The manifest says nothing: nothing to compare.
        Assert.Empty(Reasons(s => { }, Setup(registers: null)));
    });

    [Fact]
    public void A_switch_the_database_adds_is_told_and_one_of_the_package_is_not() => Lang.With("en", () =>
    {
        using var tmp = new TempFolder();
        using var catalog = TestCatalog.With(App(Setup()));
        var item = Assert.Single(PackageUpdater.Plan(new[] { Package(tmp) }, new AppConfig()));
        List<string> Notes(string suggested)
        {
            var info = Analysed(args: suggested);
            return PackageUpdater.Notes(item, PackageUpdater.Settings(item.Earlier, info, new AppConfig()), null, info);
        }
        Assert.Empty(Notes("/S"));
        Assert.Empty(Notes(""));
        Assert.Equal(new[] { T("PkgUpdate_OtherSwitches", "/S /AllUsers", "/S /NOICONS") }, Notes("/S /AllUsers"));
    });

    // "Contoso App V1.0*", left by the application until 3.1, never finds version 2.0: the name follows the new version. It is a
    // wider name, so the person is told, and it is not taken when it also reaches another application.
    [Fact]
    public void A_name_that_follows_the_new_version_is_told_and_does_not_reach_other_applications() => Lang.With("en", () =>
    {
        using var tmp = new TempFolder();
        var earlier = Package(tmp, s => { s.UninstallPattern = s.DetectionNamePattern = "Contoso App V1.0*"; s.RemovePreviousVersions = true; });
        var info = Analysed();
        var s = PackageUpdater.Settings(earlier, info, new AppConfig { OutputFolder = tmp.Path });
        Assert.Equal(("Contoso App*", "Contoso App*"), (s.UninstallPattern, s.DetectionNamePattern));
        string told = T("Analysis_PatternReplaced", "Contoso App V1.0*", "Contoso App*");
        Assert.Contains(told, info.Notes);      // in the editor
        using (TestCatalog.With(App(Setup())))
        {
            Assert.Empty(PackageUpdater.Blockers(earlier, s, null, info, Setup()));
            Assert.Contains(told, PackageUpdater.Notes(new BatchItem(App(Setup()), Setup(), earlier), s, null, info));
        }
        var viewer = new CatalogApp { Id = "Contoso.Viewer", Name = "Contoso App Viewer", NameLower = "contoso app viewer", Version = "1.0", Installers = new List<CatalogInstaller>() };
        using (TestCatalog.With(App(Setup()), viewer))
        {
            Assert.Equal(new[] { T("Batch_OthersMatch", "Contoso App*", "Contoso App Viewer") }, PackageUpdater.Blockers(earlier, s, null, info, Setup()));
            // The name the package already had was accepted when it was made.
            var same = Analysed();
            var before = Package(tmp, x => x.RemovePreviousVersions = true, "Same_1.0");
            Assert.Empty(PackageUpdater.Blockers(before, PackageUpdater.Settings(before, same, new AppConfig { OutputFolder = tmp.Path }), null, same, Setup()));
        }
    });

    // Someone wrote "Contoso App 1.0*" to keep the versions side by side: whether 2.0 replaces 1.0 is not decided here.
    [Fact]
    public void A_name_with_the_number_of_the_earlier_version_waits_for_a_decision() => Lang.With("en", () =>
    {
        using var tmp = new TempFolder();
        foreach (string registers in new[] { "Contoso App 2.0", null })     // known from the manifest, or not
        {
            var earlier = Package(tmp, s => s.UninstallPattern = s.DetectionNamePattern = "Contoso App 1.0*");
            var info = Analysed();
            var s = PackageUpdater.Settings(earlier, info, new AppConfig { OutputFolder = tmp.Path });
            Assert.Equal(("Contoso App 1.0*", "Contoso App 1.0*"), (s.UninstallPattern, s.DetectionNamePattern));
            Assert.Contains(T("Analysis_PatternOfOld", "Contoso App 1.0*", "1.0"), info.Notes);
            Assert.Equal(new[] { T("PkgUpdate_OldName", "Contoso App 1.0*") }, PackageUpdater.Blockers(earlier, s, null, info, Setup(registers: registers)));
        }
    });

    [Fact]
    public async Task What_is_skipped_opens_in_the_editor_and_a_shared_installer_is_downloaded_once()
    {
        using var tmp = new TempFolder();
        byte[] file = File.ReadAllBytes(SampleInstallers.Contoso2);
        int asked = 0;
        using var server = new ScriptedServer(async (ctx, n) => { Interlocked.Increment(ref asked); await Task.Delay(300); await ScriptedServer.SendAsync(ctx, file, "\"v1\""); });
        var installer = Setup(registers: "Fabrikam Studio 2.0");
        installer.Url = $"{server.Base}{Guid.NewGuid():N}.exe";
        installer.Sha256 = Convert.ToHexString(SHA256.HashData(file));
        using var catalog = TestCatalog.With(App(installer));
        Package(tmp);
        Package(tmp, s => s.AppName = "Contoso App for the lab", "Lab_1.0");
        var items = PackageUpdater.Plan(PackageBuilder.History(tmp.Path), new AppConfig());
        Assert.Equal(2, items.Count);
        await BatchPackager.RunAsync(items, new BatchOptions(), CancellationToken.None);
        Assert.All(items, i => Assert.Contains("Fabrikam Studio 2.0", i.Message));
        Assert.All(items, i => Assert.Equal((BatchState.Skipped, true), (i.State, i.CanOpenInEditor)));
        Assert.Equal(1, asked);
    }

    // ------------------------------------------------------------------ the app in Intune

    [Fact]
    public void The_app_published_before_is_the_one_updated_or_superseded()
    {
        using var tmp = new TempFolder();
        string before = ConfigStore.Current.IntuneTenantId;
        try
        {
            ConfigStore.Current.IntuneTenantId = Tenant;
            PublishOptions For(PublishResult published, string ifExists = "Update")
                => PackageUpdater.Publication(Package(tmp, published: published), new PublishOptions { TenantId = ConfigStore.Current.IntuneTenantId, IfExists = ifExists });
            Assert.Equal(AppId, For(Published()).AppId);
            Assert.Equal(AppId, For(Published(), "Supersede").AppId);
            // A second app, or none at all, was asked for.
            Assert.Equal("", For(Published(), "CreateNew").AppId);
            Assert.Equal("", For(Published(), "Fail").AppId);
            // Never sent to the tenant of another customer because this computer is connected to it now.
            Assert.Null(For(Published(OtherTenant)));
            // A domain and an id cannot be compared: not knowing whose tenant it is, the package is not sent.
            Assert.Null(For(Published("contoso.onmicrosoft.com")));
            // The publication wrote the id beside the domain that was typed.
            var both = Published("contoso.onmicrosoft.com");
            both.TenantGuid = Tenant.ToUpperInvariant();
            Assert.Equal(AppId, For(both).AppId);
            both.TenantGuid = OtherTenant;
            Assert.Null(For(both));
            ConfigStore.Current.IntuneTenantId = "contoso.onmicrosoft.com";
            Assert.Equal(AppId, For(Published("Contoso.onmicrosoft.com")).AppId);
            // Connected by a domain, the token of the session says which tenant it is.
            var o = new PublishOptions { TenantId = "contoso.onmicrosoft.com", IfExists = "Update" };
            Assert.Equal(AppId, PackageUpdater.Publication(Package(tmp, published: Published()), o, Tenant).AppId);
            Assert.Null(PackageUpdater.Publication(Package(tmp, published: Published()), o, OtherTenant));
            Directory.Delete(tmp.Path, true);
            Assert.Equal("", For(null).AppId);
        }
        finally { ConfigStore.Current.IntuneTenantId = before; }
    }

    // An update that was refused, failed or only generated left a package without a publication: from it, the next version went
    // to whatever tenant was connected, over the app of another customer.
    [Theory]
    [InlineData(true)]    // the earlier package is still in the folder
    [InlineData(false)]   // it was deleted: the new one says where it came from
    public void A_package_that_was_not_published_remembers_the_app_it_updates(bool kept)
    {
        using var tmp = new TempFolder();
        using var catalog = TestCatalog.With(new CatalogApp { Id = "Contoso.App", Name = "Contoso App", Version = "3.0" });
        string before = ConfigStore.Current.IntuneTenantId;
        try
        {
            var first = Package(tmp, published: Published(OtherTenant));
            var second = Package(tmp, s => (s.AppVersion, s.CatalogVersion) = ("2.0", "2.0"), "Contoso_App_2.0");
            if (!kept)
            {
                IntunePublisher.KeepOrigin(Path.Combine(second.Folder, "Intune"), first.Origin, publish: false);
                Directory.Delete(first.Folder, true);
            }
            second = PackageBuilder.History(tmp.Path).Single(i => i.HasUpdate);
            Assert.Equal("2.0", second.AppVersion);
            Assert.False(second.IsPublished);
            Assert.Null(second.Publication);
            Assert.Equal(AppId, second.Origin.AppId);

            ConfigStore.Current.IntuneTenantId = Tenant;
            Assert.Null(PackageUpdater.Publication(second, new PublishOptions { IfExists = "Update" }));
            ConfigStore.Current.IntuneTenantId = OtherTenant;
            Assert.Equal(AppId, PackageUpdater.Publication(second, new PublishOptions { IfExists = "Update" }).AppId);
            // Its own publication counts from then on.
            var own = Published(Tenant);
            own.AppId = "bbbbbbbb-1111-4111-8111-000000000002";
            tmp.File(Path.Combine("Contoso_App_2.0", "Intune", IntunePublisher.ResultFileName), JsonSerializer.Serialize(own, Json.Options));
            Assert.Equal(own.AppId, PackageBuilder.History(tmp.Path).Single(i => i.HasUpdate).Origin.AppId);
        }
        finally { ConfigStore.Current.IntuneTenantId = before; }
    }

    [Fact]
    public async Task The_sign_in_service_says_which_tenant_a_domain_is()
    {
        using var server = new ScriptedServer((ctx, n) =>
        {
            bool known = ctx.Request.Url.AbsolutePath == "/contoso.onmicrosoft.com/v2.0/.well-known/openid-configuration";
            ctx.Response.StatusCode = known ? 200 : 400;
            byte[] text = System.Text.Encoding.UTF8.GetBytes(known ? $"{{\"issuer\":\"https://login.microsoftonline.com/{Tenant}/v2.0\"}}" : "{\"error\":\"invalid_tenant\"}");
            ctx.Response.OutputStream.Write(text);
            ctx.Response.Close();
            return Task.CompletedTask;
        });
        string before = Environment.GetEnvironmentVariable("J365_LOGIN_URL");
        try
        {
            Environment.SetEnvironmentVariable("J365_LOGIN_URL", server.Base);
            Assert.Equal(Tenant, await EntraAuth.TenantOfAsync("contoso.onmicrosoft.com", CancellationToken.None));
            Assert.Equal("", await EntraAuth.TenantOfAsync("gone.example", CancellationToken.None));
            // An id is what is asked for, and an empty name asks nothing.
            Assert.Equal(OtherTenant, await EntraAuth.TenantOfAsync(OtherTenant, CancellationToken.None));
            Assert.Equal("", await EntraAuth.TenantOfAsync("", CancellationToken.None));
            // No answer: the tenant is not known, and nothing is thrown.
            Environment.SetEnvironmentVariable("J365_LOGIN_URL", "http://127.0.0.1:9");
            Assert.Equal("", await EntraAuth.TenantOfAsync("contoso.onmicrosoft.com", CancellationToken.None));
        }
        finally { Environment.SetEnvironmentVariable("J365_LOGIN_URL", before); }
    }

    // The next week, a scheduled task found nothing to update and ended with 0: the version that failed was never published.
    [Fact]
    public void An_update_that_was_not_published_is_published_the_next_time()
    {
        using var tmp = new TempFolder();
        using var catalog = TestCatalog.With(App(Setup()));
        PackageHistoryItem Second(string folder, Action<PackageSettings> change = null)
            => Package(tmp, s => { (s.AppVersion, s.CatalogVersion) = ("2.0", "2.0"); change?.Invoke(s); }, folder);
        Package(tmp, published: Published());
        // Made in the editor, or updated without the publication: a person decides.
        Second("ByHand_2.0", s => s.AppName = "By hand");
        IntunePublisher.KeepOrigin(Path.Combine(Second("Generated_2.0", s => s.AppName = "Generated").Folder, "Intune"), Published(), publish: false);
        Assert.Empty(PackageUpdater.Pending(PackageBuilder.History(tmp.Path)));

        IntunePublisher.KeepOrigin(Path.Combine(Second("Contoso_App_2.0").Folder, "Intune"), Published(), publish: true);
        var item = Assert.Single(PackageUpdater.Pending(PackageBuilder.History(tmp.Path)));
        Assert.Equal(("Contoso App 2.0", true), (item.Title, item.OnlyPublishes));
        // --check says it too, when the publication is asked for.
        Assert.Empty(PackageUpdater.Due(PackageBuilder.History(tmp.Path), publish: false));
        Assert.True((bool)Assert.Single(JsonNode.Parse(PackageUpdater.List(PackageBuilder.History(tmp.Path), publish: true)).AsArray())["AwaitsPublication"]);
        Assert.Equal(AppId, item.Earlier.Origin.AppId);
        // With a newer version in the database it is the update that is published.
        using (TestCatalog.With(new CatalogApp { Id = "Contoso.App", Name = "Contoso App", Version = "3.0" }))
            Assert.Empty(PackageUpdater.Pending(PackageBuilder.History(tmp.Path)));
        // Published since, here or in the editor.
        tmp.File(Path.Combine("Contoso_App_2.0", "Intune", IntunePublisher.ResultFileName), JsonSerializer.Serialize(Published(), Json.Options));
        Assert.Empty(PackageUpdater.Pending(PackageBuilder.History(tmp.Path)));
    }

    [Theory]
    [InlineData(Tenant)]
    [InlineData(OtherTenant)]
    public void What_was_left_out_of_Intune_is_published_in_the_tenant_of_the_app_and_in_no_other(string publishedIn) => Screen.Run(async () =>
    {
        using var tmp = new TempFolder();
        using var built = new TempFolder();
        using var catalog = TestCatalog.With(App(Setup()));
        using var intune = new IntuneGraphMock();
        intune.Existing.Add(IntuneGraphMock.Win32App(AppId, "Another name now", "1.0", "2026-01-10T10:00:00Z"));
        string folder = Path.Combine(Package(tmp, s => (s.AppVersion, s.CatalogVersion) = ("2.0", "2.0"), "Contoso_App_2.0").Folder, "Intune");
        Release28Tests.Package(built);
        Directory.Move(Path.Combine(built.Path, "Intune"), folder);
        IntunePublisher.KeepOrigin(folder, Published(publishedIn), publish: true);
        string graph = Environment.GetEnvironmentVariable("J365_GRAPH_URL"), login = Environment.GetEnvironmentVariable("J365_LOGIN_URL");
        try
        {
            Environment.SetEnvironmentVariable("J365_GRAPH_URL", intune.Base);
            Environment.SetEnvironmentVariable("J365_LOGIN_URL", intune.Base + "/login");
            Screen.SignIn();   // to Tenant
            var item = Assert.Single(PackageUpdater.Pending(PackageBuilder.History(tmp.Path)));
            await BatchPackager.RunAsync(new[] { item }, new BatchOptions { Publish = true, IfExists = "Update" }, CancellationToken.None);
            var left = PackageUpdater.Pending(PackageBuilder.History(tmp.Path));
            if (publishedIn == Tenant)
            {
                Assert.True(item.State == BatchState.Published, item.Message);
                Assert.Single(intune.Requests("PATCH", "/mobileApps/" + AppId));
                Assert.Equal(0, BatchPackager.ExitCode(new[] { item }, publish: true));
                Assert.Empty(left);
            }
            else
            {
                Assert.Equal((BatchState.Warning, T("PkgUpdate_OtherTenant", OtherTenant)), (item.State, item.Message));
                Assert.Empty(intune.Requests("PATCH", "/mobileApps"));
                Assert.Empty(intune.Requests("POST", "/mobileApps"));
                Assert.Equal(1, BatchPackager.ExitCode(new[] { item }, publish: true));
                Assert.Single(left);
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("J365_GRAPH_URL", graph);
            Environment.SetEnvironmentVariable("J365_LOGIN_URL", login);
        }
    });

    [Fact]
    public void The_command_ends_with_0_only_when_everything_that_was_asked_for_was_done()
    {
        BatchItem Item(BatchState state, PublishResult publication = null)
        {
            var i = new BatchItem(App(Setup()), Setup()) { Publication = publication };
            i.Finish(state, "");
            return i;
        }
        var noAssignment = Published();
        noAssignment.Assignment = "failed: HTTP 400";
        // Generated, and the publication was not asked for.
        Assert.Equal(0, BatchPackager.ExitCode(new[] { Item(BatchState.Done), Item(BatchState.Warning) }, publish: false));
        Assert.Equal(1, BatchPackager.ExitCode(new[] { Item(BatchState.Done), Item(BatchState.Skipped) }, publish: false));
        Assert.Equal(0, BatchPackager.ExitCode(new[] { Item(BatchState.Published, Published()), Item(BatchState.Warning, Published()) }, publish: true));
        // Generated and not published (another tenant), and published without the assignment that was asked for.
        Assert.Equal(1, BatchPackager.ExitCode(new[] { Item(BatchState.Published, Published()), Item(BatchState.Warning) }, publish: true));
        Assert.Equal(1, BatchPackager.ExitCode(new[] { Item(BatchState.Warning, noAssignment) }, publish: true));
    }

    [Fact]
    public async Task An_app_deleted_from_Intune_is_looked_up_by_its_name()
    {
        var asked = new List<string>();
        Task<PublishResult> Run(PublishOptions o)
        {
            asked.Add(o.AppId);
            return Task.FromResult(o.AppId.Length > 0 ? new PublishResult { Status = "failed", Error = $"The app {o.AppId} was not found in Intune, or it is not a Windows app (Win32)." } : Published());
        }
        var r = await PackageUpdater.PublishAsync(new PublishOptions { AppId = AppId, IfExists = "Update" }, Run);
        Assert.True(r.IsPublished);
        Assert.Equal(new[] { AppId, "" }, asked);
        // Any other failure is the answer.
        asked.Clear();
        r = await PackageUpdater.PublishAsync(new PublishOptions { AppId = AppId, IfExists = "Update" }, o => { asked.Add(o.AppId); return Task.FromResult(new PublishResult { Status = "failed", Error = "The line fell." }); });
        Assert.False(r.IsPublished);
        Assert.Single(asked);
    }

    [Fact]
    public void The_script_says_that_the_app_is_gone() => Lang.With("en", () =>
    {
        using var tmp = new TempFolder();
        using var graph = new IntuneGraphMock();
        var (exit, output, r) = Release28Tests.Publish(Release28Tests.Package(tmp), graph, $"-AppId {AppId} -IfExists Update");
        Assert.NotEqual(0, exit);
        Assert.True(IntunePublisher.AppIsGone(r), output);
        Assert.Equal(T("Ed_PublishAppGone", AppId), PublishTexts.Summary(r));
        Assert.Empty(graph.Requests("POST", "/mobileApps"));
    });

    // ------------------------------------------------------------------ the command line

    [Fact]
    public void The_command_takes_the_packages_and_the_options_of_the_publication() => Lang.With("en", () =>
    {
        var args = Core.CommandLine.Normalize(new[] { "--update-packages", "7zip.7zip", "Notepad++.Notepad++", "--publish", "--if-exists", "Supersede" });
        Assert.Equal(new[] { "--update-packages", "7zip.7zip,Notepad++.Notepad++", "--publish", "--if-exists", "Supersede" }, args);
        Assert.Equal("--update-packages", Core.CommandLine.Command(args));
        Assert.Null(Core.CommandLine.Problem(args));
        Assert.Null(Core.CommandLine.Problem(new[] { "--update-packages", "all", "--check", "--out", @"C:\Packages" }));
        // Each package keeps its own choices.
        Assert.Equal(T("Cli_OptionNotUsed", "--mode", "--update-packages"), Core.CommandLine.Problem(new[] { "--update-packages", "all", "--mode", "Silent" }));
    });

    [Fact]
    public void A_console_gets_an_arrow_it_can_write()
    {
        // Code page 850 turns U+2192 into the control character 0x1A, where "type" stops reading a log.
        Assert.Equal("Contoso App 1.0 -> 2.0", CommandLine.Plain("Contoso App 1.0 \u2192 2.0"));
        Assert.Equal("Pronto: configuração", CommandLine.Plain("Pronto: configuração"));
    }

    [Fact]
    public void The_packages_are_chosen_by_the_id_of_their_application()
    {
        using var tmp = new TempFolder();
        using var catalog = TestCatalog.With(App(Setup()), new CatalogApp { Id = "Contoso.Done", Name = "Done", Version = "1.0" });
        Package(tmp);
        Package(tmp, s => s.CatalogId = "Contoso.Done", "Done_1.0");
        var history = PackageBuilder.History(tmp.Path);
        Assert.Equal(2, PackageUpdater.Select(history, new[] { "ALL" }, out var unknown).Count);
        Assert.Empty(unknown);
        Assert.Equal("Contoso.App", Assert.Single(PackageUpdater.Select(history, new[] { "contoso.app", "Contoso.Nothing" }, out unknown)).CatalogId);
        Assert.Equal(new[] { "Contoso.Nothing" }, unknown);

        var list = JsonNode.Parse(PackageUpdater.List(history)).AsArray();
        var line = Assert.Single(list);
        Assert.Equal(("Contoso.App", "Contoso App", "1.0", "2.0"), ((string)line["Id"], (string)line["Name"], (string)line["Version"], (string)line["LatestVersion"]));
        Assert.Equal(Path.Combine(tmp.Path, "Contoso_App_1.0"), (string)line["Folder"]);
    }

    // ------------------------------------------------------------------ the window

    [Fact]
    public void The_page_updates_the_packages_it_shows() => Screen.Run(async () =>
    {
        using var tmp = new TempFolder();
        using var catalog = TestCatalog.With(App(Setup(), Setup(arch: "arm64")));
        Package(tmp);
        ConfigStore.Current.OutputFolder = tmp.Path;
        var main = new MainWindow();
        await main.Packages.RefreshAsync();
        Assert.Equal((Visibility.Visible, T("Packages_UpdateAll", 1)), (main.Packages.BtnUpdateAll.Visibility, main.Packages.UpdateAllText.Text));
        Package(tmp, s => { s.AppName = "Another name"; s.AppArch = "arm64"; }, "Another_1.0");
        await main.Packages.RefreshAsync();
        Assert.Equal(T("Packages_UpdateAll", 2), main.Packages.UpdateAllText.Text);
        // The search narrows the list, and the button with it.
        main.Show();
        main.Navigate("packages");
        await Screen.Until(() => main.Packages.IsLoaded, "the page of the packages");
        await main.Packages.RefreshAsync();
        main.Packages.Filter.Text = "Another";
        Assert.Equal(T("Packages_UpdateAll", 1), main.Packages.UpdateAllText.Text);
        main.Packages.Filter.Text = "nothing like this";
        Assert.Equal(Visibility.Collapsed, main.Packages.BtnUpdateAll.Visibility);
        main.Close();
    });

    [Fact]
    public void The_window_of_an_update_only_asks_about_the_publication() => Screen.Run(async () =>
    {
        using var tmp = new TempFolder();
        using var catalog = TestCatalog.With(App(Setup()));
        var w = new BatchWindow(new[] { Package(tmp) });
        w.Show();
        await Screen.Idle();
        Assert.Equal(Localization.Loc.Count("PkgUpdate_Heading", 1), w.Heading.Text);
        Assert.Equal(T("PkgUpdate_Intro"), w.Intro.Text);
        Assert.Equal(Localization.Loc.Count("PkgUpdate_Start", 1), w.BtnStart.Content);
        // The company, the mode and the versions installed are those of each package: a choice here would do nothing.
        foreach (var field in new FrameworkElement[] { w.TxtCompany, w.CmbMode, w.CmbExisting, w.ChkReinstall, w.ChkUpdateOnly, w.ChkSaveDefaults, w.BtnSaveKit }) Assert.False(field.IsVisible, field.Name);
        Assert.True(w.ChkPublish.IsVisible);
        w.ChkPublish.IsChecked = true;
        Assert.Equal(Localization.Loc.Count("PkgUpdate_StartPublish", 1), w.BtnStart.Content);
        Assert.Equal(T("PkgUpdate_PublishHint"), w.PublishHint.Text);
        w.Close();

        var batch = new BatchWindow(new[] { App(Setup()) });
        batch.Show();
        Assert.True(batch.TxtCompany.IsVisible);
        Assert.Equal(T("Batch_Intro"), batch.Intro.Text);
        batch.Close();
    });
}
