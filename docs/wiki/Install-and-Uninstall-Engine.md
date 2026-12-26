<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Motor-de-Instalacao-e-Desinstalacao.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 4: Install & Uninstall Core Engine**

# 4. Install & Uninstall Core Engine

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/uninstall.png" alt="Step 5 — Previous versions and uninstallation policy" width="100%"></p>

> [!IMPORTANT]
> **Why Electron Apps Previously Failed Under SYSTEM:** Standard Electron Builder NSIS installers default to `/currentuser` when invoked with `/S` alone — landing inside `C:\Windows\System32\config\systemprofile\AppData\Local` when Intune runs as `SYSTEM`! In `3.0.10`, J365 IntunePSApp detects dual-mode Electron stubs and automatically passes `/S /allusers` on install and preserves `/allusers` during removal.

---

The heart of J365 IntunePSApp (`ScriptGenerator.cs`) generates deterministic, defensive **PSAppDeployToolkit v4** (`Invoke-AppDeployToolkit.ps1`) scripts engineered for real-world enterprise endpoints running under `NT AUTHORITY\SYSTEM` or unprivileged `User` context.

---

## Execution Order During Installation

```mermaid
flowchart TD
    A["Pre-Install Phase"] --> B{"KeepNewerVersion enabled?"}
    B -- "Installed > Package" --> C["Run PostInstall Actions + Write Package Mark + Exit 0"]
    B -- "Otherwise" --> D["Welcome Dialog (Close Processes + Check Disk Space)"]
    D --> E["Run PreInstall Actions"]
    E --> F{"RemovePreviousVersions?"}
    F -- "Yes" --> G["Get-J365InstalledCopies (Name + MSI ProductCode)"]
    G --> H["Remove-J365InstalledCopy for each match"]
    H --> I["Wait-J365CopiesRemoved (Adaptive Backoff up to 30s)"]
    I --> J{"Copies remain?"}
    J -- "MSI Busy" --> K["Exit 1618 (Intune Retries in 5 min)"]
    J -- "Strict (Default)" --> L["Exit 69001 (Prevents side-by-side duplicates)"]
    J -- "InstallIfRemovalFails" --> M["Install Phase"]
    J -- "Clean" --> M
    F -- "No" --> M
    M --> N["Start-ADTMsiProcess / Start-ADTProcess (-WaitForMsiExec)"]
    N --> O["Run PostInstall Actions"]
    O --> P["Write J365 Package Mark (+ ReinstallRound)"]
    P --> Q["Completion / Restart Prompt (Notify mode)"]
```

---

## New in 3.2.0

### 1. The Result of the Installer Is the Result of the Package
PSAppDeployToolkit gives the package the exit code of the last program it started, so an action could hide what the installer answered. Each ready-made action now puts back the code it found, unless the action itself needs a restart:

| On the device | Before | Since 3.2.0 |
| --- | --- | --- |
| The installer asks for a restart (`3010`) and a later action starts another program | The restart was lost | `3010` |
| A dependency is already installed and answers `1638` | The package ended with `1638`, a failure in Intune | The code of the application |
| A dependency installed **before** the application needs a restart | The code of the installer covered it | `3010`, after the installation |
| Windows Installer stays busy for more than 10 minutes, and the package installs an MSI | `60001`, a failure in Intune | `1618`: Intune tries again in 5 minutes |
| The uninstallation removes more than one copy, and the first one asks for a restart | The code of the last one covered it | `3010` |
| The uninstaller of an `.exe` asks for a restart | The restart was lost | `3010` |
| The removal of the **old version**, during an installation, asks for a restart | The code of the installer covered it | The same, and the log says it: the files were of the old version, and the installer of the new one knows whether the device needs a restart |
| The code of a *PowerShell script* action uses `return`, or `break` outside a loop | The next actions and the package mark did not run, and Intune reported the application as not detected | Only that script ends |

