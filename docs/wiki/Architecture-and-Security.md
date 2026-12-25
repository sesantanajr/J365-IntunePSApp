<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Arquitetura-e-Seguranca.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 11: Architecture & Security Model**

# 11. Architecture & Security Model

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/about.png" alt="J365 IntunePSApp architecture and version details" width="100%"></p>

> [!NOTE]
> **Pure 7-Bit ASCII Companion Scripts:** the detection and requirement scripts, `Publish-ToIntune.ps1`, and `Sandbox-Test.ps1` encode non-ASCII characters as `[char]0xXXXX` expressions so Windows PowerShell 5.1 never misreads UTF-8 without BOM on localized Windows installations.

---

**J365 IntunePSApp** is engineered around a strict separation between the visual desktop workspace (`Views/`) and a pure, UI-independent packaging engine (`Core/`), verified on every commit by **1,088 automated tests on Windows** and **CodeQL** static analysis.

---

## High-Level Architecture

```mermaid
flowchart TB
    subgraph Inputs["Inputs & Live Knowledge"]
        I1["Local Installer (.msi / .exe)"]
        I2["Daily Winget Database (~17.5k apps)"]
        I3["Embedded Curated DB (338 enterprise apps)"]
        I4["Live Microsoft Store API (winGetApp)"]
    end

    subgraph Core["src/IntunePSApp/Core (UI-Independent Engine)"]
        C1["MsiReader (msi.dll) & InstallerAnalyzer"]
        C2["CatalogService, Http.DownloadAsync & VersionUtil"]
        C3["PackageBuilder, PackageUpdater & PackageRevision"]
        C4["ScriptGenerator & ActionCatalog (23 actions)"]
        C5["SecurityAuditor (SEC001-007) & PackageSigner"]
        C6["IntuneWinBuilder (IWAU + Native AES-256/HMAC)"]
        C7["IntuneConnection (PKCE / TPM Cert) & IntuneAppStatus"]
    end

    subgraph Outputs["Generated Artifacts & Cloud"]
        O1["Package\ (PSAppDeployToolkit v4 + Signed Scripts)"]
        O2["Intune\ (.intunewin + Pure-ASCII Detection & Requirement + Guide)"]
        O3["Windows Sandbox Disposable Verification"]
        O4["Microsoft Intune (Win32 LOB / Supersedence / Store)"]
    end

    Inputs --> C1 & C2
    C1 & C2 --> C3
    C3 --> C4 --> C5 --> C6
    C6 --> O1 & O2
    O2 --> O3 & C7
    C7 --> O4
```

---

## Core Design Principles

1. **Standard PSAppDeployToolkit v4 Output — Zero Lock-in:** Every generated `Package\` folder is a standard, human-readable PSAppDeployToolkit v4 package. Nothing proprietary runs on managed devices.
2. **PowerShell Injection Prevention:** Every user-provided value written into `Invoke-AppDeployToolkit.ps1` passes through `ScriptGenerator.Lit` (escaping all ASCII and typographic single quotes inside single-quoted PowerShell literals), and every generated script is parsed by the real **Windows PowerShell 5.1 AST parser** (`PowerShellValidator`) before the build succeeds.
3. **Pure 7-Bit ASCII Companion & Detection Scripts:** `Detection_<App>_<Version>.ps1`, `Requirement_<App>_<Version>.ps1`, `Publish-ToIntune.ps1`, and `Sandbox-Test.ps1` are guaranteed 100% ASCII (encoding accented characters as `[char]0xXXXX` expressions) so Windows PowerShell 5.1 never misinterprets UTF-8 without BOM under legacy ANSI code pages.
4. **Supply-Chain & Cryptographic Verification:**
   - Official PSAppDeployToolkit v4 releases and `IntuneWinAppUtil.exe` have their **Authenticode digital signatures and publishers verified** via `WinVerifyTrust` before extraction.
   - Catalog installers are verified against their **SHA-256** digest before analysis; mismatches abort immediately. A download that resumes is accepted only when the server says that the file is still the same (`If-Range`), and the digest is always of the whole file.
   - Archive extraction (`ArchiveHelper`) enforces path-traversal (**Zip-Slip**) protection across `.zip` and solid `.7z` archives.
   - Release builds use `<Deterministic>true</Deterministic>`, `<CETCompat>true</CETCompat>` (Hardware-enforced Stack Protection), uncompressed single-file publishing (avoiding packed-binary AV heuristics), `SHA256SUMS.txt`, and **GitHub Artifact Build Provenance Attestations**.
5. **Least-Privilege Zero-Secret Entra ID Auth:**
   - Requests only a single Microsoft Graph permission: `DeviceManagementApps.ReadWrite.All`.
   - Delegated mode uses OAuth 2.0 Authorization Code + **PKCE** on loopback with **DPAPI**-encrypted user storage.
   - Unattended certificate mode generates a **non-exportable RSA-2048 key inside the hardware TPM** (Microsoft Platform Crypto Provider) and signs short-lived PS256 JWT client assertions — zero client secrets ever exist.
6. **Build-State Integrity (`PackageRevision`):** `build-revision.json` hashes normalized `PackageSettings` so editing any field after a build immediately marks the package as stale and blocks accidental testing or publishing until rebuilt.
7. **One Rule, One Place (3.2.0):** what several parts must agree on is written once. The order of versions (`VersionUtil.Key`) generates the PowerShell of the package, of the detection and of the publication and compiles into the builder of the database; the targets no package may delete are in `ProtectedTargets`; the options of the command line, their values and the misspellings they catch are in `CommandLine`.
8. **Refuse or Say, Never Guess (3.2.0):** an option, a target, a field or a value of a kit that is not known stops with the choices that exist, and so does an option given twice or without effect. What Intune cannot do for an app is told and left out. A step that failed after another one worked (an app created and not assigned) has a result of its own.
9. **Work Is Not Lost (3.2.0):** `RecoveryDraft` keeps the open package aside, `LongWork` holds the sign-out and the sleep of the computer while something runs, and `SingleInstance` hands a second start over to the open window. Files on a server are read away from the window, which goes on answering.
10. **What Someone Wrote Stays (3.2.0):** the update of an app in Intune keeps the texts, the return codes and the requirements changed in the admin center, and names them. An app for other devices or for another kind of user is never overwritten, and a package published in one tenant never goes to another. The update of J365 IntunePSApp keeps a `README` or a policy the company put beside the executable, and an older draft never replaces a newer project.

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 10. CLI & CI/CD Automation](CLI-and-Automation.md) | [Wiki Home](Home.md) | [12. Troubleshooting & Error Code Dictionary →](Troubleshooting-and-Error-Codes.md) |
