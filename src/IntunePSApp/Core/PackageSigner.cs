using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using static J365.IntunePSApp.Localization.Loc;

namespace J365.IntunePSApp.Core
{
    /// <summary>
    /// Script signing (Settings > Components): the scripts of a package that run on the devices (deployment, detection,
    /// requirement, cleanup of each user) are signed with Authenticode (SHA-256) by a code-signing certificate of this
    /// computer, for devices that only run signed PowerShell (AllSigned execution policy, AppLocker, App Control for
    /// Business). The devices trust the signature only when they trust the certificate: its public part goes to Trusted
    /// Publishers (and to Trusted Root when it is self-signed) through Intune, as <see cref="IntuneGuide"/> explains.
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
                        // One unreadable certificate does not hide the others of the store.
                        try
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
                        catch { }
                        finally { cert.Dispose(); }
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

        /// <summary>The text of the script carries an Authenticode signature block.</summary>
        public static bool HasSignatureBlock(string scriptPath)
        {
            try { return File.Exists(scriptPath) && File.ReadAllText(scriptPath).Contains("# SIG # Begin signature block", StringComparison.Ordinal); }
            catch { return false; }
        }

        /// <summary>The detection script of the package's Intune folder is signed.</summary>
        public static bool DetectionScriptSigned(string intuneFolder)
        {
            if (string.IsNullOrEmpty(intuneFolder) || !Directory.Exists(intuneFolder)) return false;
            return Directory.GetFiles(intuneFolder, PackageLayout.DetectionPrefix + "*.ps1").Any(HasSignatureBlock);
        }

