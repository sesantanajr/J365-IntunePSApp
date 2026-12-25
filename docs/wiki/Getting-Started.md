<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Inicio-Rapido.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 1: Getting Started & First Run**

# 1. Getting Started & First Run

<table><tr><td width="50%"><b>First-Run Tool Preparation</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/setup.png" alt="First-run tool setup" width="100%"></td><td width="50%"><b>Main Workspace (Dark Theme)</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/home-dark.png" alt="J365 IntunePSApp workspace" width="100%"></td></tr></table>

> [!TIP]
> **Zero SDK Required:** `J365.IntunePSApp.exe` bundles the complete `.NET 10` runtime inside a single portable executable (~70 MB to download, about 160 MB extracted). Extract the ZIP anywhere and run it directly — no administrator privileges are required to build `.intunewin` packages.

---

**J365 IntunePSApp** is a self-contained Windows x64 application built on **.NET 10 / WPF** that turns `.msi` and `.exe` installers into standardized **PSAppDeployToolkit v4** Win32 packages for **Microsoft Intune**.

## System Requirements

| Requirement | Details |
| --- | --- |
| **Operating System** | Windows 10 (1809+) or Windows 11 (x64) |
| **.NET Runtime** | Included inside `J365.IntunePSApp.exe` (self-contained single-file, uncompressed for fast startup and clean AV heuristics) |
| **Administrator Rights** | **Not required** to run the editor, build `.intunewin` packages, sign scripts, or publish to Intune. Required only for local *Test install / Test uninstall* or enabling Windows Sandbox. |
| **PowerShell** | Uses built-in **Windows PowerShell 5.1** (the exact PowerShell engine Intune Management Extension runs on endpoints). Optional parallel Graph upload uses PowerShell 7 when run manually. |

## Portable Mode vs Per-User Installation

1. Download `J365-IntunePSApp-3.2.0-win-x64.zip` from [Releases](https://github.com/sesantanajr/J365-IntunePSApp/releases/latest) and verify its SHA-256 against `SHA256SUMS.txt`.
2. Extract to a local writable folder (avoid OneDrive-synced folders for package output so cloud sync does not lock files during `.intunewin` creation).
3. Run `J365.IntunePSApp.exe`:
   - **Portable mode (default):** stores configuration, logs, tools, and the catalog in `IntunePSApp-Data\` next to the executable (unless the folder is read-only, in which case `%LocalAppData%\J365\IntunePSApp` is used). Override at any time with `J365_INTUNEPSAPP_DATA`.
   - **Installed for your user:** go to **Settings › General › Install for my user** (or run `J365.IntunePSApp.exe --install`). Copies the executable to `%LocalAppData%\Programs\J365 IntunePSApp`, creates Start Menu and *Installed apps* entries without elevation, and migrates portable settings automatically.

## First-Run Preparation

On first launch (or via `J365.IntunePSApp.exe --setup`), three components are prepared and cryptographically verified:

1. **Application Database (`catalog.json.gz`):** ~17,500 winget packages rebuilt daily by GitHub Actions with live link verification and **338 curated enterprise definitions**.
2. **PSAppDeployToolkit v4 (Stable):** downloaded from the official GitHub release (`PSAppDeployToolkit/PSAppDeployToolkit`). Every `.psd1`/`.psm1`/`.dll`/`.exe` Authenticode signature and publisher is verified before extraction. Pre-release tags (`-alpha`, `-rc`) are never chosen automatically.
3. **IntuneWinAppUtil.exe (Optional):** Microsoft's Win32 Content Prep Tool, verified for a valid `Microsoft Corporation` signature. If unavailable or if package paths exceed `MAX_PATH`, J365 IntunePSApp automatically switches to its **built-in `.intunewin` packager** (AES-256-CBC + HMAC-SHA256 + `Detection.xml`, byte-compatible with Intune Management Extension).

An interrupted download goes on from where it stopped, its SHA-256 is computed while the file arrives, and the free disk space is checked before it starts.

## Nothing You Were Doing Is Lost (New in 3.2.0)

- **Recovery draft:** while the package on the screen has changes that exist nowhere else, a copy is kept aside every 20 seconds. After a power cut or a crash, the next start offers *Continue*, *Discard the changes* or *Ask me later*; opening the project itself offers its own draft. When the project was saved again after those changes, the question says so, and they open as a package of their own: the newer project is never replaced.
- **Signing out and sleep:** during a build, a batch, a publication or the deletion of a package, Windows shows what the application is waiting for before it ends the session, and the computer does not go to sleep by itself while the work runs.
- **One window:** a project, a kit or an installer opened while the application is already open opens in that window. While that window works on something or has a question open, it only names the file, so what it works on does not change under it.
- **Settings:** a `config.json` held by another program for a moment (antivirus, file synchronisation) is read when it is free. If it cannot be read at all, the application says so, works with the default values and keeps what the file holds.

## Keeping Up to Date

- **In-app:** **Settings › General › Check now** reads `SHA256SUMS.txt` directly from `github.com` (bypassing the 60 req/hr shared-IP GitHub REST API rate limit on corporate NATs), verifies the SHA-256 of the new release ZIP, replaces the executable in place (and only the files that came with it: a `README` or a `LICENSE` of yours in the same folder stays), and restarts seamlessly.
- **CLI:** `J365.IntunePSApp.exe --update --check` (returns exit code `10` when an update is available) or `J365.IntunePSApp.exe --update`.

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| — | [Wiki Home](Home.md) | [2. Catalog & Deep Installer Analysis →](Catalog-and-Installer-Analysis.md) |
