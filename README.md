<p align="center"><strong>English</strong> · <a href="README.pt-BR.md">Português (Brasil)</a></p>

<p align="center"><img src="docs/assets/hero-en.svg" alt="J365 IntunePSApp 3.0.8 — from installer to Intune, with control at every step" width="100%"></p>

<p align="center"><b>Fewer repetitive tasks. More consistent deployment packages.</b><br>An all-in-one offline enterprise suite to prepare, wrap, audit, sign, test and publish Windows applications for Microsoft Intune.</p>
<p align="center"><a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.0.8/J365-IntunePSApp-3.0.8-win-x64.zip"><img src="docs/assets/download-en.svg" alt="Download J365 IntunePSApp 3.0.8 — Windows x64" width="400"></a></p>
<p align="center"><a href="#new-in-308">What's new in 3.0.8</a> · <a href="#features">Explore the features</a> · <a href="docs/USER-GUIDE.md"><b>User manual</b></a> · <a href="docs/MICROSOFT-STORE.md">Microsoft Store (MSIX)</a> · <a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/tag/v3.0.8">Release notes</a></p>
<p align="center"><a href="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/build.yml"><img alt="Build and tests" src="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/build.yml/badge.svg"></a> <a href="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/codeql.yml"><img alt="CodeQL" src="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/codeql.yml/badge.svg"></a> <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/license-MIT-315CF5?style=flat-square"></a> <img alt="Windows x64 · Portable & MSIX" src="https://img.shields.io/badge/Windows-x64%20%C2%B7%20Portable%20%26%20MSIX-0A5CA8?style=flat-square"></p>

## Your next deployment package starts here

Turn an MSI or EXE installer — or any application of the winget catalog and the Microsoft Store — into an organized Microsoft Intune package. **J365 IntunePSApp** brings installation settings, user experience, actions, detection and publishing together in a guided workflow built on **PSAppDeployToolkit**.

| Prepare faster | Standardize the experience | Stay in control |
| --- | --- | --- |
| A catalog of winget and the Microsoft Store, installer analysis, silent-switch suggestions and batch deploy. | Silent installation or with notification, company logo, colors, messages and reusable defaults. | Review before building, tests, logs and protection against stale package publishing. |

<a href="docs/screenshots/en/home-dark.png"><img src="docs/screenshots/en/home-dark.png" alt="J365 IntunePSApp 3.0.8: database, packages, toolkit and Intune connection at a glance" width="100%"></a>

**One complete workflow:** catalog or installer → application → experience → actions → uninstall → detection → branding → build → test → publish. Every screen is explained in the **[user manual](docs/USER-GUIDE.md)**.

## User manual

**[Open the user manual](docs/USER-GUIDE.md)**: every screen, step by step and with captures — installation and first run, the catalog (winget and Microsoft Store), the eight steps of the editor, tests, connecting and publishing to Intune, supersedence, the install status, batch deploy, settings, updating the application, the command line and troubleshooting. *Em português: [Manual de uso](docs/USER-GUIDE.pt-BR.md).*

<a id="features"></a>
## Explore the features

Actual **3.0.8** captures with a demonstration company (Contoso) and the 7-Zip MSI, packaged for real. Click images to enlarge. The Intune connection is a sample: nothing was published to a tenant.

### 01 · Find any application

Search more than 16,500 applications of winget by name, publisher or ID — pre-bundled for offline first-run — with quick filter pills (**All**, **Curated**, **MSI**, **EXE**), every installer, the silent switches that will be used and **254 enterprise applications curated by Jornada 365** — plus the Microsoft Store live, by name or product ID. **Download and package** checks the installer against its SHA256 and opens it in the editor already filled in.

<a href="docs/screenshots/en/catalog.png"><img src="docs/screenshots/en/catalog.png" alt="Catalog search with installers, silent switches and curation" width="100%"></a>

### 02 · Present applications clearly in Intune

