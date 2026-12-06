<p align="center"><strong>English</strong> · <a href="README.pt-BR.md">Português (Brasil)</a></p>

<p align="center"><img src="docs/assets/hero-en.svg" alt="J365 IntunePSApp 3.0.10 — from installer to Intune, with control at every step" width="100%"></p>

<p align="center"><b>Fewer repetitive tasks. More consistent deployment packages.</b><br>A visual workspace to prepare, customize, test and publish Windows applications to Microsoft Intune.</p>
<p align="center"><a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.0.10/J365-IntunePSApp-3.0.10-win-x64.zip"><img src="docs/assets/download-en.svg" alt="Download J365 IntunePSApp 3.0.10 — Windows x64" width="400"></a></p>
<p align="center"><a href="#new-in-3010">What's new in 3.0.10</a> · <a href="#features">Explore the features</a> · <a href="docs/USER-GUIDE.md"><b>User manual</b></a> · <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki"><b>Wiki (EN / PT)</b></a> · <a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/tag/v3.0.10">Release notes</a></p>
<p align="center"><a href="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/build.yml"><img alt="Build and tests" src="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/build.yml/badge.svg"></a> <a href="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/codeql.yml"><img alt="CodeQL" src="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/codeql.yml/badge.svg"></a> <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/license-MIT-315CF5?style=flat-square"></a> <img alt="Windows x64" src="https://img.shields.io/badge/Windows-x64-0A5CA8?style=flat-square"></p>

## Your next deployment package starts here

Turn an MSI or EXE installer — or any application of the winget catalog and the Microsoft Store — into an organized Microsoft Intune package. **J365 IntunePSApp** brings installation settings, user experience, actions, detection and publishing together in a guided workflow built on **PSAppDeployToolkit**.

| Prepare faster | Standardize the experience | Stay in control |
| --- | --- | --- |
| A catalog of winget and the Microsoft Store, installer analysis, silent-switch suggestions and batch deploy. | Silent installation or with notification, company logo, colors, messages and reusable defaults. | Review before building, tests, logs and protection against stale package publishing. |

<a href="docs/screenshots/en/home-dark.png"><img src="docs/screenshots/en/home-dark.png" alt="J365 IntunePSApp 3.0.10: database, packages, toolkit and Intune connection at a glance" width="100%"></a>

**One complete workflow:** catalog or installer → application → experience → actions → uninstall → detection → branding → build → test → publish. Every screen is explained in the **[user manual](docs/USER-GUIDE.md)**.

## User manual & Official Wiki

**[Open the user manual](docs/USER-GUIDE.md)**: every screen, step by step and with captures — installation and first run, the catalog (winget and Microsoft Store), the eight steps of the editor, tests, connecting and publishing to Intune, supersedence, the install status, batch deploy, settings, updating the application, the command line and troubleshooting. *Em português: [Manual de uso](docs/USER-GUIDE.pt-BR.md).*

