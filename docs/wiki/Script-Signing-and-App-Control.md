<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Assinatura-de-Scripts-e-App-Control.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 9: Script Signing & App Control**

# 9. Script Signing & App Control

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/components.png" alt="Settings — Components and Authenticode script-signing configuration" width="100%"></p>

> [!WARNING]
> **Before Enabling Intune Signature Check (`EnforceSignatureCheck`):** Managed endpoints must trust both the **Issuing Root CA** (`Trusted Root`) and your **Code-Signing Leaf Certificate** in `Trusted Publishers` (`Cert:\LocalMachine\TrustedPublisher`). Use **Export .cer and Intune guide** in Settings to generate the exact OMA-URI profile.

---

Organizations enforcing PowerShell `AllSigned` execution policy, **AppLocker**, or **App Control for Business (WDAC)** require every script that runs on the devices to carry a trusted **Authenticode SHA-256 signature**: the deployment script and the ones Intune runs.

---

## How Script Signing Works in J365 IntunePSApp

1. Open **Settings › Components › Script signing**.
2. Select an enterprise **Code Signing certificate** from your Windows certificate store (`Cert:\CurrentUser\My` or `Cert:\LocalMachine\My`), or click **Create self-signed certificate** to create a local RSA-3072 code-signing certificate for testing/internal PKI.
3. Enable **Sign the scripts of new packages** (or toggle **Sign the scripts** per package on Step 8).
4. During build (`PackageBuilder.BuildAsync`):
   - Every script that runs on the devices is signed with **SHA-256 Authenticode** and an **RFC 3161 timestamp** (`http://timestamp.digicert.com` unless you choose another server) **before** the `.intunewin` archive is encrypted and sealed:

     | Script | When it exists |
     | --- | --- |
     | `Package\Invoke-AppDeployToolkit.ps1` | Always |
     | `Intune\Detection_<App>_<Version>.ps1` | Always |
     | `Intune\Requirement_<App>_<Version>.ps1` | In a package that only updates *(3.2.0)* |
     | `Package\SupportFiles\J365-UserCleanup.ps1` | When the package removes copies installed for one user |

   - `Valid` and `UnknownError` (valid signature from a self-signed cert not yet in the build PC's Root store) are accepted. A script that could not be signed (no certificate chosen, a certificate that is gone or not trusted) is a **warning of the build**, and the package is created without that signature.
   - The **timestamp** is what keeps a signature valid after the certificate expires. When the server cannot be reached the scripts are signed without it and, since 3.2.0, the package says so, with the day on which the devices stop accepting them: generate it again when the server answers.

---

## Deploying the Signing Certificate to Managed Devices

Click **Export .cer and Intune guide** in **Settings › Components**. J365 IntunePSApp exports the public `.cer` file alongside a tailored guide (`<name of the .cer>.Intune-Guide.txt`) with exact Intune configuration profiles:

1. **Root Trust (for self-signed or private CA certificates):**
   - Intune profile: *Templates › Trusted certificate* -> **Computer certificate store - Root**.
2. **Trusted Publishers Store (required for `AllSigned` / `EnforceSignatureCheck`):**
   - Because Intune's built-in *Trusted certificate* template does not target `TrustedPublisher`, deploy a *Templates › Custom* OMA-URI profile using Microsoft's documented `RootCATrustedCertificates` CSP:
   - **OMA-URI:** `./Device/Vendor/MSFT/RootCATrustedCertificates/TrustedPublisher/<THUMBPRINT>/EncodedCertificate`
   - **Data type:** `String` (Base64 body of the `.cer` — already pre-filled in your exported guide!).

> **Important:** In the *Publish to Intune* dialog, turn on **Enforce the signature check of the detection script** (`enforceSignatureCheck`) **only after** your devices have received the certificate in `Trusted Publishers`. Otherwise, Intune Management Extension rejects the detection script and reports the app as not installed.

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 8. Publishing to Intune & Supersedence](Publishing-to-Intune-and-Supersedence.md) | [Wiki Home](Home.md) | [10. CLI & CI/CD Automation →](CLI-and-Automation.md) |
