using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Views;
using Xunit;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Tests;

/// <summary>A tenant for the screens: it gives a token and lists its apps, when <see cref="Hold"/> lets it.</summary>
internal sealed class TenantStandIn : IDisposable
{
    private readonly ScriptedServer _server;
    public List<(string Id, string Name, string Version)> Apps { get; } = new List<(string, string, string)>();
    /// <summary>The devices and the account an app is for, by its id (the others do not say it).</summary>
    public Dictionary<string, (string Architectures, string Account)> Devices { get; } = new Dictionary<string, (string, string)>();
    /// <summary>The list of apps waits for this one (null: it answers at once).</summary>
    public TaskCompletionSource Hold { get; set; }

    public TenantStandIn()
    {
        _server = new ScriptedServer(async (ctx, n) =>
        {
            string answer;
            if (ctx.Request.Url.AbsolutePath.EndsWith("/token", StringComparison.Ordinal))
                answer = JsonSerializer.Serialize(new { token_type = "Bearer", expires_in = 3600, refresh_token = "made-up", access_token = Jwt("{\"scp\":\"DeviceManagementApps.ReadWrite.All\"}") });
            else
            {
                if (Hold is { } hold) await hold.Task;
                answer = JsonSerializer.Serialize(new { value = Apps.Select(a => new
                {
                    id = a.Id, displayName = a.Name, displayVersion = a.Version, allowedArchitectures = Devices.GetValueOrDefault(a.Id).Architectures, applicableArchitectures = "none",
                    installExperience = Devices.TryGetValue(a.Id, out var d) ? new { runAsAccount = d.Account } : null
                }) });
            }
            byte[] bytes = Encoding.UTF8.GetBytes(answer);
            ctx.Response.ContentType = "application/json";
            ctx.Response.ContentLength64 = bytes.Length;
            await ctx.Response.OutputStream.WriteAsync(bytes);
        });
        Environment.SetEnvironmentVariable("J365_LOGIN_URL", _server.Base);
        Environment.SetEnvironmentVariable("J365_GRAPH_URL", _server.Base);
    }

    private static string Jwt(string claims)
    {
        static string B64(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return B64("{\"alg\":\"none\"}") + "." + B64(claims) + ".sig";
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("J365_LOGIN_URL", null);
        Environment.SetEnvironmentVariable("J365_GRAPH_URL", null);
        _server.Dispose();
    }
}

/// <summary>3.2.0: what the publication, the batch and the list of packages show is what they do.</summary>
[Collection("Environment")]
public class Release320ScreensTests
{
    // ------------------------------------------------------------------ the publication of a package

    private static PublishDialog Publication(TempFolder folder, string version = "2.0")
        => new PublishDialog(folder.File(@"Intune\Publish-ToIntune.ps1", "# not run"), "Contoso App " + version, "Contoso App", "Contoso App", version);

    private static StackPanel Matches(PublishDialog d) => Screen.Field<StackPanel>(d, "_matches");
    private static Button Publish(PublishDialog d) => Screen.Field<Button>(d, "_publish");

    [Fact]
    public void The_choices_of_a_publication_wait_while_Intune_is_asked() => Screen.Run(async () =>
    {
        using var folder = new TempFolder();
        using var tenant = new TenantStandIn { Hold = new TaskCompletionSource() };
        tenant.Apps.Add(("app-1", "Contoso App", "1.0"));
        Screen.SignIn();
        var d = Publication(folder);
        d.Show();
        var assign = Screen.Field<ComboBox>(d, "_assign");
        Screen.Click(Publish(d));
        // The options were read with the click: another choice now would show one thing and publish another.
        Assert.All(new UIElement[] { assign, Screen.Field<ComboBox>(d, "_ifExists"), Screen.Field<ComboBox>(d, "_group"), Screen.Field<TextBox>(d, "_excludeGroup") }, c => Assert.False(c.IsEnabled));
        tenant.Hold.SetResult();
        await Screen.Until(() => Matches(d).Visibility == Visibility.Visible, "the apps of the tenant");
        Assert.True(assign.IsEnabled);
        d.Close();
    });

