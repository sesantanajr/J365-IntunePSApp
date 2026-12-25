<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Acoes-Prontas.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 6: 23 Ready-Made Actions & Script Audit**

# 6. 23 Ready-Made Actions & Script Audit

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/actions.png" alt="Step 4 — 23 ready-made PSAppDeployToolkit 4 actions and extra files" width="100%"></p>

> [!NOTE]
> **Per-User Settings From a SYSTEM Package:** Use **Set registry value for every user (HKCU)** (`SetUserRegistry`) instead of writing to `HKCU:` directly — it leverages PSAppDeployToolkit 4's `Invoke-ADTAllUsersRegistryAction` to update signed-in users, unloaded `NTUSER.DAT` hives, and the Default user profile.

---

Step 4 of the editor includes **23 ready-made actions** (`ActionCatalog.cs`) that compile directly into idiomatic **PSAppDeployToolkit v4** and PowerShell 5.1 commands across four lifecycle phases:

- **`PreInstall`** — runs before removing old versions and before the main installer
- **`PostInstall`** — runs after the main installer succeeds (and before writing the package mark; also runs when keeping a newer version)
- **`PreUninstall`** — runs before uninstalling copies
- **`PostUninstall`** — runs after uninstalling copies and removing the package mark

Every action supports **Continue on error**, which wraps the action in `try / catch`, logs a warning via `Write-ADTLogEntry -Severity 2`, and restores `$adtSession.GetExitCode()` so a non-critical failure does not fail the Intune deployment.

## What the Actions Guarantee Since 3.2.0

- **The answer of the installer stays.** An action that starts a program (a `.reg` import, a dependency, an uninstallation) no longer replaces the exit code of the installer; only an action that needs a restart itself says so ([chapter 4](Install-and-Uninstall-Engine.md)).
- **`return` ends that script only.** In a *PowerShell script* action it used to skip the next actions and the package mark. `exit` still ends the whole package, and the review warns about it.
- **Nothing that belongs to everyone can be deleted.** A *Delete file*, *Delete folder* or *Remove registry key* action that names a drive, Windows, Program Files, a user profile, or a key such as `HKLM:\SOFTWARE` is refused before the build, because it would run on every device.
- **Numbers are checked before a device sees them:** whole or hexadecimal (`0x10`), up to `4294967295` for `DWord` and `18446744073709551615` for `QWord`.
- **`[ ]` in names is text:** `App [x64]` is copied, extracted and deleted as it is written.
- **Variables inside an environment value** (`%ProgramFiles%\App`) are written with the type that Windows expands.
- **A `.reg` file with `HKEY_CURRENT_USER`** in a package that installs as `SYSTEM` is told in the review: it would write to the registry of the `SYSTEM` account.

---

## Complete Action Reference