**[Open the Official Bilingual Wiki (English & Português)](https://github.com/sesantanajr/J365-IntunePSApp/wiki)** — deep technical guides for administrators and automation engineers:

| English Wiki Guides | Guias da Wiki em Português |
| --- | --- |
| [Getting Started](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Getting-Started) · [Catalog & Installer Analysis](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Catalog-and-Installer-Analysis) · [8-Step Workflow](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Packaging-Workflow) · [Install & Uninstall Engine](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Install-and-Uninstall-Engine) · [Detection & Package Mark](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Detection-Rules-and-Package-Mark) · [23 Ready-Made Actions](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Ready-Made-Actions) · [Batch & Kits](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Batch-Packaging-and-Kits) · [Intune Publishing & Supersedence](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Publishing-to-Intune-and-Supersedence) · [Script Signing & App Control](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Script-Signing-and-App-Control) · [CLI & Automation](https://github.com/sesantanajr/J365-IntunePSApp/wiki/CLI-and-Automation) · [Architecture & Security](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Architecture-and-Security) · [Troubleshooting & Error Codes](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Troubleshooting-and-Error-Codes) · [FAQ](https://github.com/sesantanajr/J365-IntunePSApp/wiki/FAQ) | [Início Rápido](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Inicio-Rapido) · [Catálogo e Análise](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Catalogo-e-Analise-de-Instaladores) · [Fluxo em 8 Etapas](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Fluxo-de-Empacotamento) · [Motor de Instalação e Remoção](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Motor-de-Instalacao-e-Desinstalacao) · [Detecção e Marca do Pacote](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Regras-de-Deteccao-e-Marca-do-Pacote) · [23 Ações Prontas](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Acoes-Prontas) · [Lote e Kits](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Empacotamento-em-Lote-e-Kits) · [Publicação e Substituição](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Publicacao-no-Intune-e-Substituicao) · [Assinatura e App Control](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Assinatura-de-Scripts-e-App-Control) · [Linha de Comando](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Linha-de-Comando-e-Automacao) · [Arquitetura e Segurança](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Arquitetura-e-Seguranca) · [Solução de Problemas e Erros](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Solucao-de-Problemas-e-Codigos-de-Erro) · [FAQ](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Perguntas-Frequentes) |

<a id="features"></a>
## Explore the features

Actual **3.0.10** workflow captures with a demonstration company (Contoso) and the 7-Zip MSI, packaged for real. Click images to enlarge. The Intune connection is a sample: nothing was published to a tenant.

### 01 · Find any application

Search more than 16,500 applications of winget by name, publisher or ID — with quick filter pills (**All**, **Curated**, **MSI**, **EXE**), every installer, the silent switches that will be used and **338 enterprise applications curated by Jornada 365** — plus the Microsoft Store live, by name or product ID. **Download and package** checks the installer against its SHA256 and opens it in the editor already filled in.

<a href="docs/screenshots/en/catalog.png"><img src="docs/screenshots/en/catalog.png" alt="Catalog search with installers, silent switches and curation" width="100%"></a>

### 02 · Present applications clearly in Intune

The installer is analysed and recognised; name, version, architecture, context and icon are filled in. Description, publisher, developer, owner and information/privacy links go to Intune in their own fields.

<table><tr><td width="50%"><b>Application, architecture and context</b><br><a href="docs/screenshots/en/application.png"><img src="docs/screenshots/en/application.png" alt="Application step" width="100%"></a></td><td width="50%"><b>Information shown in Intune and the Company Portal</b><br><a href="docs/screenshots/en/metadata.png"><img src="docs/screenshots/en/metadata.png" alt="Application information for Intune" width="100%"></a></td></tr></table>

### 03 · Shape the installation experience

Choose between an installation **with notification** (the windows of the package and the notifications of Intune) and a **silent** one (nothing shows), set app closing and messages, with a live preview of the real PSAppDeployToolkit dialog. The installation cannot be deferred. Add pre/post-install actions — 23 ready-made ones for files, registry, services, firewall rules, certificates, fonts, dependencies and custom commands — with PowerShell highlighting and a check of your own script code.

<table><tr><td width="50%"><b>Silent installation or with notification</b><br><a href="docs/screenshots/en/experience.png"><img src="docs/screenshots/en/experience.png" alt="Silent installation or with notification" width="100%"></a></td><td width="50%"><b>Ready-made actions and extra files</b><br><a href="docs/screenshots/en/actions.png"><img src="docs/screenshots/en/actions.png" alt="Ready-made actions and extra files" width="100%"></a></td></tr></table>

### 04 · Plan updates and detection

Choose what each package does with the versions already installed: **remove any version** (older, the same or newer) and install again, **keep a newer version**, or **install over** what is there. Shared components (Visual C++ and .NET runtimes, WebView2, Edge) are never removed, and if a copy cannot be removed the installation stops instead of leaving two versions side by side. With **Reinstall also where the app is already installed**, Intune runs the package once on every device, also where an earlier package installed the app. Detect by name/version, product code, file, or name and file together, with the package mark, and test the rule on your computer.

<table><tr><td width="50%"><b>Previous and kept versions</b><br><a href="docs/screenshots/en/uninstall.png"><img src="docs/screenshots/en/uninstall.png" alt="Previous version handling" width="100%"></a></td><td width="50%"><b>Detection rules and local checks</b><br><a href="docs/screenshots/en/detection.png"><img src="docs/screenshots/en/detection.png" alt="Detection rules and local checks" width="100%"></a></td></tr></table>

### 05 · Make deployments reflect your company

Use your company name, logo and accent color in the PSAppDeployToolkit dialogs, save them as company defaults, and work in a light, dark or Windows-matched theme.

<table><tr><td width="50%"><b>Company branding and colors</b><br><a href="docs/screenshots/en/branding.png"><img src="docs/screenshots/en/branding.png" alt="Company branding and colors" width="100%"></a></td><td width="50%"><b>Editor appearance</b><br><a href="docs/screenshots/en/appearance.png"><img src="docs/screenshots/en/appearance.png" alt="Editor appearance" width="100%"></a></td></tr></table>

### 06 · Generate, test and know when to rebuild

One click builds the PSAppDeployToolkit package, the detection script and the `.intunewin`, with the commands and the instructions for Intune, showing the real percentage and the time left while it works. Test it here or in Windows Sandbox. Changed settings mark the result as outdated and disable publishing and testing until you generate it again.

<table><tr><td width="50%"><b>Package ready for Intune</b><br><a href="docs/screenshots/en/generated.png"><img src="docs/screenshots/en/generated.png" alt="Package ready for Intune" width="100%"></a></td><td width="50%"><b>Outdated package: generate again</b><br><a href="docs/screenshots/en/needs-rebuild.png"><img src="docs/screenshots/en/needs-rebuild.png" alt="Outdated package warning" width="100%"></a></td></tr></table>

### 07 · Connect, publish and follow the installation

Connect with your account, an app certificate kept in the TPM, an existing registration or Azure Cloud Shell. Create or update the app in Intune with the upload percentage and time left, the icon, detection, requirements and an optional assignment (available, required or uninstall, with an excluded group) — or, new in 2.8, publish the new version as a new app that **supersedes** the earlier one and roll it out group by group. **Status in Intune** then shows the devices installed, failed and pending, with every error code explained. [Publishing guide](docs/INTUNE-PUBLISH.md).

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
| **Metadata and project** | Application information and reusable project settings. |
| **Signed scripts (optional)** | With your code-signing certificate, the package script and the detection script are signed before the `.intunewin` is sealed. |

Test locally or in **Windows Sandbox**, where available, with results and logs. Command-line options support automation. [Documentation](docs/BUILDING.md).

<a id="get-started"></a>
## Get started in three steps

1. Use the download button at the top and extract the ZIP.
2. Open **`J365.IntunePSApp.exe`** and complete tool preparation. The runtime is included; no .NET SDK is required.
3. Select an installer or a catalog application, configure the project and review before building — or tick several applications (winget or Microsoft Store) and deploy them together. Validate in a pilot group before distribution. The [user manual](docs/USER-GUIDE.md) walks through every screen.

<a id="new-in-3010"></a>
## New in 3.0.10 (Core Accuracy & Reliability Overhaul)

3.0.10 deepens the accuracy of the core **installation, uninstallation, and detection** engines across real-world enterprise installers while keeping the portable ~70 MB single-file design:

- **Deep MSI table inspection (`MsiReader.Inspect`):** walks `Directory`, `Component`, `File`, and `Shortcut` tables to automatically fill **processes to close** and **portable detection file paths** (`%ProgramFiles%\...`), normalizes dual-scope MSIs (`ALLUSERS=1 MSIINSTALLPERUSER=""`), switches per-user MSIs to *User* context, and sets `ARPSYSTEMCOMPONENT=1` hidden packages to *Product code* detection.
- **Expanded `.exe` installer intelligence:** detects **Electron Builder NSIS** scope flags (`/S /allusers` for `System` packages so silent installs never land in `systemprofile`, `/S /currentuser` + *User* context for per-user-only builds), distinguishes MSI-backed **InstallShield** from **InstallScript**, recognizes **BitRock InstallBuilder** (`--mode unattended --unattendedmodeui none`), **Qt Installer**, **Setup Factory**, **InstallAware**, and **Wise**, and parses **7-Zip SFX** headers (`RunProgram` and Adobe Reader SFX).
- **Automatic `.mst` transform path resolution:** resolves relative `TRANSFORMS="corp.mst"` files across `Files\` and `SupportFiles\` via `Start-ADTMsiProcess -Transforms`, preventing Windows Installer error `1624`.
- **Assertive endpoint uninstallation:** detects hidden MSI registry entries (`UninstallString` calling `msiexec.exe {GUID}` without `WindowsInstaller = 1`), preserves `/allusers` and `/currentuser` during Electron NSIS uninstalls (eliminating `69001`/`69002` leftovers in `HKLM`), recognizes **WiX Burn**, **BitRock**, **Qt**, **Install4j**, **Velopack**, **Squirrel**, and **Chromium (`--force-uninstall`)**, and filters out `HKLM` copies in *User*-context packages.
- **Resilient detection & version comparison:** unified comparison across C# and PowerShell for Win32 comma versions (`2, 5, 1, 0`), `21.0.5_11` updates, SemVer `+build` metadata (`1.2.3+2026` == `1.2.3`), and natural numeric pre-releases (`1.0-rc10` > `1.0-rc2`); rescues blank ARP `DisplayVersion` values from `DisplayIcon` or the composite detection file; adds a **Browse...** button on Step 6 that generalizes local paths to `%ProgramFiles%`.
- **Pre-build validation, `--analyze` CLI, Intune diagnostics, 338 curated apps & Bilingual Wiki:** catches pasted `msiexec /i`, missing `.mst` files, and `x86`/`x64` `ProgramFiles` mismatches before building; adds `J365.IntunePSApp.exe --analyze <installer>` JSON inspection and richer `--build` flags; explains `0x87D30065`, `1601`, `1624`, `1625`, and `1639` in *Status in Intune*; expands curated coverage to **338 verified enterprise apps**; and introduces the **[Bilingual GitHub Wiki](https://github.com/sesantanajr/J365-IntunePSApp/wiki)**.

<a id="new-in-309"></a>
## New in 3.0.9 (fine-tuning)

3.0.9 keeps what 3.0.8 added to packages and to Intune, and takes back what did not belong in a packaging tool.

- **The download is the application again (about 70 MB):** the offline suite of 3.0.8 (a 250 MB zip with PowerShell 7, PSScriptAnalyzer, Pester, WiX, 7-Zip, lessmsi, a preview toolkit and a copy of the database) is gone. PSAppDeployToolkit and the database download on first use, as in 3.0.7, and the folders 3.0.8 left next to the executable are removed on the first start.
- **Removed:** the five preset kits (*Enterprise Starter Kits*) and the library of 20 Proactive Remediations of the home screen, both outside the job of packaging an application; the portable-to-MSI wrapper (WiX); the preview channel of PSAppDeployToolkit (4.2.0-rc2); the MSIX package and the Microsoft Store workflow; the Pester tests and hash manifest written into every package; the score and the "Defender Shield" name of the script check; the `--doctor` and `--sign` options. Your own batch kits (`.j365batch.json`) stay.
- **PSAppDeployToolkit 4.1.8 is 4.1.8 again:** 3.0.8 read an example line the toolkit leaves commented in its manifest and called the stable 4.1.8 "4.1.8-alpha1"; copies saved under that name get their name back. Only stable releases are downloaded, and a `.7z` template (4.2) is extracted in one pass.
- **Script signing that holds in Intune:** with a code-signing certificate chosen in *Settings › Components*, the package script and the detection script are signed before the `.intunewin` is sealed (3.0.8 signed the detection script after copying it, so Intune received it unsigned), with a timestamp when the service answers. The signature check of Intune is never turned on by itself: *Publish* offers it only for a signed detection script. *Export .cer and Intune guide* writes a guide with profiles that exist in Intune (Trusted Root, and Trusted Publishers through the OMA-URI of the RootCATrustedCertificates CSP).
- **Publication with Windows PowerShell 5.1 again**, as in 3.0.7 (3.0.8 depended on the PowerShell 7 it carried). An *uninstall* assignment to all users or all devices now asks first, as a *required* one already did, and the batch applies the signing, the excluded group and the supersedence saved in a kit.
- **A script check without false alarms:** `HKCU` inside `Invoke-ADTAllUsersRegistryAction` or with `-SID`, packages installed for the user, comments and the toolkit's own module are no longer flagged, and every point shows its line. `--audit <script|folder>` runs it from the command line.
- **Corrections:** firewall rules take TCP/UDP ports and ranges (3.0.8 dropped a port set with protocol *Any*, which opened the rule to every port, and filtered the local port of outbound rules) and are removed by their exact name; a font whose file is in use is installed under another name instead of failing; file detection uses the product version only when the file version follows another numbering; switches that were guesses (uninstall of InstallShield and Advanced Installer, install of 7-Zip SFX) were removed; removing the per-user installation waits for the application to close; *Settings* keeps a chosen certificate that went missing instead of clearing it; Dependabot opens one grouped pull request a month.

## New in 3.0.8

- **23 ready-made PSAppDeployToolkit 4 actions:** added **Add/Remove a Windows Firewall rule**, **Install a certificate**, **Install a font** and **Remove an AppX/MSIX package**, with PowerShell highlighting in the script viewer and the action editor.
- **Detection by name and file together** (`RegistryAndFile`), the MSI product code read directly, and the 1618 retry (another installation running) also during removal.
- **Publishing:** the *uninstall* intent, an Entra ID group excluded from the assignment, Delivery Optimization priority, Windows 11 25H2 as minimum OS and an optional signature check for signed detection scripts.
- **Installers:** silent switches of Velopack and Qt Installer, 7-Zip SFX recognised, installer markers found in UTF-16 text too, and program icons from inside NSIS and 7z installers when 7-Zip is installed on the computer.
- **254 curated enterprise applications**, deterministic builds compatible with CET shadow stacks, **CodeQL** analysis and build provenance attestations for the release files.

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

Every release passes **584 automated tests** on Windows (generated scripts parsed by Windows PowerShell 5.1, packaging, detection including `RegistryAndFile` and blank `DisplayVersion` rescue, SemVer/Win32/pre-release version comparison, custom return codes, `.mst` transforms, the 23 ready-made actions, script signing and the script check, safe `.zip`/`.7z` extraction, the publication end to end against a local stand-in of Microsoft Graph, the install status and CSV export, the Microsoft Store parsing, batch planning and `.j365batch.json` kits, 338 curated entries, localization) plus **CodeQL** analysis and interface checks that render the editor, settings, connection, publishing, status and batch windows in both languages and themes. See the [quality review](docs/QUALITY.md).

Existing projects remain readable. Updating the editor does not change existing tenant applications. New packages carry a revision record; regenerate legacy packages to create one.

**Compatibility:** WPF/.NET 10 editor for Windows x64. ARM64 package settings do not imply a native ARM64 editor. Silent switches, detection and restart behavior depend on the installer and require testing. Publishing to a live tenant (packages and Microsoft Store apps) should be validated with a pilot group.

**Signing:** releases are not Authenticode-signed yet (3.0.10 included). See the [code signing policy](#code-signing-policy) below and the [signing guidance](docs/SIGNING.md) if Windows policy blocks execution; the same guide shows how to sign the scripts of your packages with your own certificate.

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- **What is signed:** only the release executable built by GitHub Actions from this public repository, after the tests pass. Every signing request is approved by hand.
- **Committers and reviewers:** [Sérgio Sant'Ana Junior](https://github.com/sesantanajr). **Approvers:** [Sérgio Sant'Ana Junior](https://github.com/sesantanajr).
- **Privacy policy:** this program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

Signed releases start with the first version published after the project is accepted by the foundation; until then the releases are unsigned. The full policy: [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md).

## Documentation & community

[User manual](docs/USER-GUIDE.md) · [Wiki (EN / PT)](https://github.com/sesantanajr/J365-IntunePSApp/wiki) · [Changelog](CHANGELOG.md) · [Quality review](docs/QUALITY.md) · [Intune publishing](docs/INTUNE-PUBLISH.md) · [Building](docs/BUILDING.md) · [Architecture](docs/ARCHITECTURE.md)

[Contribute](CONTRIBUTING.md) · [Report an issue](https://github.com/sesantanajr/J365-IntunePSApp/issues) · [Security](SECURITY.md) · [SHA256SUMS.txt](https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.0.10/SHA256SUMS.txt)

---

<p align="center"><b>Created by <a href="https://www.linkedin.com/in/sergiosantanacloud/">Sérgio Sant'Ana Junior</a></b><br><a href="https://jornada365.cloud">Jornada 365</a> · Your journey starts here.</p>
<p align="center"><a href="https://jornada365.cloud"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/assets/j365-blog-logo-dark.png"><img src="docs/assets/j365-blog-logo.png" alt="Jornada 365" width="220"></picture></a></p>

Built on [PSAppDeployToolkit](https://psappdeploytoolkit.com), with catalog data from [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs). An independent project, not affiliated with Microsoft.

[MIT License](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Code signing policy](CODE_SIGNING_POLICY.md)
