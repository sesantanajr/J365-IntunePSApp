<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Linha-de-Comando-e-Automacao.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 10: CLI & CI/CD Automation**

# 10. CLI & CI/CD Automation

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/packages.png" alt="Package library and reusable .j365 projects" width="100%"></p>

> [!TIP]
> **Inspect Before Packaging in Pipelines:** Run `J365.IntunePSApp.exe --analyze <installer>` in PowerShell (`ConvertFrom-Json`) to inspect silent switches, MSI scope, `ProductCode`, processes to close, and detection metadata without opening a window.

---

`J365.IntunePSApp.exe` includes a full headless CLI for scripting, scheduled tasks, and CI/CD pipelines (GitHub Actions, Azure DevOps, GitLab CI).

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
- `--out "<Folder>"`
- `--native` (uses the built-in `.intunewin` packager without `IntuneWinAppUtil.exe`)

### 3. Build & Publish in Batch (`--batch`)
Packages multiple winget/Store IDs or a `.j365batch.json` kit, with optional unattended Intune publishing:

```powershell
J365.IntunePSApp.exe --batch "7zip.7zip,Google.Chrome,Mozilla.Firefox.ESR" `
  --mode Notify --company "Contoso" --existing KeepNewer --out "C:\Packages" `
  --publish --if-exists Supersede --supersedence Update `
  --assign required --assign-to Group --group "00000000-0000-0000-0000-000000000000"
```

Or using a saved kit file:
```powershell
J365.IntunePSApp.exe --batch "@Workstation-Kit.j365batch.json" --out "C:\Packages"
```

### 4. Audit PowerShell Scripts (`--audit`)
Runs rules `J365-SEC001` through `J365-SEC007` across a `.ps1` file or package folder (automatically skipping PSAppDeployToolkit's own signed module files):

```powershell
J365.IntunePSApp.exe --audit "C:\Packages\Contoso_App_1.0" --out "C:\Temp\audit.json"
```
Exit code `1` if any `Error`-severity finding matches. Add `--user` for user-context scripts.

As a CI pull-request gate, end the line with `| Out-Host`: PowerShell does not wait for a program that has a window, and without the pipe the step would pass before the audit ends.

```powershell
J365.IntunePSApp.exe --audit "C:\Packages" --out "audit.json" | Out-Host
exit $LASTEXITCODE
```

### 5. Search the Catalog (`--catalog-search`)
```powershell
J365.IntunePSApp.exe --catalog-search "PostgreSQL" --out "C:\Temp\results.json"
```

### 6. Test in Windows Sandbox (`--sandbox`)
```powershell
J365.IntunePSApp.exe --sandbox "C:\Packages\7-Zip_26.00"
```
Exit codes: `0` launched, `2` invalid folder, `3` Sandbox unsupported/disabled, `4` Sandbox already running.

### 7. Maintenance & Lifecycle Commands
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
