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