        /// <summary>Exports the public certificate (.cer, DER) and writes the Intune guide (<see cref="IntuneGuide"/>) next to it.</summary>
        public static string ExportPublicCerAndGuide(string thumbprint, string destCerPath)
        {
            using var cert = FindCodeSigningCert(thumbprint) ?? throw new InvalidOperationException(T("Trust_CertNotFound"));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destCerPath)));
            File.WriteAllBytes(destCerPath, cert.Export(X509ContentType.Cert));
            string guidePath = Path.ChangeExtension(destCerPath, ".Intune-Guide.txt");
            File.WriteAllText(guidePath, IntuneGuide(cert, Path.GetFileName(destCerPath)), TextFiles.Utf8NoBom);
            return guidePath;
        }

        /// <summary>
        /// How the devices come to trust the certificate through Intune: Trusted Root with a trusted-certificate profile (only
        /// for a self-signed certificate; Intune has no Trusted Publishers store in that profile) and Trusted Publishers with
        /// a custom profile of the RootCATrustedCertificates CSP, whose value (the certificate in Base64) goes in the guide.
        /// </summary>
        public static string IntuneGuide(X509Certificate2 cert, string cerFileName)
        {
            bool selfSigned = string.Equals(cert.Subject, cert.Issuer, StringComparison.OrdinalIgnoreCase);
            var sb = new StringBuilder();
            string title = AppInfo.Name + " - script signing certificate";
            sb.AppendLine(title);
            sb.AppendLine(new string('=', title.Length));
            sb.AppendLine($"Subject    : {cert.Subject}");
            sb.AppendLine($"Issuer     : {cert.Issuer}{(selfSigned ? "  (self-signed)" : "")}");
            sb.AppendLine($"Thumbprint : {cert.Thumbprint}");
            sb.AppendLine($"Valid      : {cert.NotBefore:yyyy-MM-dd} to {cert.NotAfter:yyyy-MM-dd}");
            sb.AppendLine($"Public CER : {cerFileName}");
            sb.AppendLine();
            sb.AppendLine("HOW THE DEVICES TRUST THE SIGNED SCRIPTS (MICROSOFT INTUNE ADMIN CENTER)");
            sb.AppendLine();
            sb.AppendLine("1. Trusted Root" + (selfSigned ? " (needed: this certificate is self-signed)" : " (not needed: the root of your company PKI is already trusted)"));
            sb.AppendLine("   Devices > Configuration > Create > New policy > Windows 10 and later > Templates > Trusted certificate.");
            sb.AppendLine("   Upload " + cerFileName + " with Destination store: Computer certificate store - Root.");
            sb.AppendLine();
            sb.AppendLine("2. Trusted Publishers (always)");
            sb.AppendLine("   Devices > Configuration > Create > New policy > Windows 10 and later > Templates > Custom > Add:");
            sb.AppendLine("   OMA-URI   : ./Device/Vendor/MSFT/RootCATrustedCertificates/TrustedPublisher/" + cert.Thumbprint + "/EncodedCertificate");
            sb.AppendLine("   Data type : String");
            sb.AppendLine("   Value     : the line below, whole");
            sb.AppendLine(Convert.ToBase64String(cert.Export(X509ContentType.Cert)));
            sb.AppendLine();
            sb.AppendLine("3. Assign the profiles to the device groups that receive the signed packages.");
            sb.AppendLine();
            sb.AppendLine("Devices that trust the certificate run the signed scripts under the AllSigned execution policy, AppLocker and");
            sb.AppendLine("App Control for Business. Turn on 'Enforce script signature check' (publication > advanced options) only after");
            sb.AppendLine("the profiles reached the devices: a device that does not trust the certificate fails the detection and reports");
            sb.AppendLine("the app as not installed. A signature does not exempt a script from antivirus scanning.");
            return sb.ToString();
        }

        /// <summary>
        /// How the signing of a script ended. <paramref name="ValidUntil"/> has a value when a timestamp was asked for and
        /// the signature has none: it then counts only until the certificate expires, on this day.
        /// </summary>
        public sealed record Result(bool Ok, string Signer, string Error, DateTime? ValidUntil = null);

        /// <summary>
        /// Signs a PowerShell script (Authenticode, SHA-256) with the code-signing certificate of this computer, with an RFC 3161
        /// timestamp when <paramref name="timestampUrl"/> answers (the signature then stays valid after the certificate expires).
        /// Success is a signature of that certificate in the file, Valid or UnknownError: on the computer that signs, a
        /// self-signed certificate not trusted there is reported as UnknownError, and the signature is still the right one.
        /// NotTrusted (a certificate in Untrusted Certificates) is a failure.
        /// </summary>
        public static Result SignScriptFile(string scriptPath, string thumbprint, string timestampUrl = DefaultTimestampUrl)
        {
            if (string.IsNullOrWhiteSpace(scriptPath) || !File.Exists(scriptPath))
                return new Result(false, "", "Script not found.");
            string norm = AppCertificate.Normalize(thumbprint);
            if (norm.Length == 0)
                return new Result(false, "", T("Trust_CertNotFound"));

            // UTF-8 with BOM before signing, so Windows PowerShell 5.1 reads the signed text the same way on every device.
            try
            {
                var (text, hasBom) = TextFiles.Read(scriptPath);
                if (!hasBom) TextFiles.Write(scriptPath, text, bom: true);
            }
            catch { }

            var psi = ToolsService.PowerShellStartInfo("-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" + SignCommand + "\"");
            psi.Environment["J365_SIGN_TP"] = norm;
            psi.Environment["J365_SIGN_FILE"] = scriptPath;
            psi.Environment["J365_SIGN_TSA"] = string.IsNullOrWhiteSpace(timestampUrl) ? "" : timestampUrl.Trim();
            var run = ToolsService.RunPowerShell(psi, 90000);
            return run.TimedOut ? new Result(false, "", "Signing timed out.") : ReadResult(run.Output, run.ExitCode);
        }

        /// <summary>Reads the last line <see cref="SignCommand"/> wrote: OK:signer, OK-NO-TIMESTAMP:day:signer or FAIL:reason.</summary>
        internal static Result ReadResult(string output, int exitCode)
        {
            output = (output ?? "").Trim();
            const string noTimestamp = "OK-NO-TIMESTAMP:";
            foreach (var line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Reverse())
            {
                if (line.StartsWith("OK:", StringComparison.Ordinal)) return new Result(true, line.Substring(3).Trim(), "");
                if (line.StartsWith("FAIL:", StringComparison.Ordinal)) return new Result(false, "", line.Substring(5).Trim());
                if (line.StartsWith(noTimestamp, StringComparison.Ordinal)
                    && line.Substring(noTimestamp.Length).Split(':', 2) is { Length: 2 } parts
                    && DateTime.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var until))
                    return new Result(true, parts[1].Trim(), "", until);
            }
            return new Result(false, "", output.Length == 0 ? $"Exit code {exitCode}" : output);
        }

        /// <summary>
        /// The signing, in Windows PowerShell (one line for -Command; the values come in environment variables). With a
        /// timestamp server it signs with the timestamp first and signs again without it only when the file did not get
        /// that signature (server down, no internet), which the result says; it is read back from the file with
        /// Get-AuthenticodeSignature.
        /// </summary>
        internal const string SignCommand =
            "$ErrorActionPreference='Stop';" +
            "try {" +
            " $tp=$env:J365_SIGN_TP; $file=$env:J365_SIGN_FILE; $tsa=$env:J365_SIGN_TSA;" +
            // The signing cmdlets from the module of this PowerShell, whatever PSModulePath was inherited.
            " Import-Module ($PSHOME + '\\Modules\\Microsoft.PowerShell.Security\\Microsoft.PowerShell.Security.psd1') -ErrorAction SilentlyContinue;" +
            // The stores opened directly, not through the Cert: drive (which needs that module loaded first).
            " $cert=$null;" +
            " foreach ($loc in 'CurrentUser','LocalMachine') {" +
            "  $store=New-Object System.Security.Cryptography.X509Certificates.X509Store('My',$loc);" +
            "  try { $store.Open('ReadOnly'); $cert=@($store.Certificates | Where-Object { $_.Thumbprint -eq $tp })[0] } catch { } finally { $store.Close() };" +
            "  if ($cert) { break }" +
            " };" +
            " if (-not $cert) { throw ('Code-signing certificate ' + $tp + ' not found in CurrentUser\\My or LocalMachine\\My.') };" +
            " if (-not $cert.HasPrivateKey) { throw ('The private key of certificate ' + $tp + ' is not on this computer.') };" +
            " $done=$false;" +
            " if ($tsa) {" +
            "  try { [void](Set-AuthenticodeSignature -LiteralPath $file -Certificate $cert -HashAlgorithm SHA256 -TimestampServer $tsa -ErrorAction Stop) } catch { };" +
            "  $sig=Get-AuthenticodeSignature -LiteralPath $file;" +
            "  $done=[bool]($sig.SignerCertificate -and $sig.SignerCertificate.Thumbprint -eq $tp -and $sig.TimeStamperCertificate)" +
            " };" +
            " if (-not $done) { [void](Set-AuthenticodeSignature -LiteralPath $file -Certificate $cert -HashAlgorithm SHA256 -ErrorAction Stop) };" +
            " $sig=Get-AuthenticodeSignature -LiteralPath $file;" +
            " if ($sig.SignerCertificate -and $sig.SignerCertificate.Thumbprint -eq $tp -and ($sig.Status -eq 'Valid' -or $sig.Status -eq 'UnknownError')) {" +
            "  if ($tsa -and -not $done) { 'OK-NO-TIMESTAMP:' + $cert.NotAfter.ToString('yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture) + ':' + $cert.Subject } else { 'OK:' + $cert.Subject }" +
            " }" +
            " else { 'FAIL:' + $sig.Status + ' ' + $sig.StatusMessage }" +
            "} catch { 'FAIL:' + $_.Exception.Message }";
    }
}
