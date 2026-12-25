using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Views;
using Xunit;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: a sign-out, a power cut or a second start of the application do not cost the work of the window.</summary>
public sealed class Release320SessionTests : IDisposable
{
    public Release320SessionTests() => Dispose();
    public void Dispose()
    {
        if (Directory.Exists(RecoveryDraft.Folder)) Directory.Delete(RecoveryDraft.Folder, true);
        SingleInstance.Take();
    }

    private const string Message = "Finance must close the ledger first.";

    // ------------------------------------------------------------------ work that must not be cut

    [Fact]
    public void While_a_long_work_runs_the_computer_stays_awake_and_says_why()
    {
        Assert.Null(LongWork.Current);
        int ended = 0;
        void Count() => ended++;
        LongWork.Ended += Count;
        try
        {
            using (var batch = LongWork.Begin("Packaging 3 applications"))
            {
                Assert.True(batch.KeepsAwake);
                // What encloses the others is what the person started.
                using (LongWork.Begin("Generating Contoso App")) Assert.Equal("Packaging 3 applications", LongWork.Current);
                Assert.Equal(0, ended);
                // A download alone does not hold the sign-out of anyone.
                using (LongWork.Begin("Downloading", holdsSession: false)) { }
                Assert.Equal(0, ended);
            }
            Assert.Null(LongWork.Current);
            Assert.Equal(1, ended);
            using (LongWork.Begin("Downloading", holdsSession: false)) Assert.Null(LongWork.Current);
            Assert.Equal(1, ended);
        }
        finally { LongWork.Ended -= Count; }
    }

    [Fact]
    public async Task Generating_and_packaging_in_batch_are_long_work()
    {
        var seen = new List<string>();
        void Look(LogEntry e) { if (LongWork.Current is string work) lock (seen) seen.Add(work); }
        Log.Entry += Look;
        try
        {
            using var tmp = new TempFolder();
            // An .exe without silent switches (a warning, logged) and without a name (an error): the build stops there.
            var s = new PackageSettings { InstallerPath = SampleInstallers.Contoso1, InstallerType = "EXE", AppVersion = "1.0", OutputRoot = tmp.Path };
            await Assert.ThrowsAsync<InvalidOperationException>(() => PackageBuilder.BuildAsync(s, true, CancellationToken.None));
            Assert.Contains(T("Work_Building", "1.0"), seen);
            seen.Clear();
            await BatchPackager.RunAsync(new List<BatchItem> { new BatchItem(new CatalogApp { Id = "Contoso.App", Name = "Contoso App" }, null) }, new BatchOptions(), CancellationToken.None);
            Assert.Contains(Localization.Loc.Count("Batch_Status", 1).TrimEnd('.'), seen);
            Assert.Null(LongWork.Current);
        }
        finally { Log.Entry -= Look; }
    }

    // ------------------------------------------------------------------ the package kept aside

    [Fact]
    public void A_draft_is_a_project_that_remembers_where_it_came_from()
    {
        Assert.Empty(RecoveryDraft.All());
        string first = RecoveryDraft.NewFile(), second = RecoveryDraft.NewFile();
        Assert.NotEqual(first, second);
        RecoveryDraft.Save(first, new PackageSettings { AppName = "Contoso App", AppVersion = "1.0", WelcomeMessage = Message }, @"C:\Packages\Contoso\project.json");
        RecoveryDraft.Save(second, new PackageSettings { AppName = "Fabrikam Tool", AppVersion = "3.0" }, null);
        File.SetLastWriteTimeUtc(first, DateTime.UtcNow.AddMinutes(-5));
        File.WriteAllText(Path.Combine(RecoveryDraft.Folder, "damaged.json"), "{ \"AppName\": ");
        var all = RecoveryDraft.All();
        Assert.Equal(new[] { "Fabrikam Tool", "Contoso App" }, all.Select(d => d.Settings.AppName));
        Assert.Equal(new[] { "", @"C:\Packages\Contoso\project.json" }, all.Select(d => d.Project));
        Assert.Equal(Message, all[1].Settings.WelcomeMessage);
        Assert.InRange(DateTime.Now - all[1].Kept, TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(6));
        // It also opens by hand, as any project.
        Assert.Equal(Message, PackageBuilder.LoadProject(first).WelcomeMessage);
        RecoveryDraft.Remove(first);
        Assert.Equal(second, Assert.Single(RecoveryDraft.All()).File);
    }