The installer is analysed and recognised; name, version, architecture, context and icon are filled in. Description, publisher, developer, owner and information/privacy links go to Intune in their own fields.

<table><tr><td width="50%"><b>Application, architecture and context</b><br><a href="docs/screenshots/en/application.png"><img src="docs/screenshots/en/application.png" alt="Application step" width="100%"></a></td><td width="50%"><b>Information shown in Intune and the Company Portal</b><br><a href="docs/screenshots/en/metadata.png"><img src="docs/screenshots/en/metadata.png" alt="Application information for Intune" width="100%"></a></td></tr></table>

### 03 · Shape the installation experience

Choose between an installation **with notification** (the windows of the package and the notifications of Intune) and a **silent** one (nothing shows), set app closing and messages, with a live preview of the real PSAppDeployToolkit dialog. The installation cannot be deferred. Add pre/post-install actions for files, registry, services, dependencies and custom commands.

<table><tr><td width="50%"><b>Silent installation or with notification</b><br><a href="docs/screenshots/en/experience.png"><img src="docs/screenshots/en/experience.png" alt="Silent installation or with notification" width="100%"></a></td><td width="50%"><b>Ready-made actions and extra files</b><br><a href="docs/screenshots/en/actions.png"><img src="docs/screenshots/en/actions.png" alt="Ready-made actions and extra files" width="100%"></a></td></tr></table>

### 04 · Plan updates and detection

Choose what each package does with the versions already installed: **remove any version** (older, the same or newer) and install again, **keep a newer version**, or **install over** what is there. Shared components (Visual C++ and .NET runtimes, WebView2, Edge) are never removed, and if a copy cannot be removed the installation stops instead of leaving two versions side by side. With **Reinstall also where the app is already installed**, Intune runs the package once on every device, also where an earlier package installed the app. Detect by name/version, product code or file, with the package mark, and test the rule on your computer.

<table><tr><td width="50%"><b>Previous and kept versions</b><br><a href="docs/screenshots/en/uninstall.png"><img src="docs/screenshots/en/uninstall.png" alt="Previous version handling" width="100%"></a></td><td width="50%"><b>Detection rules and local checks</b><br><a href="docs/screenshots/en/detection.png"><img src="docs/screenshots/en/detection.png" alt="Detection rules and local checks" width="100%"></a></td></tr></table>

### 05 · Make deployments reflect your company

Use your company name, logo and accent color in the PSAppDeployToolkit dialogs, save them as company defaults, and work in a light, dark or Windows-matched theme.

<table><tr><td width="50%"><b>Company branding and colors</b><br><a href="docs/screenshots/en/branding.png"><img src="docs/screenshots/en/branding.png" alt="Company branding and colors" width="100%"></a></td><td width="50%"><b>Editor appearance</b><br><a href="docs/screenshots/en/appearance.png"><img src="docs/screenshots/en/appearance.png" alt="Editor appearance" width="100%"></a></td></tr></table>

### 06 · Generate, test and know when to rebuild

One click builds the PSAppDeployToolkit package, the detection script and the `.intunewin`, with the commands and the instructions for Intune, showing the real percentage and the time left while it works. Test it here or in Windows Sandbox. Changed settings mark the result as outdated and disable publishing and testing until you generate it again.

<table><tr><td width="50%"><b>Package ready for Intune</b><br><a href="docs/screenshots/en/generated.png"><img src="docs/screenshots/en/generated.png" alt="Package ready for Intune" width="100%"></a></td><td width="50%"><b>Outdated package: generate again</b><br><a href="docs/screenshots/en/needs-rebuild.png"><img src="docs/screenshots/en/needs-rebuild.png" alt="Outdated package warning" width="100%"></a></td></tr></table>

### 07 · Connect, publish and follow the installation

