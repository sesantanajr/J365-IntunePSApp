using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>2.6: silent packages that do not notify the user, batch packaging, and the fixes of the database knowledge.</summary>
public class Release26Tests
{
    // ------------------------------------------------------------------ silent installation without notifying the user

    [Theory]
    [InlineData("Silent", "hideAll")]
    [InlineData("silent", "hideAll")]
    [InlineData("Notify", "showAll")]
    [InlineData("", "showAll")]
    // The modes of versions before 3.0 showed the windows of the package: they notify.
    [InlineData("Auto", "showAll")]
    [InlineData("WhenNeeded", "showAll")]
    [InlineData("Interactive", "showAll")]
    public void Intune_toasts_follow_the_mode_of_the_package(string mode, string expected)
        => Assert.Equal(expected, PackageBuilder.IntuneNotifications(new PackageSettings { DeployMode = mode }));

    [Fact]
    public void A_silent_package_never_makes_Intune_restart_the_device()
    {
        Assert.Equal("suppress", PackageBuilder.RestartBehavior(new PackageSettings { DeployMode = "Silent" }));
        Assert.Equal("basedOnReturnCode", PackageBuilder.RestartBehavior(new PackageSettings { DeployMode = "Notify" }));
    }

    [Fact]
    public void Metadata_of_a_silent_package_hides_the_toasts_and_the_restart()
    {
        using var tmp = new TempFolder();
        var s = Fakes.Settings();
        s.DeployMode = "Silent";
        var r = new BuildResult { PackageFolder = tmp.Path, IntuneFolder = tmp.Path, IntuneWinFile = "app.intunewin", DetectionScript = "detect.ps1" };
        typeof(PackageBuilder).GetMethod("WriteCompanions", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { s, r });
        using var json = JsonDocument.Parse(File.ReadAllText(r.MetadataFile));
        Assert.Equal("hideAll", json.RootElement.GetProperty("notifications").GetString());
        Assert.Equal("suppress", json.RootElement.GetProperty("restartBehavior").GetString());
    }

    [Fact]
    public void The_publication_assigns_with_the_toasts_of_the_package()
    {
        string script = PackageBuilder.EmbeddedText("Publish-ToIntune.ps1");
        Assert.Contains("notifications = $notifications", script);
        // The assignment used to hard-code every toast; "showAll" now only remains as the fallback of an unknown value.
        Assert.DoesNotContain("win32LobAppAssignmentSettings'; notifications = 'showAll'", script);
        Assert.Contains("$notifications = [string]$app.notifications", script);
        Ps.AssertParses(script);
    }

    [Fact]
    public void A_silent_script_has_no_message_countdown_or_restart_prompt()
    {
        var s = Fakes.Settings();
        s.DeployMode = "Silent";
        s.WelcomeMessage = "Save your work";
        s.CompletionMessage = "Done";
        s.RestartPrompt = true;
        string script = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        Assert.DoesNotContain("AllowDefer", script);
        Assert.DoesNotContain("PersistPrompt", script);
        Assert.DoesNotContain("CustomText", script);
        Assert.DoesNotContain("CloseProcessesCountdown", script);
        // PSAppDeployToolkit shows a dialog to whoever starts a blocked application, in every mode: a silent package does not block.
        Assert.DoesNotContain("BlockExecution", script);
        Assert.DoesNotContain("Show-ADTInstallationPrompt", script);
        Assert.DoesNotContain("Show-ADTInstallationRestartPrompt", script);
        // The applications in use are still closed (silently, by the toolkit) before the installation.
        Assert.Contains("$saiwParams.Add('CloseProcesses', $adtSession.AppProcessesToClose)", script);
        Ps.AssertParses(script);

        s.DeployMode = "Notify";
        string notify = ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe");
        // 3.0: the installation is never deferred, in either mode.
        Assert.DoesNotContain("AllowDefer", notify);
        Assert.DoesNotContain("DeferTimes", notify);
        Assert.Contains("PersistPrompt = $true", notify);
        Assert.Contains("Show-ADTInstallationRestartPrompt", notify);
    }