    private static MainWindow Window(out EditorView editor)
    {
        var main = new MainWindow();
        editor = main.Editor;
        editor.StartKeepingDrafts();
        return main;
    }

    [Fact]
    public void Changes_are_kept_aside_until_they_are_saved_or_given_up() => Screen.Run(async () =>
    {
        var main = Window(out var editor);
        editor.KeepDraft();
        await Screen.Idle(200);
        Assert.Empty(RecoveryDraft.All());
        editor.TxtName.Text = "Contoso App";
        editor.TxtWelcome.Text = Message;
        editor.KeepDraft();
        await Screen.Until(() => RecoveryDraft.All().Count == 1, "the draft");
        Assert.Equal(Message, RecoveryDraft.All()[0].Settings.WelcomeMessage);
        editor.TxtWelcome.Text = Message + " Thank you.";
        editor.KeepDraft();
        await Screen.Until(() => RecoveryDraft.All().SingleOrDefault()?.Settings.WelcomeMessage == Message + " Thank you.", "the newer text in the same draft");
        // Another package on the screen (saved, generated or replaced): there is nothing left to recover.
        editor.LoadSettings(ConfigStore.Current.NewPackage());
        await Screen.Until(() => RecoveryDraft.All().Count == 0, "the draft to go away");
    });

    [Fact]
    public void After_a_sign_out_the_package_is_offered_again() => Screen.Run(async () =>
    {
        var main = Window(out var editor);
        editor.TxtName.Text = "Contoso App";
        editor.TxtVersion.Text = "1.0";
        editor.TxtWelcome.Text = Message;
        // Windows asks: it may go on, nobody is asked anything, and the text is on the disk before the answer.
        Assert.True(main.EndSession());
        var draft = Assert.Single(RecoveryDraft.All());
        main.Close();
        Assert.Empty(Screen.Questions);
        Assert.Single(RecoveryDraft.All());

        // "Later" leaves it for the next start.
        main = new MainWindow();
        await main.OfferDraftsAsync();
        Assert.Contains("Contoso App 1.0", Assert.Single(Screen.Questions));
        Assert.NotEqual(Message, main.Editor.TxtWelcome.Text);
        Assert.Single(RecoveryDraft.All());

        Screen.Answer = _ => T("Draft_Open");
        main = new MainWindow();
        await main.OfferDraftsAsync();
        Assert.Equal(Message, main.Editor.TxtWelcome.Text);
        Assert.True(main.Editor.HasUnsavedChanges);
        // Still on the disk until it is saved: the next power cut does not take it either.
        Assert.Equal(draft.File, Assert.Single(RecoveryDraft.All()).File);

        // Closed by the person, who accepts to lose it.
        Screen.Questions.Clear();
        Screen.Answer = _ => T("Main_ExitAnyway");
        main.Close();
        Assert.Equal(T("Main_ConfirmExitUnsaved"), Assert.Single(Screen.Questions));
        await Screen.Until(() => RecoveryDraft.All().Count == 0, "the draft to go away");
    });

