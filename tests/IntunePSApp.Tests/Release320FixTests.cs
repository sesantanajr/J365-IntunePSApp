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
        public void A_new_version_replaces_a_pattern_that_only_finds_the_old_one(string pattern, string oldVersion, string newVersion, string suggested, string expected)
        {
            var s = new PackageSettings { AppVersion = oldVersion, UninstallPattern = pattern, DetectionNamePattern = pattern, InstallerType = "EXE" };
            InstallerAnalyzer.ApplyNewVersion(s, new InstallerInfo { Path = "x.exe", Type = "EXE", AppVersion = newVersion, UninstallPattern = suggested });
            Assert.Equal(expected, s.UninstallPattern);
            Assert.Equal(expected, s.DetectionNamePattern);
            Assert.Equal(newVersion, s.AppVersion);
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