    [Fact]
    public void Another_connection_forgets_the_apps_found_with_the_one_before() => Screen.Run(async () =>
    {
        using var folder = new TempFolder();
        Screen.SignIn();
        var d = Publication(folder);
        d.Show();
        d.ShowSampleMatches(new List<RelatedApp> { new RelatedApp("app-1", "Contoso App", "1.0", SameMark: true) });
        var openBrowser = EntraAuth.OpenBrowser;
        using var tenant = new TenantStandIn();
        try
        {
            EntraAuth.OpenBrowser = _ => throw new OperationCanceledException();
            await (Task)typeof(PublishDialog).GetMethod("ConnectAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(d, new object[] { false });
        }
        finally { EntraAuth.OpenBrowser = openBrowser; }
        // An app of the tenant before would be updated by its id, which this one does not have.
        Assert.Equal(Visibility.Collapsed, Matches(d).Visibility);
        Assert.Equal(Visibility.Collapsed, Screen.Field<TextBlock>(d, "_existsNote").Visibility);
        Assert.False(Screen.Field<bool>(d, "_sameProductFound"));
        d.Close();
    });

    [Theory]
    // The devices and the account of the app, those of the package, and whether the app is its earlier version.
    [InlineData("x64", "system", "x64", "system", true)]
    [InlineData("x64,x86", "system", "x64", "system", true)]
    [InlineData("x64, arm64", "system", "x64", "system", true)]
    [InlineData("x64", "system", "x64x86", "system", true)]
    [InlineData("neutral", "system", "arm64", "system", true)]
    [InlineData("", "", "arm64", "user", true)]                      // made by hand, without a choice
    [InlineData("arm64", "system", "arm64", "system", true)]
    [InlineData("arm64", "system", "x64", "system", false)]
    [InlineData("x64", "system", "arm64", "system", false)]
    [InlineData("x64,arm64", "system", "arm64", "system", false)]    // the x64 devices would be left without theirs
    [InlineData("x86", "system", "x64", "system", false)]
    [InlineData("x64", "user", "x64", "system", false)]
    [InlineData("x64", "system", "x64", "", true)]                   // a package that does not say it
    [InlineData("x64", "system", "", "", true)]
    public void The_earlier_version_is_for_the_same_devices_and_the_same_kind_of_user(string devices, string account, string architecture, string context, bool same)
        => Assert.Equal(same, new RelatedApp("app-1", "Contoso App", "1.0", Architectures: devices, Account: account).IsFor(architecture, context));

    [Fact]
    public void An_app_for_other_devices_is_not_chosen_and_says_what_it_is_for() => Screen.Run(async () =>
    {
        using var folder = new TempFolder();
        folder.File(@"Intune\intune-app.json", "{\"displayName\":\"Contoso App\",\"architecture\":\"x64\",\"installExperience\":\"system\"}");
        using var tenant = new TenantStandIn();
        tenant.Apps.Add(("app-arm", "Contoso App", "1.9"));
        tenant.Apps.Add(("app-x64", "Contoso App", "1.0"));
        tenant.Devices["app-arm"] = ("arm64", "system");
        tenant.Devices["app-x64"] = ("x64", "system");
        Screen.SignIn();
        var d = Publication(folder);
        d.Show();
        async Task<List<RadioButton>> Find()
        {
            Matches(d).Children.Clear();
            Matches(d).Visibility = Visibility.Collapsed;
            Screen.Click(Publish(d));
            await Screen.Until(() => Matches(d).Visibility == Visibility.Visible, "the apps of the tenant");
            return Matches(d).Children.OfType<RadioButton>().ToList();
        }
        var choices = await Find();
        // The ARM64 app is newer than the x64 one: it was the one offered to be superseded, and the one chosen.
        Assert.Equal(new[] { "app-x64", "supersede:app-x64", "app-arm", "new" }, choices.Select(c => (string)c.Tag));
        Assert.Equal("app-x64", (string)choices.Single(c => c.IsChecked == true).Tag);
        Assert.Equal(T("Publish_UpdateOtherTarget", "Contoso App", "1.9", "ARM64 · " + T("Publish_ForComputer")), choices[2].Content);
        // Only that one is there: nothing is updated without being chosen.
        tenant.Apps.RemoveAt(1);
        choices = await Find();
        Assert.Equal(new[] { "app-arm", "new" }, choices.Select(c => (string)c.Tag));
        Assert.Equal("new", (string)choices.Single(c => c.IsChecked == true).Tag);
        d.Close();
    });

    [Fact]
    public void Going_back_to_an_older_version_is_said_and_asked_first() => Screen.Run(async () =>
    {
        using var folder = new TempFolder();
        using var tenant = new TenantStandIn();
        tenant.Apps.Add(("app-1", "Contoso App", "3.1"));
        Screen.SignIn();
        var d = Publication(folder, "2.0");
        bool? answer = Screen.ShowDialog(d, async () =>
        {
            Screen.Click(Publish(d));
            await Screen.Until(() => Matches(d).Visibility == Visibility.Visible, "the apps of the tenant");
            var update = Matches(d).Children.OfType<RadioButton>().First(r => (string)r.Tag == "app-1");
            Assert.Equal(T("Publish_UpdateNewer", "Contoso App", "3.1"), update.Content);
            update.IsChecked = true;
            Screen.Answer = _ => null;
            Screen.Click(Publish(d));
            await Screen.Idle();
            Assert.Equal(T("Publish_ConfirmOlder", "Contoso App", "3.1", "2.0"), Assert.Single(Screen.Questions));
            Assert.Null(d.InAppOptions);
            Screen.Answer = _ => T("Publish_GoBack", "2.0");
            Screen.Click(Publish(d));
            await Screen.Until(() => !d.IsVisible, "the dialog to close");
        });
        Assert.True(answer);
        Assert.Equal(("Update", "app-1"), (d.InAppOptions.IfExists, d.InAppOptions.AppId));
    });

    // ------------------------------------------------------------------ the batch

    private static CatalogApp StoreApp() => new CatalogApp { Id = "9PM860492SZD", Name = "Store App", Version = "1.0", IsStore = true };
    private static CatalogApp WithoutInstaller() => new CatalogApp { Id = "Contoso.Nothing", Name = "Contoso App", Version = "1.0", Installers = new List<CatalogInstaller>() };
    private static List<BatchItem> ItemsOf(BatchWindow w) => ((IEnumerable<BatchItem>)w.Items.ItemsSource).ToList();

    [Fact]
    public void The_choices_of_a_batch_wait_while_it_is_prepared() => Screen.Run(async () =>
    {
        Screen.SignIn();
        var w = new BatchWindow(new[] { StoreApp() });
        w.Show();
        Screen.Choose(w.CmbAssign, "required|AllDevices");
        bool? open = null;
        Screen.Answer = _ => { open = w.SettingsCard.IsEnabled || w.BtnSaveKit.IsEnabled; return null; };
        Screen.Click(w.BtnStart);
        Assert.False(w.SettingsCard.IsEnabled);
        await Screen.Until(() => open != null, "the confirmation");
        await Screen.Idle();
        Assert.False(open);
        Assert.True(w.SettingsCard.IsEnabled);
        w.Close();
    });

    [Fact]
    public void Store_apps_left_out_are_tried_again_once_the_publication_is_chosen() => Screen.Run(async () =>
    {
        var w = new BatchWindow(new[] { StoreApp(), WithoutInstaller() });
        w.Show();
        w.ChkPublish.IsChecked = false;
        Screen.Click(w.BtnStart);
        await Screen.Until(() => ItemsOf(w).All(i => i.IsFinished), "the batch");
        await Screen.Idle();
        Assert.All(ItemsOf(w), i => Assert.Equal(BatchState.Skipped, i.State));
        Assert.Equal(T("Batch_StoreNeedsPublish"), ItemsOf(w)[0].Message);
        Assert.False(w.BtnStart.IsEnabled);
        // What the reason of the item asks for.
        w.ChkPublish.IsChecked = true;
        Assert.True(w.BtnStart.IsEnabled);
        Assert.Equal(Localization.Loc.Count("Batch_Retry", 1), w.BtnStart.Content);
        w.ChkPublish.IsChecked = false;
        Assert.False(w.BtnStart.IsEnabled);
        w.Close();
    });

    // ------------------------------------------------------------------ the packages

    [Theory]
    [InlineData(@"\\server\share\Contoso App 1.0", false)]
    [InlineData(@"\\?\UNC\server\share\Contoso App 1.0", false)]
    [InlineData(@"C:\Packages\Contoso App 1.0", true)]
    public void Only_a_disk_of_this_computer_has_a_Recycle_Bin(string folder, bool expected) => Assert.Equal(expected, Ui.GoesToRecycleBin(folder));

    [Fact]
    public void A_package_of_a_network_folder_is_not_said_to_go_to_the_Recycle_Bin() => Screen.Run(async () =>
    {
        using var tmp = new TempFolder();
        string shared = @"\\localhost\" + tmp.Path[0] + "$" + tmp.Path.Substring(2);
        if (!Directory.Exists(shared)) return;      // a computer without the administrative shares
        string project = tmp.File(@"Contoso App 1.0\project.json");
        Json.Save(project, new PackageSettings { AppName = "Contoso App", AppVersion = "1.0" });
        ConfigStore.Current.OutputFolder = shared;
        var main = new MainWindow();
        await main.Packages.RefreshAsync();
        var item = (PackageHistoryItem)Assert.Single(main.Packages.List.Items);
        void Delete() => typeof(PackagesView).GetMethod("Delete_Click", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(main.Packages, new object[] { new Button { Tag = item }, new RoutedEventArgs() });
        Delete();
        await Screen.Until(() => Screen.Questions.Count > 0, "the question");
        await Screen.Idle();    // the first click ends before the second one
        Assert.Equal(T("Packages_ConfirmDeleteForever", item.Title, item.Folder), Assert.Single(Screen.Questions));
        Assert.True(File.Exists(project));
        Screen.Answer = _ => T("Packages_DeleteForever");
        // Half of a package would stay on the disk: closing the window meanwhile asks first, and a sign-out waits.
        int held = 0;
        void Ended() => Interlocked.Increment(ref held);
        LongWork.Ended += Ended;
        try
        {
            Delete();
            await Screen.Until(() => !File.Exists(project) && Screen.Toasts(main).Count > 0, "the package to be deleted");
        }
        finally { LongWork.Ended -= Ended; }
        Assert.Equal(T("Packages_DeletedForever", item.Title), Assert.Single(Screen.Toasts(main)));
        Assert.Equal(1, held);
    });

    /// <summary>A drive that does not exist here, as a disconnected one.</summary>
    private static string MissingDrive() => Enumerable.Range('D', 'Z' - 'D' + 1).Select(c => (char)c + @":\").Reverse().First(d => !Directory.Exists(d));

    [Fact]
    public void A_folder_out_of_reach_is_not_an_empty_one()
    {
        using var tmp = new TempFolder();
        Assert.Empty(PackageBuilder.History(Path.Combine(tmp.Path, "nothing packaged yet")));
        string gone = MissingDrive() + "Packages";
        Assert.Contains(gone, Assert.Throws<DirectoryNotFoundException>(() => PackageBuilder.History(gone)).Message);
    }

    [Fact]
    public void The_first_opening_does_not_say_there_are_no_packages_before_looking() => Screen.Run(async () =>
    {
        using var tmp = new TempFolder();
        Json.Save(tmp.File(@"Contoso App 1.0\project.json"), new PackageSettings { AppName = "Contoso App", AppVersion = "1.0" });
        ConfigStore.Current.OutputFolder = tmp.Path;
        var home = new MainWindow().Home;
        var reading = home.RefreshAsync();
        Assert.Equal(Visibility.Collapsed, home.RecentEmpty.Visibility);
        Assert.Equal("—", home.StatPackages.Text);
        await reading;
        Assert.Equal("1", home.StatPackages.Text);
    });

    [Fact]
    public void The_pages_say_that_the_packages_are_out_of_reach() => Screen.Run(async () =>
    {
        string gone = ConfigStore.Current.OutputFolder = MissingDrive() + "Packages";
        var main = new MainWindow();
        await main.Packages.RefreshAsync();
        Assert.Equal(Visibility.Visible, main.Packages.RefreshError.Visibility);
        Assert.Contains(gone, main.Packages.RefreshErrorText.Text);
        Assert.Equal(Visibility.Collapsed, main.Packages.Empty.Visibility);
        await main.Home.RefreshAsync();
        Assert.Contains(gone, main.Home.RecentEmpty.Text);
        Assert.Equal("—", main.Home.StatPackages.Text);
        // Back in reach: the page says again what there is.
        using var tmp = new TempFolder();
        ConfigStore.Current.OutputFolder = tmp.Path;
        await main.Home.RefreshAsync();
        Assert.Equal(T("Home_RecentEmpty"), main.Home.RecentEmpty.Text);
        Assert.Equal("0", main.Home.StatPackages.Text);
    });
}