    [Fact]
    public void Silent_packages_warn_about_messages_that_are_never_shown()
    {
        var s = Fakes.Settings();
        s.DeployMode = "Silent";
        Assert.DoesNotContain(T("Val_Warn_SilentHidesDialogs"), PackageBuilder.Validate(s).Warnings);
        s.CompletionMessage = "Done";
        Assert.Contains(T("Val_Warn_SilentHidesDialogs"), PackageBuilder.Validate(s).Warnings);
    }

    [Fact]
    public void The_toasts_are_no_longer_a_setting_of_their_own()
    {
        // 3.0: the mode decides. A project that chose them (2.6 to 2.8) is read without them and saved without them.
        const string old = "{ \"AppName\": \"Contoso\", \"DeployMode\": \"Auto\", \"IntuneNotifications\": \"hideAll\" }";
        var s = JsonSerializer.Deserialize<PackageSettings>(old, Json.Options);
        PackageBuilder.Migrate(s);
        Assert.Equal("Notify", s.DeployMode);
        Assert.Equal("showAll", PackageBuilder.IntuneNotifications(s));
        Assert.DoesNotContain("IntuneNotifications", JsonSerializer.Serialize(s, Json.Options));
    }

    [Fact]
    public void New_packages_take_the_default_mode_of_the_company()
    {
        Assert.Equal("Silent", new AppConfig { DeployMode = "Silent" }.NewPackage().DeployMode);
        Assert.Equal("Notify", new AppConfig().NewPackage().DeployMode);
        // A configuration saved by an earlier version.
        Assert.Equal("Notify", new AppConfig { DeployMode = "WhenNeeded" }.NewPackage().DeployMode);
    }

    // ------------------------------------------------------------------ database knowledge

