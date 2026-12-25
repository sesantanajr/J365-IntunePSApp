<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Linha-de-Comando-e-Automacao.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 10: CLI & CI/CD Automation**

# 10. CLI & CI/CD Automation

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/packages.png" alt="Package library and reusable projects" width="100%"></p>

> [!TIP]
> **Inspect Before Packaging in Pipelines:** Run `J365.IntunePSApp.exe --analyze <installer>` in PowerShell (`ConvertFrom-Json`) to inspect silent switches, MSI scope, `ProductCode`, processes to close, and detection metadata without opening a window.

---

`J365.IntunePSApp.exe` includes a full headless CLI for scripting, scheduled tasks, and CI/CD pipelines (GitHub Actions, Azure DevOps, GitLab CI).

## Three Rules Before Anything Else

1. **End the line with `| Out-Host`.** PowerShell does not wait for a program that has a window. The pipe makes it wait, and only then is `$LASTEXITCODE` that of the application:

   ```powershell
   J365.IntunePSApp.exe --audit "C:\Packages" | Out-Host
   if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
   ```
2. **What is not right stops the command before it starts** *(3.2.0)*, with exit code `2` and a message that suggests the right spelling. Before, it was ignored, and a misspelled `--assign-to` could reach everyone:
   - a command or an option that does not exist (`--bacth` → *Did you mean --batch?*), one the command does not use, or one without its value;
   - the same option twice: only one of them would count;
   - an option without effect: `--filter-mode` without a filter, `--supersedence` without `--if-exists Supersede`, an option of the publication without `--publish`, a group without `--assign`;
   - settings (`config.json`) that cannot be read, in `--build`, `--batch`, `--update-packages` and `--status`: with the default ones, the packages would be looked for in another folder and the answer would be "nothing to update".
3. **The exit code says whether everything was done.** `0`: everything that was asked for. `1`: something was not, and its line says why. `2`: nothing was started. The exceptions are in each command, below.

The names of earlier documents are accepted: `--output` (now `--out`), `--reinstall-mark` (`--reinstall`) and `--remove-previous any|older|none` (`--existing RemoveAll|KeepNewer|InstallOver`).

---

## CLI Command Reference

### 1. Inspect an Installer (`--analyze`) — *New in 3.0.10*
Analyses an `.msi` or `.exe` installer, applies catalog/curated rules, runs pre-build validation, and outputs structured JSON:

```powershell
J365.IntunePSApp.exe --analyze "C:\Installers\postgresql-17.2-windows-x64.exe" --out "C:\Temp\analysis.json"
```

Returns JSON containing `sha256`, `type`, `technology`, `architecture`, `signedBy`, `appName`, `appVersion`, `productCode`, `catalogMatch`, `installBehavior`, `installArgs`, `installCommand`, `uninstallCommand`, `uninstallPattern`, `uninstallExeArgs`, `processesToClose`, `detectionMethod`, `detectionFilePath`, `packageMark`, `notes`, `warnings`, and `errors`. Since **3.1.0** it also returns `technologyConfidence`, `technologyEvidence`, `engineVersion`, `msiMajorUpgrade`, `companionFiles`, `launchConditions`, `perUserCopies`, `removesUpgradeFamily`, `detectsUpgradeFamily` and `setupLog` (whether the installation asks the setup for a log of its own). Exit code: `0` when valid, `1` if validation errors exist, `2` on invalid path.

### 2. Build a Single Package (`--build`)
Builds a `project.json` or raw `.msi`/`.exe` installer without opening the GUI:

```powershell
J365.IntunePSApp.exe --build "C:\Installers\7z2600-x64.msi" --mode Silent --company "Contoso" --existing KeepNewer --out "C:\Packages"
```

Flags:
- `--mode Silent|Notify`
- `--company "<Name>"`
- `--existing RemoveAll|KeepNewer|InstallOver`
- `--peruser Ignore|ActiveUser|AllUsers` (*3.1.0*: what a `SYSTEM` package does with copies installed for one user; default `ActiveUser`. Also accepted by `--batch` and as `"PerUserCopies"` in a `.j365batch.json` kit)
- `--reinstall` (stamps a new `ReinstallRound`)
- `--update-only` (*3.2.0*: installs only where the application already exists; see [chapter 5](Detection-Rules-and-Package-Mark.md))
- `--install-time <minutes>` (*3.2.0*: time Intune gives the installation, 60 by default and up to 1440)
- `--disk-space <MB>` (*3.2.0*: free disk space a device needs to get the application)
- `--out "<Folder>"`
- `--native` (uses the built-in `.intunewin` packager without `IntuneWinAppUtil.exe`)

### 3. Build & Publish in Batch (`--batch`)
Packages multiple winget/Store IDs or a `.j365batch.json` kit, with optional unattended Intune publishing:

```powershell
J365.IntunePSApp.exe --batch "7zip.7zip,Google.Chrome,Mozilla.Firefox.ESR" `
  --mode Notify --company "Contoso" --existing KeepNewer --out "C:\Packages" `
  --publish --if-exists Supersede --supersedence Update `
  --assign required --group "00000000-0000-0000-0000-000000000000" | Out-Host