### 2. One Order of Versions, and Names That Change With the Version
*Keep a newer version*, *Remove older versions* and the wait after the removal compare versions with the same rules as the detection and the publication. An installed `1.2.3 (64-bit)` or `5.0 (Build 1234)` is no longer older than the package that put it there: the rules are in [chapter 5](Detection-Rules-and-Package-Mark.md). The name of the application accepts `[0-9]` for a digit, besides `*` and `?`, for vendors that glue the version to the name ([chapter 2](Catalog-and-Installer-Analysis.md)).

### 3. A Package That Only Updates (`UpdateOnly`)
The requirement rule of the package finds the installed versions with what the removal uses: the names, the product code, the upgrade family of the MSI and, when *Copies installed for one user only* are removed, the copies of whoever is signed in. See [chapter 5](Detection-Rules-and-Package-Mark.md).

The old version is removed before the new one is installed, so an installer that fails in between leaves the device without the application, and the rule would then answer *Not applicable* for good. The package writes a note when it starts (one value under `SOFTWARE\J365\IntunePSApp\PendingUpdates`) and removes it when the new version is in, or when it stops with a version still installed: while the note is there, Intune goes on trying.

---

## New in 3.1.0

### 1. Copies Installed for One User (`PerUserCopies`)
A package that runs as `NT AUTHORITY\SYSTEM` only sees `HKLM` and its own `HKCU`: the "user" setups of Chrome, Zoom, Teams or VS Code that somebody installed without administrator rights are invisible to it, and the old copy would stay next to the new one. Step 5 now has **Copies installed for one user only**:

