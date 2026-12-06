<p align="right"><strong>English</strong> · <a href="Perguntas-Frequentes.md">Português (Brasil)</a></p>

# Frequently Asked Questions (FAQ)

### Does J365 IntunePSApp require administrator rights on my technician PC?
**No.** Analysing installers, searching the catalog, building `.intunewin` packages, signing scripts with a `CurrentUser` certificate, and publishing to Microsoft Intune all run as a standard user. Elevation is only requested if you run *Test install / Test uninstall* on your own PC or enable the optional Windows Sandbox feature.

### Why are there only two installation modes (*With notification* and *Silent*) and no deferral button?
In enterprise Intune rollouts, legacy modes (`Auto`, `Interactive`, `WhenNeeded`) caused branding dialogs to vanish whenever target apps weren't currently running, while user deferrals left critical security updates unapplied indefinitely. Since 3.0, **With notification** reliably displays branded dialogs whenever a user is signed in (staying silent during Autopilot OOBE/ESP or at the lock screen), and **Silent** hides all windows and Intune toasts.

### Why does my Electron `.exe` installer install into `C:\Windows\System32\config\systemprofile` when deployed via Intune?
Electron Builder NSIS installers default to `/currentuser` when only `/S` is passed under `NT AUTHORITY\SYSTEM`. Version **3.0.10** automatically inspects Electron NSIS binary stubs: if machine-wide installation is supported, it sets `/S /allusers` (and preserves `/allusers` on uninstallation); if the installer is strictly per-user (`onlyCurrentUser`), it switches the package to **User** context with `/S /currentuser`.

### What happens if an older or manually installed copy is already on the device?
With **Require the mark of this package** enabled (default), an unmanaged copy has no `J365` registry mark, so Intune runs your package. Before installing, the package removes existing copies according to Step 5 (*Remove any version* or *Keep newer*), waiting for child uninstaller processes and verifying removal before starting the new installer. Shared runtimes (`Edge`, `WebView2`, `VC++`, `.NET`) are protected by `neverRemove` and never uninstalled.

### How do I force Intune to reinstall a package on devices that already received an earlier J365 package?
Open Step 5 (**Uninstall**), turn on **Reinstall also where the app is already installed**, rebuild, and update the app in Intune. That stamps a new UTC `ReinstallRound` required by the detection script, running a clean one-time reinstall across assigned devices.

### What if Microsoft's `IntuneWinAppUtil.exe` cannot be downloaded or fails on long OneDrive paths?
J365 IntunePSApp automatically falls back to its **built-in `.intunewin` packager** (`IntuneWinBuilder.cs`), which implements the exact AES-256-CBC + HMAC-SHA256 + `Detection.xml` container specification expected by Intune Management Extension, with no 260-character path ceiling.

### Why did SmartScreen or Smart App Control warn about `J365.IntunePSApp.exe`?
Public releases up to `3.0.10` are built deterministically on GitHub Actions with SHA-256 checksums and GitHub Build Provenance Attestations, while open-source Authenticode signing via SignPath Foundation is pending approval. On SmartScreen, verify `SHA256SUMS.txt` and choose *More info › Run anyway*; for WDAC / Smart App Control details, see [Script Signing & App Control](Script-Signing-and-App-Control.md).
