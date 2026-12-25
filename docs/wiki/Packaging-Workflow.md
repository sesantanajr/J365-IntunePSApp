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
- Dropping another version of the same application asks what to do: **Keep my customisations** (only the installer, version, architecture and product code change), **Start from scratch**, or Esc, which leaves everything as it was. On the step of the extra files, an installer that is dropped can also be added as an extra file.
- What you typed before choosing the installer stays where the installer and the database have nothing to say.

## Step 2 — Application
- Reviews **Application name**, **Publisher**, **Version**, **Architecture** (`x64`, `x86`, `arm64`, or `Any`), **Silent installation switches**, and **Install for** (`System` vs `User`).
- **Processes to close:** comma-separated executable names without `.exe` (with **Pick from running...** to choose live processes).
- **Intune metadata:** Description, Website, Privacy URL, Developer, Owner, **Application icon** (extracted from the installer, rescued from inner NSIS/7z archives or local install, or generated as clean initials, never using generic setup wizard icons), **Minimum OS** (up to `W11_25H2`), `-WaitForChildProcesses`, and **Extra exit codes treated as success** (propagated to PSADT, `intune-app.json`, Intune `returnCodes`, and Windows Sandbox).
- **Time for the installation (minutes)** and **Free disk space required (MB)** *(3.2.0)*: Intune gives up after 60 minutes unless you say otherwise (up to 1440, for large applications), and does not download the application to a device with less free space than you ask for. The review warns when the wait to close the applications would use most of that time.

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
- **Install only where the app already exists (update only)** *(3.2.0)*: the package takes a requirement rule with it. On a device without any version of the application, Intune answers *Not applicable* and installs nothing, so the update can be assigned to every device. See [chapter 5](Detection-Rules-and-Package-Mark.md).

## Step 6 — Detection
- Choose between **Installed program, by name**, **Product code / uninstall key**, **File on disk**, or **Composite: Installed program name AND target file on disk** (`RegistryAndFile`).
- Use **Browse...** on the file path to select any local `.exe`/`.dll` and automatically generalize its path to `%ProgramFiles%`, `%ProgramFiles(x86)%`, `%LocalAppData%`, etc.
- Test immediately with **Test on this computer** and inspect the pure-ASCII PowerShell script with **View the script**. In a package that only updates, the test also says when this computer would be left out.

## Step 7 — Branding
- Customize **Dialog style** (`Fluent` modern rounded dialog or `Classic` banner), **Company name**, **Logo**, **Accent color** (8 presets or any `#RRGGBB`), and **Dialog language**, with an instant live preview for both *App open* and *App closed* states.

## Step 8 — Review, Build & Test
- Runs `PackageBuilder.Validate` (blocking errors + actionable warnings), previews the full `Invoke-AppDeployToolkit.ps1`, optionally signs scripts with Authenticode, and builds the `.intunewin` with real-time byte-accurate percentage and ETA.
- Outputs:
  - `Package\` — complete PSAppDeployToolkit v4 directory (`Files\`, `SupportFiles\`, `Strings\`, `Invoke-AppDeployToolkit.ps1`, `Invoke-AppDeployToolkit.exe`).
  - `Intune\` — `<App>_<Version>.intunewin`, `Detection_<App>_<Version>.ps1`, `Requirement_<App>_<Version>.ps1` (only when the package just updates), `AppIcon.png`, `Intune-Instructions.html` & `.txt`, `intune-app.json`, `Publish-ToIntune.ps1`.
  - `Sandbox\` — `Sandbox-Test.ps1`, which installs the package in Windows Sandbox and runs the detection rule as Intune reads it: a rule that already answers "installed" before the installation, or text in `STDERR`, fails the test.
  - `project.json` & `build-revision.json` — tracks the exact cryptographic state of settings; editing any setting disables *Publish* and *Test* until rebuilt.

## My Packages

<table><tr><td width="50%"><b>Packages with a newer version</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/packages.png" alt="Package library with the Update all button" width="100%"></td><td width="50%"><b>Update every package at once</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/update.png" alt="Window that updates every package" width="100%"></td></tr></table>

- **Update** opens the new version of one package in the editor; **Update all** *(3.2.0)* generates the new version of each package that has one, and can publish them. The rules are in [chapter 7](Batch-Packaging-and-Kits.md).
- A project that cannot be read is listed with the reason, and the update is offered only on the newest package of each application. **F5** reads the list again.
- Deleting a package sends it to the Recycle Bin. On the network or on a removable drive, where Windows has none, the application says that the package cannot be restored before it asks.

## Saving, Closing and Recovering

- Closing the window or opening another package asks about what was not saved. Changing the page asks nothing: what was typed, in the package and in Settings, is still there when you come back.
- After a power cut or a crash, the next start offers the open package back as a **recovery draft**, at most 20 seconds behind. A draft older than its project is told as that, and opens as a package of its own.
- Closing the window while a package is being generated asks first, and what was not saved is offered at the next start.
- A file that is not a project of the application is refused (another JSON would be replaced by the next `Ctrl+S`), and a batch kit opens in the catalog.
- A logo, an installer, a project, a kit or an output folder on a server that does not answer no longer stops the window: the file is read aside, and a long reading can be cancelled.

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 2. Catalog & Deep Installer Analysis](Catalog-and-Installer-Analysis.md) | [Wiki Home](Home.md) | [4. Install & Uninstall Core Engine →](Install-and-Uninstall-Engine.md) |
