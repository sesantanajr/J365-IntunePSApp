using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using Xunit;

namespace J365.IntunePSApp.Tests
{
    /// <summary>The defects corrected in 3.2.0, one region each.</summary>
    public class Release320NameTests
    {
        [Theory]
        [InlineData("HeavyLoad V4.0 (64 bit)", "HeavyLoad")]
        [InlineData("Inno Setup version 6.7.3", "Inno Setup")]
        [InlineData("PuTTY release 0.85 (64-bit)", "PuTTY")]
        [InlineData("TAMRON Lens Utility Ver 5.0", "TAMRON Lens Utility")]
        [InlineData("ELAN_7.1", "ELAN")]
        [InlineData("QuPath-0.7.1", "QuPath")]
        [InlineData("scilab-2027.0.0 (64-bit)", "scilab")]
        [InlineData("eufyMake Studio V_1.5.26.2_E1.8.0", "eufyMake Studio")]
        [InlineData("OpenModelica1.26.3-64bit", "OpenModelica")]
        [InlineData("Java 8 Update 513 (64-bit)", "Java 8")]
        // The numbers that belong to the name stay.
        [InlineData("PyPy3.11", "PyPy3.11")]
        [InlineData("WindowsAppRuntime.1.5", "WindowsAppRuntime.1.5")]
        [InlineData("Lotus 1-2-3 File Converter", "Lotus 1-2-3 File Converter")]
        [InlineData("Milestones Professional 2019-64", "Milestones Professional")]
        [InlineData("Microsoft Visual C++ 2015-2022 Redistributable (x64) - 14.44.35211", "Microsoft Visual C++")]
        [InlineData("Duplicacy Command Line Version", "Duplicacy Command Line Version")]
        [InlineData("v1.2", "v1.2")]
        [InlineData("0.2.0", "0.2.0")]
        public void CleanAppName_leaves_the_version_out_however_the_vendor_wrote_it(string input, string expected)
            => Assert.Equal(expected, Names.CleanAppName(input));

        // The pattern must find the next version of the same product and nothing else: "ELAN*" would also match (and remove)
        // the touchpad driver "ELAN Touchpad", so a version that is glued to the name becomes "any number".
        [Theory]
        [InlineData("7-Zip 26.06 (x64 edition)", "26.06", "7-Zip*")]
        [InlineData("HeavyLoad V4.0 (64 bit)", "4.0", "HeavyLoad*")]
        [InlineData("Inno Setup version 6.7.3", "6.7.3", "Inno Setup version*")]
        [InlineData("ELAN_7.1", "7.1", "ELAN_[0-9]*")]
        [InlineData("QuPath-0.7.1", "0.7.1", "QuPath-[0-9]*")]
        [InlineData("Nelson-1.16.0.5575 (64 bits)", "1.16.0.5575", "Nelson-[0-9]*")]
        [InlineData("VisIt3.4.2_x64", "3.4.2", "VisIt[0-9]*")]
        [InlineData("MonitorTest-V4.0", "4.0.1002", "MonitorTest-V[0-9]*")]
        [InlineData("Miniconda3 py314_26.10.0-0 (Python 3.14.10 64-bit)", "py314_26.10.0-0", "Miniconda3 py314_[0-9]*")]
        [InlineData("Java 8 Update 513 (64-bit)", "8.0.5130.9", "Java 8 Update [0-9]*")]
        // Series that live side by side keep the number of the series.
        [InlineData("PyPy3.11", "7.3.17", "PyPy3.11*")]
        [InlineData("WindowsAppRuntime.1.5", "1.5.9", "WindowsAppRuntime.1.5*")]
        // Without letters there would be nothing left to recognise the product by.
        [InlineData("v1.2", "1.2", "v1.2*")]
        [InlineData("0.2.0", "0.2.0", "0.2.0*")]
        [InlineData("ELAN_7.1", null, "ELAN_7.1*")]
        public void NamePattern_follows_the_next_versions_of_the_product_only(string name, string version, string expected)
        {
            string pattern = Names.NamePattern(name, version);
            Assert.Equal(expected, pattern);
            Assert.Matches(InstallerAnalyzer.WildcardToRegex(pattern), name);
        }