Connect with your account, an app certificate kept in the TPM, an existing registration or Azure Cloud Shell. Create or update the app in Intune with the upload percentage and time left, the icon, detection, requirements and an optional assignment — or, new in 2.8, publish the new version as a new app that **supersedes** the earlier one and roll it out group by group. **Status in Intune** then shows the devices installed, failed and pending, with every error code explained. [Publishing guide](docs/INTUNE-PUBLISH.md).

<table><tr><td width="50%"><b>Ways to connect</b><br><a href="docs/screenshots/en/connection.png"><img src="docs/screenshots/en/connection.png" alt="Microsoft Intune connection options" width="100%"></a></td><td width="50%"><b>Publish to Intune</b><br><a href="docs/screenshots/en/publish.png"><img src="docs/screenshots/en/publish.png" alt="Publishing dialog" width="100%"></a></td></tr><tr><td width="50%"><b>A new version that supersedes the earlier one</b><br><a href="docs/screenshots/en/publish-supersede.png"><img src="docs/screenshots/en/publish-supersede.png" alt="Update an earlier version, supersede it, or create another app" width="100%"></a></td><td width="50%"><b>Status in Intune</b><br><a href="docs/screenshots/en/status.png"><img src="docs/screenshots/en/status.png" alt="Devices installed, failed and pending, with the error codes explained" width="100%"></a></td></tr></table>

### 08 · Deploy many applications at once

Tick applications of the catalog (winget or Microsoft Store), set what they share, and generate — and optionally publish — them all. The shared choices include what to do with the versions already installed and the reinstall where the app already is; each application shows its step, percentage and time left. Anything that would need a guess is skipped with the reason and can be finished in the editor.

<a href="docs/screenshots/en/batch.png"><img src="docs/screenshots/en/batch.png" alt="Batch packaging and deploy with the state of every application" width="100%"></a>

### 09 · Find packages and resume your work

Reopen projects, search by name or publisher, sort by date, name or available updates, and recover from an empty search with one click.

<table><tr><td width="50%"><b>Package library and sorting</b><br><a href="docs/screenshots/en/packages.png"><img src="docs/screenshots/en/packages.png" alt="Package library and sorting" width="100%"></a></td><td width="50%"><b>Actionable empty search results</b><br><a href="docs/screenshots/en/no-results.png"><img src="docs/screenshots/en/no-results.png" alt="Actionable empty search results" width="100%"></a></td></tr></table>

### 10 · Work your way

English or Portuguese, light or dark, portable or installed for your user, updates from inside the application, and defaults that every new package starts from.

<table><tr><td width="50%"><b>General settings, updates and folders</b><br><a href="docs/screenshots/en/settings.png"><img src="docs/screenshots/en/settings.png" alt="General settings" width="100%"></a></td><td width="50%"><b>Connection settings and status</b><br><a href="docs/screenshots/en/intune.png"><img src="docs/screenshots/en/intune.png" alt="Connection settings and status" width="100%"></a></td></tr></table>

## What each build delivers

| Output | Purpose |
| --- | --- |
| **`.intunewin`** | Content prepared for upload to Microsoft Intune. |
| **PSAppDeployToolkit package** | Installation, uninstallation, actions and user experience. |
| **Detection script** | Check installation against your configured rule. |
| **Commands and instructions** | Installation/uninstallation reference and Intune field guidance. |
| **Metadata, tests and project** | Application information, Pester verification suite (`Tests\Package.Tests.ps1`), SHA-256 manifest (`PackageHashManifest.json`) and reusable project settings. |

Test locally or in **Windows Sandbox**, where available, with results and logs. Command-line options support automation. [Documentation](docs/BUILDING.md).

<a id="get-started"></a>
## Get started in three steps

1. Use the download button at the top and extract the ZIP.
2. Open **`J365.IntunePSApp.exe`** and complete tool preparation. The runtime is included; no .NET SDK is required.
3. Select an installer or a catalog application, configure the project and review before building — or tick several applications (winget or Microsoft Store) and deploy them together. Validate in a pilot group before distribution. The [user manual](docs/USER-GUIDE.md) walks through every screen.

