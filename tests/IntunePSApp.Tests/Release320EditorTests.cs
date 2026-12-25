using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using J365.IntunePSApp.Views;
using Xunit;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: the editor and the settings do not lose what was typed, nor say something was saved when it was not.</summary>
public class Release320EditorTests
{
    private const string Message = "Please save your work: Finance must close the ledger first.";

    private static ObservableCollection<PackageAction> Actions(EditorView editor) => Screen.Field<ObservableCollection<PackageAction>>(editor, "_actions");

    private static void Customise(EditorView editor)
    {
        editor.TxtWelcome.Text = Message;
        var action = new PackageAction { Type = "RunProgram", Phase = "PostInstall" };
        ActionCatalog.Normalize(action);
        Actions(editor).Add(action);
    }

    // ------------------------------------------------------------------ the package open in the editor

    [Fact]
    public void Customisations_kept_for_a_new_version_still_have_to_be_saved() => Screen.Run(async () =>
    {
        var editor = new MainWindow().Editor;
        await editor.AnalyzeFileAsync(SampleInstallers.Contoso1);
        Assert.False(editor.HasUnsavedChanges);
        Customise(editor);
        Screen.Answer = text => T("Ed_SameAppKeep");
        await editor.AnalyzeFileAsync(SampleInstallers.Contoso2);
        Assert.Equal("2.0.0.0", editor.TxtVersion.Text);
        Assert.Equal(Message, editor.TxtWelcome.Text);
        Assert.True(editor.HasUnsavedChanges);
    });

    [Fact]
    public void Closing_the_question_about_another_version_changes_nothing() => Screen.Run(async () =>
    {
        var editor = new MainWindow().Editor;
        await editor.AnalyzeFileAsync(SampleInstallers.Contoso1);
        Customise(editor);
        await editor.AnalyzeFileAsync(SampleInstallers.Contoso2);   // Esc
        Assert.Single(Screen.Questions);
        Assert.Equal("1.0.0.0", editor.TxtVersion.Text);
        Assert.Equal(Message, editor.TxtWelcome.Text);
        Assert.Single(Actions(editor));

        Screen.Answer = text => T("Ed_SameAppReset");
        await editor.AnalyzeFileAsync(SampleInstallers.Contoso2);
        Assert.Equal("2.0.0.0", editor.TxtVersion.Text);
        Assert.Equal("", editor.TxtWelcome.Text);
        Assert.Empty(Actions(editor));
    });

    [Fact]
    public void What_was_typed_before_the_installer_was_chosen_stays() => Screen.Run(async () =>
    {
        var editor = new MainWindow().Editor;
        Customise(editor);
        editor.TxtCompletion.Text = "Done";
        editor.TxtCountdown.Text = "900";
        editor.TxtOwner.Text = "Service desk";
        await editor.AnalyzeFileAsync(SampleInstallers.Contoso1);
        Assert.Equal("Contoso App", editor.TxtName.Text);
        Assert.Equal((Message, "Done", "900", "Service desk"), (editor.TxtWelcome.Text, editor.TxtCompletion.Text, editor.TxtCountdown.Text, editor.TxtOwner.Text));
        Assert.Single(Actions(editor));
        Assert.True(editor.HasUnsavedChanges);
    });

    [Fact]
    public void The_installer_answers_first_and_the_draft_where_it_says_nothing()
    {
        var draft = new PackageSettings { AppName = "typed", Description = "Typed description", Homepage = "https://intranet.contoso.com", InstallArgs = "/typed", WelcomeMessage = "Hi" };
        draft.ProcessesToClose.Add("typedapp");
        InstallerAnalyzer.ApplyToDraft(draft, new InstallerInfo { Path = @"C:\x\setup.exe", Type = "EXE", AppName = "Contoso App", AppVersion = "1.0", InstallArgs = "/S", Processes = new List<string> { "contoso" } });
        Assert.Equal(("Contoso App", "1.0", "/S", "Typed description", "https://intranet.contoso.com", "Hi"),
            (draft.AppName, draft.AppVersion, draft.InstallArgs, draft.Description, draft.Homepage, draft.WelcomeMessage));
        Assert.Equal(new[] { "contoso", "typedapp" }, draft.ProcessesToClose);
    }

    [Fact]
    public void The_results_of_the_package_before_are_not_shown_for_the_next() => Screen.Run(async () =>
    {
        var editor = new MainWindow().Editor;
        await editor.AnalyzeFileAsync(SampleInstallers.Contoso1);
        editor.TxtPattern.Text = "zz-nothing-like-this*";
        Screen.Press(editor, "ShowInstalled_Click");
        Assert.NotEqual("", editor.InstalledInfo.Text);
        Screen.Press(editor, "TestDetection_Click");   // still running when the next package arrives
        Screen.Answer = text => T("Ed_Discard");
        await editor.AnalyzeFileAsync(SampleInstallers.Fabrikam);
        Assert.Equal((Visibility.Collapsed, Visibility.Collapsed, ""), (editor.InstalledList.Visibility, editor.DetResult.Visibility, editor.InstalledInfo.Text));
        await Task.Delay(6000);                         // the answer of the first test must not appear either
        Assert.Equal(Visibility.Collapsed, editor.DetResult.Visibility);
    });