| Option | What the package does |
| --- | --- |
| **Remove the copies of the user who is signed in** (`ActiveUser`, default) | `Get-J365UserCopies` looks for the application in every loaded user hive; `Invoke-J365UserCleanup` copies `SupportFiles\J365-UserCleanup.ps1` to `%ProgramFiles%\J365\IntunePSApp\UserCleanup` and runs it **as the signed-in user** with `Start-ADTProcessAsUser` (hidden, 30-minute limit). The copy of the script is deleted afterwards. |
| **Remove the copies of every user** (`AllUsers`) | The same, plus `Set-ADTActiveSetup`: Windows runs the script once for every other user at their next sign-in. The script stays in `%ProgramFiles%` as `J365.UserCleanup.<id>.ps1` (a name no file of the package has, because the toolkit copies a file of `Files\` with the name of the stub over it). Active Setup starts it with `-Detach`: Windows runs Active Setup before the desktop appears, so the script starts itself again in the background and the sign-in is never held by an uninstaller. On uninstallation Active Setup is registered again with `-Detach -Uninstall`. |
| **Leave them installed** (`Ignore`) | The behaviour of 3.0.10. |

`J365-UserCleanup.ps1` is plain ASCII, does not need the toolkit or elevation, uses the same version comparison and the same silent switches by technology as the package, keeps a newer copy when *Keep newer version* is on (the uninstallation removes it too), writes `%LOCALAPPDATA%\J365\IntunePSApp\Logs\<Package>_UserCleanup.log` and **always exits with `0`**: a copy of a user never fails the deployment of the computer. Packages with `InstallBehavior = User` already see the copies of their user and are not affected. When script signing is on, the cleanup script is signed with the others.

### 2. Removal by MSI Upgrade Family
When the MSI declares a **major upgrade** (a row of its `Upgrade` table that removes its own `UpgradeCode`), `Get-J365FamilyProductCodes` reads the products Windows Installer registered under that code (`HKLM\SOFTWARE\Classes\Installer\UpgradeCodes`, `HKLM\...\CurrentVersion\Installer\UpgradeCodes` and the per-user root) and `Get-J365InstalledCopies` adds them to the copies found by name. A product that changed its display name between versions is removed too. MSIs that share an upgrade code to install side by side (no major upgrade) are never removed by family. With *Keep newer version*, the check that keeps a newer copy also asks the family: a newer product of the same upgrade code is kept whatever name it registered, so the package never downgrades it.

### 3. A Second Chance and Orphan Entries (`SmartRemoval`)
When an uninstaller ends and its copy is still registered after the wait, `Invoke-J365RemovalRecovery` acts once per copy:
1. **Orphan entry:** the uninstaller of the entry and its install folder no longer exist → the registry entry is removed and logged. Before, such an entry stopped every deployment with `69001`.
2. **Second removal:** processes that still run **from the folder of that copy** are closed and the uninstaller runs once more. The folder must be a real application folder: Windows, `Program Files` itself, `ProgramData`, anything under `Common Files`, `WindowsApps`, a profile root, a drive root, relative and network paths never qualify (`Test-J365AppFolder`).

Two more rules keep the second removal from touching what nobody asked to remove:
- **A folder other applications are installed in is the folder of a suite.** When another installed application (one the package is not removing) registers the same folder, or a folder inside it, nothing is closed: a component such as Visio or Project never closes Word, Excel and Outlook, which run from the folder they share. The log says which application shares the folder.
- **A copy whose uninstaller was never started gets no second removal.** A copy without a silent command and of an unrecognised technology, a Windows Installer entry without a product code, or an entry whose command names another product would not be removed the second time either, so its programs are left running.

On uninstallation the same second removal runs when the uninstaller throws. `"SmartRemoval": false` in the project restores the script of 3.0.10.

### 4. MSI Entries the Toolkit Skips
PSAppDeployToolkit reports a custom `Uninstall` key whose command runs `msiexec` as a Windows Installer entry **without a product code**, and `Uninstall-ADTApplication` skips such entries. `Remove-J365InstalledCopy` now takes the `{GUID}` from `UninstallString`/`QuietUninstallString` and runs `msiexec.exe /x {GUID} /qn REBOOT=ReallySuppress` itself.

`Get-J365CommandProductCode` reads the code that follows `msiexec` in each command (never a code further on in the text, such as the folder of a package cache). When that code is registered under `Uninstall\{GUID}` with a name the package is **not** removing, the entry belongs to another product (an add-in whose command changes the suite it belongs to): nothing is started and the log says why. A restart Windows Installer asks for (`3010`) ends the package with `3010`.

### 5. The Setup's Own Log and Exit Codes (`NativeInstallerLog`)
| Technology | Added to the installation command | Why |
| --- | --- | --- |
| **Inno Setup** | `/LOG="<LogPath>\<InstallName>_Setup.log"` and, with `/NORESTART`, `/RESTARTEXITCODE=3010` | The setup log lands next to the toolkit log (collected by Intune diagnostics); a restart the setup needs is reported as a **soft reboot** instead of success. |
| **WiX Burn** | `/log "<...>_Setup.log"` | Bundle log with every chained package. |
| **Advanced Installer** | `/L*V "<...>_Setup.log"` | Verbose Windows Installer log of the wrapped MSI. |
| **BitRock InstallBuilder** | `--debugtrace "<...>_Setup.log"` | Trace of the unattended installation. |

Arguments that already name a log or a restart code are left untouched, and nothing is added to an empty argument list. When Inno Setup (`1`–`8`) or NSIS (`1`, `2`) fails, the meaning of the exit code is written to the log (for example *"Inno Setup: the setup was cancelled before the installation started (it may be asking a question: check the silent arguments)"*).

### 6. MSI Minor Update
When the package installs over what is there (or goes on after a removal that failed) and **the same product code is installed with an older version**, the installation runs `Start-ADTMsiProcess ... -AdditionalArgumentList 'REINSTALL=ALL REINSTALLMODE=vomus ...' -SkipMSIAlreadyInstalledCheck`. Without it the toolkit logs *"The MSI is already installed on this system. Skipping action"* and the old version stays while Intune shows success.

---

## Key Engine Capabilities in 3.0.10

### 1. Automatic MSI `.mst` Transform Path Resolution
When `InstallArgs` contains relative transform files such as `TRANSFORMS="corp.mst;region.mst" ALLUSERS=1`, `ScriptGenerator.SplitMsiTransforms` extracts the relative `.mst` filenames and generates:
- `Start-ADTMsiProcess -Action 'Install' -FilePath ... -Transforms @(...) -AdditionalArgumentList 'ALLUSERS=1'`
- Each `.mst` automatically resolves from `$adtSession.DirFiles` (when *Include installer folder* is used) or `$adtSession.DirSupportFiles` (when added under *Extra files*), preventing **MSI error `1624`** (`ERROR_INSTALL_TRANSFORM_FAILURE`). Embedded transforms (`:1046.mst`) remain untouched in `-AdditionalArgumentList`.

### 2. Windows Installer Collision Recovery (`1618`)
- `.exe` installers run with `-WaitForMsiExec` so PSAppDeployToolkit waits if `Global\_MSIExecute` is held by another setup.
- If an `.exe` wrapper fails (e.g. Adobe Reader returning exit code `2`) while `Test-J365InstallerBusy` detects an active `msiexec` transaction, the script exits with **`1618`** (`ERROR_INSTALL_ALREADY_RUNNING`) instead of failing permanently — instructing Intune Management Extension to retry automatically in 5 minutes.

### 3. Assertive Multi-Technology Silent Uninstallation (`Remove-J365InstalledCopy`)
Every copy returned by `Get-J365InstalledCopies` (matched by wildcard name **and** by the package's MSI `ProductCode`) is removed without ever risking a hung GUI dialog under `SYSTEM`:

1. **Standard MSI (`WindowsInstaller == 1`):** removed via `Uninstall-ADTApplication` (`msiexec /x {GUID} /qn REBOOT=ReallySuppress`).
2. **Hidden MSI ARP Entries (`!WindowsInstaller` with `msiexec.exe {GUID}` in `UninstallString`):** detected via GUID regex and removed cleanly via `Start-Process -FilePath "$env:SystemRoot\System32\msiexec.exe" -ArgumentList "/x $msiGuid /qn REBOOT=ReallySuppress" -Wait`.
3. **Explicit Package EXE Switches (`UninstallExeArgs`):** passed with `-WaitForChildProcesses` (crucial for NSIS/7-Zip uninstallers that copy themselves to `%TEMP%` and return immediately). If the registered `UninstallString` contains `/allusers` or `/currentuser` (Electron Builder NSIS), that scope flag is preserved automatically so machine-wide `HKLM` installs are actually removed!
4. **`QuietUninstallString` Registered by the Vendor:** executed automatically with `-WaitForChildProcesses`.
5. **Binary Uninstaller Inspection (`Get-J365SilentSwitches`):** scans the first 4 MB + even-aligned 512 KB tail of `UninstallStringFilePath` in ASCII and UTF-16LE to apply verified switches for:
   - **Inno Setup** (`*_is1` key or `Inno Setup` / `JR.Inno.Setup` stub) -> `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART`
   - **NSIS / Electron NSIS** (`Nullsoft.NSIS` / `NullsoftInst`) -> `[/allusers|/currentuser] /S`
   - **WiX Burn** (`.wixburn` / `WixBurnManifest` / `WixBundleProviderKey`) -> `/uninstall /quiet /norestart`
   - **BitRock InstallBuilder** -> `--mode unattended --unattendedmodeui none`
   - **Install4j** -> `-q`
   - **Qt Installer Framework** -> `--default-answer --confirm-command purge`
   - **Velopack / Squirrel** -> `--uninstall --silent` / `--uninstall -s`
   - **Chromium-based Uninstallers** -> appends `--force-uninstall`
6. **Unrecognized `.exe` without silent switches:** never launched blindly under `SYSTEM` (where an interactive prompt would hang for 60 minutes until IME timeout). Instead, it logs the exact copy name and exits with **`69001`** (pre-install removal) or **`69002`** (uninstallation) so *Status in Intune* pinpoints the reason immediately.

### 4. Per-User Package `HKLM` Isolation
When `InstallBehavior` is `User`, `Get-J365InstalledCopies` filters out `HKEY_LOCAL_MACHINE` ARP entries so non-elevated user packages only manage per-user installations and never fail on administrator-installed copies.

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 3. 8-Step Packaging Workflow](Packaging-Workflow.md) | [Wiki Home](Home.md) | [5. Detection Rules & Package Mark →](Detection-Rules-and-Package-Mark.md) |
