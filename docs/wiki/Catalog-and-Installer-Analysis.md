<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Catalogo-e-Analise-de-Instaladores.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 2: Catalog & Deep Installer Analysis**

# 2. Catalog & Deep Installer Analysis

<table><tr><td width="50%"><b>17,500+ Winget &amp; 338 Curated Apps</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/catalog.png" alt="Catalog search and curated switches" width="100%"></td><td width="50%"><b>Step 1 — Automatic Installer Inspection</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/installer.png" alt="Installer analysis step" width="100%"></td></tr></table>

> [!IMPORTANT]
> **Never Guesses Under SYSTEM:** If an `.exe` wrapper cannot be positively matched to a known silent switch (curated database, winget manifest, or binary signature), J365 IntunePSApp leaves the argument field explicit for you to verify rather than risking a hung UI dialog on managed devices.

---

J365 IntunePSApp combines three layers of intelligence whenever you pick an application or drop a local `.msi` / `.exe` file:

1. **Binary & MSI Database Inspection (`MsiReader` & `InstallerAnalyzer`)**
2. **Daily Verified Winget Database (`CatalogBuilder` — 17,500+ apps)**
3. **Jornada 365 Curated Knowledge (`catalog/curated.json` — 338 enterprise apps)**

---

## 1. Deep MSI Inspection (`MsiReader.Inspect`)

Unlike basic wrappers that only read `ProductCode` and `ProductVersion`, version **3.0.10** queries multiple Windows Installer database tables directly via `msi.dll`:

- **`Property` & Summary Information Stream:** reads `ProductName`, `ProductVersion`, `Manufacturer`, `ProductCode`, `UpgradeCode`, `ARPURLINFOABOUT`, `ALLUSERS`, `MSIINSTALLPERUSER`, and `ARPSYSTEMCOMPONENT`, plus architecture (`x64`, `Arm64`, `Intel` -> `x86`) from the Template summary property.
- **`Directory` + `Component` + `File` + `Shortcut` Tables:**
  - Walks the parent chain in the `Directory` table up to standard Windows Installer roots (`ProgramFiles64Folder` -> `%ProgramFiles%`, `ProgramFilesFolder` -> `%ProgramFiles(x86)%`, `LocalAppDataFolder` -> `%LocalAppData%`, `CommonAppDataFolder` -> `%ProgramData%`).
  - Identifies user-facing executables referenced by shortcuts (filtering out `uninstall`, `updater`, `crashreporter`, `msiexec` helpers) to auto-populate **Processes to close** and **Suggested Detection File Path**.
- **Scope & Visibility Safeguards:**
  - **Dual-purpose MSIs** (`ALLUSERS=2` + `MSIINSTALLPERUSER=1`): automatically appends `ALLUSERS=1 MSIINSTALLPERUSER=""` so `SYSTEM` installs machine-wide instead of per-user.
  - **Per-user MSIs** (no `ALLUSERS`): switches **Install for** to `User` context and explains why.
  - **Hidden system components** (`ARPSYSTEMCOMPONENT=1`): switches detection from *Program name* to *Product code* because Windows hides the entry in *Installed apps*.

---

## 2. EXE Setup Framework Detection (`InstallerAnalyzer`)

`InstallerAnalyzer` scans the first **16 MB** and last **512 KB** (even-aligned for UTF-16LE) of `.exe` installers using vectorized byte search alongside PE version resources:

| Technology | Suggested Install Switches | Suggested Uninstall Switches | Special Handling in 3.0.10 |
| --- | --- | --- | --- |
| **NSIS (Standard)** | `/S` | `/S` | Case-sensitive `/S` |
| **Electron Builder NSIS (Machine)** | `/S /allusers` | `/allusers /S` | Prevents `SYSTEM` from installing into `systemprofile\AppData\Local\Programs` |
| **Electron Builder NSIS (Per-User)** | `/S /currentuser` | `/currentuser /S` | Automatically sets `InstallBehavior = User` |
| **Inno Setup** | `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART` | `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART` | Adds `/ALLUSERS` or `/CURRENTUSER` when catalog scope is explicit |
| **WiX Burn Bundle** | `/quiet /norestart` | `/uninstall /quiet /norestart` | Recognizes `.wixburn`, `WixBurnManifest`, `WixBundleProviderKey` |
| **InstallShield (MSI-backed)** | `/s /v"/qn REBOOT=ReallySuppress"` | Via MSI ProductCode | Differentiated from pure InstallScript setups |
| **InstallShield (InstallScript)** | None suggested | None suggested | Needs a response file: record it with `setup.exe /r` and use `/s /f1"setup.iss"` |
| **Advanced Installer** | `/exenoui /qn /norestart` | Via MSI ProductCode | Recognizes Caphyon stubs |
| **BitRock InstallBuilder** | `--mode unattended --unattendedmodeui none` | `--mode unattended --unattendedmodeui none` | Used by PostgreSQL and enterprise agents |
| **Install4j** | `-q` | `-q` | Common across Java IDEs and security tools |
| **Qt Installer Framework** | `--accept-licenses --default-answer --confirm-command install` | `--default-answer --confirm-command purge` | Recognizes `QtInstallerFramework` / `QInstaller::` |
| **Velopack / Squirrel** | `--silent` | `--uninstall --silent` / `--uninstall -s` | Per-user auto-updating frameworks |
| **7-Zip SFX** | Parsed from header | App-dependent | Parses `;!@Install@!UTF-8! ... ;!@InstallEnd@!`; auto-configures Adobe Reader SFX |