        [Fact]
        public void A_set_in_a_pattern_means_the_same_here_and_on_the_device()
        {
            var cases = new List<(string Pattern, string Name, bool Match)>
            {
                ("ELAN_[0-9]*", "ELAN_7.2", true), ("ELAN_[0-9]*", "ELAN Touchpad 15.7", false), ("ELAN_[0-9]*", "ELAN_x", false),
                ("App `[Beta`]*", "App [Beta] 2", true), ("App `[Beta`]*", "App B", false),
                ("Tool [a-c]?", "tool B1", true), ("Tool [a-c]?", "tool D1", false), ("Tool [ac]", "Tool b", false)
            };
            var here = cases.Select(c => InstallerAnalyzer.WildcardToRegex(c.Pattern).IsMatch(c.Name)).ToList();
            Assert.Equal(cases.Select(c => c.Match), here);
            string there = Ps.Run(string.Join("\n", cases.Select(c => $"[string]({ScriptGenerator.Lit(c.Name)} -like {ScriptGenerator.Lit(c.Pattern)})")));
            Assert.Equal(cases.Select(c => c.Match.ToString()), there.Split('\n').Select(l => l.Trim()));
        }

        // A project made until 3.1 may carry the version in the pattern: the package of the next version would look for
        // "HeavyLoad V4.0*" on a device that registers "HeavyLoad V4.1", and Intune would install it again for ever.
        [Theory]
        [InlineData("HeavyLoad V4.0*", "4.0", "4.1", "HeavyLoad*", "HeavyLoad*")]
        [InlineData("ELAN_7.1*", "7.1", "8.0", "ELAN_[0-9]*", "ELAN_[0-9]*")]
        [InlineData("Java 8 Update 513*", "8.0.5130.9", "8.0.5210.1", "Java 8 Update [0-9]*", "Java 8 Update [0-9]*")]
        // What the person wrote, and the series of the product, stay.
        [InlineData("Contoso HeavyLoad*", "4.0", "4.1", "HeavyLoad*", "Contoso HeavyLoad*")]
        [InlineData("Python 3.12*", "3.12.4", "3.12.5", "Python*", "Python 3.12*")]
        [InlineData("PyPy3.11*", "7.3.17", "7.3.18", "PyPy3.11*", "PyPy3.11*")]
        [InlineData("ELAN_7.1*", "7.1", "8.0", "", "ELAN_7.1*")]
        // No version of the application ever left a number after a space (none of the 17,162 names of the database gave one):
        // someone wrote it, to keep the versions side by side. "QGIS*" would remove the other one from every device.
        [InlineData("QGIS 3.44*", "3.44.14", "4.2.3", "QGIS*", "QGIS 3.44*")]
        [InlineData("Python 3.12*", "3.12.5", "3.13.1", "Python*", "Python 3.12*")]
        [InlineData("MySQL Server 8.0*", "8.0.40", "8.4.9", "MySQL Server*", "MySQL Server 8.0*")]
        public void A_new_version_replaces_a_pattern_that_only_finds_the_old_one(string pattern, string oldVersion, string newVersion, string suggested, string expected)
        {
            var s = new PackageSettings { AppVersion = oldVersion, UninstallPattern = pattern, DetectionNamePattern = pattern, InstallerType = "EXE" };
            InstallerAnalyzer.ApplyNewVersion(s, new InstallerInfo { Path = "x.exe", Type = "EXE", AppVersion = newVersion, UninstallPattern = suggested });
            Assert.Equal(expected, s.UninstallPattern);
            Assert.Equal(expected, s.DetectionNamePattern);
            Assert.Equal(newVersion, s.AppVersion);
        }

        private static void Project(TempFolder tmp, string folder, string id, string version, string arch = "x64", int schema = PackageSettings.CurrentSchema, string installer = "")
        {
            var s = new PackageSettings { AppName = "Contoso App", AppVersion = version, CatalogId = id, CatalogVersion = version, AppArch = arch, InstallerPath = installer, InstallerType = "EXE", SchemaVersion = schema };
            tmp.File(Path.Combine(folder, "project.json"), System.Text.Json.JsonSerializer.Serialize(s, Json.Options));
        }

