using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Views;
using Xunit;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: the window answers while files are slow, is read by a screen reader, works from the keyboard and can be read in both themes.</summary>
[Collection("Environment")]
public class Release320InterfaceTests
{
    // ------------------------------------------------------------------ names and keyboard

    private static IEnumerable<DependencyObject> Tree(DependencyObject d)
    {
        yield return d;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) foreach (var x in Tree(VisualTreeHelper.GetChild(d, i))) yield return x;
    }

    private static string NameOf(UIElement e) => new string((UIElementAutomationPeer.CreatePeerForElement(e)?.GetName() ?? "").Where(c => c is not (>= '\uE000' and <= '\uF8FF')).ToArray()).Trim();

    /// <summary>
    /// The controls and the rows on screen that a screen reader would announce without saying what they are. What a row holds
    /// is made by its template too, and is not a part of a control as the arrow of a scroll bar is.
    /// </summary>
    private static IEnumerable<string> Nameless(string place, DependencyObject root)
        => Tree(root).OfType<FrameworkElement>()
            .Where(x => x.IsVisible && x.TemplatedParent is null or ContentPresenter && x is ButtonBase or TextBoxBase or ComboBox or PasswordBox or ListBoxItem)
            .Where(x => x is not GridViewColumnHeader { Role: GridViewColumnHeaderRole.Padding })      // the empty space after the last column
            .Where(x => NameOf(x) is var name && (name.Length == 0 || name.StartsWith("System.", StringComparison.Ordinal) || name.StartsWith("J365.IntunePSApp.", StringComparison.Ordinal)))
            .Select(x => $"{place}: {x.GetType().Name} {x.Name} {x.ToolTip as string} {(x.TemplatedParent == null ? "" : "(in a row)")}".Trim());

    /// <summary>A curated application: the page of the database shows it before any search (a search asks the Microsoft Store too).</summary>
    private static CatalogApp ContosoApp(string version = "1.0") => new CatalogApp
    {
        Id = "Contoso.App", Name = "Contoso App", Publisher = "Contoso", Version = version, Extra = new CuratedEntry(),
        Installers = { new CatalogInstaller { Arch = "x64", Type = "msi", Url = "https://example.com/app.msi", Sha256 = new string('A', 64) } }
    };

    [Fact]
    public void Every_control_says_its_name_to_a_screen_reader() => Screen.Run(async () =>
    {
        using var tmp = new TempFolder();
        using var catalog = TestCatalog.With(ContosoApp("2.0"));
        Json.Save(tmp.File(@"Packages\Contoso App 1.0\project.json"), new PackageSettings { AppName = "Contoso App", AppVersion = "1.0", CatalogId = "Contoso.App", AppArch = "x64" });
        ConfigStore.Current.OutputFolder = Path.Combine(tmp.Path, "Packages");
        var nameless = new List<string>();
        var main = new MainWindow { Width = 1400, Height = 900 };
        main.Show();
        await Screen.Idle(400);
        await main.Editor.AnalyzeFileAsync(SampleInstallers.Contoso1);
        var package = Screen.Collect(main.Editor);
        package.Actions.Add(new PackageAction { Type = ActionCatalog.All[0].Type });
        package.ExtraFiles.Add(tmp.File("license.txt", "x"));
        main.Editor.LoadSettings(package);
        await main.Packages.RefreshAsync();
        await main.Home.RefreshAsync();
        foreach (string page in new[] { "home", "catalog", "packages", "settings", "editor" })
        {
            main.Navigate(page);
            await Screen.Idle(250);
            nameless.AddRange(Nameless(page, main));
        }
        for (int step = 0; step < 8; step++)
        {
            main.Editor.GoStep(step);
            await Screen.Idle(150);
            nameless.AddRange(Nameless("editor step " + (step + 1), main));
        }
        // The rows were on the pages: without them there would be nothing to read.
        Assert.Equal((1, 1, 1, 1), (main.Packages.List.Items.Count, main.Home.Recent.Items.Count, main.Catalog.Results.Items.Count, main.Editor.ActionsList.Items.Count));
        var app = new CatalogApp { Id = "Contoso.App", Name = "Contoso App", Version = "1.0" };
        foreach (var (place, window) in new (string, Window)[]
        {
            ("publication", new PublishDialog(tmp.File(@"Intune\Publish-ToIntune.ps1", "# not run"), "Contoso App 2.0", "Contoso App", "Contoso App", "2.0")),
            ("batch", new BatchWindow(new[] { app })),
            ("script", new TextViewerWindow("Script", Script)),
            ("status", new AppStatusWindow("app", "Contoso App", null, Status(3)))
        })
        {
            window.Show();
            await Screen.Idle(250);
            nameless.AddRange(Nameless(place, window));
            window.Close();
        }
        Assert.True(nameless.Count == 0, nameless.Count + " controls without a name:\n" + string.Join("\n", nameless.Distinct()));
    });

    [Fact]
    public void A_row_and_a_card_are_read_with_everything_they_show() => Screen.Run(async () =>
    {
        using var tmp = new TempFolder();
        using var catalog = TestCatalog.With(ContosoApp("2.0"));
        Json.Save(tmp.File(@"Contoso App 1.0\project.json"), new PackageSettings { AppName = "Contoso App", AppVersion = "1.0", AppVendor = "Contoso", CatalogId = "Contoso.App", AppArch = "x64" });
        ConfigStore.Current.OutputFolder = tmp.Path;
        var main = new MainWindow { Width = 1400, Height = 900 };
        main.Show();
        await main.Packages.RefreshAsync();
        await main.Home.RefreshAsync();
        main.Navigate("home");
        await Screen.Idle(250);
        // A card said its title and not its number.
        Assert.StartsWith(T("Home_StatPackages") + ", 1", NameOf(Tree(main.Home.Stats).OfType<Button>().ElementAt(1)));

        main.Navigate("packages");
        await Screen.Idle(250);
        // As the screen reader asks for it: through the list.
        string Row(ListBox list) => UIElementAutomationPeer.CreatePeerForElement(list).GetChildren().Single(p => p.GetAutomationControlType() is AutomationControlType.ListItem or AutomationControlType.DataItem).GetName();
        var item = (PackageHistoryItem)main.Packages.List.Items[0];
        string name = Row(main.Packages.List);
        Assert.StartsWith($"Contoso App, 1.0, {T("Packages_NewVersion")} 2.0, ", name);
        Assert.DoesNotContain(item.Initials + ",", name.Substring(0, 5));     // a drawing made of letters
        Assert.DoesNotContain(T("Packages_Damaged"), name);                   // it is in the row, and not on the screen
        Assert.DoesNotContain(T("Packages_Reopen"), name);                    // the buttons say their names themselves
        main.Navigate("catalog");
        await Screen.Idle(400);
        var app = (CatalogApp)main.Catalog.Results.Items[0];
        Assert.Equal($"Contoso App, {app.Subtitle}, v2.0, {app.SourceLabel}", Row(main.Catalog.Results));
        Assert.Equal($"{app.Installers[0].ArchLabel}, {app.Installers[0].TypeLabel}", string.Join(", ", Row(main.Catalog.DInstallers).Split(", ").Take(2)));
        // What changes in the row changes in the name.
        var batch = new BatchWindow(new[] { ContosoApp("2.0") });
        batch.Show();
        await Screen.Idle(250);
        var waiting = (BatchItem)batch.Items.Items[0];
        Assert.StartsWith("Contoso App 2.0, ", Row(batch.Items));
        Assert.Contains(waiting.StateLabel, Row(batch.Items));
        waiting.Finish(BatchState.Failed, "The installer is gone.");
        await Screen.Idle();
        Assert.Contains(waiting.StateLabel, Row(batch.Items));
        Assert.Contains("The installer is gone.", Row(batch.Items));
        batch.Close();
        main.Close();
    });

    [Fact]
    public void A_button_of_a_row_says_which_row_it_belongs_to() => Screen.Run(async () =>
    {
        var main = new MainWindow { Width = 1400, Height = 900 };
        main.Show();
        await Screen.Idle(300);
        var actions = ActionCatalog.All.Take(2).Select(a => new PackageAction { Type = a.Type }).ToList();
        main.Editor.LoadSettings(new PackageSettings { AppName = "Contoso App", Actions = actions });
        main.Navigate("editor");
        main.Editor.GoStep(3);
        await Screen.Idle(300);
        // The rows of this list are not read by themselves: four equal buttons for each action, and none said of which.
        var names = Tree(main.Editor.ActionsList).OfType<Button>().Select(NameOf).ToList();
        Assert.Equal(actions.SelectMany(a => new[] { "Ed_MoveUp", "Ed_MoveDown", "Ed_Edit", "Common_Remove" }.Select(k => T(k) + ", " + a.TypeLabel)), names);
        main.Close();
    });

    [Fact]
    public void A_tile_of_the_status_says_what_it_counts_and_keeps_the_focus() => Screen.Run(async () =>
    {
        var window = new AppStatusWindow("app", "Contoso App", null, Status(3));
        window.Show();
        await Screen.Idle(300);
        Button Tile(InstallOutcome outcome) => Tree(window).OfType<Button>().First(b => b.ToolTip as string == T("AppStatus_FilterTip", AppStatusWindow.OutcomeLabel(outcome)));
        var installed = Tile(InstallOutcome.Installed);
        Assert.Equal("2, " + AppStatusWindow.OutcomeLabel(InstallOutcome.Installed), NameOf(installed));
        installed.Focus();
        Assert.True(installed.IsKeyboardFocused);
        Screen.Click(installed);
        await Screen.Idle(200);
        // The whole window is drawn again: the keyboard went back to its beginning.
        Assert.True(Tile(InstallOutcome.Installed).IsKeyboardFocused);
        window.Close();
    });

    /// <summary>The choices that do not fit the box that shows them, when no tooltip says the rest.</summary>
    private static IEnumerable<string> CutChoices(string place, DependencyObject root)
    {
        foreach (var box in Tree(root).OfType<ComboBox>().Where(x => x.IsVisible && x.TemplatedParent == null && !x.IsEditable).ToList())
        {
            var shown = Tree(box).OfType<ContentPresenter>().First(p => p.TemplatedParent == box);
            // A text that goes on in a second line is as wide as its box: what counts is the height the box gives it.
            bool wraps = Tree(shown).OfType<TextBlock>().FirstOrDefault()?.TextWrapping == TextWrapping.Wrap;
            int chosen = box.SelectedIndex;
            for (int i = 0; i < box.Items.Count; i++)
            {
                if (((box.Items[i] as ContentControl)?.Content as string ?? box.Items[i] as string) is not string choice) continue;
                if (wraps) { box.SelectedIndex = i; box.UpdateLayout(); }
                var slot = LayoutInformation.GetLayoutSlot(shown);
                double room = slot.Width - shown.Margin.Left - shown.Margin.Right, height = slot.Height - shown.Margin.Top - shown.Margin.Bottom;
                var whole = new TextBlock { Text = choice, FontFamily = box.FontFamily, FontSize = box.FontSize, FontWeight = box.FontWeight, TextWrapping = wraps ? TextWrapping.Wrap : TextWrapping.NoWrap };
                whole.Measure(new Size(wraps ? room : double.PositiveInfinity, double.PositiveInfinity));
                // The box rounds its height to whole pixels; a line that does not show would be 17 or more.
                if (whole.DesiredSize.Width > room + 0.5 || (wraps && whole.DesiredSize.Height > height + 2))
                    yield return $"{place}: {box.Name} \"{choice}\" needs {whole.DesiredSize.Width:0} x {whole.DesiredSize.Height:0} and has {room:0} x {height:0}";
            }
            if (wraps) box.SelectedIndex = chosen;
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("pt-BR")]
    public void A_choice_is_read_whole_in_its_box(string language) => Screen.Run(async () =>
    {
        using var tmp = new TempFolder();
        var cut = new List<string>();
        Screen.SignIn();
        var main = new MainWindow { Width = 1280, Height = 860 };
        main.Show();
        await Screen.Idle(400);
        main.Editor.LoadSettings(new PackageSettings { AppName = "Contoso App" });
        foreach (string page in new[] { "catalog", "packages", "settings" })
        {
            main.Navigate(page);
            await Screen.Idle(250);
            cut.AddRange(CutChoices(page, main));
        }
        main.Navigate("editor");
        for (int step = 0; step < 8; step++)
        {
            main.Editor.GoStep(step);
            await Screen.Idle(150);
            cut.AddRange(CutChoices("editor step " + (step + 1), main));
        }
        var batch = new BatchWindow(new[] { new CatalogApp { Id = "Contoso.App", Name = "Contoso App", Version = "1.0" } });
        foreach (var (place, window) in new (string, Window)[]
        {
            ("publication", new PublishDialog(tmp.File(@"Intune\Publish-ToIntune.ps1", "# not run"), "Contoso App 2.0", "Contoso App", "Contoso App", "2.0")),
            ("batch", batch)
        })
        {
            window.MaxWidth = Math.Min(window.MaxWidth, 992); // a screen of 1024 px (1280x800 at 125 %), whatever the one of this computer
            window.Show();
            batch.ChkPublish.IsChecked = true;
            Screen.Choose(Tree(window).OfType<ComboBox>().Single(c => c.Items.OfType<ComboBoxItem>().Any(i => i.Tag as string == "required|AllDevices")), "required|AllDevices");
            var fields = Screen.Field<AssignmentFields>(window, "_fields");
            fields.Filter.Text = "7c1f0e52-6a3b-4d8e-9b27-5e4c3a2d1f60";
            ((UIElement)VisualTreeHelper.GetParent(fields.Devices)).Visibility = Visibility.Visible; // the advanced options of the publication
            await Screen.Idle(250);
            cut.AddRange(CutChoices(place, window));
            Assert.True(fields.Filter.IsVisible && fields.FilterMode.IsVisible, place + " hides the filter.");
            if (fields.Filter.ExtentWidth > fields.Filter.ViewportWidth) cut.Add($"{place}: the ID of the filter needs {fields.Filter.ExtentWidth:0} and has {fields.Filter.ViewportWidth:0}");
            window.Close();
        }
        Assert.True(cut.Count == 0, cut.Count + " choices do not fit:\n" + string.Join("\n", cut.Distinct()));
    }, language);

    /// <summary>The button of the keyboard and of the screen reader around an element.</summary>
    private static Button ButtonAround(DependencyObject e)
    {
        while (e != null && e is not Button) e = VisualTreeHelper.GetParent(e);
        return e as Button;
    }

    private static void Invoke(Button b) => ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(b).GetPattern(PatternInterface.Invoke)).Invoke();

    [Fact]
    public void The_cards_of_home_are_buttons() => Screen.Run(async () =>
    {
        var main = new MainWindow { Width = 1400, Height = 900 };
        main.Show();
        await Screen.Idle(400);
        var home = Tree(main).OfType<HomeView>().Single();
        foreach (var value in new[] { home.StatApps, home.StatPackages, home.StatPsadt, home.StatIntune })
        {
            var button = ButtonAround(value);
            Assert.True(button != null && button.Focusable, value.Name + " cannot be reached from the keyboard.");
        }
        Invoke(ButtonAround(home.StatPackages));
        await Screen.Idle(250);
        Assert.NotEmpty(Tree(main).OfType<PackagesView>());
    });

    [Theory]
    [InlineData("en", 1184)]     // the page of the catalog in a window of 1440 px,
    [InlineData("pt-BR", 1184)]
    [InlineData("en", 1104)]     // in one of the size it opens with,
    [InlineData("pt-BR", 1104)]
    [InlineData("en", 1038)]     // on a whole screen of 1280 px
    [InlineData("pt-BR", 1038)]
    [InlineData("en", 960)]      // and of 1024 px, where the menu only shows its icons
    [InlineData("pt-BR", 960)]
    [InlineData("pt-BR", 928)]   // the narrowest page the whole menu leaves
    public void The_table_of_the_installers_fits_in_the_window_and_shows_its_whole_texts(string language, double page) => Screen.Run(async () =>
    {
        var main = new MainWindow { Width = 1440, Height = 900 };
        main.Show();
        main.Navigate("catalog");
        main.Catalog.Width = page; // and not of the window: Windows opens none larger than the screen, and the one of a build server is small
        main.Catalog.Main.Visibility = Visibility.Visible; // the page without a database only offers to download it
        CatalogInstaller Installer(string type, string scope, string silent = null) => new() { Arch = "x64", Type = type, Scope = scope, Silent = silent, Url = "https://contoso.example/app." + type };
        main.Catalog.Select(new CatalogApp { Id = "Contoso.App", Name = "Contoso App", Version = "1.0", Installers = new List<CatalogInstaller>
            { Installer("wix", "machine"), Installer("inno", null), Installer("burn", "user"), Installer("exe", null, "/S /quiet /norestart /log=\"C:\\Windows\\Logs\\contoso-app.log\"") } });
        await Screen.Idle(400);
        var table = Tree(main).OfType<ListView>().Single(x => x.IsVisible && x.View is GridView);
        Assert.Equal("", CutTexts(table, 5, 4));
        // The switches take the room the other columns leave, and nothing has to be scrolled sideways.
        var columns = ((GridView)table.View).Columns;
        Assert.InRange(columns.Sum(c => c.ActualWidth), table.ActualWidth - 40, table.ActualWidth);
        // Where there is room for it, the title of the last one is whole too.
        var last = Tree(table).OfType<GridViewColumnHeader>().Single(h => h.Column == columns[^1]);
        if (page > 1100) Assert.False(Trimmed(Tree(last).OfType<TextBlock>().First()));
    }, language);

    /// <summary>A text that ends with an ellipsis on the screen.</summary>
    private static bool Trimmed(TextBlock shown)
    {
        var whole = new TextBlock { Text = shown.Text, FontFamily = shown.FontFamily, FontSize = shown.FontSize, FontWeight = shown.FontWeight };
        whole.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return whole.DesiredSize.Width > shown.ActualWidth + 0.5;
    }

    [Theory]
    [InlineData("en")]
    [InlineData("pt-BR")]
    public void The_table_of_installed_programs_ends_a_long_name_with_an_ellipsis(string language) => Screen.Run(async () =>
    {
        var main = new MainWindow { Width = 1440, Height = 900 };
        main.Show();
        main.Navigate("editor");
        main.Editor.LoadSettings(new PackageSettings { AppName = "Contoso App" });
        main.Editor.GoStep(4);
        main.Editor.InstalledList.ItemsSource = new[]
        {
            new InstalledProgram { Name = "Contoso Visual Runtime 2015-2026 Redistributable (x64)", Version = "14.44.35211.12345 (x64)", Type = "EXE", Scope = T("Installed_ScopeMachine64") },
            new InstalledProgram { Name = "Contoso App", Version = "1.0", Type = "MSI", SilentMethod = "Inno Setup", Scope = T("Installed_ScopeUser") }
        };
        main.Editor.InstalledList.Visibility = Visibility.Visible;
        await Screen.Idle(400);
        Assert.Equal("", CutTexts(main.Editor.InstalledList, 5, 2));
    }, language);

    /// <summary>The titles and the cells of a table that do not show their whole text. A cell that ends with an ellipsis and says the rest in a tooltip is fine.</summary>
    private static string CutTexts(ListView table, int columns, int lines)
    {
        var cut = new List<string>();
        var titles = Tree(table).OfType<GridViewColumnHeader>().Where(h => h.IsVisible && h.Column?.Header is string).ToList();
        var rows = Tree(table).OfType<GridViewRowPresenter>().Where(r => r.IsVisible).ToList();
        Assert.Equal((columns, lines), (titles.Count, rows.Count));
        foreach (var h in titles)
        {
            var title = Tree(h).OfType<TextBlock>().First(x => x.Text == (string)h.Column.Header);
            if (title.TextTrimming == TextTrimming.None || title.ToolTip as string != title.Text) Measure(title, h.ActualWidth - 2 * title.TransformToAncestor(h).Transform(new Point()).X);
        }
        foreach (var row in rows)
            for (int i = 0; i < columns; i++)
            {
                var cell = Tree(VisualTreeHelper.GetChild(row, i)).OfType<TextBlock>().First();
                if (cell.TextTrimming == TextTrimming.None || cell.ToolTip as string != cell.Text) Measure(cell, row.Columns[i].ActualWidth - cell.Margin.Left - cell.Margin.Right);
            }
        return string.Join(Environment.NewLine, cut.Distinct());

        void Measure(TextBlock shown, double room)
        {
            var whole = new TextBlock { Text = shown.Text, FontFamily = shown.FontFamily, FontSize = shown.FontSize, FontWeight = shown.FontWeight };
            whole.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (whole.DesiredSize.Width > room + 0.5) cut.Add($"\"{shown.Text}\" needs {whole.DesiredSize.Width:0} and has {room:0}.");
        }
    }

    private static void Point(TextBlock text, bool leave = false)
        => text.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = leave ? UIElement.MouseLeaveEvent : UIElement.MouseEnterEvent });

    [Fact]
    public void A_text_that_does_not_fit_is_shown_whole_when_the_mouse_is_over_it() => Screen.Run(async () =>
    {
        // The ID of the connection in Settings, or the folder of a package, ended with an ellipsis and could not be read anywhere.
        _ = new MainWindow();   // the start of the application turns this on for every window
        var text = new TextBlock { Width = 200, TextTrimming = TextTrimming.CharacterEllipsis, Text = @"C:\Users\Public\Documents\Packages\Contoso App 1.0" };
        new Window { Content = text, Width = 400, Height = 200 }.Show();
        await Screen.Idle(200);
        Point(text);
        Assert.Equal(text.Text, (text.ToolTip as TextBlock)?.Text);
        Point(text, leave: true);
        Assert.Null(text.ToolTip);

        text.Text = "Contoso App 1.0";
        await Screen.Idle(200);
        Point(text);
        Assert.Null(text.ToolTip);

        // Several lines with room for one.
        text.TextWrapping = TextWrapping.Wrap;
        text.MaxHeight = 20;
        text.Text = "The version in Intune is newer than the one of this package, which was generated last month";
        await Screen.Idle(200);
        Point(text);
        Assert.Equal(text.Text, (text.ToolTip as TextBlock)?.Text);
        Point(text, leave: true);

        // What an element already says when it is pointed to stays.
        text.ToolTip = "The folder of the packages";
        Point(text);
        Assert.Equal("The folder of the packages", text.ToolTip);
        Point(text, leave: true);
        Assert.Equal("The folder of the packages", text.ToolTip);
    });

    // ------------------------------------------------------------------ colours

    private const string Script = "# Installs the application\nfunction Install-ADTDeployment {\n    [CmdletBinding()]\n    param([string]$Name = \"Contoso App\", [int]$Count = 42)\n    if ($Name -eq 'x') { return }\n    Start-ADTProcess -FilePath \"$PSScriptRoot\\setup.exe\" -ArgumentList '/S'\n}\n";

    private static double Luminance(Color c)
    {
        static double Part(byte b) { double v = b / 255.0; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        return 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B);
    }

    private static double Contrast(Color a, Color b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void A_script_can_be_read_in_both_themes(string theme) => Screen.Run(async () =>
    {
        try
        {
            ThemeManager.Initialize(theme);
            var window = new TextViewerWindow("Script", Script);
            window.Show();
            await Screen.Idle(250);
            var editor = Tree(window).OfType<TextEditor>().Single();
            // What is really behind the text: a pixel of the empty part of the editor.
            var picture = new RenderTargetBitmap((int)editor.ActualWidth, (int)editor.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            picture.Render(editor);
            var pixel = new byte[4];
            picture.CopyPixels(new Int32Rect((int)editor.ActualWidth - 60, (int)editor.ActualHeight - 60, 1, 1), pixel, 4, 0);
            Assert.True(pixel[3] == 255, "The editor has no background of its own.");
            var background = Color.FromRgb(pixel[2], pixel[1], pixel[0]);
            Assert.True(theme == "Dark" ? Luminance(background) < 0.1 : Luminance(background) > 0.8, $"The background of the script is {background} in the {theme} theme.");
            var unreadable = editor.SyntaxHighlighting.NamedHighlightingColors
                .Select(c => (c.Name, Colour: (c.Foreground?.GetBrush(null) as SolidColorBrush)?.Color ?? ((SolidColorBrush)editor.Foreground).Color))
                .Append((Name: "text", Colour: ((SolidColorBrush)editor.Foreground).Color))
                .Where(c => Contrast(c.Colour, background) < 4.5).Select(c => $"{c.Name} {c.Colour} {Contrast(c.Colour, background):0.0}:1").ToList();
            Assert.True(unreadable.Count == 0, "Hard to read: " + string.Join(", ", unreadable));
        }
        finally { ThemeManager.Initialize("Light"); }
    });

    // ------------------------------------------------------------------ slow files

    /// <summary>The longest time the window did not answer while something ran.</summary>
    private static async Task<TimeSpan> Silence(Func<Task> work)
    {
        var worst = TimeSpan.Zero;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var beat = new DispatcherTimer(TimeSpan.FromMilliseconds(20), DispatcherPriority.Normal, (s, e) => { if (watch.Elapsed > worst) worst = watch.Elapsed; watch.Restart(); }, Dispatcher.CurrentDispatcher);
        beat.Start();
        try { await work(); await Task.Delay(100); }
        finally { beat.Stop(); }
        return worst;
    }

    [Fact]
    public void A_server_that_does_not_answer_does_not_stop_the_window() => Screen.Run(async () =>
    {
        // An address of the range kept for examples: Windows takes about 20 seconds to give up on it.
        const string Gone = @"\\192.0.2.1\share\";
        var main = new MainWindow();
        var editor = main.Editor;
        editor.LoadSettings(new PackageSettings { AppName = "Contoso App", AppVersion = "1.0", InstallerPath = Gone + "setup.exe", InstallerType = "EXE", InstallArgs = "/S" });
        var worst = await Silence(async () =>
        {
            editor.TxtLogo.Text = Gone + "logo.png";
            await Task.Delay(100);
            editor.GoStep(7);
            await Task.Delay(500);
            Screen.Press(editor, "Generate_Click");
            // Waiting for the server can be given up (Windows may have remembered that it does not answer: then there is no wait).
            bool Checking() => Screen.Field<bool>(editor, "_checking");
            await Screen.Until(() => !Checking() || main.BusyOverlay.Visibility == Visibility.Visible, "the window to say what it waits for");
            if (Checking()) Screen.Click(main.BusyCancel);
            await Screen.Until(() => !Checking(), "the wait to be given up", 10);
        });
        Assert.True(worst < TimeSpan.FromSeconds(3), $"The window did not answer for {worst.TotalSeconds:0.0} s.");
        Assert.False(editor.IsBuilding);
        Assert.Equal(Visibility.Collapsed, main.BusyOverlay.Visibility);
    });

    [Fact]
    public void A_kit_or_a_package_of_a_server_that_does_not_answer_does_not_stop_the_window() => Screen.Run(async () =>
    {
        var main = new MainWindow();
        // One address for each: Windows remembers for a while which server did not answer.
        string Gone(int host) => $@"\\192.0.2.{host}\share\";
        void Press(string click, PackageHistoryItem item) => typeof(PackagesView).GetMethod(click, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(main.Packages, new object[] { new Button { Tag = item }, new RoutedEventArgs() });
        foreach (var (what, work) in new (string, Action)[]
        {
            ("a file opened", () => _ = main.OpenFileAsync(Gone(2) + "kit.json")),
            ("a kit", () => _ = main.Catalog.LoadBatchKitFileAsync(Gone(3) + "kit.j365batch.json")),
            ("the instructions of a package", () => Press("Instructions_Click", new PackageHistoryItem { AppName = "Contoso App", Folder = Gone(4), SummaryHtml = Gone(4) + "instructions.html" })),
            ("the deletion of a package", () => Press("Delete_Click", new PackageHistoryItem { AppName = "Contoso App", Folder = Gone(5) + "Contoso App 1.0" })),
        })
        {
            var worst = await Silence(async () => { work(); await Task.Delay(1000); });
            Assert.True(worst < TimeSpan.FromSeconds(3), $"The window did not answer for {worst.TotalSeconds:0.0} s: {what}.");
        }
        // Nothing is asked about a package that is not there (a kit that could not be read may have said so already).
        Assert.DoesNotContain(T("Packages_ConfirmDeleteForever", "Contoso App", Gone(5) + "Contoso App 1.0"), Screen.Questions);
    });

    [Theory]
    [InlineData("setup.msi", true)]
    [InlineData("SETUP.EXE", true)]
    [InlineData("kit.j365batch.json", true)]
    [InlineData("notes.txt", false)]
    [InlineData("", false)]
    public void What_is_dragged_over_the_window_is_judged_by_its_name(string file, bool expected)
        // Asked for every movement of the mouse: the disk (or the server) is only asked when it is dropped.
        => Assert.Equal(expected, MainWindow.IsSupportedWindowDrop(file.Length == 0 ? file : @"\\192.0.2.6\share\" + file));

    // ------------------------------------------------------------------ settings

    [Fact]
    public void New_defaults_of_signing_and_of_the_folder_reach_the_open_package() => Screen.Run(async () =>
    {
        using var tmp = new TempFolder();
        var main = new MainWindow();
        await main.Editor.AnalyzeFileAsync(SampleInstallers.Contoso1);
        Assert.False(main.Editor.ChkSignScripts.IsChecked);
        main.Navigate("settings");
        main.Settings.ChkAutoSign.IsChecked = true;
        main.Settings.TxtOutput.Text = tmp.Path;
        Screen.Press(main.Settings, "Save_Click");
        Assert.True(main.Editor.ChkSignScripts.IsChecked);
        Assert.Contains(tmp.Path, main.Editor.FooterInfo.Text);
    });

    [Fact]
    public void Settings_that_could_not_be_read_are_said_on_the_screen() => Screen.Run(async () =>
    {
        Json.Save(AppPaths.ConfigFile, new AppConfig { CompanyName = "Contoso" });
        MainWindow main;
        // Held by another program (a backup, an antivirus) when the application starts.
        using (new FileStream(AppPaths.ConfigFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            typeof(ConfigStore).GetField("_current", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, null);
            main = new MainWindow();
            main.Show();
            await Screen.Until(() => Screen.Toasts(main).Any(t => t.Contains("config.json")), "the notice");
        }
        var session = ConfigStore.Current;
        Assert.NotEqual("Contoso", session.CompanyName);
        // The first save writes what was changed in this session over what the file holds, not over the defaults.
        session.WelcomeMessage = "Hello";
        Assert.True(ConfigStore.Save());
        var saved = Json.Load<AppConfig>(AppPaths.ConfigFile);
        Assert.Equal(("Contoso", "Hello"), (saved.CompanyName, saved.WelcomeMessage));
        Assert.Equal(("Contoso", "Hello"), (session.CompanyName, session.WelcomeMessage));
        Assert.Empty(Directory.GetFiles(AppPaths.Data, "config.json.bad-*"));
    });

    // ------------------------------------------------------------------ the status of an app

    private static AppDeployment Status(int devices)
    {
        var d = new AppDeployment { AppId = "app", Name = "Contoso App", Version = "1.0", ReportRead = true, AssignmentsRead = true, Total = devices };
        for (int i = 0; i < devices; i++)
            d.Devices.Add(new DeviceInstallStatus { Device = $"PC-{i:0000}", User = $"user{i}@contoso.com", Outcome = i % 7 == 0 ? InstallOutcome.Failed : InstallOutcome.Installed, ErrorCode = i % 7 == 0 ? "0x87D1041C" : "", Changed = DateTime.Now.AddMinutes(-i) });
        return d;
    }

    [Fact]
    public void The_list_of_devices_waits_for_the_end_of_the_typing() => Screen.Run(async () =>
    {
        var window = new AppStatusWindow("app", "Contoso App", null, Status(2000));
        window.Show();
        await Screen.Idle(300);
        var host = Screen.Field<StackPanel>(window, "_deviceHost");
        var search = Tree(window).OfType<TextBox>().Single();
        var before = host.Children[0];
        foreach (char c in "PC-0123") { search.Text += c; await Task.Delay(20); }
        Assert.Same(before, host.Children[0]);
        await Screen.Until(() => !ReferenceEquals(before, host.Children[0]), "the filtered list", 5);
        Assert.Contains("PC-0123", Screen.All<TextBlock>(host).Select(t => t.Text));
        Assert.DoesNotContain("PC-0001", Screen.All<TextBlock>(host).Select(t => t.Text));
        window.Close();
    });

    [Fact]
    public void A_report_opens_in_columns_in_the_Excel_of_the_country()
    {
        // Excel splits the columns of a .csv by the list separator of Windows: a semicolon in Brazil and most of Europe.
        var item = new BatchItem(new CatalogApp { Id = "Contoso.App", Name = "Contoso; App", Version = "1.0" }, null);
        string[] lines = BatchPackager.CsvReport(new[] { item }, ";").Split("\r\n");
        Assert.StartsWith("\"Contoso; App\";1.0;", lines[1]);
        Assert.Equal(4, lines[0].Count(c => c == ';'));
        Assert.StartsWith("PC-0000;user0@contoso.com;Failed;", IntuneAppStatus.FormatCsv(Status(1), o => o.ToString(), ";").Split("\r\n")[1]);
        Assert.Contains(TextFiles.ListSeparator, new[] { ",", ";", "\t", "|" });
        // The reports read by programs keep the comma.
        Assert.StartsWith("\"Contoso; App\",1.0,", BatchPackager.CsvReport(new[] { item }).Split("\r\n")[1]);
    }
}
