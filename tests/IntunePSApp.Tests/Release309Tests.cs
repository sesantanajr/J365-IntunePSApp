using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using Xunit;

namespace J365.IntunePSApp.Tests;

/// <summary>
/// 3.0.9, the fine-tuning of 3.0.8. Removed: the offline suite (bundled/ and runtime/, a 200-300 MB zip), MSIX and the
/// Microsoft Store workflow, the preset kits, the Proactive Remediations library, the portable-to-MSI wrapper, the
/// preview channel of the toolkit, the generated Tests folder, the score of the script check, --doctor and --sign.
/// Fixed: PSAppDeployToolkit 4.1.8 shown as "4.1.8-alpha1"; script signing (the detection script signed before the
/// .intunewin, the timestamp kept, the Intune signature check only when chosen); the publication back on Windows
/// PowerShell 5.1; the script check of HKCU paths of the toolkit's functions.
/// </summary>
public class Release309Tests
{
    [Fact]
    public void Version_is_current_everywhere()
    {
        string root = Repo.Root;
        string csproj = File.ReadAllText(Path.Combine(root, "src", "IntunePSApp", "IntunePSApp.csproj"));
        string manifest = File.ReadAllText(Path.Combine(root, "src", "IntunePSApp", "app.manifest"));
        Assert.Contains("<Version>3.0.10</Version>", csproj);
        Assert.Contains("<AssemblyVersion>$(Version).0</AssemblyVersion>", csproj);
        Assert.Contains("<FileVersion>$(Version).0</FileVersion>", csproj);
        Assert.Contains("<CETCompat>true</CETCompat>", csproj);
        Assert.Contains("version=\"3.0.10.0\"", manifest);
        Assert.Equal("3.0.10", AppInfo.Version);
        Assert.Contains("W11_25H2", PackageBuilder.MinimumOsOptions);
    }

