using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using J365.IntunePSApp.Core;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: the update of the application, the icon read with 7-Zip and the downloads of a batch.</summary>
public class Release320MaintenanceTests
{
    // ------------------------------------------------------------------ update of the application

    [Fact]
    public void An_update_only_replaces_the_files_that_came_with_the_application()
    {
        using var tmp = new TempFolder();
        string zip = Path.Combine(tmp.Path, "release.zip");
        string root = Repo.Root;
        // The files of the zip, as the workflow of the release packs them: the executable knows each one.
        string packed = Regex.Match(File.ReadAllText(Path.Combine(root, ".github", "workflows", "build.yml")), @"Copy-Item (README\.md[^\r\n]*) publish/").Groups[1].Value;
        var names = packed.Split(',', StringSplitOptions.TrimEntries);
        Assert.Equal(names.Order(), AppUpdater.CompanionFiles.Order());
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
            foreach (var n in names)
            {
                using var w = new StreamWriter(z.CreateEntry(n).Open());
                w.Write("new " + n);
            }

        // The executable copied into a folder of somebody else's project: nothing there is of this application.
        string project = Path.Combine(tmp.Path, "project");
        Directory.CreateDirectory(project);
        foreach (var n in names) File.WriteAllText(Path.Combine(project, n), "# Contoso packages\r\n\r\nPackages of the Contoso workstations.\r\n");
        File.WriteAllText(Path.Combine(project, "README.md"), "# Contoso packages\r\n\r\n" + new string('x', 1200) + "\r\nMade with J365 IntunePSApp.\r\n");
        AppUpdater.RefreshCompanionFiles(zip, project);
        Assert.All(names, n => Assert.StartsWith("# Contoso packages", File.ReadAllText(Path.Combine(project, n))));
        // Files that only speak of it, and one of ours where somebody wrote something: an update deleted them without a copy.
        var theirs = new Dictionary<string, string>
        {
            ["README.md"] = "# How we use J365 IntunePSApp at Contoso\r\n\r\nThe executable is in this folder.\r\n",
            ["CHANGELOG.md"] = "# Changelog\r\n\r\n- 7-Zip 26.06, packaged with J365 IntunePSApp (Jornada 365)\r\n",
            ["LICENSE"] = File.ReadAllText(Path.Combine(root, "LICENSE")).Replace("Copyright (c) 2026", "Copyright (c) 2026 Contoso, after"),
            ["NOTICE.md"] = File.ReadAllText(Path.Combine(root, "NOTICE.md")) + "\r\nInstalled by the service desk on 2026-12-01.\r\n"
        };
        foreach (var (n, text) in theirs) File.WriteAllText(Path.Combine(project, n), text);
        AppUpdater.RefreshCompanionFiles(zip, project);
        Assert.All(theirs, t => Assert.Equal(t.Value, File.ReadAllText(Path.Combine(project, t.Key))));

        // A portable copy: the files of this release are recognised and stay current.
        string portable = Path.Combine(tmp.Path, "portable");
        Directory.CreateDirectory(portable);
        foreach (var n in names) File.Copy(Path.Combine(root, n), Path.Combine(portable, n));
        AppUpdater.RefreshCompanionFiles(zip, portable);
        Assert.All(names, n => Assert.Equal("new " + n, File.ReadAllText(Path.Combine(portable, n))));
    }

    [Fact]
    public void A_renamed_copy_is_still_this_application()
    {
        using var tmp = new TempFolder();
        string exe = Path.Combine(AppContext.BaseDirectory, AppUpdater.ExeName);
        string renamed = Path.Combine(tmp.Path, "Packager.exe");
        File.Copy(exe, renamed);
        Assert.True(AppUpdater.IsThisApplication(exe));
        Assert.True(AppUpdater.IsThisApplication(renamed));
        Assert.False(AppUpdater.IsThisApplication(Path.Combine(Environment.SystemDirectory, "cmd.exe")));
        Assert.False(AppUpdater.IsThisApplication(Path.Combine(tmp.Path, "missing.exe")));
    }