<a id="new-in-308"></a>
## New in 3.0.8 (Major Enterprise Offline Suite Update)

- **All-in-one 100% open-source offline suite (~200–300 MB, zero dummy padding):** bundles Microsoft-signed **PowerShell 7.7**, **PSScriptAnalyzer 1.25**, **Pester 5.7**, Patch My PC-signed **PSAppDeployToolkit 4.1.8 (Stable)** + **4.2.0-rc2 (Preview `.7z`)**, **WiX Toolset 3.14.1 RTM** (MS-RL), **7-Zip 26.06**, **lessmsi 2.12**, the offline **16,500+ winget catalog**, **5 Enterprise Starter Kits**, **20 Intune Proactive Remediations**, and an SPDX 2.3 SBOM (`sbom.spdx.json`). Everything runs offline on first launch with zero downloads required.
- **Anti-false-positive hardening & Defender Shield:** removed the plaintext `CI\Policy` (`VerifiedAndReputablePolicyState`) registry edit and `CiTool.exe` call from `Sandbox-Test.ps1`, replaced the hidden `cmd.exe /c ... ping` self-delete loop with clean PowerShell, enabled deterministic builds and hardware `<CETCompat>true</CETCompat>`, added **Defender Shield** (built-in + `PSScriptAnalyzer` script auditor, Trust & Antivirus Diagnostics window, one-click Defender workspace exclusion snippet, and direct Microsoft Security Intelligence submission), and added **Authenticode package script signing** (list code-signing certificates, create a local RSA-3072 CNG test cert, export `.cer` + Intune Trusted Publisher deployment guide, and auto-sign scripts before `.intunewin` creation).
- **Portable-to-MSI Wrapper & deep installer intelligence:** convert any portable `.zip`, `.7z`, `.exe` or folder into a native Windows Installer `.msi` via the bundled **WiX 3.14** compiler (deterministic `UpgradeCode`, Start Menu shortcut, clean uninstall), extract `.7z`/NSIS inner program icons automatically, and detect silent switches for **Velopack**, **7-Zip SFX**, **Qt Installer**, **Squirrel**, **InstallShield**, **Caphyon**, **WiX Burn**, **Install4j**, **Inno Setup**, and **NSIS** across both ASCII and UTF-16LE buffers.
- **Evolved install, uninstall, detection & Intune deployment:**
  - **23 ready-made PSADT 4 actions** (added **Add/Remove Windows Firewall rule**, **Install certificate**, **Install font**, and **Remove AppX/MSIX package**) with **AvalonEdit** PowerShell syntax highlighting and Defender Shield audit inside the script viewer and action editor.
  - **Composite `RegistryAndFile` detection** (combine Installed Apps registry + file/version check), $O(1)$ MSI `ProductCode` detection, fixed `0.0.0.0` version fallback, deterministic `try/finally` registry handle cleanup, and `1618` busy-installer retry inside uninstall too.
  - **4× faster parallel Intune upload** on PowerShell 7 (chunked 4-way parallel Azure Blob upload with PS 5.1 fallback), OData type-cast `$select` lookup, **`uninstall` assignment intent**, **Entra ID exclusion group** (`exclusionGroupAssignmentTarget`), **Delivery Optimization priority**, **Windows 11 25H2**, and **`EnforceSignatureCheck`** for signed detection scripts.
  - **254 curated enterprise apps**, **5 Enterprise Starter Kits**, **20 Proactive Remediation script pairs** (40 pure-ASCII scripts ready for Intune), and automatic **Pester + SHA-256 hash manifest** generation for every package.
- **Microsoft Store MSIX & supply-chain security:** every release now ships a Store-ready **`J365-IntunePSApp-3.0.8-win-x64.msix`** package alongside the portable ZIP, `msstore.yml` Partner Center publish workflow ([Microsoft Store guide](docs/MICROSOFT-STORE.md)), **CodeQL** static security analysis, **Dependabot**, **SPDX 2.3 SBOM**, and **GitHub Artifact Attestations**. New CLI diagnostics: `--doctor`, `--audit`, `--sign`, and `--catalog-search`.