    [Fact]
    public void The_offline_suite_MSIX_kits_remediations_and_wrapper_are_gone()
    {
        string root = Repo.Root;
        foreach (var dir in new[] { "assets", "store" })
            Assert.False(Directory.Exists(Path.Combine(root, dir)), dir);
        foreach (var file in new[] { "tools/Build-Msix.ps1", "tools/Stage-Bundle.ps1", ".github/workflows/msstore.yml", "docs/MICROSOFT-STORE.md",
                     "src/IntunePSApp/Core/RemediationsService.cs", "src/IntunePSApp/Core/MsiWrapperBuilder.cs", "src/IntunePSApp/Views/EnterpriseDialogs.cs" })
            Assert.False(File.Exists(Path.Combine(root, file)), file);

        // The release zip is the application again (about 60 MB), with no size floor.
        string build = File.ReadAllText(Path.Combine(root, ".github", "workflows", "build.yml"));
        Assert.Contains("Compress-Archive -Path publish/* -DestinationPath $app", build);
        Assert.DoesNotContain("Stage-Bundle", build);
        Assert.DoesNotContain("msix", build, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("200-300", build);

        string home = File.ReadAllText(Path.Combine(root, "src", "IntunePSApp", "Views", "HomeView.xaml"));
        Assert.DoesNotContain("StarterKits", home);
        Assert.DoesNotContain("Remediations", home);
        string settings = File.ReadAllText(Path.Combine(root, "src", "IntunePSApp", "Views", "SettingsView.xaml"));
        Assert.DoesNotContain("CmbPsadtChannel", settings);
        Assert.DoesNotContain("TrustDiagnostics", settings);

        var keys = Loc.Instance.Keys(Loc.EnglishCode).ToList();
        Assert.DoesNotContain(keys, k => k.StartsWith("Kit_") || k.StartsWith("Rem_") || k.StartsWith("MsiWrap_") || k.StartsWith("Settings_PsadtChannel")
            || k is "Home_StarterKits" or "Home_Remediations" or "Ed_WrapPortable" or "Trust_GenTests" or "Trust_OpenDiagnostics" or "Trust_AuditBtn");
        foreach (var code in new[] { Loc.EnglishCode, Loc.PortugueseCode })
            Lang.With(code, () => Assert.DoesNotContain(keys, k => Loc.Instance[k].Contains("Defender Shield", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Command_line_keeps_audit_and_catalog_search_and_documents_them()
    {
        string app = File.ReadAllText(Path.Combine(Repo.Root, "src", "IntunePSApp", "App.xaml.cs"));
        Assert.DoesNotContain("\"--doctor\"", app);
        Assert.DoesNotContain("\"--sign\"", app);
        Assert.Contains("\"--audit\"", app);
        Assert.Contains("\"--catalog-search\"", app);
        foreach (var code in new[] { Loc.EnglishCode, Loc.PortugueseCode })
            Lang.With(code, () =>
            {
                string help = Loc.Instance["Cli_Help"];
                Assert.Contains("--audit <", help);
                Assert.Contains("--catalog-search <", help);
            });
    }

    [Theory]
    [InlineData("@{\n    RootModule = 'PSAppDeployToolkit.psm1'\n    ModuleVersion = '4.1.8'\n    PrivateData = @{\n        PSData = @{\n            # Prerelease = 'alpha1'\n        }\n    }\n}", "4.1.8")]
    [InlineData("@{\n    ModuleVersion = '4.2.0'\n    PrivateData = @{\n        PSData = @{\n            Prerelease = 'rc2'\n        }\n    }\n}", "4.2.0-rc2")]
    [InlineData("@{\n    ModuleVersion = \"4.0.6\"\n}", "4.0.6")]
    [InlineData("@{\n    RootModule = 'PSAppDeployToolkit.psm1'\n}", null)]
    public void Toolkit_version_ignores_the_commented_example_tag(string psd1, string expected)
        => Assert.Equal(expected, ToolsService.ManifestVersion(psd1));

    [Fact]
    public void Copies_named_4_1_8_alpha1_get_their_name_back_and_previews_are_not_used()
    {
        string psadt = ToolsService.PsadtBase;
        Directory.CreateDirectory(psadt);
        string proper = Path.Combine(psadt, "4.1.8");
        bool hadProper = Directory.Exists(proper);
        string mislabeled = FakeToolkit(psadt, "4.1.8-alpha1", "ModuleVersion = '4.1.8'\n    # Prerelease = 'alpha1'");
        string preview = FakeToolkit(psadt, "4.2.0-rc2", "ModuleVersion = '4.2.0'\n    Prerelease = 'rc2'");
        try
        {
            string local = ToolsService.LocalPsadt();
            Assert.NotNull(local);
            Assert.DoesNotContain("-", Path.GetFileName(local));
            Assert.False(Directory.Exists(mislabeled));
            Assert.True(Directory.Exists(proper));
            // A genuine pre-release keeps its folder; it is only never chosen for a package.
            Assert.True(Directory.Exists(preview));
        }
        finally
        {
            if (!hadProper) try { Directory.Delete(proper, true); } catch { }
            try { Directory.Delete(mislabeled, true); } catch { }
            try { Directory.Delete(preview, true); } catch { }
        }
    }

    private static string FakeToolkit(string root, string name, string manifestLines)
    {
        string dir = Path.Combine(root, name);
        Directory.CreateDirectory(Path.Combine(dir, "PSAppDeployToolkit"));
        File.WriteAllText(Path.Combine(dir, "Invoke-AppDeployToolkit.ps1"), Fakes.Template);
        File.WriteAllText(Path.Combine(dir, "PSAppDeployToolkit", "PSAppDeployToolkit.psd1"), "@{\n    " + manifestLines + "\n}\n");
        return dir;
    }

    [Fact]
    public void Only_stable_toolkit_releases_are_downloaded()
    {
        const string json = """
        [
          { "tag_name": "4.2.0-rc2", "prerelease": true, "draft": false,
            "assets": [ { "name": "PSAppDeployToolkit_Template_v4.7z", "browser_download_url": "https://example.test/rc2.7z" } ] },
          { "tag_name": "4.1.9", "prerelease": false, "draft": true,
            "assets": [ { "name": "PSAppDeployToolkit_Template_v4.zip", "browser_download_url": "https://example.test/draft.zip" } ] },
          { "tag_name": "4.1.8", "prerelease": false, "draft": false,
            "assets": [
              { "name": "PSAppDeployToolkit_Template_v4_ZeroConfig.zip", "browser_download_url": "https://example.test/zeroconfig.zip" },
              { "name": "PSAppDeployToolkit_Template_v4.zip", "browser_download_url": "https://example.test/v4.zip" }
            ] }
        ]
        """;
        var release = ToolsService.ParsePsadtReleases(json);
        Assert.Equal("4.1.8", release?.Version);
        Assert.Equal("https://example.test/v4.zip", release?.Url);

        // A stable 4.2 ships its template as .7z.
        const string json42 = """[ { "tag_name": "4.2.0", "prerelease": false, "draft": false, "assets": [ { "name": "PSAppDeployToolkit_Template_v4.7z", "browser_download_url": "https://example.test/v42.7z" } ] } ]""";
        Assert.Equal("https://example.test/v42.7z", ToolsService.ParsePsadtReleases(json42)?.Url);
        Assert.Null(ToolsService.ParsePsadtReleases("[]"));
        Assert.Null(ToolsService.ParsePsadtReleases("not json"));
    }

    [Fact]
    public void Signing_never_turns_on_the_signature_check_of_Intune()
    {
        // Intune checks the signature of the detection script only with -EnforceSignatureCheck, chosen in the dialog.
        string publish = PackageBuilder.EmbeddedText("Publish-ToIntune.ps1");
        Assert.Contains("enforceSignatureCheck = [bool]$EnforceSignatureCheck", publish);
        Assert.DoesNotContain("$app.enforceSignatureCheck", publish);
        Assert.Null(typeof(IntuneAppMetadata).GetProperty("EnforceSignatureCheck"));
        Assert.Null(typeof(PackageSettings).GetProperty("EnforceSignatureCheck"));

        var batch = new BatchOptions { SignScripts = true };
        Assert.False(batch.PublishOptions(false).EnforceSignatureCheck);
        var s = Fakes.Settings();
        BatchPackager.ApplyOptions(s, batch);
        Assert.True(s.SignScripts);
        Assert.True(new AppConfig { AutoSignPackages = true }.NewPackage().SignScripts);

        // The option of the dialog exists only for a signed detection script.
        using var tmp = new TempFolder();
        tmp.File("Detection_App.ps1", "exit 0");
        Assert.False(PackageSigner.DetectionScriptSigned(tmp.Path));
        tmp.File("Detection_App.ps1", "exit 0\r\n\r\n# SIG # Begin signature block\r\n# MIIF\r\n# SIG # End signature block\r\n");
        Assert.True(PackageSigner.DetectionScriptSigned(tmp.Path));
    }

    [Fact]
    public void The_signing_command_parses_and_keeps_the_timestamp()
    {
        string command = PackageSigner.SignCommand;
        Ps.AssertParses(command);
        Assert.DoesNotContain("\"", command);
        Assert.Contains("-TimestampServer $tsa", command);
        Assert.Contains("TimeStamperCertificate", command);
        Assert.Contains("Get-AuthenticodeSignature", command);
    }

    [Fact]
    public void The_Intune_guide_uses_profiles_that_exist()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Contoso Intune Code Signing", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid(PackageSigner.CodeSigningOid) }, true));
        using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        string guide = PackageSigner.IntuneGuide(cert, "contoso.cer");
        Assert.Contains("./Device/Vendor/MSFT/RootCATrustedCertificates/TrustedPublisher/" + cert.Thumbprint + "/EncodedCertificate", guide);
        Assert.Contains(Convert.ToBase64String(cert.Export(X509ContentType.Cert)), guide);
        Assert.Contains("Computer certificate store - Root", guide);
        Assert.Contains("(self-signed)", guide);
        Assert.DoesNotContain("Defender", guide);
    }

    [Fact]
    public void A_script_is_signed_with_a_certificate_of_this_computer()
    {
        // Creates a certificate in the store of the current user: only on the build machine of GitHub, never on a developer's.
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true") return;
        using var cert = PackageSigner.CreateSelfSignedCodeSigningCert("J365 Test Code Signing " + Guid.NewGuid().ToString("N")[..8], 1, softwareOnly: true);
        try
        {
            using var tmp = new TempFolder();
            string script = tmp.File("Detection_Test.ps1", "Write-Output 'Installed'\r\nexit 0\r\n");
            var signed = PackageSigner.SignScriptFile(script, cert.Thumbprint, timestampUrl: "");
            if (!signed.Ok) Assert.Fail(signed.Error + Environment.NewLine + Diagnose(cert.Thumbprint));
            Assert.Contains("J365 Test Code Signing", signed.Signer);
            Assert.True(PackageSigner.HasSignatureBlock(script));
            Assert.True(PackageSigner.DetectionScriptSigned(tmp.Path));
            Ps.AssertParses(File.ReadAllText(script));
        }
        finally
        {
            using (var store = new X509Store(StoreName.My, StoreLocation.CurrentUser))
            {
                store.Open(OpenFlags.ReadWrite);
                store.Remove(cert);
            }
            try { (cert.GetRSAPrivateKey() as RSACng)?.Key.Delete(); } catch { }
        }
    }

    /// <summary>What Windows PowerShell sees of the certificate stores, for the message of a failed signing.</summary>
    private static string Diagnose(string thumbprint)
    {
        const string probe = "'PSModulePath=' + $env:PSModulePath; 'Drives=' + ((Get-PSDrive).Name -join ',');" +
            " foreach ($l in 'CurrentUser','LocalMachine') { $s = New-Object System.Security.Cryptography.X509Certificates.X509Store('My', $l); $s.Open('ReadOnly');" +
            " foreach ($c in $s.Certificates) { $l + ' ' + $c.Thumbprint + ' key=' + $c.HasPrivateKey }; $s.Close() };" +
            " try { 'Cert: drive items=' + @(Get-ChildItem Cert:\\CurrentUser\\My -ErrorAction Stop).Count } catch { 'Cert: drive error: ' + $_.Exception.Message }";
        try
        {
            var run = ToolsService.RunPowerShell(ToolsService.PowerShellStartInfo("-NoLogo -NoProfile -NonInteractive -Command \"" + probe + "\""));
            return "Looked for " + thumbprint + Environment.NewLine + run.Output;
        }
        catch (Exception ex) { return ex.Message; }
    }

    [Fact]
    public void Script_check_has_texts_for_every_rule_and_knows_where_HKCU_is_right()
    {
        foreach (var code in new[] { Loc.EnglishCode, Loc.PortugueseCode })
        {
            var keys = Loc.Instance.Keys(code).ToHashSet();
            for (int i = 1; i <= 7; i++) Assert.Contains($"Audit_SEC00{i}", keys);
        }

        // The registry functions of the toolkit take HKCU\ (no colon): under SYSTEM it is the hive of SYSTEM.
        const string toolkitHkcu = "Set-ADTRegistryKey -Key 'HKCU\\Software\\Contoso' -Name 'Theme' -Value 'Dark'";
        Assert.Contains(SecurityAuditor.AuditScriptText(toolkitHkcu, "System").Findings, f => f.RuleId == "J365-SEC006");
        Assert.Empty(SecurityAuditor.AuditScriptText(toolkitHkcu, "User").Findings);
        Assert.Empty(SecurityAuditor.AuditScriptText("Invoke-ADTAllUsersRegistryAction -ScriptBlock {\n    if ($true) {\n        Set-ADTRegistryKey -Key 'HKCU\\Software\\Contoso' -Name 'Theme' -Value 'Dark'\n    }\n    Set-ItemProperty -Path 'HKCU:\\Software\\Contoso' -Name 'Size' -Value 1\n}", "System").Findings);
        // After the block closes, HKCU is the hive of SYSTEM again.
        var after = SecurityAuditor.AuditScriptText("Invoke-ADTAllUsersRegistryAction -ScriptBlock { Set-ADTRegistryKey -Key 'HKCU\\Software\\A' -Name 'X' -Value 1 -SID $_.SID }\nSet-ItemProperty -Path 'HKCU:\\Software\\B' -Name 'Y' -Value 1", "System");
        Assert.Equal(2, Assert.Single(after.Findings).Line);

        // The generated user-registry action under SYSTEM passes the check.
        var s = Fakes.Settings();
        s.Actions.Add(new PackageAction { Type = "SetUserRegistry", Phase = "PostInstall", Params = { ["SubKey"] = @"Software\Contoso", ["Name"] = "Theme", ["Value"] = "Dark", ["Type"] = "String" } });
        Assert.Empty(SecurityAuditor.AuditScriptText(ScriptGenerator.DeployScript(Fakes.Template, s, "setup.exe"), "System").Findings);

        // Comments are not code, and the line of a finding is the line of the text.
        var report = SecurityAuditor.AuditScriptText("# iex only in a comment\nStart-Sleep -Seconds 1\niex $code");
        Assert.Equal(3, Assert.Single(report.Findings).Line);
        Lang.With(Loc.PortugueseCode, () => Assert.StartsWith("Linha 3: ", SecurityAuditor.AuditScriptText("# x\n\niex $code").Describe()));
    }

    [Fact]
    public void The_offline_suite_left_by_3_0_8_is_removed_and_nothing_else()
    {
        using var tmp = new TempFolder();
        tmp.File(@"bundled/psadt/4.1.8/Invoke-AppDeployToolkit.ps1", "x");
        tmp.File(@"bundled/tools/7zip/7z.exe", "x");
        tmp.File(@"bundled/catalog/catalog.json.gz", "x");
        tmp.File(@"runtime/pwsh/pwsh.exe", "x");
        tmp.File(@"runtime/modules/Pester/Pester.psd1", "x");
        tmp.File("bundle-manifest.json", "{ \"schema\": 1, \"appVersion\": \"3.0.8\", \"components\": [] }");
        tmp.File(@"LICENSES/LICENSE.txt", "MIT");
        tmp.File(@"LICENSES/THIRD-PARTY-NOTICES.md", "notices");
        tmp.File("J365.IntunePSApp.exe", "x");
        AppUpdater.RemoveOfflineSuite(tmp.Path);
        Assert.False(Directory.Exists(Path.Combine(tmp.Path, "bundled")));
        Assert.False(Directory.Exists(Path.Combine(tmp.Path, "runtime")));
        Assert.False(File.Exists(Path.Combine(tmp.Path, "bundle-manifest.json")));
        Assert.False(Directory.Exists(Path.Combine(tmp.Path, "LICENSES")));
        Assert.True(File.Exists(Path.Combine(tmp.Path, "J365.IntunePSApp.exe")));

        // Folders of the same name but another layout (or with files of their own) stay.
        using var other = new TempFolder();
        other.File(@"bundled/psadt/readme.txt", "x");
        other.File(@"bundled/mine/data.txt", "x");
        other.File(@"runtime/pwsh/pwsh.exe", "x");
        other.File(@"runtime/notes.txt", "x");
        other.File("bundle-manifest.json", "{ \"mine\": true }");
        other.File(@"LICENSES/LICENSE.txt", "MIT");
        other.File(@"LICENSES/other-product.txt", "x");
        AppUpdater.RemoveOfflineSuite(other.Path);
        Assert.True(Directory.Exists(Path.Combine(other.Path, "bundled")));
        Assert.True(Directory.Exists(Path.Combine(other.Path, "runtime")));
        Assert.True(File.Exists(Path.Combine(other.Path, "bundle-manifest.json")));
        Assert.True(Directory.Exists(Path.Combine(other.Path, "LICENSES")));
    }
}