    [Fact]
    public void Inno_rows_take_the_install_mode_of_their_scope()
    {
        Assert.EndsWith("/CURRENTUSER", CatalogService.SilentArgsFor(new CatalogInstaller { Type = "inno", Scope = "user" }));
        Assert.EndsWith("/ALLUSERS", CatalogService.SilentArgsFor(new CatalogInstaller { Type = "inno", Scope = "machine" }));
        Assert.DoesNotContain("/ALLUSERS", CatalogService.SilentArgsFor(new CatalogInstaller { Type = "inno", Scope = "user" }));
        Assert.DoesNotContain("/CURRENTUSER", CatalogService.SilentArgsFor(new CatalogInstaller { Type = "inno" }));
        // A mode given by the manifest is never doubled or contradicted.
        string given = CatalogService.SilentArgsFor(new CatalogInstaller { Type = "inno", Scope = "user", Custom = "/CURRENTUSER" });
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(given, "/CURRENTUSER"));
        Assert.DoesNotContain("/CURRENTUSER", CatalogService.SilentArgsFor(new CatalogInstaller { Type = "inno", Scope = "user", Custom = "/ALLUSERS" }));
    }

    [Theory]
    [InlineData("Microsoft Windows Desktop Runtime 10.0.15 (x64)", true)]
    [InlineData("Microsoft Windows Desktop Runtime - 10.0.0 (x64)", true)]
    [InlineData("Microsoft Windows Desktop Runtime - 8.0.10 (x64)", false)]
    [InlineData("Microsoft Windows Desktop Runtime - 9.0.10 (x86)", false)]
    public void The_curated_name_of_the_NET_10_desktop_runtime_matches_what_it_registers(string registered, bool expected)
    {
        using var stream = typeof(PackageBuilder).Assembly.GetManifestResourceStream("curated.json");
        var curated = JsonSerializer.Deserialize<CuratedFile>(stream, Json.Options);
        string pattern = curated.Apps["Microsoft.DotNet.DesktopRuntime.10"].NamePattern;
        Assert.Equal(expected, InstallerAnalyzer.WildcardToRegex(pattern).IsMatch(registered));
    }

    // ------------------------------------------------------------------ icons

    [Fact]
    public void The_generic_icon_of_setup_programs_is_recognised_and_application_icons_are_not()
    {
        using var tmp = new TempFolder();
        // The reference thumbnail drawn at 256 px, as Windows extracts a 32 px icon at that size.
        string generic = Path.Combine(tmp.Path, "generic.png");
        using (var small = new System.Drawing.Bitmap(16, 16))
        {
            var t = ImageTools.GenericSetupThumbnail;
            for (int y = 0, i = 0; y < 16; y++)
                for (int x = 0; x < 16; x++, i += 3) small.SetPixel(x, y, System.Drawing.Color.FromArgb(t[i], t[i + 1], t[i + 2]));
            using var big = new System.Drawing.Bitmap(256, 256);
            using (var g = System.Drawing.Graphics.FromImage(big))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(small, 0, 0, 256, 256);
            }
            big.Save(generic, System.Drawing.Imaging.ImageFormat.Png);
        }
        Assert.True(ImageTools.IsGenericSetupIcon(generic));

        string tile = Path.Combine(tmp.Path, "tile.png");
        ImageTools.SaveInitialsIcon("WinMerge", "#0A5CA8", tile);
        Assert.False(ImageTools.IsGenericSetupIcon(tile));
        string white = Path.Combine(tmp.Path, "white.png");
        using (var w = new System.Drawing.Bitmap(64, 64))
        {
            using (var g = System.Drawing.Graphics.FromImage(w)) g.Clear(System.Drawing.Color.White);
            w.Save(white, System.Drawing.Imaging.ImageFormat.Png);
        }
        Assert.False(ImageTools.IsGenericSetupIcon(white));
        Assert.False(ImageTools.IsGenericSetupIcon(Path.Combine(tmp.Path, "missing.png")));
    }

    [Fact]
    public void A_plain_exe_row_without_switches_keeps_the_switches_found_in_the_file()
    {
        // NSIS recognised in the file, the row of the database only has custom switches.
        var app = new CatalogApp { Id = "Contoso.Electron", Name = "Contoso Electron", Version = "1.0" };
        var row = new CatalogInstaller { Type = "exe", Arch = "x64", Scope = "machine", Custom = "--no-desktop" };
        var nsis = new InstallerInfo { Type = "EXE", Technology = "NSIS", InstallArgs = "/S", UninstallExeArgs = "/S", AppName = "Contoso Electron" };
        CatalogService.Apply(nsis, app, row, "download");
        Assert.Equal("/S --no-desktop", nsis.InstallArgs);
        Assert.Equal("/S", nsis.UninstallExeArgs);
        Assert.Equal("NSIS", nsis.Technology);

        // Squirrel without anything in the row.
        var squirrel = new InstallerInfo { Type = "EXE", Technology = "Squirrel", InstallArgs = "--silent", AppName = "Contoso Electron" };
        CatalogService.Apply(squirrel, app, new CatalogInstaller { Type = "exe", Arch = "x64" }, "download");
        Assert.Equal("--silent", squirrel.InstallArgs);

        // A switch the row already gives is not doubled (quoted parts stay whole).
        var installShield = new InstallerInfo { Type = "EXE", Technology = "InstallShield", InstallArgs = "/s /v\"/qn REBOOT=ReallySuppress\"", AppName = "Contoso" };
        CatalogService.Apply(installShield, app, new CatalogInstaller { Type = "exe", Custom = "/s" }, "download");
        Assert.Equal("/v\"/qn REBOOT=ReallySuppress\" /s", installShield.InstallArgs);

        // Nothing recognised: the row decides, as before.
        var unknown = new InstallerInfo { Type = "EXE", Technology = InstallerAnalyzer.TechUnknown, InstallArgs = "", AppName = "Contoso" };
        CatalogService.Apply(unknown, app, row, "download");
        Assert.Equal("--no-desktop", unknown.InstallArgs);

        // A row that states its switches wins over the file.
        var stated = new InstallerInfo { Type = "EXE", Technology = "NSIS", InstallArgs = "/S", AppName = "Contoso" };
        CatalogService.Apply(stated, app, new CatalogInstaller { Type = "exe", Silent = "--silent-install" }, "download");
        Assert.Equal("--silent-install", stated.InstallArgs);
    }

    [Fact]
    public void Every_reference_of_a_generic_setup_icon_is_recognised()
    {
        var references = ImageTools.GenericSetupIcons.Value;
        Assert.True(references.Count >= 20, "references: " + references.Count);
        Assert.Contains(references, r => r.Name == "nsis-modern-install");
        Assert.Contains(references, r => r.Name == "inno-SetupClassicIcon");
        using var tmp = new TempFolder();
        foreach (var (name, thumbnail) in references)
        {
            string png = Path.Combine(tmp.Path, name + ".png");
            using (var small = new System.Drawing.Bitmap(16, 16))
            {
                for (int y = 0, i = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++, i += 3) small.SetPixel(x, y, System.Drawing.Color.FromArgb(thumbnail[i], thumbnail[i + 1], thumbnail[i + 2]));
                using var big = new System.Drawing.Bitmap(256, 256);
                using (var g = System.Drawing.Graphics.FromImage(big))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.DrawImage(small, 0, 0, 256, 256);
                }
                big.Save(png, System.Drawing.Imaging.ImageFormat.Png);
            }
            Assert.NotNull(ImageTools.GenericSetupIconName(png));
        }
    }

    // ------------------------------------------------------------------ publication texts

    [Fact]
    public void Steps_of_the_publication_are_said_in_the_language_of_the_interface()
    {
        Assert.Equal(T("Publish_StepSignIn"), PublishTexts.StepText("Signing in to Microsoft Graph..."));
        Assert.Equal(T("Publish_StepLooking"), PublishTexts.StepText("Looking for the app to update..."));
        Assert.Equal(Loc.T("Publish_StepUploading", "12.5 MB"), PublishTexts.StepText("Uploading 12.5 MB..."));
        Assert.Equal("Something new", PublishTexts.StepText("Something new"));
        Assert.Equal(T("Ed_PublishCancelled"), PublishTexts.Summary(new PublishResult { Status = "cancelled" }));
        Assert.Equal("", PublishTexts.Summary(null));
    }

    // ------------------------------------------------------------------ batch packaging

    private static CatalogApp App(string id, params CatalogInstaller[] installers) => new CatalogApp
    {
        Id = id, Name = id.Split('.').Last(), Publisher = "Contoso", Version = "1.0", Installers = installers.ToList()
    };

    [Fact]
    public void A_batch_plans_each_application_once_with_the_installer_the_editor_would_choose()
    {
        var app = App("Contoso.App",
            new CatalogInstaller { Type = "nullsoft", Arch = "x64", Scope = "user", Url = "https://example.com/u.exe" },
            new CatalogInstaller { Type = "wix", Arch = "x64", Scope = "machine", Url = "https://example.com/m.msi" },
            new CatalogInstaller { Type = "msix", Arch = "x64", Url = "https://example.com/a.msix" });
        var none = App("Contoso.Store", new CatalogInstaller { Type = "msix", Arch = "x64" });
        var items = BatchPackager.Plan(new[] { app, app, none }, new AppConfig { PreferredArch = "x64", PreferredLocale = "en-US" });
        Assert.Equal(2, items.Count);
        Assert.Equal("wix", items[0].Installer.Type);
        Assert.Null(items[1].Installer);
        Assert.Equal(BatchState.Waiting, items[0].State);
    }

    [Fact]
    public void Batch_choices_replace_the_company_defaults_and_the_rest_comes_from_the_installer()
    {
        var cfg = new AppConfig { CompanyName = "Old", DeployMode = "Notify", LogoPath = @"C:\logo.png", AccentColor = "#112233" };
        var info = new InstallerInfo { Path = @"C:\setup.exe", Type = "EXE", AppName = "Contoso App", AppVersion = "2.0", InstallArgs = "/S", UninstallPattern = "Contoso App*", CatalogId = "Contoso.App", CatalogMatch = "download" };
        var s = BatchPackager.Settings(info, cfg, new BatchOptions { CompanyName = " Jornada 365 ", DeployMode = "silent", Owner = "TI" });
        Assert.Equal("Jornada 365", s.CompanyName);
        Assert.Equal("Silent", s.DeployMode);
        Assert.Equal("hideAll", PackageBuilder.IntuneNotifications(s));   // the toasts follow the mode
        Assert.Equal("TI", s.Owner);
        Assert.Equal(@"C:\logo.png", s.LogoPath);              // what the batch does not set stays the company default
        Assert.Equal("#112233", s.AccentColor);
        Assert.Equal("Contoso App", s.AppName);                // and the application comes from the analysis
        Assert.Equal("Contoso App*", s.DetectionNamePattern);
        Assert.Equal("Contoso.App", s.CatalogId);

        var unknownMode = BatchPackager.Settings(info, cfg, new BatchOptions { DeployMode = "Loud" });
        Assert.Equal("Notify", unknownMode.DeployMode);
    }

    [Fact]
    public void A_batch_never_builds_an_exe_whose_silent_switches_are_unknown()
    {
        var s = Fakes.Settings();
        s.InstallArgs = "";
        var blockers = BatchPackager.Blockers(s, new ValidationResult(), null);
        Assert.Contains(T("Batch_NoSilentArgs"), blockers);

        s.InstallArgs = "/S";
        Assert.DoesNotContain(T("Batch_NoSilentArgs"), BatchPackager.Blockers(s, new ValidationResult(), null));
        var msi = Fakes.Settings("MSI");
        Assert.DoesNotContain(T("Batch_NoSilentArgs"), BatchPackager.Blockers(msi, new ValidationResult(), null));
    }

    [Fact]
    public void Errors_of_the_validation_stop_a_package_of_the_batch()
    {
        var v = new ValidationResult();
        v.Errors.Add("broken");
        Assert.Contains("broken", BatchPackager.Blockers(Fakes.Settings(), v, null));
    }

    [Fact]
    public void Batch_item_states_have_texts_in_both_languages()
    {
        foreach (var code in new[] { Loc.EnglishCode, Loc.PortugueseCode })
            Lang.With(code, () =>
            {
                foreach (BatchState state in System.Enum.GetValues(typeof(BatchState)))
                    Assert.True(Loc.Instance.Has("Batch_State_" + state), $"Batch_State_{state} ({code})");
            });
    }

    [Fact]
    public void Ticking_an_application_for_the_batch_notifies_the_catalog()
    {
        var app = App("Contoso.Tick", new CatalogInstaller { Type = "msi", Arch = "x64" });
        int raised = 0;
        void Handler(CatalogApp a) { if (a == app) raised++; }
        CatalogApp.QueuedChanged += Handler;
        try
        {
            app.IsQueued = true;
            app.IsQueued = true;   // no change, no event
            app.IsQueued = false;
        }
        finally { CatalogApp.QueuedChanged -= Handler; }
        Assert.Equal(2, raised);
    }

    [Fact]
    public void The_publication_of_a_batch_uses_the_connection_and_valid_choices()
    {
        var o = new BatchOptions { Publish = true, IfExists = "whatever", AssignIntent = "required", AssignTo = "Group", GroupId = " 11111111-2222-3333-4444-555555555555 " };
        var po = o.PublishOptions(certificate: false);
        Assert.Equal("Update", po.IfExists);                       // unknown: update the app with the same name (created when none)
        Assert.Equal("required", po.AssignIntent);
        Assert.Equal("Group", po.AssignTo);
        Assert.Equal("11111111-2222-3333-4444-555555555555", po.GroupId);
        Assert.Equal("", po.CertificateThumbprint);
        Assert.Equal(IntuneConnection.TenantId, po.TenantId);
        // Since 3.2.0 an unknown assignment is refused before anything is sent, instead of becoming another one.
        var unknown = new BatchOptions { AssignIntent = "everyone" }.PublishOptions(false);
        unknown.TenantId = "contoso.onmicrosoft.com";
        unknown.ClientId = "11111111-2222-3333-4444-555555555555";
        Assert.Equal("Publish_UnknownAssignment", IntunePublisher.Check(unknown));
        Assert.Equal("CreateNew", new BatchOptions { IfExists = "CreateNew" }.PublishOptions(false).IfExists);
        Assert.False(BatchOptions.FromConfig(new AppConfig()).Publish);
    }

    [Fact]
    public void Lines_of_the_publishing_script_move_the_item_of_the_batch()
    {
        var item = new BatchItem(App("Contoso.Pub", new CatalogInstaller { Type = "msi", Arch = "x64" }), null);
        item.Update(BatchState.Publishing, "", 0);
        BatchPackager.OnPublishLine(item, "> Uploading 48.2 MB...");
        Assert.Equal(Loc.T("Publish_StepUploading", "48.2 MB"), item.Message);
        BatchPackager.OnPublishLine(item, "  42 %");
        Assert.Equal(42, item.Percent);
        Assert.Equal(Loc.T("Publish_StepUploading", "48.2 MB"), item.Message);
        BatchPackager.OnPublishLine(item, "OK Uploaded");
        Assert.Equal(Loc.T("Publish_StepUploading", "48.2 MB"), item.Message);
        item.Finish(BatchState.Published, "done");
        BatchPackager.OnPublishLine(item, "> Signing in...");      // after the end, lines change nothing
        Assert.Equal("done", item.Message);
        Assert.True(item.Succeeded);
        Assert.Equal(100, item.Percent);
    }

    [Fact]
    public void The_batch_report_has_one_line_per_application_and_no_broken_cells()
    {
        var a = new BatchItem(App("Contoso.A", new CatalogInstaller { Type = "msi", Arch = "x64" }), null);
        var b = new BatchItem(App("Contoso.B", new CatalogInstaller { Type = "exe", Arch = "x64" }), null);
        a.Finish(BatchState.Done, "ok");
        b.Finish(BatchState.Skipped, "line one\nline\ttwo");
        var lines = BatchPackager.Report(new[] { a, b }).Split("\r\n", System.StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);
        Assert.Equal(T("Batch_ReportHeader"), lines[0]);
        Assert.All(lines, l => Assert.Equal(4, l.Count(c => c == '\t')));
        Assert.Contains("line one line two", lines[2]);
    }

    [Fact]
    public void Only_a_skipped_or_failed_application_with_its_installer_opens_in_the_editor()
    {
        using var tmp = new TempFolder();
        var item = new BatchItem(App("Contoso.Open", new CatalogInstaller { Type = "exe", Arch = "x64" }), null);
        item.Finish(BatchState.Skipped, "no switches");
        Assert.False(item.CanOpenInEditor);                       // nothing downloaded
        item.InstallerFile = tmp.File("setup.exe", "x");
        Assert.True(item.CanOpenInEditor);
        item.Finish(BatchState.Done, "built");
        Assert.False(item.CanOpenInEditor);
    }

    // ------------------------------------------------------------------ Microsoft Store (answers recorded from the Store)

    private const string StoreSearch = @"{""$type"":""x"",""Data"":[{""PackageIdentifier"":""9PM860492SZD"",""PackageName"":""Microsoft PC Manager"",""Publisher"":""Microsoft Corporation"",""Versions"":[{""PackageVersion"":""Unknown""}]},
        {""PackageIdentifier"":""ULT1MAT3.PCManager"",""PackageName"":""ULT1MAT3 PC Manager"",""Publisher"":""ULT1MAT3""},{""PackageIdentifier"":""9PM860492SZD"",""PackageName"":""Duplicate""}]}";

    private const string StoreManifest = @"{""Data"":{""PackageIdentifier"":""9PM860492SZD"",""Versions"":[{""PackageVersion"":""Unknown"",""DefaultLocale"":{""PackageLocale"":""en"",""Publisher"":""Microsoft Corporation"",
        ""PackageName"":""Microsoft PC Manager"",""ShortDescription"":""A utility app for your PC."",""PublisherUrl"":""https://pcmanager.microsoft.com/"",""PrivacyUrl"":""https://go.microsoft.com/fwlink/?LinkId=521839""},
        ""Installers"":[{""MSStoreProductIdentifier"":""9PM860492SZD"",""Architecture"":""x64"",""InstallerType"":""msstore"",""Scope"":""user""},{""Architecture"":""arm64"",""InstallerType"":""msstore"",""Scope"":""user""}]}]}}";

    private const string StoreDisplay = @"{""Products"":[{""LocalizedProperties"":[{""ProductTitle"":""Microsoft PC Manager"",""ShortDescription"":""O Gerenciador do PC da Microsoft é um aplicativo utilitário."",
        ""PublisherName"":""Microsoft Corporation"",""Images"":[{""ImagePurpose"":""Tile"",""Width"":620,""Height"":300,""Uri"":""//store-images.s-microsoft.com/wide.png""},
        {""ImagePurpose"":""Logo"",""Width"":88,""Height"":88,""Uri"":""//store-images.s-microsoft.com/small.png""},{""ImagePurpose"":""Logo"",""Width"":300,""Height"":300,""Uri"":""//store-images.s-microsoft.com/logo.png""},
        {""ImagePurpose"":""BoxArt"",""Width"":2160,""Height"":2160,""Uri"":""//store-images.s-microsoft.com/boxart.png""}]}]}]}";

    [Theory]
    [InlineData("9PM860492SZD", true)]
    [InlineData("9pm860492szd", true)]
    [InlineData("XPDP273C0XHQH2", true)]
    [InlineData("xp8bt8dw290mpq", true)]
    [InlineData("9PM860492SZ", false)]
    [InlineData("XPDP273C0XHQH", false)]
    [InlineData("7zip.7zip", false)]
    [InlineData("", false)]
    public void Product_ids_of_the_Store_are_recognised(string id, bool expected) => Assert.Equal(expected, StoreCatalog.IsStoreId(id));

    [Fact]
    public void The_Store_search_gives_one_application_per_product_id_and_ignores_ids_of_winget()
    {
        var apps = StoreCatalog.ParseSearch(StoreSearch);
        var app = Assert.Single(apps);
        Assert.Equal("9PM860492SZD", app.Id);
        Assert.Equal("Microsoft PC Manager", app.Name);
        Assert.True(app.IsStore && app.CanDeploy && !app.IsSupported);
        Assert.True(app.Installers.Single().IsStore);
        Assert.Equal(T("Type_Store"), app.SourceLabel);
        Assert.Equal(T("Silent_Store"), app.Installers[0].SilentLabel);
        // The same product id is the same object in every search: a tick for the batch survives a new search.
        Assert.Same(app, StoreCatalog.ParseSearch(StoreSearch).Single());
        Assert.Empty(StoreCatalog.ParseSearch("not json"));
        Assert.Empty(StoreCatalog.ParseSearch(null));
    }

    [Fact]
    public void The_manifest_and_the_catalog_of_the_Store_describe_the_app()
    {
        var app = StoreCatalog.ParseManifest(StoreManifest);
        Assert.Equal("Microsoft PC Manager", app.Name);
        Assert.Equal("Microsoft Corporation", app.Publisher);
        Assert.Equal("A utility app for your PC.", app.Description);
        Assert.Equal(new[] { "x64", "arm64" }, app.Architectures);
        Assert.True(app.UserOnly);
        Assert.False(app.IsWin32);
        // UWP/MSIX apps of the Store are provisioned in the system context, whatever their manifest says.
        Assert.Equal("system", app.RunAsAccount);
        StoreCatalog.ApplyDisplay(app, StoreDisplay);
        Assert.StartsWith("O Gerenciador do PC", app.Description);
        Assert.Equal("https://store-images.s-microsoft.com/logo.png", app.LogoUrl);   // square, the largest up to 300 px
        Assert.Null(StoreCatalog.ParseManifest(@"{""Data"":{""PackageIdentifier"":""7zip.7zip"",""Versions"":[{}]}}"));
        Assert.Null(StoreCatalog.ParseManifest(""));

        var win32 = new StoreApp { Id = "XPDP273C0XHQH2" };
        Assert.Equal("system", win32.RunAsAccount);                 // no scope stated
        win32.Scopes.Add("user");
        Assert.Equal("user", win32.RunAsAccount);                   // a Win32 app of the Store that installs per user only
        Assert.Equal("BR", StoreCatalog.Market("pt-BR"));
        Assert.Equal("US", StoreCatalog.Market("en"));
    }

    [Fact]
    public void A_Store_app_goes_to_Intune_as_a_WinGet_app_with_its_logo_and_the_toasts_of_the_batch()
    {
        var app = StoreCatalog.ParseManifest(StoreManifest);
        var body = StorePublisher.AppBody(app, "Jornada 365", new byte[] { 0x89, 0x50, 0x4E, 0x47 }, "image/png");
        Assert.Equal("#microsoft.graph.winGetApp", (string)body["@odata.type"]);
        Assert.Equal("9PM860492SZD", (string)body["packageIdentifier"]);
        Assert.Equal("system", (string)body["installExperience"]["runAsAccount"]);
        Assert.Equal("Microsoft PC Manager", (string)body["displayName"]);
        Assert.Equal("Jornada 365", (string)body["owner"]);
        Assert.Equal("https://go.microsoft.com/fwlink/?LinkId=521839", (string)body["privacyInformationUrl"]);
        Assert.Equal("image/png", (string)body["largeIcon"]["type"]);
        Assert.Equal("iVBORw==", (string)body["largeIcon"]["value"]);
        Assert.Null(StorePublisher.AppBody(app, "", null, null)["largeIcon"]);

        var po = new BatchOptions { AssignIntent = "available", AssignTo = "Group", GroupId = "11111111-2222-3333-4444-555555555555" }.PublishOptions(false);
        var assignment = StorePublisher.AssignmentBody(po, "hideAll")["mobileAppAssignments"][0];
        Assert.Equal("available", (string)assignment["intent"]);
        Assert.Equal("#microsoft.graph.groupAssignmentTarget", (string)assignment["target"]["@odata.type"]);
        Assert.Equal("11111111-2222-3333-4444-555555555555", (string)assignment["target"]["groupId"]);
        Assert.Equal("#microsoft.graph.winGetAppAssignmentSettings", (string)assignment["settings"]["@odata.type"]);
        Assert.Equal("hideAll", (string)assignment["settings"]["notifications"]);
        Assert.Equal("#microsoft.graph.allDevicesAssignmentTarget",
            (string)StorePublisher.AssignmentBody(new BatchOptions { AssignIntent = "required", AssignTo = "AllDevices" }.PublishOptions(false), "showAll")["mobileAppAssignments"][0]["target"]["@odata.type"]);
    }

    [Fact]
    public async System.Threading.Tasks.Task A_batch_publishes_Store_apps_instead_of_packaging_them()
    {
        var store = StoreCatalog.ParseSearch(StoreSearch).Single();
        var items = BatchPackager.Plan(new[] { store }, new AppConfig());
        Assert.True(items[0].Installer.IsStore);
        Assert.Equal(T("Batch_StoreInstaller"), items[0].InstallerLabel);
        // Without the publication there is nothing to do with an app of the Store: it is skipped with the reason.
        await BatchPackager.RunAsync(items, new BatchOptions { Publish = false }, System.Threading.CancellationToken.None);
        Assert.Equal(BatchState.Skipped, items[0].State);
        Assert.Equal(T("Batch_StoreNeedsPublish"), items[0].Message);
    }

    private static string T(string key) => Loc.T(key);
}