## New in 3.0.7 (Big Update)

- **18 ready-made PSAppDeployToolkit 4 actions:** added **Set user registry value (all users)** via `Invoke-ADTAllUsersRegistryAction` (`HKCU` across signed-in users, unloaded profiles and the Default profile), **Start a service** (with startup type) and **Extract a `.zip` archive**, plus live search in the action picker, double-click editing and single-file `CopyFile` fixes.
- **175 curated enterprise applications** (more than doubled from 84), verified against the live winget database with processes to close, *Installed apps* patterns, silent install/uninstall switches, `neverRemove`/`removePrevious` rules and bilingual notes, alongside **All / Curated / MSI / EXE** filter pills and prefix-ranked search.
- **Batch deployment kits (`.j365batch.json`), N+1 prefetching and CSV export:** save and reload batch selections and shared options (**Save kit** / **Load kit** or `--batch @kit.j365batch.json`), download the next installer in the background while the current package builds, and export reports to **CSV**.
- **One-click Publish from *My packages*, saved Entra ID group presets and custom return codes:** publish built packages straight from the library, reuse friendly Entra group presets across publishing, batch and status views, and propagate `ExtraSuccessCodes` into `intune-app.json`, Intune `returnCodes` and Windows Sandbox.
- **Interactive *Status in Intune* & smarter installer/version handling:** click any outcome card or type to filter devices, export CSV reports, inspect new hints (`0x87D30067`, `1638`, `3010`, `60008`, `60012`), target **Windows 11 24H2 / 25H2**, detect **WiX Burn** and **Install4j** silent switches, and rank pre-release versions (`1.0-beta1` < `1.0`) accurately across detection, removal and supersedence.

## New in 3.0.1 to 3.0.6

