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
| **`1618`** | `0x80070652` | **Another installation is already in progress** (`_MSIExecute` mutex busy). Marked as `Retry` — Intune retries in 5 minutes. A package made until 3.1 that installs an MSI ended with `60001` when the wait was longer than 10 minutes; since 3.2.0 it ends with `1618` too. |
| **`1624`** | `0x80070658` | **Error applying `.mst` transform.** Verify the `.mst` file matches this exact MSI version and is included in the package (3.0.10 resolves relative `.mst` paths automatically). |
| **`1625`** | `0x80070659` | **Blocked by system policy.** Check AppLocker, Software Restriction Policies, or Windows Installer GPOs. |
| **`1638`** | `0x80070666` | **Another version of this product is already installed.** Enable removing previous versions on Step 5 or add `1638` to *Extra exit codes treated as success*. |
| **`1639`** | `0x80070667` | **Invalid MSI command-line argument.** Review extra MSI properties on Step 2 (check unescaped quotes or pasted `/i`). |
| **`2`** | `0x80070002` | **Exit code 2 ("File not found").** If the PSADT log exists on the endpoint, the vendor setup returned `2` (missing companion `.cab`/config -> turn on *Include every file of the installer folder*). If no PSADT log exists, IME could not launch the entry point. |

### Intune Management Extension (IME) Codes
| Hex Code | Meaning & Resolution |
| --- | --- |
| **`0x87D1041C`** | **Not detected after installation succeeded.** The installer exited `0`, but the detection script did not find the app. **Packages made until 3.1:** an application that registers its version with text (`1.2.3 (64-bit)`, `5.0 (Build 1234)`) or its name with the version (`HeavyLoad V4.0`) is reported like this while installed: open the package in 3.2.0, generate it again and update the app. Otherwise verify *Program name* (`Show matches on this PC`), architecture (`%ProgramFiles%` vs `%ProgramFiles(x86)%`), or `EnforceSignatureCheck` trust. |
| **`0x87D30065`** | **Content download timeout / interrupted staging.** Check endpoint network stability, proxy size limits, or Delivery Optimization peers. |
| **`0x87D30067`** | **Failed to decrypt or stage `.intunewin` content.** Republish the package or check SSL inspection / proxy caching corrupting Azure Storage chunks. |

### No Error, and Nothing Installed
| What *Status in Intune* shows | Meaning & Resolution |
| --- | --- |
| **Not applicable** | The device does not meet a requirement. In a package that **only updates**, it has no version of the application, which is what the option is for. (A device that lost the application to an update that failed keeps a note of it, and Intune tries again.) Otherwise check the architecture, the minimum Windows version and the free disk space of step 2. |
| **Nothing at all** | The app has no assignment, or the assignment has a **start** in the future or a **filter** that leaves the devices out. *Status in Intune* lists the assignments. |
| **Installs days later** | The assignment has a **deadline**: Intune installs a required app at that time, not earlier. |

---

## Messages of the Application

| Message | What to do |
| --- | --- |
| *The assignment failed (...)* / *The supersedence of ... could not be created* | The app is in Intune and complete. Correct the reason shown (a group that does not exist, an ID that is not of a filter) and add it in the admin center. |
| *Nothing was published: the supersedence chain of ... already has 10 apps* | Intune keeps at most 10 apps in one chain. Delete in the admin center the versions that no device runs any more, or update the app instead of superseding it. |
| *Cannot convert argument "val2" ... for "Max" to type "System.Int32"* | The package has more than 2 GB, and the versions before 3.2.0 stopped its upload after the first block. Update J365 IntunePSApp and publish again: the package that is already generated will do. |
| *An Intune role must be active for your account now* | With Privileged Identity Management, activate the role and try again a minute later: there is no need to connect again. |
| *Intune has version X, newer than this package* | Publishing would put the older version in its place for every device of the assignment. Go back only on purpose. |
| *Generated, not published: the earlier package was published in another tenant* | **Update all** never takes a package to a tenant other than its own. Connect to that tenant and publish it from *My packages*. |
| *Intune did not say whether "X" was created* (or changed) | The line fell before the answer. Look for the app in the admin center: with the new version, there is nothing to do; without content, delete it and publish again. |
| *The settings of the app could not be read, so nothing was changed* | An update reads the app first, to keep what was changed in the admin center. Publish again. |
| *... which is for other devices or users* (publication window) | The app is the ARM64 or the per-user edition of the same product, or the opposite. It is not an earlier version: choose *Create a new app*, unless it is to be replaced on purpose. |
| *The kit has "X", which is not a field of a kit* | The name is misspelled, and nothing would be done with it. Correct it as the message suggests; for a note of your own, start the name with `_`. |
| *The project ... was saved again: it is newer than these changes* (recovery draft) | The changes that were kept aside are older than the project on the disk. Opened, they are a package of their own, and the project stays as it is. |
| *Signed without a timestamp* | The timestamp server did not answer: the devices stop accepting the scripts on the day shown. Generate the package again when it does. |
| *There is not enough space on C:\ to generate this package* | While it is made, a package takes about three times the size of its installer: a copy of it, and two compressed ones. Free some space, or choose in **Settings** a packages folder on another disk. Nothing was copied. |
| *Project cannot be read* (My packages) | The `project.json` of that package is damaged or in use; the reason is on the card. The files of the package are not touched. |
| *The settings could not be read and this session started with the default ones* | Another program holds `config.json`, or the file is damaged. What it holds is kept: close that program and open the application again, or correct the file (the copy is `config.json.bad-…`). |
| Exit code `2` on the command line | Nothing was started: a command or an option that does not exist, has no value, is given twice or would have no effect; or settings (`config.json`) that cannot be read. The message says which one and suggests the right spelling. |

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 11. Architecture & Security Model](Architecture-and-Security.md) | [Wiki Home](Home.md) | [13. Frequently Asked Questions (FAQ) →](FAQ.md) |