### Applications
| Action | Type | Description |
| --- | --- | --- |
| **Install a dependency** | `InstallDependency` | Runs an `.msi` (`Start-ADTMsiProcess`) or `.exe` (`Start-ADTProcess -WaitForMsiExec`) from `SupportFiles\` with configurable success codes (`0, 1638, 3010, 1641`). |
| **Uninstall another application** | `UninstallApp` | Removes a legacy/competing product by wildcard name (MSI + EXE with `-WaitForChildProcesses`). |
| **Remove AppX / Store app** | `RemoveAppxPackage` | Removes matching AppX/MSIX packages for `-AllUsers` and deprovisions `AppxProvisionedPackage -Online`. |

### Files & Folders
| Action | Type | Description |
| --- | --- | --- |
| **Copy file or folder** | `CopyFile` | Copies an extra file/folder from `SupportFiles\` to an expanded path (creating parent directories automatically even when destination is a specific filename). |
| **Extract `.zip` archive** | `ExtractArchive` | Extracts a `.zip` from `SupportFiles\` into a target directory (`Expand-Archive -Force`). |
| **Copy file to every user profile** | `CopyToUserProfiles` | Uses `Copy-ADTFileToUserProfiles` to copy configs/templates into `AppData\Roaming`, `AppData\Local`, `Desktop`, `Documents`, `StartMenu`, or `Profile` root of every user. |
| **Delete file** | `DeleteFile` | Deletes a file via `Remove-ADTFile` (uses `-LiteralPath` when no `*`/`?` wildcards are present so `[x64]` brackets work safely). |
| **Delete folder** | `DeleteFolder` | Recursively deletes a folder via `Remove-ADTFolder -LiteralPath`. |

### Registry
| Action | Type | Description |
| --- | --- | --- |
| **Set registry value** | `SetRegistry` | Writes `DWord`, `QWord`, `String`, `ExpandString`, or `MultiString` (`;` separated) via `Set-ADTRegistryKey`. Validates numeric/hex inputs before build. |
| **Set registry value for every user (`HKCU`)** | `SetUserRegistry` | Uses `Invoke-ADTAllUsersRegistryAction` to write `HKCU` settings into every signed-in session, every unloaded `NTUSER.DAT` profile, and the `Default User` hive for future sign-ins! |
| **Remove registry key or value** | `RemoveRegistry` | Deletes a specific value or recursively deletes the entire key via `Remove-ADTRegistryKey`. |
| **Import `.reg` file** | `ImportRegFile` | Imports a `.reg` file from `SupportFiles\` using `System32\reg.exe import`. |

### Shortcuts
| Action | Type | Description |
| --- | --- | --- |
| **Remove desktop shortcut** | `RemoveDesktopShortcut` | Deletes `.lnk` from Public Desktop (`System` package) or User Desktop (`User` package). |
| **Remove Start menu shortcut** | `RemoveStartMenuShortcut` | Searches subfolders of `CommonPrograms` (or `Programs`) and removes matching `.lnk` files. |
| **Create shortcut** | `CreateShortcut` | Creates a Desktop or Start Menu shortcut via `New-ADTShortcut` with custom arguments and icon. |

### System & Security
| Action | Type | Description |
| --- | --- | --- |
| **End process** | `StopProcess` | Force-closes background agents/updaters (`Stop-Process -Force`). |
| **Stop Windows service** | `StopService` | Stops a service and optionally sets startup to `Disabled` or `Manual`. |
| **Start Windows service** | `StartService` | Sets startup to `Automatic` or `Manual` and starts the service. |
| **Disable scheduled task** | `DisableScheduledTask` | Disables matching scheduled tasks (wildcards supported, e.g., `AdobeAcrobatUpdate*`). |
| **Set environment variable** | `SetEnvironment` | Sets machine/user variables; for list variables (`PATH`, `PSModulePath`, `PATHEXT`), safely appends unexpanded `REG_EXPAND_SZ` entries without clobbering `%SystemRoot%`, then calls `Update-ADTEnvironmentPsProvider` + `Update-ADTDesktop`. |
| **Add firewall rule** | `AddFirewallRule` | Idempotently replaces and creates a Windows Defender Firewall rule (`Inbound` `-LocalPort` or `Outbound` `-RemotePort`, validating ports `1..65535` and requiring `TCP`/`UDP`). |
| **Remove firewall rule** | `RemoveFirewallRule` | Removes rules matching exact `DisplayName` (avoiding `Remove-NetFirewallRule -DisplayName` wildcard accidents). |
| **Install certificate (`.cer`)** | `InstallCertificate` | Imports a `.cer` from `SupportFiles\` into `Cert:\LocalMachine\TrustedPublisher`, `Root`, or `My`. |
| **Install system font (`.ttf`/`.otf`)** | `InstallFont` | Copies font to `%SystemRoot%\Fonts` (falling back to a SHA-256-suffixed filename if locked in use) and registers it in `HKLM:\...\Fonts`. |

### Run & User
| Action | Type | Description |
| --- | --- | --- |
| **Run program** | `RunProgram` | Runs a binary on disk or in `SupportFiles\` via `Start-ADTProcess` (optional `-IgnoreExitCodes '*'`). |
| **PowerShell script** | `RunPowerShell` | Embeds custom PowerShell verbatim (preserving column-0 here-strings `@' ... '@`), with full PSADT v4 session access. |
| **Show message** | `ShowMessage` | Shows `Show-ADTInstallationPrompt` (`-NoWait` or `-NoExitOnTimeout` so unanswered prompts never fail deployments). |
| **Wait** | `Wait` | Pauses `1..3600` seconds via `Start-Sleep`. |

---

## Built-in Script Check (`SecurityAuditor`: `J365-SEC001` – `SEC007`)

Clicking **Check script** in the editor or running `J365.IntunePSApp.exe --audit <script|folder>` checks PowerShell code for patterns that trigger endpoint antivirus (AMSI) blocks or fail silently under `SYSTEM`:

- **`J365-SEC001`:** `Invoke-Expression` / `iex` dynamic execution
- **`J365-SEC002`:** Base64 `-EncodedCommand` obfuscation
- **`J365-SEC003`:** Tampering with Microsoft Defender, Smart App Control, or Code Integrity policies
- **`J365-SEC004`:** Downloading and executing remote code at install time
- **`J365-SEC005`:** Cleartext credentials (`ConvertTo-SecureString -AsPlainText`)
- **`J365-SEC006`:** Writing to `HKCU:` / `HKCU\` under `SYSTEM` outside `Invoke-ADTAllUsersRegistryAction` / `-SID`
- **`J365-SEC007`:** Malware-like `cmd /c ping -n` sleep loops

Since 3.2.0 the check reads the code and not the comments, as PowerShell does: a help text that says *"replaces Invoke-Expression"* is not a finding. A `#` inside a text or in the middle of a word does not start a comment, a comment that nobody closed hides nothing, and the line numbers stay those of the file.

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 5. Detection Rules & Package Mark](Detection-Rules-and-Package-Mark.md) | [Wiki Home](Home.md) | [7. Batch Packaging & Reusable Kits →](Batch-Packaging-and-Kits.md) |
