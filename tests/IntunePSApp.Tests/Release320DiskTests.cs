using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using J365.IntunePSApp.Core;
using Xunit;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Tests;

/// <summary>3.2.0: a package takes less of the disk while it is made, and one that does not fit is said before the work starts.</summary>
public sealed class Release320DiskTests : IDisposable
{
    private const long MB = 1024 * 1024;
    private readonly Func<string, long?> _free = DiskSpace.Free;
    private readonly TempFolder _tmp = new();

    public void Dispose() { DiskSpace.Free = _free; _tmp.Dispose(); }

    /// <summary>A file of zeros of a given size: what counts here is its name and its length.</summary>
    private string Sized(string name, long bytes)
    {
        string path = _tmp.File(name);
        using var f = File.OpenWrite(path);
        f.SetLength(bytes);
        return path;
    }

    [Fact]
    public void The_zip_is_gone_before_the_package_is_written()
    {
        Sized(@"src\Files\setup.exe", 10 * MB);
        _tmp.File(@"src\" + IntuneWinBuilder.SetupFile, "launcher");
        string output = Path.Combine(_tmp.Path, "app.intunewin");
        var before = Directory.GetDirectories(AppPaths.Temp, "_intunewin_*");
        var copies = new List<string>();
        IntuneWinBuilder.BuildNative(Path.Combine(_tmp.Path, "src"), IntuneWinBuilder.SetupFile, output, default, _ =>
        {
            if (File.Exists(output)) copies.Add(string.Join(" + ", Directory.GetDirectories(AppPaths.Temp, "_intunewin_*").Except(before).SelectMany(Directory.GetFiles).Select(Path.GetFileName)));
        });
        Assert.NotEmpty(copies);
        Assert.All(copies, c => Assert.True(c is "IntunePackage.intunewin" or "", c));
        Assert.True(IntuneWinBuilder.Validate(output).Valid);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]  // the whole folder of the installer
    public async Task A_package_that_does_not_fit_on_the_disk_is_said_before_the_work_starts(bool folder)
    {
        var s = new PackageSettings
        {
            AppName = "Contoso App", AppVersion = "1.0", DetectionVersion = "1.0", UninstallPattern = "Contoso App*", OutputRoot = Path.Combine(_tmp.Path, "packages"),
            InstallerType = "EXE", InstallerPath = Sized(@"source\setup.exe", 40 * MB), InstallArgs = "/S", UninstallExeArgs = "/S", IncludeInstallerFolder = folder
        };
        s.ExtraFiles.Add(Sized("languages.cab", 60 * MB));
        if (folder) Sized(@"source\data1.cab", 100 * MB);
        long needed = (folder ? 200 : 100) * MB * 28 / 10;
        DiskSpace.Free = _ => needed - 1;
        var ex = await Assert.ThrowsAsync<DiskSpaceException>(() => PackageBuilder.BuildAsync(s, true, CancellationToken.None));
        Assert.Equal(T("Err_DiskSpacePackage", Path.GetPathRoot(AppPaths.Temp), DiskSpace.Text(needed), DiskSpace.Text(needed - 1)), ex.Message);
        Assert.False(Directory.Exists(s.OutputRoot));  // nothing was copied
    }

    [Fact]
    public void Only_what_would_not_fit_is_refused()
    {
        string output = Path.Combine(_tmp.Path, "packages");
        string Refused(long content, long? temporary, long? packages)
        {
            DiskSpace.Free = f => f.StartsWith(output, StringComparison.OrdinalIgnoreCase) ? packages : temporary;
            try { DiskSpace.RequireForPackage(AppPaths.Temp, output, content); return null; }
            catch (DiskSpaceException ex) { return ex.Message; }
        }
        // One disk: the copy of the content, then the zip and its encrypted copy (or the encrypted copy and the package).
        Assert.NotNull(Refused(1000, 2799, 2799));
        Assert.Null(Refused(1000, 2800, 2800));
        // Two disks: the working copies in one, the copy of the content and the package in the other.
        Assert.NotNull(Refused(1000, 1799, 9000));
        Assert.NotNull(Refused(1000, 9000, 1899));
        Assert.Null(Refused(1000, 1800, 1900));
        // Nobody says how much there is, or nothing in the package is large.
        Assert.Null(Refused(1000, null, null));
        Assert.Null(Refused(0, 5, 5));
    }

    [Fact]
    public void What_a_packager_makes_smaller_is_not_counted()
    {
        var files = new[] { Sized("setup.exe", 20 * MB), Sized("data.bin", 500 * MB), Sized("disc.iso", 300 * MB), Sized("small.msi", MB) };
        Assert.Equal(20 * MB, IntuneWinBuilder.DenseBytes(files));
    }
}