    [Fact]
    public void Changes_older_than_the_project_never_take_its_place() => Screen.Run(async () =>
    {
        // "Ask me later", then the project was opened, changed and saved: Ctrl+S on the draft put the old package over it.
        using var tmp = new TempFolder();
        string project = tmp.File("project.json");
        Json.Save(project, new PackageSettings { AppName = "Contoso App", AppVersion = "2.0" });
        string file = RecoveryDraft.NewFile();
        RecoveryDraft.Save(file, new PackageSettings { AppName = "Contoso App", AppVersion = "1.0", WelcomeMessage = Message }, project);
        File.SetLastWriteTime(file, DateTime.Now.AddDays(-3));
        Screen.Answer = _ => T("Draft_OpenOlder");
        var main = new MainWindow();
        await main.OfferDraftsAsync();
        string When(string f) => File.GetLastWriteTime(f).ToString("g", J365.IntunePSApp.Localization.Loc.Instance.Culture);
        Assert.Equal(T("Draft_QuestionOlder", "Contoso App 1.0", When(file), When(project), "project.json"), Assert.Single(Screen.Questions));
        Assert.Equal(Message, main.Editor.TxtWelcome.Text);
        Assert.Null(Screen.Field<string>(main.Editor, "_projectPath"));
        Assert.True(main.Editor.HasUnsavedChanges);

        // Newer than the project, they are the changes of that project, as before.
        File.SetLastWriteTime(project, DateTime.Now.AddDays(-4));
        Screen.Answer = _ => T("Draft_Open");
        main = new MainWindow();
        await main.OfferDraftsAsync();
        Assert.Equal(project, Screen.Field<string>(main.Editor, "_projectPath"));
    });

    [Fact]
    public void A_project_opened_with_a_double_click_offers_its_own_changes() => Screen.Run(async () =>
    {
        using var tmp = new TempFolder();
        string project = tmp.File("project.json"), other = tmp.File("other.json");
        foreach (var f in new[] { project, other }) { Json.Save(f, new PackageSettings { AppName = "Contoso App", AppVersion = "1.0" }); File.SetLastWriteTime(f, DateTime.Now.AddDays(-1)); }
        RecoveryDraft.Save(RecoveryDraft.NewFile(), new PackageSettings { AppName = "Contoso App", AppVersion = "1.0", WelcomeMessage = Message }, project);
        Screen.Answer = _ => T("Draft_Open");
        var main = new MainWindow();
        Assert.False(await main.OfferDraftsAsync(other));     // the changes of another project wait for their turn
        Assert.Empty(Screen.Questions);
        Assert.Single(RecoveryDraft.All());
        main = new MainWindow();
        Assert.True(await main.OfferDraftsAsync(Path.Combine(tmp.Path, ".", "PROJECT.json")));
        Assert.Equal(Message, main.Editor.TxtWelcome.Text);
    });

    [Fact]
    public void Closing_while_a_package_is_generated_keeps_what_was_not_saved() => Screen.Run(() =>
    {
        // The question only spoke of the package being generated, and the text typed for it was deleted with the draft.
        var main = Window(out var editor);
        main.Show();
        editor.TxtName.Text = "Contoso App";
        editor.TxtWelcome.Text = Message;
        typeof(EditorView).GetProperty(nameof(EditorView.IsBuilding)).SetValue(editor, true);
        Screen.Answer = _ => null;
        main.Close();
        Assert.True(main.IsVisible);
        Assert.Equal(T("Main_ConfirmExitBuilding"), Assert.Single(Screen.Questions));
        Screen.Answer = _ => T("Common_Yes");
        main.Close();
        Assert.False(main.IsVisible);
        Assert.Equal(Message, Assert.Single(RecoveryDraft.All()).Settings.WelcomeMessage);
    });

    [Fact]
    public void A_draft_that_is_not_wanted_goes_away() => Screen.Run(async () =>
    {
        RecoveryDraft.Save(RecoveryDraft.NewFile(), new PackageSettings { AppName = "Contoso App" }, null);
        Screen.Answer = _ => T("Draft_Discard");
        var main = new MainWindow();
        await main.OfferDraftsAsync();
        Assert.Single(Screen.Questions);
        Assert.Empty(RecoveryDraft.All());
        Assert.NotEqual("Contoso App", main.Editor.TxtName.Text);
        Assert.False(main.Editor.HasUnsavedChanges);
    });

