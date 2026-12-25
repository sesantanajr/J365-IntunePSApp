<p align="center"><strong>🇺🇸 English</strong> · <a href="README.pt-BR.md">🇧🇷 Português (Brasil)</a></p>

<p align="center"><img src="docs/assets/hero-en.svg" alt="J365 IntunePSApp 3.1.0 — from installer to Intune, with control at every step" width="100%"></p>

<p align="center"><b>Fewer repetitive tasks. More consistent deployment packages.</b><br>A 100% self-contained visual workspace and CLI to analyze, package, test, sign, and publish Windows applications to Microsoft Intune on <b>PSAppDeployToolkit 4</b>.</p>

<p align="center">
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.1.0/J365-IntunePSApp-3.1.0-win-x64.zip"><img src="docs/assets/download-en.svg" alt="Download J365 IntunePSApp 3.1.0 — Windows x64" width="380"></a>
  &nbsp;
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki"><img src="docs/assets/open-wiki-en.svg" alt="Open Official Bilingual Wiki and User Manual" width="360"></a>
</p>

<p align="center">
  <a href="#new-in-310">What's new in 3.1.0</a> ·
  <a href="#official-wiki-and-manual"><b>Wiki &amp; Manual (EN / PT)</b></a> ·
  <a href="#features">Explore the features</a> ·
  <a href="#cli-and-automation">CLI &amp; Automation</a> ·
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/tag/v3.1.0">Release notes (v3.1.0)</a>
</p>

<p align="center">
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/build.yml"><img alt="Build and tests" src="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/build.yml/badge.svg"></a>
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/codeql.yml"><img alt="CodeQL" src="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/codeql.yml/badge.svg"></a>
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/latest"><img alt="Latest Release" src="https://img.shields.io/github/v/release/sesantanajr/J365-IntunePSApp?style=flat-square&color=315CF5&label=release"></a>
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/license-MIT-10B981?style=flat-square"></a>
  <img alt="Windows 10 | 11 x64" src="https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0A5CA8?style=flat-square">
  <img alt=".NET 10 Self-Contained" src="https://img.shields.io/badge/.NET%2010-Self--Contained-6366F1?style=flat-square">
  <img alt="PSAppDeployToolkit 4" src="https://img.shields.io/badge/PSADT-v4-D99B26?style=flat-square">
</p>

<p align="center"><img src="docs/assets/metrics-en.svg" alt="J365 IntunePSApp v3.1.0 Key Metrics: 16,700+ Apps, 338 Curated Apps, 23 Actions, 639 Tests, ~70 MB Portable" width="100%"></p>

---

## Your next deployment package starts here

Turn any `.msi` or `.exe` installer — or any application from the **16,700+ winget catalog** and the **Microsoft Store** — into a standardized, production-ready Microsoft Intune package. **J365 IntunePSApp** brings deep installer inspection, silent install/uninstall intelligence, user experience, 23 ready-made actions, resilient detection, Authenticode script signing, and Microsoft Graph publishing together in one guided workflow built on **PSAppDeployToolkit 4**.

| Prepare with accuracy | Standardize the experience | Stay in full control |
| --- | --- | --- |
| Deep MSI table inspection (`Directory`/`File`/`Shortcut`), Electron/NSIS/Inno/Burn/BitRock/7z-SFX recognition, **338 curated enterprise profiles**, daily link verification, and batch deploy. | Silent installation or branded user notification, company logo, accent colors, running-app prompts, **23 ready-made PSADT 4 actions**, and reusable company defaults. | Pre-build validation, script audit, local &amp; Windows Sandbox testing, Authenticode script signing before `.intunewin` sealing, supersedence, and live Intune device status. |

<table>
  <tr>
    <td width="50%"><b>Workspace — Dark Theme</b><br><a href="docs/screenshots/en/home-dark.png"><img src="docs/screenshots/en/home-dark.png" alt="J365 IntunePSApp 3.1.0 dark workspace: database, packages, toolkit and Intune connection" width="100%"></a></td>
    <td width="50%"><b>Workspace — Light Theme</b><br><a href="docs/screenshots/en/home.png"><img src="docs/screenshots/en/home.png" alt="J365 IntunePSApp 3.1.0 light workspace: database, packages, toolkit and Intune connection" width="100%"></a></td>
  </tr>
