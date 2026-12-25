<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Perguntas-Frequentes.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 13: Frequently Asked Questions (FAQ)**

# 13. Frequently Asked Questions (FAQ)

<table><tr><td width="50%"><b>Reusable Company Branding</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/company.png" alt="Company branding defaults" width="100%"></td><td width="50%"><b>Default Package Policies</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/defaults.png" alt="Default package policies" width="100%"></td></tr></table>

> [!NOTE]
> Have a question or enterprise installer scenario not covered here? [Open an issue on GitHub](https://github.com/sesantanajr/J365-IntunePSApp/issues) with the output of `J365.IntunePSApp.exe --analyze <installer>`.

---

### Does J365 IntunePSApp require administrator rights on my technician PC?
**No.** Analysing installers, searching the catalog, building `.intunewin` packages, signing scripts with a `CurrentUser` certificate, and publishing to Microsoft Intune all run as a standard user. Elevation is only requested if you run *Test install / Test uninstall* on your own PC or enable the optional Windows Sandbox feature.

### Why are there only two installation modes (*With notification* and *Silent*) and no deferral button?
In enterprise Intune rollouts, legacy modes (`Auto`, `Interactive`, `WhenNeeded`) caused branding dialogs to vanish whenever target apps weren't currently running, while user deferrals left critical security updates unapplied indefinitely. Since 3.0, **With notification** reliably displays branded dialogs whenever a user is signed in (staying silent during Autopilot OOBE/ESP or at the lock screen), and **Silent** hides all windows and Intune toasts.

### Why does my Electron `.exe` installer install into `C:\Windows\System32\config\systemprofile` when deployed via Intune?
Electron Builder NSIS installers default to `/currentuser` when only `/S` is passed under `NT AUTHORITY\SYSTEM`. Since **3.0.10** the application inspects Electron NSIS binary stubs: if machine-wide installation is supported, it sets `/S /allusers` (and preserves `/allusers` on uninstallation); if the installer is strictly per-user (`onlyCurrentUser`), it switches the package to **User** context with `/S /currentuser`.

### What happens if an older or manually installed copy is already on the device?
With **Require the mark of this package** enabled (default), an unmanaged copy has no `J365` registry mark, so Intune runs your package. Before installing, the package removes existing copies according to Step 5 (*Remove any version* or *Keep newer*), waiting for child uninstaller processes and verifying removal before starting the new installer. Shared runtimes (`Edge`, `WebView2`, `VC++`, `.NET`) are protected by `neverRemove` and never uninstalled.

### How do I update an application only where it is already installed?
Turn on **Install only where the app already exists (update only)** on step 5 (`--update-only` on the command line) *(3.2.0)*. The package takes a requirement rule with it: a device without any version of the application answers **Not applicable** and nothing is installed there, so the update can be assigned to every device.

### How do I keep all my packages up to date?
**My packages** shows which packages have a newer version, and **Update all** *(3.2.0)* generates and publishes them at once, each with its own messages, actions, switches, and detection. The same runs without a window with `--update-packages all`, which fits a scheduled task ([chapter 10](CLI-and-Automation.md)). A version that is no longer like the earlier one (another format, another name in Windows) is skipped with the reason instead of being packaged wrong.

### Does an update erase what I changed in the Intune admin center?
Not since *3.2.0*. The publication compares the app with what the last one from this computer asked for: the name, the description, the return codes, the requirements, and the other settings that a person changed since stay, and the output names them. What the package itself changed goes to the app ([chapter 8](Publishing-to-Intune-and-Supersedence.md#what-an-update-keeps-320)).

### I have the x64 and the ARM64 edition of the same application in Intune. Which one is updated?
The one for the same devices as the package *(3.2.0)*. The other is named and left as it is, and the same goes for the edition of the whole computer beside the one of each user. In the publication window the others come last, with what they are for, and are never selected by themselves.

### Can the installation wait for the night, or for a maintenance window?
Yes *(3.2.0)*. In a required assignment, the **deadline** is when Intune installs: the content is downloaded before, and the installation happens at that time, on the clock of each device or in UTC. The **start** is when the app becomes available. Both are optional.

### My packages from earlier versions: do I have to generate them again?
They keep working, and a `project.json` of any earlier version opens as it was. Generate again, and update the app in Intune, the ones that fall in one of these cases, corrected in 3.2.0:
- Intune reports `0x87D1041C` (not detected) for an application that is installed.
- The package has an action that starts a program, and the installer asks for a restart (`3010`) or a dependency is already there (`1638`): the result of the action replaced that of the installer.
- An action *PowerShell script* uses `return`: the actions after it and the package mark were skipped.
- The package installs an MSI, and *Status in Intune* shows `60001` on devices where Windows Installer was busy with something else for a long time.
- The scripts are signed and the timestamp server was not reachable when the package was generated.

### How do I force Intune to reinstall a package on devices that already received an earlier J365 package?
Open Step 5 (**Uninstall**), turn on **Reinstall also where the app is already installed**, rebuild, and update the app in Intune. That stamps a new UTC `ReinstallRound` required by the detection script, running a clean one-time reinstall across assigned devices.

### What if Microsoft's `IntuneWinAppUtil.exe` cannot be downloaded or fails on long OneDrive paths?
J365 IntunePSApp automatically falls back to its **built-in `.intunewin` packager** (`IntuneWinBuilder`), which implements the exact AES-256-CBC + HMAC-SHA256 + `Detection.xml` container specification expected by Intune Management Extension, with no 260-character path ceiling.

### Why did SmartScreen or Smart App Control warn about `J365.IntunePSApp.exe`?
Public releases are built deterministically on GitHub Actions with SHA-256 checksums and GitHub Build Provenance Attestations, while open-source Authenticode signing via SignPath Foundation is pending approval. On SmartScreen, verify `SHA256SUMS.txt` and choose *More info › Run anyway*; for WDAC / Smart App Control details, see [Script Signing & App Control](Script-Signing-and-App-Control.md).

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 12. Troubleshooting & Error Code Dictionary](Troubleshooting-and-Error-Codes.md) | [Wiki Home](Home.md) | — |