    [Fact]
    public void What_an_update_leaves_behind_is_found_under_the_name_of_the_copy()
    {
        using var tmp = new TempFolder();
        var started = DateTime.UtcNow.AddMinutes(-1);
        foreach (var n in new[] { "Packager.exe", "Packager.exe.old", "Packager.exe.638000000000000000.old", "Packager.exe.new", "Packager.exe.new.part", "notes.old", "Other.exe.old" })
            File.WriteAllText(Path.Combine(tmp.Path, n), "x");
        // A download that started before this process is a leftover; one of now is not.
        File.SetLastWriteTimeUtc(Path.Combine(tmp.Path, "Packager.exe.new"), started.AddHours(-1));
        Assert.Equal(new[] { "Packager.exe.638000000000000000.old", "Packager.exe.new", "Packager.exe.old" },
            AppUpdater.LeftBehind(tmp.Path, "Packager.exe", started).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal));
    }

    // ------------------------------------------------------------------ 7-Zip

    /// <summary>A stand-in for 7z.exe: a listing for "l", a file with the name of the entry for "e".</summary>
    private static string SevenZip(TempFolder tmp, string listing, string before = "")
    {
        string list = tmp.File("listing.txt", listing);
        return tmp.File("7z.cmd", "@echo off\r\n" + before
            + $"if \"%1\"==\"l\" (type \"{list}\" & exit /b 0)\r\n"
            + "set out=%~3\r\n"
            + ":next\r\nif \"%~2\"==\"\" goto done\r\nset name=%~2\r\nshift\r\ngoto next\r\n:done\r\n"
            + "echo %name%> \"%out:~2%\\inner.exe\"\r\n");
    }

    [Fact]
    public void The_largest_program_inside_the_installer_gives_the_icon()
    {
        // Each record ends with an empty line; the sizes used to go to the record after the one they belong to.
        using var tmp = new TempFolder();
        string zip = SevenZip(tmp, "Path = small.exe\r\nSize = 1000\r\nPacked Size = 1\r\n\r\nPath = readme.txt\r\nSize = 90000\r\n\r\nPath = app\\Main.exe\r\nSize = 50000\r\n\r\nPath = tool.exe\r\nSize = 3000\r\n\r\n");
        string installer = tmp.File("setup.exe", "MZ");
        var found = ArchiveHelper.ExtractInnerExecutables(installer, Path.Combine(tmp.Path, "work"), 2, zip);
        Assert.Equal(new[] { @"app\Main.exe", "tool.exe" }, found.Select(f => File.ReadAllText(f).Trim()));
    }

    [Fact]
    public void A_7Zip_that_waits_does_not_hold_the_package()
    {
        // An encrypted archive asks for its password: nobody is there to answer, and the time limit never came.
        using var tmp = new TempFolder();
        string zip = SevenZip(tmp, "Path = app.exe\r\nSize = 10\r\n\r\n", "ping -n 30 127.0.0.1 >nul\r\n");
        string installer = tmp.File("setup.exe", "MZ");
        var watch = Stopwatch.StartNew();
        Assert.Empty(ArchiveHelper.ExtractInnerExecutables(installer, Path.Combine(tmp.Path, "work"), 2, zip, TimeSpan.FromSeconds(1)));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(15), watch.Elapsed.ToString());
    }

    [Fact]
    public void A_question_of_7Zip_finds_nobody()
    {
        // The standard input is closed: a program that reads it gets the end of the file at once.
        using var tmp = new TempFolder();
        string zip = SevenZip(tmp, "Path = app.exe\r\nSize = 10\r\n\r\n", "set /p password=Enter password: 1>&2\r\n");
        string installer = tmp.File("setup.exe", "MZ");
        Assert.Single(ArchiveHelper.ExtractInnerExecutables(installer, Path.Combine(tmp.Path, "work"), 2, zip, TimeSpan.FromSeconds(20)));
    }

    // ------------------------------------------------------------------ downloads of a batch

    [Fact]
    public async Task An_installer_downloaded_in_advance_is_not_asked_for_twice()
    {
        var file = new byte[200_000];
        new Random(7).NextBytes(file);
        string sha = Convert.ToHexString(SHA256.HashData(file));
        int first = 0, second = 0;
        using var server = new ScriptedServer(async (ctx, n) =>
        {
            bool one = ctx.Request.Url.AbsolutePath.Contains("first");
            if (one) Interlocked.Increment(ref first); else Interlocked.Increment(ref second);
            await Task.Delay(one ? 50 : 1500);
            await ScriptedServer.SendAsync(ctx, file, "\"v1\"");
        });
        string round = Guid.NewGuid().ToString("N")[..8];
        CatalogApp App(string name)
        {
            var app = new CatalogApp { Id = $"Contoso.{name}{round}", Name = $"Contoso {name} {round}", Publisher = "Contoso", Version = "1.0" };
            app.Installers = new List<CatalogInstaller> { new CatalogInstaller { Url = $"{server.Base}{name}/{name}{round}.exe", Sha256 = sha, Type = "exe", Arch = "x64", Scope = "machine" } };
            return app;
        }
        var a = App("first");
        var b = App("second");
        var store = new CatalogApp { Id = "9NBLGGH4NNS1", Name = "Contoso Store", Publisher = "Contoso", IsStore = true };
        var items = new[] { new BatchItem(a, a.Installers[0]), new BatchItem(store, null), new BatchItem(b, b.Installers[0]) };
        // Unknown switches: both items stop after the analysis, so only the downloads count here.
        await BatchPackager.RunAsync(items, new BatchOptions(), CancellationToken.None);
        Assert.All(items, i => Assert.True(i.IsFinished, i.Message));
        Assert.Equal(sha, Hashing.Sha256File(items[2].InstallerFile));
        Assert.Equal((1, 1), (first, second));
    }
}