        // The list said "new version" for the package of 1.0 even with the package of 2.0 next to it.
        [Fact]
        public void Only_the_newest_package_of_an_application_offers_the_update()
        {
            using var tmp = new TempFolder();
            using var catalog = TestCatalog.With(new CatalogApp { Id = "Contoso.App", Name = "Contoso App", Version = "3.0" }, new CatalogApp { Id = "Contoso.Done", Name = "Done", Version = "2.0" });
            Project(tmp, "App_1.0", "Contoso.App", "1.0");
            Project(tmp, "App_2.0", "Contoso.App", "2.0");
            Project(tmp, "App_1.5_arm64", "Contoso.App", "1.5", "arm64");
            Project(tmp, "Done_1.0", "Contoso.Done", "1.0");
            Project(tmp, "Done_2.0", "Contoso.Done", "2.0");
            var items = PackageBuilder.History(tmp.Path).ToDictionary(i => Path.GetFileName(i.Folder));
            Assert.Equal(new[] { "App_1.5_arm64", "App_2.0" }, items.Where(i => i.Value.HasUpdate).Select(i => i.Key).OrderBy(k => k, StringComparer.Ordinal));
            Assert.Equal("3.0", items["App_2.0"].LatestVersion);
            Assert.Equal("2.0", items["App_1.0"].NewerPackage);
            Assert.Equal("2.0", items["Done_1.0"].NewerPackage);
            Assert.Null(items["Done_2.0"].NewerPackage);
        }

        [Fact]
        public void A_package_whose_project_cannot_be_read_is_listed_with_the_reason()
        {
            using var tmp = new TempFolder();
            Project(tmp, "Good_1.0", "", "1.0");
            tmp.File(Path.Combine("Broken_2.0", "project.json"), "{ \"AppName\": \"Bro");
            tmp.File(Path.Combine("Not a package", "readme.txt"), "x");
            var items = PackageBuilder.History(tmp.Path).ToDictionary(i => Path.GetFileName(i.Folder));
            Assert.Equal(2, items.Count);
            Assert.False(items["Good_1.0"].HasProblem);
            var broken = items["Broken_2.0"];
            Assert.True(broken.HasProblem);
            Assert.Equal("Broken_2.0", broken.AppName);
            Assert.NotEmpty(broken.Problem);
            Assert.False(broken.CanPublish);
            Assert.False(broken.HasUpdate);
        }

        // Every visit to the page opened the installer of each package made before 3.1 (seconds for a large one on a share).
        [Fact]
        public void Listing_the_packages_does_not_open_their_installers()
        {
            using var tmp = new TempFolder();
            string installer = tmp.File("setup.exe", "MZ");
            Project(tmp, "Old_1.0", "", "1.0", schema: 3, installer: installer);
            string project = Path.Combine(tmp.Path, "Old_1.0", "project.json");

            using (new FileStream(installer, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.Equal("Contoso App", Assert.Single(PackageBuilder.History(tmp.Path)).AppName);
            Assert.Equal(3, PackageBuilder.ReadProject(project).SchemaVersion);               // read as it is...
            Assert.Equal(PackageSettings.CurrentSchema, PackageBuilder.LoadProject(project).SchemaVersion);   // ...and brought up to date only when opened
        }

        [Fact]
        public void A_pattern_made_only_of_wildcards_and_sets_is_too_generic()
        {
            using var tmp = new TempFolder();
            string installer = Path.Combine(tmp.Path, "setup.exe");
            File.WriteAllBytes(installer, new byte[] { 0x4D, 0x5A });
            var s = new PackageSettings { AppName = "App", AppVendor = "V", AppVersion = "1.0", InstallerPath = installer, InstallerType = "EXE", InstallArgs = "/S", UninstallPattern = "v[0-9]*" };
            Assert.Contains(PackageBuilder.Validate(s).Errors, e => e == Loc.T("Val_PatternTooGeneric", "v[0-9]*"));
        }
    }
}