---

## 3. Structure First, Text Second (New in 3.1.0)

Text markers alone can lie: a setup that carries another setup in its payload contains the names of both. Since 3.1.0 `PeInspector` reads the **PE section table** and finds where the **overlay** (the payload after the last section) starts, and `InstallerAnalyzer.InspectExeStub` decides in this order:

| Evidence | Technology | Confidence |
| --- | --- | --- |
| PE section `.wixburn` | WiX Burn | High |
| NSIS first header (`0xDEADBEEF` + `NullsoftInst`) where the overlay starts, or the `Nullsoft.NSIS.exehead` manifest in the image | NSIS | High |
| `JR.Inno.Setup` manifest in the image; the `Inno Setup Setup Data (x.y.z)` header then gives the **engine version** (alone, inside a payload, it decides nothing) | Inno Setup | High |
| `7-Zip.7-Zip.7zipInstall` manifest in the image (the installer of 7-Zip itself, silent with `/S`) | 7-Zip Installer | High |
| 7-Zip signature or `;!@Install@!UTF-8!` block where the overlay starts | 7-Zip SFX | High |
| `Rar!` signature where the overlay starts | WinRAR SFX | High |
| Text markers in the program itself (its version resource and its image), then anywhere in the stub (the method of 3.0.10) | any | Medium |

The analysis notes and `--analyze` show the confidence and the evidence (`technologyConfidence`, `technologyEvidence`, `engineVersion`). New technologies: **IExpress** (`/Q:A /R:N`), **WinRAR SFX** (no universal silent switch: the note says what to check), **InstallAnywhere** (`-i silent`) and **7-Zip Installer** (`/S` to install and to uninstall). The technology is stored in the project (`InstallerTechnology`) and drives the installation command (see [chapter 4](Install-and-Uninstall-Engine.md)).

For an MSI, three more tables are read:
- **`Upgrade`:** a row that removes the package's own `UpgradeCode` is a **major upgrade** (`msiMajorUpgrade`): the package removes and detects by upgrade family.
- **`Media`:** cabinets whose name does not start with `#` live **outside the `.msi`** (`companionFiles`). Validation refuses to build without *Include every file of the installer folder* when they are next to the installer, and warns with the names when they are missing (errors `1311`/`2356` on the devices).
- **`LaunchCondition`:** shown in the analysis; an InstallShield MSI that requires `ISSETUPDRIVEN` gets `ISSETUPDRIVEN=1` so it installs without its `setup.exe`.

---

## 4. Daily Catalog, Link Checker & 338 Curated Apps

- **Daily Link Health:** every day, `CatalogBuilder` checks all ~17,500 installer URLs (`HEAD` + 1-byte `Range` fallback). If the latest manifest version returns `404`/`410`, it automatically falls back to the newest working earlier version; if all versions are offline, the installer is marked *Link unavailable* so batch runs never fail mid-flight.
- **Catalog Switch Synthesis (`CatalogService`):** resolves `NestedInstallerType` (`nt`) when `Type == "exe"`, falls back to `SilentWithProgress` (`swp`) when `Silent` (`sw`) is empty, and strips accidentally pasted `msiexec /i` prefixes from community manifests.
- **338 Curated Enterprise Apps (`catalog/curated.json`):** verified against live ARP `DisplayName` entries — providing exact processes to close, wildcard uninstall/detection patterns, custom EULA flags (e.g., Adobe Reader, Tableau, PostgreSQL), `removePrevious: false` for self-updating apps (Chrome, Brave, Citrix), and `neverRemove: true` for shared runtimes (Edge, WebView2, VC++ Redistributables, .NET Desktop Runtimes).
- **Microsoft Store Live Integration:** search by name or Store ID (e.g., `9PM860492SZD`) to publish directly to Intune as *Microsoft Store app (new)* (`winGetApp` via Graph beta), managed automatically by Intune without `.intunewin` packaging.

---

## 5. Downloads That Resume, Names That Carry the Version (New in 3.2.0)

**Downloads.** An installer that stops halfway goes on from where it stopped (`Range` + `If-Range`), as many times as the line falls while it makes progress, and the SHA-256 is computed while the file arrives. The free disk space is checked first, `Retry-After` is respected, and the sign-in page of a proxy is not taken for an installer.

**Names.** The package finds the application by the name it registers in *Installed apps*, and some vendors put the version in that name. A pattern with the version inside never finds the next one, so the version is left out, or becomes "any number" where it is glued to the rest:

| Name in Windows | Pattern |
| --- | --- |
| `HeavyLoad V4.0 (64 bit)` | `HeavyLoad*` |
| `ELAN_7.1` | `ELAN_[0-9]*` (it finds `ELAN_7.2` and not `ELAN Touchpad 15.7`) |
| `Java 8 Update 513 (64-bit)` | `Java 8 Update [0-9]*` |

`[0-9]`, `*` and `?` work in every name field, in the package and in the detection. Projects that carry the old version in the pattern are corrected when they are updated to a new version.

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 1. Getting Started & First Run](Getting-Started.md) | [Wiki Home](Home.md) | [3. 8-Step Packaging Workflow →](Packaging-Workflow.md) |