```

Or using a saved kit file:
```powershell
J365.IntunePSApp.exe --batch "@Workstation-Kit.j365batch.json" --out "C:\Packages" | Out-Host
```

What is written on the command line wins over the kit. A field of the kit that does not exist stops the command, with the closest name ([chapter 7](Batch-Packaging-and-Kits.md)).

It takes the options of a package (above) and, with `--publish`, those of the publication:

| Option | Values |
| --- | --- |
| `--if-exists` | `Update` (default), `Supersede`, `CreateNew` or `Fail` |
| `--supersedence` | With `Supersede`: `Update` (default) or `Replace` |
| `--assign` | `none` (default), `available`, `required` or `uninstall` |
| `--assign-to` | `AllUsers` (default), `AllDevices` or `Group` |
| `--group` | Object ID of the group; it already means `--assign-to Group` |
| `--exclude-group` *(3.2.0)* | Object ID of the group left out |
| `--available-time`, `--deadline` *(3.2.0)* | `"yyyy-MM-dd HH:mm"`, on the clock of each device |
| `--utc` *(3.2.0)* | The two times are UTC |
| `--filter`, `--filter-mode` *(3.2.0)* | ID of an assignment filter; `include` (default) or `exclude` |
| `--auto-update` *(3.2.0)* | With `available` and `Supersede`: updates by itself who installed the earlier version from the Company Portal |

Exit codes: `0` every package was generated (and published), `1` one of them was not, or was published without the supersedence or the assignment that was asked for (its line says why), `2` a call or a kit that is not right.

### 4. Update the Packages Already Made (`--update-packages`) — *New in 3.2.0*
Generates the new version of the packages of the output folder that have one in the database, each with its own customisations ([chapter 7](Batch-Packaging-and-Kits.md)). It takes `all` or the winget IDs, `--out`, `--native` and the publication options above:

```powershell
J365.IntunePSApp.exe --update-packages "7zip.7zip,Google.Chrome" --out "C:\Packages" --publish --if-exists Update | Out-Host
```

- **Each package goes only to its own tenant.** One that was published in another tenant, or in one that cannot be confirmed, is generated and not published, and its line says so.
- **What was left behind is published next time.** A new version that an earlier run generated and could not publish (the network, a refusal of Intune, a cancel) is published by the next `--publish`, without being generated again.
- **`--check`** only lists what is behind, as JSON (`Id`, `Name`, `Version`, `LatestVersion`, `Architecture`, `Folder`, `Published`, `AwaitsPublication`), and ends with `10` when there is any. With `--publish` the list also has the packages that only wait for the publication.

Exit codes: `0` nothing was left to do, `1` a package was skipped, failed or is not in Intune as asked, `2` a call that is not right. A script for a weekly scheduled task, with the user whose Windows account has the connection to Intune:

```powershell
$app = 'C:\J365\J365.IntunePSApp.exe'
& $app --update-catalog | Out-Host
& $app --update-packages all --publish --if-exists Update | Out-Host
exit $LASTEXITCODE
```

### 5. Follow a Published App (`--status`) — *New in 3.2.0*
What Intune says about an app, as JSON: assignments (with the filter, the start and the deadline, on the clock of each device or in UTC), supersedence, the count of devices, and each failure with what its code means. It takes a package folder, a `project.json` or the ID of the app in Intune:

```powershell
J365.IntunePSApp.exe --status "C:\Packages\7-Zip_26.00" --out "C:\Temp\status.json" | Out-Host
```

Exit codes: `0` read, `1` could not be read, `2` wrong usage, a package never published, or a computer that is not connected.

### 6. Audit PowerShell Scripts (`--audit`)
Runs rules `J365-SEC001` through `J365-SEC007` across a `.ps1` file or package folder (automatically skipping PSAppDeployToolkit's own signed module files):

```powershell
J365.IntunePSApp.exe --audit "C:\Packages\Contoso_App_1.0" --out "C:\Temp\audit.json"
```
Exit code `1` if any `Error`-severity finding matches. Add `--user` for user-context scripts.

As a CI pull-request gate, `| Out-Host` is what makes the step wait: without it, the step would pass before the audit ends.

```powershell
J365.IntunePSApp.exe --audit "C:\Packages" --out "audit.json" | Out-Host
exit $LASTEXITCODE
```

### 7. Search the Catalog (`--catalog-search`)
```powershell
J365.IntunePSApp.exe --catalog-search "PostgreSQL" --out "C:\Temp\results.json"
```

### 8. Test in Windows Sandbox (`--sandbox`)
```powershell
J365.IntunePSApp.exe --sandbox "C:\Packages\7-Zip_26.00"
```
Exit codes: `0` launched, `2` invalid folder, `3` Sandbox unsupported/disabled, `4` Sandbox already running.

### 9. Maintenance & Lifecycle Commands
```powershell
J365.IntunePSApp.exe --setup                         # Download & verify database, PSADT v4, and IntuneWinAppUtil
J365.IntunePSApp.exe --update-catalog --force        # Force refresh catalog.json.gz
J365.IntunePSApp.exe --update --check                # Exit 0 if current, 10 if update available
J365.IntunePSApp.exe --update                        # Self-update executable in place
J365.IntunePSApp.exe --install --quiet               # Install per-user silently
J365.IntunePSApp.exe --uninstall --purge --quiet     # Remove per-user copy + data silently
```

Global options: `--lang en|pt-BR`, `--version`, `--help`.

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 9. Script Signing & App Control](Script-Signing-and-App-Control.md) | [Wiki Home](Home.md) | [11. Architecture & Security Model →](Architecture-and-Security.md) |
