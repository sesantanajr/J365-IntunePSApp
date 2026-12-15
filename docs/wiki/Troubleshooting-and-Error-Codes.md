<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Solucao-de-Problemas-e-Codigos-de-Erro.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 12: Troubleshooting & Error Code Dictionary**

# 12. Troubleshooting & Error Code Dictionary

<table><tr><td width="50%"><b>Device Status &amp; Error Hints</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/status.png" alt="Intune status error explanations" width="100%"></td><td width="50%"><b>Connection Diagnostics</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/connect-failed.png" alt="Connection diagnostics" width="100%"></td></tr></table>

> [!TIP]
> **Click Any Card to Filter:** In **Status in Intune**, click **Failed**, **Installed**, or **Pending** (or search by device, user, or hex code) to isolate affected endpoints and export an RFC 4180 CSV report for ticketing.

---

## Where Logs Are Stored

| Location | Contents |
| --- | --- |
| **Editor Logs** (`Settings › General › Logs` -> `...\logs\app-YYYYMMDD.log`) | Downloads, installer analyses, builds, Graph publishing, update checks (14-day retention). |
| **Package Build Log** (`<PackageFolder>\build.log`) | Complete step-by-step log of generating that specific package. |
| **Endpoint IME & PSADT Logs** (`C:\ProgramData\Microsoft\IntuneManagementExtension\Logs`) | `<App>_PSAppDeployToolkit_Install.log` (or `Uninstall.log`), MSI verbose logs, `AppWorkload.log`, and `IntuneManagementExtension.log`. (If IME log redirection is disabled in Settings: `C:\Windows\Logs\Software`.) |
| **Setup's Own Log** (same folder, `<InstallName>_Setup.log`, *3.1.0*) | Written by Inno Setup, WiX Burn, Advanced Installer and BitRock when the package asks for it: the first place to look when the installer itself fails. |
| **Per-User Cleanup Log** (`%LOCALAPPDATA%\J365\IntunePSApp\Logs\<Package>_UserCleanup.log`, *3.1.0*) | In the profile of each user: which per-user copies were found, removed, kept as newer or left installed. |

---

## Return & Error Code Reference (*Status in Intune*)

### J365 IntunePSApp Custom Deployment Codes (`69000`–`69999`)
| Code | Hex in Intune | Meaning & Resolution |
| --- | --- | --- |
| **`69001`** | `0x80070D89` | **Previous version remained installed after pre-install removal.** The package stopped intentionally so two versions do not end up side by side. Open `<App>_PSAppDeployToolkit_Install.log` on the device to see which copy stayed, add silent uninstall switches on Step 5, or enable *If the removal fails, install over the existing copy anyway*. |
| **`69002`** | `0x80070D8A` | **Application remained installed after uninstallation.** No silent uninstaller was recognized or the vendor uninstaller exited without removing its ARP key. Check Step 5 uninstall switches. |

### PSAppDeployToolkit v4 Codes (`60000`–`68999`)
| Code | Hex in Intune | Meaning & Resolution |
| --- | --- | --- |
| **`60001`** | `0x8007EA61` | Generic unhandled script error inside `Invoke-AppDeployToolkit.ps1` (for example a failing custom `RunPowerShell` action without *Continue on error*). Check `<App>_PSAppDeployToolkit_Install.log`. |
| **`60008`** | `0x8007EA68` | Another PSAppDeployToolkit deployment was already active (`fast-retry`); Intune retries automatically. |
| **`60012`** | `0x8007EA6C` | User deferred/timed out on an interactive prompt; Intune retries on the next evaluation cycle. |

### Windows Installer (MSI) & Setup Codes
| Code | Hex in Intune | Meaning & Resolution |
| --- | --- | --- |
| **`0` / `1707`** | `0x0` | **Success.** Installed and detected cleanly. |
| **`3010`** | `0x80070BC2` | **Soft reboot required.** Installation succeeded; takes full effect after restart. |
| **`1641`** | `0x80070669` | **Hard reboot initiated.** Installer initiated a restart. |
| **`1601`** | `0x80070641` | **Windows Installer service unavailable.** Check the `msiserver` service on the endpoint and restart. |
| **`1602`** | `0x80070642` | **Cancelled by user** (or prompt timed out). Intune retries automatically. |
| **`1603`** | `0x80070643` | **Fatal error during installation.** Common causes: app still open, missing prerequisite (VC++/.NET), disk space, or vendor custom action failure. Inspect the MSI log in `IntuneManagementExtension\Logs`. |
| **`1618`** | `0x80070652` | **Another installation is already in progress** (`_MSIExecute` mutex busy). Marked as `Retry` — Intune retries in 5 minutes. |
| **`1624`** | `0x80070658` | **Error applying `.mst` transform.** Verify the `.mst` file matches this exact MSI version and is included in the package (3.0.10 resolves relative `.mst` paths automatically). |
| **`1625`** | `0x80070659` | **Blocked by system policy.** Check AppLocker, Software Restriction Policies, or Windows Installer GPOs. |
| **`1638`** | `0x80070666` | **Another version of this product is already installed.** Enable removing previous versions on Step 5 or add `1638` to *Extra exit codes treated as success*. |
| **`1639`** | `0x80070667` | **Invalid MSI command-line argument.** Review extra MSI properties on Step 2 (check unescaped quotes or pasted `/i`). |
| **`2`** | `0x80070002` | **Exit code 2 ("File not found").** If the PSADT log exists on the endpoint, the vendor setup returned `2` (missing companion `.cab`/config -> turn on *Include every file of the installer folder*). If no PSADT log exists, IME could not launch the entry point. |

### Intune Management Extension (IME) Codes
| Hex Code | Meaning & Resolution |
| --- | --- |
| **`0x87D1041C`** | **Not detected after installation succeeded.** The installer exited `0`, but `Detection_<App>.ps1` did not detect the app. Verify *Program name* (`Show matches on this PC`), architecture (`%ProgramFiles%` vs `%ProgramFiles(x86)%`), or `EnforceSignatureCheck` trust. |
| **`0x87D30065`** | **Content download timeout / interrupted staging.** Check endpoint network stability, proxy size limits, or Delivery Optimization peers. |
| **`0x87D30067`** | **Failed to decrypt or stage `.intunewin` content.** Republish the package or check SSL inspection / proxy caching corrupting Azure Storage chunks. |

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 11. Architecture & Security Model](Architecture-and-Security.md) | [Wiki Home](Home.md) | [13. Frequently Asked Questions (FAQ) →](FAQ.md) |