</table>

**One complete workflow:** catalog or installer → application → experience → actions → uninstall → detection → branding → build → test → publish.

---

<a id="official-wiki-and-manual"></a>
## Official Bilingual Wiki &amp; User Manual

- **[Official Technical Wiki — English (`Home`)](https://github.com/sesantanajr/J365-IntunePSApp/wiki)** · **[Wiki Oficial em Português (`Início`)](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Inicio-PT)** — 13 in-depth chapters with architecture diagrams, real UI captures, engine rules, CLI automation, and Intune error-code diagnostics.
- **[Screen-by-Screen User Manual (EN)](docs/USER-GUIDE.md)** · **[Manual de Uso Passo a Passo (PT-BR)](docs/USER-GUIDE.pt-BR.md)** — single-document visual walkthrough inside the repository.

<table>
  <tr>
    <td width="50%" valign="top">
      <b>1. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Getting-Started">Getting Started &amp; First Run</a></b><br>
      Portable vs per-user setup, automatic PSADT 4 &amp; IntuneWinAppUtil preparation, folder layout, and first package.
    </td>
    <td width="50%" valign="top">
      <b>2. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Catalog-and-Installer-Analysis">Catalog &amp; Deep Installer Analysis</a></b><br>
      16,700+ winget apps, 338 curated profiles, Microsoft Store search, <code>MsiReader.Inspect</code>, and 15+ EXE installer families.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>3. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Packaging-Workflow">8-Step Packaging Workflow</a></b><br>
      Every step of the visual editor, Company Portal metadata, pre-build validation, revision hashes, and Windows Sandbox testing.
    </td>
    <td width="50%" valign="top">
      <b>4. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Install-and-Uninstall-Engine">Install &amp; Uninstall Engine</a></b><br>
      Electron <code>/S /allusers</code> scope protection, <code>.mst</code> transforms, hidden MSI ARP removal, <code>1618</code> mutex backoff, and exit codes <code>69001</code>/<code>69002</code>.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>5. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Detection-Rules-and-Package-Mark">Detection Rules &amp; Package Mark</a></b><br>
      Registry, MSI, File, and composite <code>RegistryAndFile</code> rules, blank <code>DisplayVersion</code> rescue, unified version math, and <code>ReinstallWhereInstalled</code>.
    </td>
    <td width="50%" valign="top">
      <b>6. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Ready-Made-Actions">23 Ready-Made PSADT 4 Actions</a></b><br>
      All-users <code>HKCU</code> registry, services, TCP/UDP firewall rules, certificates, locked-font upgrades, AppX removal, dependencies, and script audit.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>7. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Batch-Packaging-and-Kits">Batch Packaging &amp; Kits</a></b><br>
      Multi-app winget &amp; Store builds, reusable <code>.j365batch.json</code> kits, N+1 background prefetching, and RFC 4180 CSV reports.
    </td>
    <td width="50%" valign="top">
      <b>8. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Publishing-to-Intune-and-Supersedence">Publishing to Intune &amp; Supersedence</a></b><br>
      4 Entra ID sign-in modes (including TPM app certs), encrypted Azure chunk upload, group exclusions, supersedence, and live device status.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>9. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Script-Signing-and-App-Control">Script Signing &amp; App Control</a></b><br>
      Pre-seal Authenticode signing for <code>Invoke-AppDeployToolkit.ps1</code> &amp; <code>Detect-*.ps1</code>, RFC 3161 timestamps, and Intune Trusted Publishers CSP.
    </td>
    <td width="50%" valign="top">
      <b>10. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/CLI-and-Automation">CLI &amp; CI/CD Automation</a></b><br>
      Headless <code>--analyze</code> JSON, <code>--build</code>, <code>--batch</code>, <code>--audit</code>, <code>--status</code>, and GitHub Actions / Azure DevOps pipelines.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>11. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Architecture-and-Security">Architecture &amp; Security</a></b><br>
      Single-file <code>.NET 10</code> design, CET shadow stacks, Zip Slip protection, PowerShell code-injection defenses, and zero telemetry.
    </td>
    <td width="50%" valign="top">
      <b>12. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Troubleshooting-and-Error-Codes">Troubleshooting &amp; Error Codes</a></b> · <b>13. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/FAQ">FAQ</a></b><br>
      Complete Intune, MSI (<code>1601</code>–<code>1639</code>, <code>3010</code>), PSADT (<code>60001</code>–<code>60012</code>), and J365 (<code>69001</code>–<code>69002</code>) reference plus common questions.
    </td>
  </tr>
</table>

---

<a id="features"></a>
## Explore the features

### Keyboard navigation

Use **Ctrl+1** through **Ctrl+5** to switch between Home, Catalog, Editor, Packages and Settings, and **Ctrl+K** to search the catalog (**Esc** goes back to where you were). In the editor, **Ctrl+N**, **Ctrl+O**, **Ctrl+S** and **Ctrl+Shift+S** create, open, save and save a project as. Use the browse button instead of dragging an installer, and the action move buttons to reorder actions. In catalog results, **Enter** packages the selected application and **Space** toggles its batch selection.

- **F6** moves from the sidebar, the title bar or the steps to the main part of the page, and from there back to the sidebar. **Shift+F6** goes the other way, stopping at the steps, sections or filters of the page.
- **Alt+1**, **Alt+2** and so on choose the steps of the editor (1 to 8), the sections of Settings (1 to 7), the filters of the catalog (1 to 4), the connection method and the matching app when publishing.
- **Ctrl+Shift+1**, **Ctrl+Shift+2** and so on choose the options inside a page: deployment mode (1 and 2) and preview moment (3 and 4) in the Experience step, detection method (1 to 4), and theme (1 to 3).
- **Ctrl+Shift+E** and **Ctrl+Shift+P** switch the interface to English or Portuguese.

A shortcut moves the focus to its button and chooses it, so a screen reader announces the result.

Screen-reader and high-contrast accessibility is still being improved; the application has not been assessed for WCAG conformance.

Actual **3.1.0** workflow captures with a demonstration company (Contoso) and the 7-Zip MSI, packaged for real. Click any image to enlarge. The Intune connection is a sample: nothing was published to a live tenant.

### 01 · Find any application

Search more than 16,700 applications from winget by name, publisher, or ID — with quick filter pills (**All**, **Curated**, **MSI**, **EXE**), every installer architecture, exact silent switches, daily link verification, and **338 enterprise applications curated by Jornada 365** — plus live Microsoft Store search by name or product ID. **Download and package** verifies the SHA-256 hash and opens the installer directly in the editor with every field pre-filled.

<a href="docs/screenshots/en/catalog.png"><img src="docs/screenshots/en/catalog.png" alt="Catalog search with installers, silent switches and curation" width="100%"></a>

### 02 · Deep installer analysis &amp; rich Intune metadata

Drop any `.msi` or `.exe` and the analyzer inspects MSI tables (`Property`, `Directory`, `Component`, `File`, `Shortcut`) or PE resources, manifests, overlays, and 7-Zip SFX headers — automatically filling name, version, architecture, execution context (`System` vs `User`), silent switches, processes to close,portable detection paths, and program icon. Description, publisher, developer, owner, and privacy/info URLs map straight to Intune and Company Portal fields.

<table><tr><td width="50%"><b>Application, architecture and context</b><br><a href="docs/screenshots/en/application.png"><img src="docs/screenshots/en/application.png" alt="Application step" width="100%"></a></td><td width="50%"><b>Information shown in Intune and the Company Portal</b><br><a href="docs/screenshots/en/metadata.png"><img src="docs/screenshots/en/metadata.png" alt="Application information for Intune" width="100%"></a></td></tr></table>

### 03 · Shape the installation experience &amp; 23 ready-made actions

Choose between an installation **with notification** (branded PSAppDeployToolkit dialogs and Intune toast notifications) and a **silent** one (zero UI), configure running-app closure and custom messages with a live dialog preview. Add pre/post-install actions — **23 ready-made PSAppDeployToolkit 4 actions** for files, folders, `.zip` archives, machine &amp; all-user `HKCU` registry values, services, TCP/UDP firewall rules, certificates, fonts, AppX removal, dependencies, and custom PowerShell — complete with syntax highlighting and line-accurate static script checks.

<table><tr><td width="50%"><b>Silent installation or with notification</b><br><a href="docs/screenshots/en/experience.png"><img src="docs/screenshots/en/experience.png" alt="Silent installation or with notification" width="100%"></a></td><td width="50%"><b>23 ready-made actions and extra files</b><br><a href="docs/screenshots/en/actions.png"><img src="docs/screenshots/en/actions.png" alt="Ready-made actions and extra files" width="100%"></a></td></tr></table>

### 04 · Assertive uninstallation &amp; resilient detection

Choose what each package does with installed copies: **remove any version** (older, same, or newer) before installing cleanly, **keep a newer version**, or **install over** what is there. Shared runtimes (Visual C++, .NET, WebView2, Edge) are protected from removal; Electron NSIS `/allusers` vs `/currentuser` scopes and hidden MSI `UninstallString` GUIDs are handled automatically; and if an old copy refuses to uninstall, the script halts (`69001`) instead of leaving duplicate entries. Detect by **Registry**, **MSI ProductCode**, **File**, or **Registry + File (`RegistryAndFile`)** — with blank `DisplayVersion` rescue, `Browse...` path generalization (`%ProgramFiles%\...`), package revision marks, and one-click local rule testing.

<table><tr><td width="50%"><b>Previous and kept versions</b><br><a href="docs/screenshots/en/uninstall.png"><img src="docs/screenshots/en/uninstall.png" alt="Previous version handling" width="100%"></a></td><td width="50%"><b>Detection rules and local checks</b><br><a href="docs/screenshots/en/detection.png"><img src="docs/screenshots/en/detection.png" alt="Detection rules and local checks" width="100%"></a></td></tr></table>

### 05 · Make deployments reflect your company

Use your company name, logo, and accent color across PSAppDeployToolkit dialogs, save them once as company defaults for all future projects, and work in light, dark, or Windows-matched themes.

<table><tr><td width="50%"><b>Company branding and colors</b><br><a href="docs/screenshots/en/branding.png"><img src="docs/screenshots/en/branding.png" alt="Company branding and colors" width="100%"></a></td><td width="50%"><b>Editor appearance</b><br><a href="docs/screenshots/en/appearance.png"><img src="docs/screenshots/en/appearance.png" alt="Editor appearance" width="100%"></a></td></tr></table>

### 06 · Pre-build validation, build, test &amp; stale-package protection

Before building, the engine validates MSI property syntax, `.mst` transform existence, architecture/path consistency, and `ProductCode` formatting. One click builds the PSAppDeployToolkit 4 folder, detection script, optional Authenticode signatures, and `.intunewin` with real-time percentage and ETA. Test locally or in **Windows Sandbox**. Any subsequent edit marks the build as outdated and locks publishing until rebuilt.

<table><tr><td width="50%"><b>Package ready for Intune</b><br><a href="docs/screenshots/en/generated.png"><img src="docs/screenshots/en/generated.png" alt="Package ready for Intune" width="100%"></a></td><td width="50%"><b>Outdated package: generate again</b><br><a href="docs/screenshots/en/needs-rebuild.png"><img src="docs/screenshots/en/needs-rebuild.png" alt="Outdated package warning" width="100%"></a></td></tr></table>

### 07 · Connect, publish, supersede &amp; track device status

Connect via interactive Entra ID sign-in, an app certificate protected in your **TPM**, your own app registration, or Azure Cloud Shell. Create or update Win32 and Microsoft Store apps in Intune with encrypted upload progress, icon, detection, OS requirements (up to Windows 11 25H2), custom return codes, and optional assignments (*Available*, *Required*, or *Uninstall* with Entra ID group exclusions) — or publish a new version that **supersedes** the previous app for phased ring rollouts. **Status in Intune** displays installed, failed, and pending devices with interactive filtering, CSV export, and plain-language explanations for Intune, MSI, PSADT, and J365 exit codes. [Publishing guide](docs/INTUNE-PUBLISH.md).

<table><tr><td width="50%"><b>Ways to connect</b><br><a href="docs/screenshots/en/connection.png"><img src="docs/screenshots/en/connection.png" alt="Microsoft Intune connection options" width="100%"></a></td><td width="50%"><b>Publish to Intune</b><br><a href="docs/screenshots/en/publish.png"><img src="docs/screenshots/en/publish.png" alt="Publishing dialog" width="100%"></a></td></tr><tr><td width="50%"><b>Supersede an earlier version</b><br><a href="docs/screenshots/en/publish-supersede.png"><img src="docs/screenshots/en/publish-supersede.png" alt="Update an earlier version, supersede it, or create another app" width="100%"></a></td><td width="50%"><b>Status in Intune</b><br><a href="docs/screenshots/en/status.png"><img src="docs/screenshots/en/status.png" alt="Devices installed, failed and pending, with the error codes explained" width="100%"></a></td></tr></table>

### 08 · Deploy many applications at once

Tick multiple winget or Microsoft Store applications, set shared policies (experience, version removal, reinstall mark, signing, assignment, excluded group, supersedence), save or load reusable **`.j365batch.json` kits**, and build — or build and publish — everything in one run with N+1 background installer prefetching and CSV reporting. Anything that would require guessing silent switches is safely skipped with a clear reason.

<a href="docs/screenshots/en/batch.png"><img src="docs/screenshots/en/batch.png" alt="Batch packaging and deploy with the state of every application" width="100%"></a>

### 09 · Manage your package library &amp; spot catalog updates

Reopen `.j365` projects, search by name or publisher, sort by date, name, or available winget updates, publish directly from the library, and recover from empty filters in one click.

<table><tr><td width="50%"><b>Package library and sorting</b><br><a href="docs/screenshots/en/packages.png"><img src="docs/screenshots/en/packages.png" alt="Package library and sorting" width="100%"></a></td><td width="50%"><b>Actionable empty search results</b><br><a href="docs/screenshots/en/no-results.png"><img src="docs/screenshots/en/no-results.png" alt="Actionable empty search results" width="100%"></a></td></tr></table>

### 10 · Portable or per-user, English or Portuguese

Run portably from any folder or install for your user, switch instantly between English and Portuguese, inspect component status and code-signing certificates, and check for SHA-256 verified updates inside the app.

<table><tr><td width="50%"><b>General settings, updates and folders</b><br><a href="docs/screenshots/en/settings.png"><img src="docs/screenshots/en/settings.png" alt="General settings" width="100%"></a></td><td width="50%"><b>Connection settings and status</b><br><a href="docs/screenshots/en/intune.png"><img src="docs/screenshots/en/intune.png" alt="Connection settings and status" width="100%"></a></td></tr></table>

---

## What each build delivers

| Output | Purpose |
| --- | --- |
| **`Package/*.intunewin`** | Encrypted content package ready for upload to Microsoft Intune. |
| **`Source/Invoke-AppDeployToolkit.ps1`** | Complete PSAppDeployToolkit 4 deployment folder (`Files\`, `SupportFiles\`, branding, pre/post actions, install &amp; uninstall). |
| **`Detect-<App>.ps1`** | Resilient PowerShell detection script matching your configured rule, version comparison, and package mark. |
| **`Intune-Instructions.txt` &amp; `intune-app.json`** | Ready-to-copy install/uninstall commands, return codes, requirements, and machine-readable Graph publishing manifest. |
| **`project.j365`** | Reusable project definition with revision tracking so you can reopen, update, and rebuild cleanly. |
| **Authenticode signatures (optional)** | With your code-signing certificate selected, both deployment and detection scripts are signed and timestamped *before* `.intunewin` sealing. |

---

<a id="get-started"></a>
## Get started in three steps

1. **[Download the portable ZIP](https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.1.0/J365-IntunePSApp-3.1.0-win-x64.zip)** (~70 MB) and extract it to any folder.
2. Open **`J365.IntunePSApp.exe`** and let first-run setup fetch PSAppDeployToolkit 4, `IntuneWinAppUtil.exe`, and the daily catalog. The `.NET 10` runtime is built in — no SDK required.
3. Pick an application from the catalog or drop your own `.msi` / `.exe`, review the pre-filled steps, click **Generate**, test locally or in **Windows Sandbox**, and publish to a pilot group in Microsoft Intune.

---

<a id="cli-and-automation"></a>
## Command-line &amp; CI/CD automation

Automate installer inspection, packaging, script auditing, batch kits, and Intune publishing from PowerShell or CI runners (see **[Wiki Chapter 10 — CLI &amp; Automation](https://github.com/sesantanajr/J365-IntunePSApp/wiki/CLI-and-Automation)**):

```powershell
# Inspect any MSI or EXE and emit structured JSON (type, switches, scope, processes, detection)
J365.IntunePSApp.exe --analyze "C:\Installers\7z2409-x64.msi"

# Search the 16,700+ app database (including curated silent switches)
J365.IntunePSApp.exe --catalog-search "Notepad++"

# Headless build from an installer or existing .j365 project (with optional Intune publish)
J365.IntunePSApp.exe --build "C:\Installers\app.exe" --output "C:\Out\App" --remove-previous any --reinstall-mark

# Build (and optionally publish) a multi-app batch kit
J365.IntunePSApp.exe --batch "@C:\Kits\workstation-core.j365batch.json" --output "C:\Out"

# Run static Intune/SYSTEM safety checks on any PS1 script or package folder
J365.IntunePSApp.exe --audit "C:\Out\App\Source"
```

---

<a id="new-in-310"></a>
## New in 3.1.0 (the package knows what it installs and what it removes)

3.1.0 is the biggest step of the engine since 3.0. Every generated command was checked against the source of PSAppDeployToolkit 4.1.8:

- **Copies installed for one user are finally removed:** a package that runs as `SYSTEM` cannot see the "user" setups of Chrome, Zoom, Teams or VS Code. The package now finds those copies and removes them **as the signed-in user** (`J365-UserCleanup.ps1` through `Start-ADTProcessAsUser`); with *every user*, Active Setup serves the other users at their next sign-in. New option on step 5 and `--peruser Ignore|ActiveUser|AllUsers` on the command line.
- **Removal that recovers by itself:** a copy still registered after its uninstaller gets a **second chance** (what still runs from the folder of that copy is closed and the uninstaller runs once more); an **orphan entry** (uninstaller and folder gone) is taken out of the list of programs instead of stopping every deployment with `69001`; MSI entries the toolkit skips are removed with `msiexec /x {GUID}`; an MSI that declares a major upgrade removes **every product of its `UpgradeCode`**, whatever name it registered. It stays careful: nothing is closed in a folder another installed application shares (a component of a suite never closes the programs of the suite), a newer version of the family is kept when *keep a newer version* is on, and an uninstall command that names another product is not run.
- **Setup technology read from the structure of the file:** the PE section table and the overlay decide before any text does (`.wixburn`, the NSIS overlay header, the Inno Setup manifest and engine version, 7-Zip/RAR signatures), with **confidence** and **evidence** in the analysis. New: **IExpress**, **WinRAR SFX**, **InstallAnywhere** and the **installer of 7-Zip itself**.
- **An installation command that tells what happened:** Inno Setup, WiX Burn, Advanced Installer and BitRock write **their own log** next to the toolkit log; Inno Setup with `/NORESTART` gets `/RESTARTEXITCODE=3010` so a pending restart is a soft reboot; Inno Setup and NSIS exit codes are explained in the log.
- **MSI done right:** the same product code with an older version gets a **minor update** (`REINSTALL=ALL REINSTALLMODE=vomus`) instead of being skipped as "already installed"; cabinets outside the `.msi` are validated before the build; `ISSETUPDRIVEN=1` for InstallShield MSIs; and `TRANSFORMS=` no longer stops the installation with *"The term 'if' is not recognized"*.
- **Detection by product code accepts a newer version** of the same upgrade family, so *keep a newer version* and product-code detection work together.

See the [changelog](CHANGELOG.md) and [chapter 4 of the Wiki](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Install-and-Uninstall-Engine) for the details.

<a id="new-in-3010"></a>
## New in 3.0.10 (Core Accuracy &amp; Reliability Overhaul)

3.0.10 deepens the accuracy of the core **installation, uninstallation, and detection** engines across real-world enterprise installers while keeping the portable ~70 MB single-file design:

- **Deep MSI table inspection (`MsiReader.Inspect`):** walks `Directory`, `Component`, `File`, and `Shortcut` tables to automatically fill **processes to close** and **portable detection file paths** (`%ProgramFiles%\...`), normalizes dual-scope MSIs (`ALLUSERS=1 MSIINSTALLPERUSER=""`), switches per-user MSIs to *User* context, and sets `ARPSYSTEMCOMPONENT=1` hidden packages to *Product code* detection.
- **Expanded `.exe` installer intelligence:** detects **Electron Builder NSIS** scope flags (`/S /allusers` for `System` packages so silent installs never land in `systemprofile`, `/S /currentuser` + *User* context for per-user-only builds), distinguishes MSI-backed **InstallShield** from **InstallScript**, recognizes **BitRock InstallBuilder** (`--mode unattended --unattendedmodeui none`), **Qt Installer**, **Setup Factory**, **InstallAware**, and **Wise**, and parses **7-Zip SFX** headers (`RunProgram` and Adobe Reader SFX).
- **Automatic `.mst` transform path resolution:** resolves relative `TRANSFORMS="corp.mst"` files across `Files\` and `SupportFiles\` via `Start-ADTMsiProcess -Transforms`, preventing Windows Installer error `1624`.
- **Assertive endpoint uninstallation:** detects hidden MSI registry entries (`UninstallString` calling `msiexec.exe {GUID}` without `WindowsInstaller = 1`), preserves `/allusers` and `/currentuser` during Electron NSIS uninstalls (eliminating `69001`/`69002` leftovers in `HKLM`), recognizes **WiX Burn**, **BitRock**, **Qt**, **Install4j**, **Velopack**, **Squirrel**, and **Chromium (`--force-uninstall`)**, and filters out `HKLM` copies in *User*-context packages.
- **Resilient detection &amp; version comparison:** unified comparison across C# and PowerShell for Win32 comma versions (`2, 5, 1, 0`), `21.0.5_11` updates, SemVer `+build` metadata (`1.2.3+2026` == `1.2.3`), and natural numeric pre-releases (`1.0-rc10` > `1.0-rc2`); rescues blank ARP `DisplayVersion` values from `DisplayIcon` or the composite detection file; adds a **Browse...** button on Step 6 that generalizes local paths to `%ProgramFiles%`.
- **Pre-build validation, `--analyze` CLI, Intune diagnostics, 338 curated apps &amp; Bilingual Wiki:** catches pasted `msiexec /i`, missing `.mst` files, and `x86`/`x64` `ProgramFiles` mismatches before building; adds `J365.IntunePSApp.exe --analyze <installer>` JSON inspection and richer `--build` flags; explains `0x87D30065`, `1601`, `1624`, `1625`, and `1639` in *Status in Intune*; expands curated coverage to **338 verified enterprise apps**; and launches the **[Official Bilingual GitHub Wiki](https://github.com/sesantanajr/J365-IntunePSApp/wiki)**.

<details>
<summary><b>Earlier 3.0.x release highlights (3.0.0 – 3.0.9)</b> — click to expand</summary>

<a id="new-in-309"></a>
### New in 3.0.9 (fine-tuning)

- **Portable ~70 MB single-file release:** PSAppDeployToolkit and the catalog download on first use, keeping the editor lean and fast.
- **Pre-seal Authenticode script signing:** signs both `Invoke-AppDeployToolkit.ps1` and `Detect-*.ps1` (with RFC 3161 timestamping) *before* sealing `.intunewin`, and generates an Intune certificate deployment guide (Trusted Root + Trusted Publishers OMA-URI).
- **Accurate PSADT 4.1.8 manifest parsing &amp; smarter script audit:** ignores commented example prerelease tags, eliminates false positives on `Invoke-ADTAllUsersRegistryAction` / `-SID`, and supports `--audit <script|folder>`.
- **Firewall, font &amp; publishing refinements:** preserves TCP/UDP port ranges, upgrades locked fonts cleanly, confirms broad *Uninstall* assignments, and runs Graph publishing cleanly on Windows PowerShell 5.1.

### New in 3.0.8

- **23 ready-made PSAppDeployToolkit 4 actions:** added Windows Firewall rules, certificate installation, font installation, and AppX/MSIX removal, plus PowerShell syntax highlighting.
- **Composite `RegistryAndFile` detection**, direct MSI `ProductCode` reading, and `1618` mutex retry during uninstallation.
- **Publishing enhancements:** *Uninstall* assignment intent, Entra ID exclusion groups, Delivery Optimization priority, Windows 11 25H2 minimum OS, and optional signature check enforcement.
- ** CET shadow-stack compatibility**, CodeQL scanning, and GitHub build provenance attestations.

### New in 3.0.7

- **All-user `HKCU` registry action (`Invoke-ADTAllUsersRegistryAction`)**, service startup control, and `.zip` extraction.
- **Batch kits (`.j365batch.json`)**, N+1 background installer prefetching, interactive *Status in Intune* filtering, RFC 4180 CSV exports, saved Entra ID group presets, and custom return codes.

### New in 3.0.0 – 3.0.6

- **Streamlined UX (`With notification` vs `Silent`)**, guaranteed pre-install removal (`RemovePrevious`), `ReinstallWhereInstalled` package marks, real percentage + ETA across `.intunewin` creation and Graph uploads, daily winget link health checks with automatic fallback, and `1618` collision retry. Full history: [CHANGELOG.md](CHANGELOG.md).

</details>

---

## Quality as the product evolves

Every release passes **639 automated tests** on Windows (generated scripts parsed by Windows PowerShell 5.1, packaging, detection including `RegistryAndFile` and blank `DisplayVersion` rescue, SemVer/Win32/pre-release version comparison, custom return codes, `.mst` transforms, the 23 ready-made actions, script signing and the script check, safe `.zip`/`.7z` extraction, end-to-end publication against a local Microsoft Graph stand-in, install status and CSV export, Microsoft Store parsing, batch planning and `.j365batch.json` kits, 338 curated entries, localization) plus **CodeQL** analysis and UI checks across both languages and themes. See the [quality review](docs/QUALITY.md).

Existing projects remain readable. Updating the editor does not change existing tenant applications. **Compatibility:** WPF/.NET 10 editor for Windows x64. Silent switches, detection, and restart behavior depend on the installer — always validate with a pilot group before broad rollout.

**Signing:** releases are not Authenticode-signed yet (3.1.0 included). See the [code signing policy](#code-signing-policy) below and the [signing guidance](docs/SIGNING.md) if Windows policy blocks execution; the same guide shows how to sign the scripts of your packages with your own certificate.

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- **What is signed:** only the release executable built by GitHub Actions from this public repository, after the tests pass. Every signing request is approved by hand.
- **Committers and reviewers:** [Sérgio Sant'Ana Junior](https://github.com/sesantanajr). **Approvers:** [Sérgio Sant'Ana Junior](https://github.com/sesantanajr).
- **Privacy policy:** this program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

Signed releases start with the first version published after the project is accepted by the foundation; until then the releases are unsigned. The full policy: [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md).

## Documentation &amp; community

[Official Wiki (EN)](https://github.com/sesantanajr/J365-IntunePSApp/wiki) · [Wiki Oficial (PT-BR)](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Inicio-PT) · [User manual](docs/USER-GUIDE.md) · [Changelog](CHANGELOG.md) · [Quality review](docs/QUALITY.md) · [Intune publishing](docs/INTUNE-PUBLISH.md) · [Building](docs/BUILDING.md) · [Architecture](docs/ARCHITECTURE.md)

[Contribute](CONTRIBUTING.md) · [Report an issue](https://github.com/sesantanajr/J365-IntunePSApp/issues) · [Security](SECURITY.md) · [SHA256SUMS.txt](https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.1.0/SHA256SUMS.txt)

---

<p align="center"><b>Created by <a href="https://www.linkedin.com/in/sergiosantanacloud/">Sérgio Sant'Ana Junior</a></b><br><a href="https://jornada365.cloud">Jornada 365</a> · Your journey starts here.</p>
<p align="center"><a href="https://jornada365.cloud"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/assets/j365-blog-logo-dark.png"><img src="docs/assets/j365-blog-logo.png" alt="Jornada 365" width="220"></picture></a></p>

Built on [PSAppDeployToolkit](https://psappdeploytoolkit.com), with catalog data from [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs). An independent project, not affiliated with Microsoft.

[MIT License](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Code signing policy](CODE_SIGNING_POLICY.md)