    [Fact]
    public void An_installer_dropped_on_the_extra_files_asks_what_it_is() => Screen.Run(async () =>
    {
        var editor = new MainWindow().Editor;
        await editor.AnalyzeFileAsync(SampleInstallers.Contoso1);
        await editor.DropInstallerOnExtrasAsync(SampleInstallers.Fabrikam);   // Esc: nothing
        Assert.Single(Screen.Questions);
        Assert.Equal("Contoso App", editor.TxtName.Text);
        Assert.Empty(editor.Collect().ExtraFiles);

        Screen.Answer = text => T("Ed_DropAsExtra");
        await editor.DropInstallerOnExtrasAsync(SampleInstallers.Fabrikam);
        Assert.Equal("Contoso App", editor.TxtName.Text);
        Assert.Equal(new[] { SampleInstallers.Fabrikam }, editor.Collect().ExtraFiles);
    });

    // ------------------------------------------------------------------ project files

    [Fact]
    public void Only_a_project_opens_as_a_project()
    {
        using var tmp = new TempFolder();
        foreach (var (name, json) in new[] { ("other.json", "{ \"name\": \"web\", \"version\": \"1.0.0\", \"dependencies\": {} }"), ("list.json", "[1, 2]"), ("empty.json", "{}") })
            Assert.Equal(T("Err_ProjectNotOne", name), Assert.Throws<InvalidDataException>(() => PackageBuilder.LoadProject(tmp.File(name, json))).Message);

        string kit = tmp.File("Workstation.json", "{ \"Name\": \"Workstation\", \"Apps\": [ { \"Id\": \"7zip.7zip\" } ] }");
        Assert.Equal(T("Err_ProjectIsKit", "Workstation.json"), Assert.Throws<InvalidDataException>(() => PackageBuilder.LoadProject(kit)).Message);

        // What an old version saved, with few fields, is still one.
        Assert.Equal("7-Zip", PackageBuilder.LoadProject(tmp.File("project.json", "{ \"AppName\": \"7-Zip\", \"InstallerPath\": \"C:\\\\x\\\\7z.msi\" }")).AppName);
    }

    [Fact]
    public void A_file_that_is_not_a_project_leaves_the_editor_and_the_file_alone() => Screen.Run(async () =>
    {
        using var tmp = new TempFolder();
        string other = tmp.File("package.json", "{ \"name\": \"web\", \"scripts\": { \"build\": \"x\" } }");
        var editor = new MainWindow().Editor;
        await editor.AnalyzeFileAsync(SampleInstallers.Contoso1);
        await editor.LoadProjectAsync(other);
        Assert.Contains(T("Err_ProjectNotOne", "package.json"), Assert.Single(Screen.Questions));
        Assert.Equal("Contoso App", editor.TxtName.Text);
        Assert.NotEqual("package.json", editor.WorkspacePath.Text);
        Assert.Contains("scripts", File.ReadAllText(other));
    });

    // ------------------------------------------------------------------ settings

    [Fact]
    public void Settings_that_could_not_be_written_are_not_called_saved() => Screen.Run(async () =>
    {
        ConfigStore.Current.CompanyName = "Old name";
        Assert.True(ConfigStore.Save());
        var main = new MainWindow();
        main.Navigate("settings");
        await Screen.Idle();
        File.SetAttributes(AppPaths.ConfigFile, FileAttributes.ReadOnly);
        Assert.False(ConfigStore.Save());

        main.Settings.TxtCompany.Text = "Contoso";
        Screen.Press(main.Settings, "Save_Click");
        Assert.DoesNotContain(T("Settings_Saved"), Screen.Toasts(main));
        Assert.Contains(Screen.Toasts(main), t => t.Contains(AppPaths.ConfigFile));

        main.ClearToasts();
        main.Editor.TxtCompany.Text = "Fabrikam";
        Screen.Press(main.Editor, "SaveCompany_Click");
        Assert.DoesNotContain(T("Ed_CompanySaved"), Screen.Toasts(main));
        Assert.Contains(Screen.Toasts(main), t => t.Contains(AppPaths.ConfigFile));
    });

    [Fact]
    public void Settings_typed_and_not_saved_wait_for_the_person() => Screen.Run(async () =>
    {
        var main = new MainWindow();
        main.Navigate("settings");
        await Screen.Idle();
        Assert.False(main.Settings.HasUnsavedChanges);
        Assert.True(main.ConfirmClosing());

        main.Settings.TxtCompany.Text = "Contoso";
        main.Settings.TxtWelcome.Text = "A long company message";
        main.Navigate("home"); await Screen.Idle();
        main.Navigate("settings"); await Screen.Idle();
        Assert.Equal(("Contoso", "A long company message"), (main.Settings.TxtCompany.Text, main.Settings.TxtWelcome.Text));
        Assert.True(main.Settings.HasUnsavedChanges);

        Assert.False(main.ConfirmClosing());                      // Esc
        Assert.Equal(T("Main_ConfirmExitSettings"), Assert.Single(Screen.Questions));

        Screen.Press(main.Settings, "Save_Click");
        Assert.False(main.Settings.HasUnsavedChanges);
        Assert.True(main.ConfirmClosing());
        Assert.Equal("Contoso", ConfigStore.Current.CompanyName);
    });

    [Fact]
    public void The_preferred_language_of_the_installers_is_kept_when_the_list_does_not_have_it() => Screen.Run(async () =>
    {
        ConfigStore.Current.PreferredLocale = "de-DE";
        var main = new MainWindow();
        main.Navigate("settings");
        await Screen.Idle();
        Assert.Equal("de-DE", SettingsView.TagOf(main.Settings.CmbLocale));
        Screen.Press(main.Settings, "Save_Click");
        Assert.Equal("de-DE", ConfigStore.Current.PreferredLocale);
        // One entry for it, however many times the page is shown.
        main.Settings.Refresh();
        Assert.Single(main.Settings.CmbLocale.Items.OfType<ComboBoxItem>(), i => (string)i.Tag == "de-DE");
    });
}