- **Remove any installed version** (3.0.1): one choice, in the editor, the company defaults and the batch. The package removes older versions, the same one and newer ones before installing, silently or with notification; shared components are never removed.
- **Reinstall also where the app is already installed** (3.0.3): Intune runs the package once on every device, even where an earlier package of the same app installed it (until now the mark of that package made Intune consider the app installed).
- **Real percentage and time left** (3.0.2 and 3.0.4): while the `.intunewin` is created (the six passes of Microsoft's tool, measured by the actual work), on each application of the batch, during the upload to Intune (reported every 10% before) and on downloads.
- **Every application of the catalog downloads** (3.0.5): the database checks every installer link each day. When the newest version in winget has a dead link (about 2% of them, Autodesk DWG TrueView 2027 among them), the earlier version that works takes its place; when none works, the application is marked *Link unavailable*, *Supported only* hides it, the batch skips it with the reason and the vendor's site is offered.
- **Installations that collide are tried again** (3.0.6): an `.exe` setup waits for Windows Installer, and one that fails while another installation runs ends with 1618, which Intune retries, instead of a failure. A copy that cannot be removed ends with a code of its own (69001), explained in *Status in Intune*, and the publication finds an app of the same product under another name by its package mark (written in the notes of the app) before creating a second one.
- **A clearer batch** (3.0.1): the catalog bar on one line, with the count, and texts in the singular for one application.

## New in 3.0

- **Silent installation or with notification:** the four display modes, the choice of Intune notifications and the deferrals became one choice. *With notification* shows the windows of the package and the notifications of Intune; *Silent* shows nothing. Older projects still open.
- **No deferral:** the option to let the user defer the installation (3 times by default) was removed.
- **Removal guaranteed before installing:** whatever is installed goes first, the same version included. An MSI by its product code; an .exe by the switches of the package, by the silent command it registered or by the switches of Inno Setup and NSIS, recognised on the device. If a copy is still installed, the installation stops with an error (or installs over it, if you allow it).
- **Less for an antivirus to doubt:** the executable is no longer compressed and the application no longer removes the "mark of the web" of the files it downloads. Smart App Control still requires a signed release ([how to sign](docs/SIGNING.md)).

2.8 brought supersedence (a new version, group by group) and the install status in Intune; 2.7, update checks that work on company networks and the [user manual](docs/USER-GUIDE.md). All changes: [CHANGELOG](CHANGELOG.md).
## Quality as the product evolves

Every release passes **550+ automated tests** on Windows (generated scripts parsed by Windows PowerShell 5.1, packaging, detection including composite `RegistryAndFile`, pre-release version comparison, custom return codes, Defender Shield security audit, WiX MSI wrapper, 7z archive safety, Authenticode signing config, 23 ready-made actions, 254 curated entries, 5 Starter Kits, 20 Proactive Remediations, publication end to end against a local stand-in of Microsoft Graph, install status and CSV export, Microsoft Store parsing, batch planning and `.j365batch.json` kits, localization), plus **CodeQL** static analysis, `--doctor` smoke checks, bundle integrity verification, and interface checks that render the editor, settings, connection, publishing, status and batch windows in both languages and themes. See the [quality review](docs/QUALITY.md).

Existing projects remain readable. Updating the editor does not change existing tenant applications. New packages carry a revision record; regenerate legacy packages to create one.

**Compatibility:** WPF/.NET 10 editor for Windows x64. ARM64 package settings do not imply a native ARM64 editor. Silent switches, detection and restart behavior depend on the installer and require testing. Publishing to a live tenant (packages and Microsoft Store apps) should be validated with a pilot group.

**Signing & Microsoft Store:** portable GitHub releases are not Authenticode-signed yet until SignPath Foundation onboarding completes (3.0.8 includes Defender Shield, local script signing, SBOM, CodeQL, provenance attestation, and a Store-ready `.msix` package that Microsoft signs upon Store certification). See the [code signing policy](#code-signing-policy), [signing guidance](docs/SIGNING.md), and [Microsoft Store publishing guide](docs/MICROSOFT-STORE.md).

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- **What is signed:** only the release executable built by GitHub Actions from this public repository, after the tests pass. Every signing request is approved by hand.
- **Committers and reviewers:** [Sérgio Sant'Ana Junior](https://github.com/sesantanajr). **Approvers:** [Sérgio Sant'Ana Junior](https://github.com/sesantanajr).
- **Privacy policy:** this program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

Signed releases start with the first version published after the project is accepted by the foundation; until then the releases are unsigned. The full policy: [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md).

## Documentation & community

[User manual](docs/USER-GUIDE.md) · [Microsoft Store (MSIX)](docs/MICROSOFT-STORE.md) · [Changelog](CHANGELOG.md) · [Quality review](docs/QUALITY.md) · [Intune publishing](docs/INTUNE-PUBLISH.md) · [Building](docs/BUILDING.md) · [Architecture](docs/ARCHITECTURE.md)

[Contribute](CONTRIBUTING.md) · [Report an issue](https://github.com/sesantanajr/J365-IntunePSApp/issues) · [Security](SECURITY.md) · [SHA256SUMS.txt](https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.0.8/SHA256SUMS.txt) · [SBOM (SPDX)](https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.0.8/sbom.spdx.json)

---

<p align="center"><b>Created by <a href="https://www.linkedin.com/in/sergiosantanacloud/">Sérgio Sant'Ana Junior</a></b><br><a href="https://jornada365.cloud">Jornada 365</a> · Your journey starts here.</p>
<p align="center"><a href="https://jornada365.cloud"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/assets/j365-blog-logo-dark.png"><img src="docs/assets/j365-blog-logo.png" alt="Jornada 365" width="220"></picture></a></p>

Built on [PSAppDeployToolkit](https://psappdeploytoolkit.com), with catalog data from [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs). An independent project, not affiliated with Microsoft.

[MIT License](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Code signing policy](CODE_SIGNING_POLICY.md)
