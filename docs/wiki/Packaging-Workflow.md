<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Fluxo-de-Empacotamento.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 3: 8-Step Packaging Workflow**

# 3. 8-Step Packaging Workflow

<table><tr><td width="50%"><b>Step 2 — Application &amp; Context</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/application.png" alt="Application step" width="100%"></td><td width="50%"><b>Step 3 — Experience &amp; Dialog Preview</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/experience.png" alt="Experience step" width="100%"></td></tr><tr><td width="50%"><b>Step 7 — Corporate Branding</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/branding.png" alt="Corporate branding" width="100%"></td><td width="50%"><b>Step 8 — Package Built &amp; Ready</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/generated.png" alt="Generated package" width="100%"></td></tr></table>

> [!NOTE]
> **Stale-Package Protection:** Editing any field after generating a package immediately flags the output as outdated (`build-revision.json`) and disables **Test** and **Publish** until you click **Generate** again.

---

The visual editor guides every Win32 package through **8 structured steps**, tracking modifications in real time so you never accidentally publish an outdated `.intunewin`.

## Step 1 — Installer
- Drag and drop an `.msi` or `.exe` anywhere on the window, click **Browse**, or select **Pick from the catalog**.
- Turn on **Include every file of the installer folder** for multi-file installers that depend on external `.cab`, `.mst`, `.ini`, or payload folders (protected against accidentally bundling `Downloads`, `Desktop`, or the output directory).
- Dropping a newer installer of the same application offers **Keep my customisations**, updating the installer, version, architecture, and product code while preserving your actions, branding, and messages.

## Step 2 — Application
- Reviews **Application name**, **Publisher**, **Version**, **Architecture** (`x64`, `x86`, `arm64`, or `Any`), **Silent installation switches**, and **Install for** (`System` vs `User`).
- **Processes to close:** comma-separated executable names without `.exe` (with **Pick from running...** to choose live processes).
- **Intune metadata:** Description, Website, Privacy URL, Developer, Owner, **Application icon** (extracted from the installer, rescued from inner NSIS/7z archives or local install, or generated as clean initials, never using generic setup wizard icons), **Minimum OS** (up to `W11_25H2`), `-WaitForChildProcesses`, and **Extra exit codes treated as success** (propagated to PSADT, `intune-app.json`, Intune `returnCodes`, and Windows Sandbox).

## Step 3 — Experience
- Two clear deployment modes (no ambiguous legacy modes and no user deferrals):
  - **With notification (`Notify`):** shows PSAppDeployToolkit v4 Fluent or Classic dialogs to signed-in users when apps need closing, progress, completion, and optional restart countdown, and sets Intune toast notifications to `showAll` (automatically runs silently during Autopilot ESP/OOBE or when nobody is signed in).
  - **Silent (`Silent`):** shows zero windows, suppresses Intune toast notifications (`hideAll`), and sets restart behavior to `suppress`.

## Step 4 — Actions & Extra Files
- Add **Dependencies** declared in the winget manifest with one click (downloaded, SHA-256 verified, placed in `SupportFiles\`, and wired as `PreInstall` actions).
- Add any of the **[23 Ready-Made Actions](Ready-Made-Actions.md)** across `PreInstall`, `PostInstall`, `PreUninstall`, and `PostUninstall` without writing PowerShell, or write custom PowerShell in the syntax-highlighted AvalonEdit studio with **Check script** (`SecurityAuditor`).

## Step 5 — Previous Versions & Uninstall
- Choose how versions already on the device are handled:
  1. **Remove any installed version** (older, same, or newer) and install clean.
  2. **Remove older versions and the same one; keep a newer version** (default — prevents browser/app profile downgrades).
  3. **Do not remove: install over what is there.**
- **Show matches on this PC** previews every matching ARP entry on your machine and shows the exact silent removal method recognized (`Yes (MSI)`, `Yes (Inno Setup)`, `Yes (NSIS)`, etc.).
- **Reinstall also where the app is already installed** stamps a new UTC `ReinstallRound` so Intune re-runs the package once even on devices that already have the earlier package mark.

## Step 6 — Detection
- Choose between **Installed program, by name**, **Product code / uninstall key**, **File on disk**, or **Composite: Installed program name AND target file on disk** (`RegistryAndFile`).
- Use **Browse...** on the file path to select any local `.exe`/`.dll` and automatically generalize its path to `%ProgramFiles%`, `%ProgramFiles(x86)%`, `%LocalAppData%`, etc.
- Test immediately with **Test on this computer** and inspect the pure-ASCII PowerShell script with **View the script**.

## Step 7 — Branding
- Customize **Dialog style** (`Fluent` modern rounded dialog or `Classic` banner), **Company name**, **Logo**, **Accent color** (8 presets or any `#RRGGBB`), and **Dialog language**, with an instant live preview for both *App open* and *App closed* states.

## Step 8 — Review, Build & Test
- Runs `PackageBuilder.Validate` (blocking errors + actionable warnings), previews the full `Invoke-AppDeployToolkit.ps1`, optionally signs scripts with Authenticode, and builds the `.intunewin` with real-time byte-accurate percentage and ETA.
- Outputs:
  - `Package\` — complete PSAppDeployToolkit v4 directory (`Files\`, `SupportFiles\`, `Strings\`, `Invoke-AppDeployToolkit.ps1`, `Invoke-AppDeployToolkit.exe`).
  - `Intune\` — `<App>.intunewin`, `Detection_<App>.ps1`, `AppIcon.png`, `Intune-Instructions.html` & `.txt`, `intune-app.json`, `Publish-ToIntune.ps1`, `Sandbox-Test.ps1`.
  - `project.json` & `build-revision.json` — tracks the exact cryptographic state of settings; editing any setting disables *Publish* and *Test* until rebuilt.

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 2. Catalog & Deep Installer Analysis](Catalog-and-Installer-Analysis.md) | [Wiki Home](Home.md) | [4. Install & Uninstall Core Engine →](Install-and-Uninstall-Engine.md) |