    [Fact]
    public void Closing_stops_the_work_that_runs_only_after_a_question() => Screen.Run(() =>
    {
        var main = new MainWindow();
        main.Show();
        using (LongWork.Begin("Publishing Contoso App to Intune"))
        {
            main.Close();
            Assert.Equal(T("Main_ConfirmExitWork", "Publishing Contoso App to Intune"), Assert.Single(Screen.Questions));
            Assert.True(main.IsVisible);
        }
        main.Close();
        Assert.Single(Screen.Questions);
        Assert.False(main.IsVisible);
    });

    [Fact]
    public void A_sign_out_waits_for_the_work_that_runs() => Screen.Run(() =>
    {
        var main = Window(out var editor);
        editor.TxtName.Text = "Contoso App";
        using (LongWork.Begin("Publishing Contoso App to Intune"))
        {
            Assert.False(main.EndSession());
            // The person may choose to go on without waiting: the package is already on the disk.
            Assert.Single(RecoveryDraft.All());
        }
        Assert.True(main.EndSession());
    });

    // ------------------------------------------------------------------ a second start

    [Fact]
    public void The_files_of_a_second_start_reach_the_open_window_once()
    {
        using var tmp = new TempFolder();
        string a = tmp.File("a.json", "{}"), b = tmp.File("b.json", "{}");
        SingleInstance.Leave(a);
        SingleInstance.Leave(b);
        Assert.Equal(new[] { a, b }, SingleInstance.Take());
        Assert.Empty(SingleInstance.Take());
    }

    [Fact]
    public void A_file_waits_for_the_window_that_is_open_and_not_for_the_next_one()
    {
        using var tmp = new TempFolder();
        string file = tmp.File("a.json", "{}");
        void Left(TimeSpan ago)
        {
            SingleInstance.Leave(file);
            foreach (string request in Directory.GetFiles(Path.Combine(AppPaths.Data, "open-requests"))) File.SetLastWriteTimeUtc(request, DateTime.UtcNow - ago);
        }
        var before = SingleInstance.Started;
        try
        {
            SingleInstance.Started = DateTime.UtcNow.AddMinutes(-20);
            // This window waited ten minutes for the answer to a question of its start.
            Left(TimeSpan.FromMinutes(10));
            Assert.Equal(file, Assert.Single(SingleInstance.Take()));
            // Left to a window that ended without looking at it.
            Left(TimeSpan.FromMinutes(30));
            Assert.Empty(SingleInstance.Take());
            // Left to one that was closing just before this one started.
            SingleInstance.Started = DateTime.UtcNow;
            Left(TimeSpan.FromSeconds(20));
            Assert.Equal(file, Assert.Single(SingleInstance.Take()));
        }
        finally { SingleInstance.Started = before; }
    }

    [Fact]
    public void The_open_window_opens_the_file_of_a_second_start() => Screen.Run(async () =>
    {
        using var tmp = new TempFolder();
        string project = tmp.File("project.json");
        Json.Save(project, new PackageSettings { AppName = "Contoso App", AppVersion = "1.0" });
        var main = Window(out var editor);
        SingleInstance.Leave(project);
        await main.OpenRequestedAsync();
        Assert.Equal("Contoso App", editor.TxtName.Text);

        // While something runs, the window says why the file did not open.
        Json.Save(project, new PackageSettings { AppName = "Fabrikam Tool", AppVersion = "3.0" });
        main.ShowBusy("Working", "");
        SingleInstance.Leave(project);
        await main.OpenRequestedAsync();
        main.HideBusy();
        Assert.Equal("Contoso App", editor.TxtName.Text);
        Assert.Contains(T("Main_OpenLater", "project.json"), Screen.Toasts(main));
    });

    // ------------------------------------------------------------------ the keyboard

    [Fact]
    public void F5_generates_the_package_as_documented() => Screen.Run(async () =>
    {
        var main = Window(out _);
        main.Show();
        await Screen.Idle(300);
        void PressF5() => main.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(main), 0, Key.F5) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        PressF5();
        await Screen.Idle(200);
        Assert.Empty(Screen.Toasts(main));      // Home: nothing to generate
        main.Navigate("editor");
        PressF5();
        await Screen.Until(() => Screen.Toasts(main).Contains(T("Ed_FixFirst")), "the answer of Generate");
    });
}
