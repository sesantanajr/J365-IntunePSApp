using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// Authenticode script signing and Mark-of-the-Web trust management (Defender Shield).
    /// Enables organizations to sign generated PSAppDeployToolkit and Intune detection scripts with
    /// an enterprise or self-signed code-signing certificate so Windows Defender, SmartScreen, WDAC
    /// and Intune's enforceSignatureCheck trust every deployed package.
    /// </summary>
    public static class PackageSigner
    {
        public const string CodeSigningOid = "1.3.6.1.5.5.7.3.3";
        public const string DefaultTimestampUrl = "http://timestamp.digicert.com";

        public sealed class SigningCertInfo
        {
            public string Thumbprint { get; init; } = "";
            public string Subject { get; init; } = "";
            public string CommonName { get; init; } = "";
            public string Issuer { get; init; } = "";
            public DateTime NotBefore { get; init; }
            public DateTime NotAfter { get; init; }
            public bool HasPrivateKey { get; init; }
            public StoreLocation StoreLocation { get; init; }
            public bool IsExpired => NotAfter <= DateTime.Now;
            public bool IsSelfSigned => string.Equals(Subject, Issuer, StringComparison.OrdinalIgnoreCase);
            public string Display => $"{CommonName}  ·  {Thumbprint[..Math.Min(12, Thumbprint.Length)]}...  ({NotAfter:yyyy-MM-dd})";
        }

        public sealed class SignResult
        {
            public bool Success { get; init; }
            public int SignedCount { get; init; }
            public string SignerSubject { get; init; } = "";
            public string Error { get; init; } = "";
            public List<string> SignedFiles { get; } = new List<string>();
        }

        /// <summary>Lists valid, non-expired code-signing certificates with private keys in CurrentUser\My (and LocalMachine\My if accessible).</summary>
        public static List<SigningCertInfo> ListCodeSigningCertificates(bool includeExpired = false)
        {
            var list = new List<SigningCertInfo>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var loc in new[] { StoreLocation.CurrentUser, StoreLocation.LocalMachine })
            {
                try
                {
                    using var store = new X509Store(StoreName.My, loc);
                    store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                    foreach (var cert in store.Certificates)
                    {
                        using (cert)
                        {
                            if (!cert.HasPrivateKey) continue;
                            if (!includeExpired && cert.NotAfter <= DateTime.Now) continue;
                            if (!HasCodeSigningEku(cert)) continue;
                            if (!seen.Add(cert.Thumbprint)) continue;
                            list.Add(new SigningCertInfo
                            {
                                Thumbprint = cert.Thumbprint,
                                Subject = cert.Subject,
                                CommonName = cert.GetNameInfo(X509NameType.SimpleName, false) ?? cert.Subject,
                                Issuer = cert.Issuer,
                                NotBefore = cert.NotBefore,
                                NotAfter = cert.NotAfter,
                                HasPrivateKey = cert.HasPrivateKey,
                                StoreLocation = loc
                            });
                        }
                    }
                }
                catch { }
            }
            return list.OrderByDescending(c => c.NotAfter).ToList();
        }

        public static bool HasCodeSigningEku(X509Certificate2 cert)
        {
            if (cert == null) return false;
            foreach (var ext in cert.Extensions)
            {
                if (ext is X509EnhancedKeyUsageExtension eku)
                {
                    foreach (var oid in eku.EnhancedKeyUsages)
                        if (oid.Value == CodeSigningOid) return true;
                }
            }
            return false;
        }

        /// <summary>Finds a code-signing certificate with private key by thumbprint across CurrentUser\My and LocalMachine\My.</summary>
        public static X509Certificate2 FindCodeSigningCert(string thumbprint)
        {
            string norm = AppCertificate.Normalize(thumbprint);
            if (norm.Length == 0) return null;
            foreach (var loc in new[] { StoreLocation.CurrentUser, StoreLocation.LocalMachine })
            {
                try
                {
                    using var store = new X509Store(StoreName.My, loc);
                    store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                    foreach (var c in store.Certificates.Find(X509FindType.FindByThumbprint, norm, false))
                    {
                        if (c.HasPrivateKey && HasCodeSigningEku(c)) return c;
                        c.Dispose();
                    }
                }
                catch { }
            }
            return null;
        }

        /// <summary>
        /// Creates an RSA-3072 Code Signing certificate in CurrentUser\My using Microsoft Software Key Storage Provider (CNG).
        /// Export the public .cer and deploy it to Intune Trusted Root + Trusted Publishers so endpoints trust signed scripts.
        /// </summary>
        public static X509Certificate2 CreateSelfSignedCodeSigningCert(string subjectCn, int validYears = 3, bool softwareOnly = false)
        {
            string cn = string.IsNullOrWhiteSpace(subjectCn) ? "J365 Intune Packaging Code Signing" : subjectCn.Trim();
            validYears = Math.Clamp(validYears, 1, 10);
            string keyName = "J365-CodeSign-" + Guid.NewGuid().ToString("N");
            var providers = softwareOnly
                ? new[] { CngProvider.MicrosoftSoftwareKeyStorageProvider }
                : new[] { CngProvider.MicrosoftSoftwareKeyStorageProvider, CngProvider.MicrosoftPlatformCryptoProvider };
            CngKey key = null;
            Exception last = null;
            foreach (var provider in providers)
            {
                try
                {
                    var p = new CngKeyCreationParameters
                    {
                        Provider = provider,
                        KeyCreationOptions = CngKeyCreationOptions.None,
                        KeyUsage = CngKeyUsages.Signing,
                        ExportPolicy = CngExportPolicies.None
                    };
                    p.Parameters.Add(new CngProperty("Length", BitConverter.GetBytes(3072), CngPropertyOptions.None));
                    key = CngKey.Create(CngAlgorithm.Rsa, keyName, p);
                    break;
                }
                catch (CryptographicException ex) { last = ex; }
            }
            if (key == null) throw new CryptographicException(T("Cert_ErrCreate", last?.Message ?? "?"), last);

            try
            {
                using var rsa = new RSACng(key);
                var dn = new X500DistinguishedNameBuilder();
                dn.AddCommonName(cn);
                dn.AddOrganizationalUnitName("Intune App Packaging");
                dn.AddOrganizationName(string.IsNullOrWhiteSpace(ConfigStore.Current.CompanyName) ? AppInfo.Brand : ConfigStore.Current.CompanyName.Trim());
                var req = new CertificateRequest(dn.Build(), rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
                req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
                req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid(CodeSigningOid) }, true));
                req.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(req.PublicKey, false));
                var now = DateTimeOffset.UtcNow;
                using var created = req.CreateSelfSigned(now.AddMinutes(-10), now.AddYears(validYears));
                using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
                store.Open(OpenFlags.ReadWrite);
                store.Add(created);
                return FindCodeSigningCert(created.Thumbprint) ?? throw new CryptographicException(T("Cert_ErrStore"));
            }
            catch
            {
                try { key.Delete(); } catch { }
                throw;
            }
            finally { key.Dispose(); }
        }

        /// <summary>Exports the public certificate (.cer DER) and writes an Intune Trusted Publisher rollout guide next to it.</summary>
        public static string ExportPublicCerAndGuide(string thumbprint, string destCerPath)
        {
            using var cert = FindCodeSigningCert(thumbprint) ?? throw new InvalidOperationException(T("Trust_CertNotFound"));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destCerPath)));
            File.WriteAllBytes(destCerPath, cert.Export(X509ContentType.Cert));

            string guidePath = Path.ChangeExtension(destCerPath, ".Intune-Guide.txt");
            var sb = new StringBuilder();
            sb.AppendLine("J365 IntunePSApp - Enterprise Script Code Signing & Intune Trusted Publisher Guide");
            sb.AppendLine("===================================================================================");
            sb.AppendLine($"Subject    : {cert.Subject}");
            sb.AppendLine($"Thumbprint : {cert.Thumbprint}");
            sb.AppendLine($"Valid From : {cert.NotBefore:yyyy-MM-dd}");
            sb.AppendLine($"Valid To   : {cert.NotAfter:yyyy-MM-dd}");
            sb.AppendLine($"Public CER : {Path.GetFileName(destCerPath)}");
            sb.AppendLine();
            sb.AppendLine("HOW TO TRUST THIS CERTIFICATE ON WINDOWS ENDPOINTS VIA MICROSOFT INTUNE:");
            sb.AppendLine("1. Sign in to https://intune.microsoft.com -> Devices -> Configuration -> Create -> New policy.");
            sb.AppendLine("2. Platform: Windows 10 and later | Profile type: Templates -> Trusted certificate.");
            sb.AppendLine("3. Upload this .cer file and select Destination store: Computer certificate store - Trusted Publishers.");
            sb.AppendLine("   (If this certificate is self-signed, also create a second Trusted certificate profile targeting");
            sb.AppendLine("    Computer certificate store - Root, or issue a Code Signing cert from your internal ADCS / Enterprise PKI.)");
            sb.AppendLine("4. Assign to your Windows device groups.");
            sb.AppendLine("5. Once deployed, Windows Defender, WDAC/Smart App Control, PowerShell AllSigned policy,");
            sb.AppendLine("   and Intune 'Enforce script signature check' will natively trust all J365 signed packages.");
            File.WriteAllText(guidePath, sb.ToString(), TextFiles.Utf8NoBom);
            return guidePath;
        }

        /// <summary>Authenticode-signs a single PowerShell script (.ps1) with SHA-256 and optional RFC 3161 timestamping.</summary>
        public static (bool Ok, string Signer, string Error) SignScriptFile(string scriptPath, string thumbprint, string timestampUrl = DefaultTimestampUrl)
        {
            if (string.IsNullOrWhiteSpace(scriptPath) || !File.Exists(scriptPath))
                return (false, "", "Script not found.");
            string norm = AppCertificate.Normalize(thumbprint);
            if (norm.Length == 0)
                return (false, "", T("Trust_CertNotFound"));

            // Ensure UTF-8 with BOM before signing so Windows PowerShell 5.1 validates signature bytes consistently.
            try
            {
                var (text, hasBom) = TextFiles.Read(scriptPath);
                if (!hasBom) TextFiles.Write(scriptPath, text, bom: true);
            }
            catch { }

            string psCode =
                "$ErrorActionPreference='Stop';" +
                "$tp=$env:J365_SIGN_TP;" +
                "$file=$env:J365_SIGN_FILE;" +
                "$tsa=$env:J365_SIGN_TSA;" +
                "$cert=Get-ChildItem Cert:\\CurrentUser\\My,$('Cert:\\LocalMachine\\My') -ErrorAction SilentlyContinue | Where-Object { $_.Thumbprint -eq $tp -and $_.HasPrivateKey } | Select-Object -First 1;" +
                "if(-not $cert){ throw 'Code signing certificate not found in CurrentUser\\My or LocalMachine\\My.' };" +
                "$r=$null;" +
                "if($tsa){ try { $r=Set-AuthenticodeSignature -LiteralPath $file -Certificate $cert -HashAlgorithm SHA256 -TimestampServer $tsa } catch { $r=$null } };" +
                "if(-not $r -or $r.Status -eq 'UnknownError'){ $r=Set-AuthenticodeSignature -LiteralPath $file -Certificate $cert -HashAlgorithm SHA256 };" +
                "if($r.Status -ne 'Valid' -and $r.Status -ne 'UnknownError'){ Write-Output ('STATUS:'+$r.Status+':'+$r.StatusMessage) }" +
                "else { Write-Output ('OK:'+$cert.Subject) }";

            var psi = ToolsService.PowerShellStartInfo("-NoLogo -NoProfile -NonInteractive -Command \"" + psCode + "\"");
            psi.Environment["J365_SIGN_TP"] = norm;
            psi.Environment["J365_SIGN_FILE"] = scriptPath;
            psi.Environment["J365_SIGN_TSA"] = string.IsNullOrWhiteSpace(timestampUrl) ? "" : timestampUrl.Trim();
            var run = ToolsService.RunPowerShell(psi, 60000);
            string output = (run.Output ?? "").Trim();
            if (run.TimedOut) return (false, "", "Signing timed out.");
            foreach (var line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Reverse())
            {
                if (line.StartsWith("OK:", StringComparison.Ordinal))
                    return (true, line.Substring(3).Trim(), "");
                if (line.StartsWith("STATUS:", StringComparison.Ordinal))
                {
                    // Self-signed certs without local Root trust report Status=UnknownError or UntrustedRoot on the authoring machine
                    // even though the Authenticode signature block was embedded properly into the script.
                    if (line.Contains("UntrustedRoot", StringComparison.OrdinalIgnoreCase) || line.Contains("NotTrusted", StringComparison.OrdinalIgnoreCase))
                    {
                        using var cert = FindCodeSigningCert(norm);
                        return (true, cert?.Subject ?? norm, "");
                    }
                    return (false, "", line);
                }
            }
            return (false, "", string.IsNullOrWhiteSpace(output) ? $"Exit code {run.ExitCode}" : output);
        }

        /// <summary>Signs all J365-generated PowerShell scripts inside a package directory (excluding PSAppDeployToolkit vendor signed files).</summary>
        public static SignResult SignPackageScripts(string packageRoot, string thumbprint, string timestampUrl = DefaultTimestampUrl)
        {
            var targets = new List<string>();
            string mainDeploy = Path.Combine(packageRoot, PackageLayout.PackageDir, "Invoke-AppDeployToolkit.ps1");
            if (File.Exists(mainDeploy)) targets.Add(mainDeploy);

            foreach (var sub in new[] { PackageLayout.IntuneDir, PackageLayout.SandboxDir, "Tests" })
            {
                string dir = Path.Combine(packageRoot, sub);
                if (!Directory.Exists(dir)) continue;
                targets.AddRange(Directory.GetFiles(dir, "*.ps1", SearchOption.TopDirectoryOnly));
            }

            var signed = new List<string>();
            string signer = "";
            foreach (var file in targets.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var r = SignScriptFile(file, thumbprint, timestampUrl);
                if (!r.Ok)
                    return new SignResult { Success = false, SignedCount = signed.Count, SignerSubject = signer, Error = $"{Path.GetFileName(file)}: {r.Error}" };
                signed.Add(file);
                if (string.IsNullOrEmpty(signer)) signer = r.Signer;
            }
            var res = new SignResult { Success = true, SignedCount = signed.Count, SignerSubject = signer };
            res.SignedFiles.AddRange(signed);
            return res;
        }
    }
}
