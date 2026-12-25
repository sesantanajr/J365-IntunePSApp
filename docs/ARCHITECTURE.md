# Architecture

A short tour for people who want to read, change or reuse the code. (Em português: o código e os comentários estão em inglês; este documento resume como as peças se encaixam. Dúvidas podem ser abertas em português nas issues.)

## The idea

J365 IntunePSApp does not deploy anything by itself. It **writes a standard [PSAppDeployToolkit](https://psappdeploytoolkit.com) v4 package** from the answers given in the interface, wraps it in an `.intunewin` file and explains how to register it in Intune:

```
installer (.msi/.exe)  ─┐
application database   ─┼─►  PackageSettings  ─►  PackageBuilder  ─►  Package\  (PSADT template + generated Invoke-AppDeployToolkit.ps1)
answers in the wizard  ─┘        (project.json)                      Intune\   (.intunewin, detection script, instructions, intune-app.json)
```

Everything a package needs is in `PackageSettings`, saved as `project.json` next to the package. A project can be reopened, changed, built again from the interface or with `--build`.

## Projects

| Project | Role |
|---|---|
| `src/IntunePSApp` | The WPF application (.NET 10, single-file, self-contained). |
| `tests/IntunePSApp.Tests` | xUnit tests of the core. |
| `tools/CatalogBuilder` | Console tool run by GitHub Actions to build the application database. |

## `src/IntunePSApp/Core` (no UI code)

| File | Responsibility |
|---|---|
| `Models.cs` | `AppInfo` (product identity), `PackageSettings`, `PackageAction`, `AppConfig`, catalog model. |
| `Infrastructure.cs` | `AppPaths` (portable vs. installed data folder), `Log`, `ConfigStore` (a file held by another program is read when it is free and never replaced with the default settings), `Http`, small helpers (`Names`). |
| `Downloads.cs` | `Http.DownloadAsync`: resumes an interrupted file (`Range` + `If-Range`), computes the SHA-256 while it arrives, respects `Retry-After`, refuses a web page where a file was expected. `FileSwap` puts a complete file in the place of the one in use. |
| `DiskSpace.cs` | The free space of a disk or of a network share, asked before a download. |
| `VersionUtil.cs` | The order of versions, one set of rules for the application, the generated scripts, `Publish-ToIntune.ps1` and the builder of the database ([below](#one-order-of-versions-32)). |
| `CommandLine.cs` | The commands, the options each one takes, their values, and what is wrong with a call. |
| `ProtectedTargets.cs` | What no package may delete: a drive, Windows, Program Files, the profiles, `HKLM\SOFTWARE`. |
| `RecoveryDraft.cs` | The open package, kept aside while it has changes that exist nowhere else. |
| `LongWork.cs` | Work that must not be cut in the middle: keeps the computer awake and says what a sign-out would stop. |
| `CatalogService.cs` | Loads, updates and searches the database; picks the best installer; maps winget metadata (including `NestedInstallerType` and `SilentWithProgress`) to silent switches. |
| `InstallerAnalyzer.cs` | Reads an installer: deep MSI properties/scope/layout, EXE technology (Inno, NSIS + Electron `/allusers`/`/currentuser`, WiX Burn, InstallShield MSI vs InstallScript, BitRock, Qt, Install4j, Velopack, Squirrel, 7-Zip SFX header), signature, database match, and `--analyze` JSON output. |
| `ActionCatalog.cs` | The 23 ready-made actions: definition (fields), validation and the PSADT/PowerShell code each one generates. |
| `ScriptGenerator.cs` | Generates `Invoke-AppDeployToolkit.ps1` from the toolkit template (including `.mst` transform resolution, hidden MSI and Electron scope-aware uninstallation), patches `config.psd1` / `strings.psd1`, writes the pure-ASCII detection script (with blank `DisplayVersion` rescue) and the requirement script of a package that only updates. |
| `PackageBuilder.cs` | Orchestrates a build, validates settings, knows the package layout, loads/migrates projects. |
| `PackageUpdater.cs` | The new version of packages already made: plans which ones have one, builds each from the project of the earlier package, and skips the ones a person must look at ([below](#updating-the-packages-already-made-32)). |
| `IntuneWinBuilder.cs` | Creates and validates `.intunewin` (Microsoft's tool, or the built-in implementation of the same format). |
| `SummaryWriter.cs` | The Intune instructions (HTML and text). |
| `ToolsService.cs` | Downloads and validates PSAppDeployToolkit and IntuneWinAppUtil; `PowerShellValidator` parses generated scripts with Windows PowerShell 5.1. |
| `SetupService.cs` | First-run dependency setup and the update checks. |
| `IntuneConnection.cs` | Entra ID sign-in (authorization code + PKCE on a loopback port), the session kept with DPAPI, the automatic app registration (application, enterprise application, admin consent) with its steps, the connection code and the Graph calls of publishing (test, earlier versions of an app). |
| `ConnectScripts.cs` | The Azure CLI commands (Bash and PowerShell) that create the same registration from Azure Cloud Shell. |
| `AppUpdater.cs` | Updates the application while it is open: reads the latest GitHub release, downloads the zip, checks it against `SHA256SUMS.txt`, puts the new executable in place of the running one and restarts. |
| `InstallService.cs` | Optional per-user installation (also over an installed copy that is open), shortcuts, uninstall. |
| `Integrations.cs` | Windows Sandbox: state of the Windows feature (ready, open, turned off, not in this edition), enabling it with DISM, the `.wsb` configuration and the result of the test. Launcher of the publishing script. |
| `Native.cs`, `ImageTools.cs` | P/Invoke (`MsiReader.Inspect` walking `Directory`/`Component`/`File`/`Shortcut` tables, `WinVerifyTrust`, icons) and image work: the icon of an installer, of the program an `.msi` installs (read from its cabinet with `expand.exe`) or of the copy installed on the computer. Generic setup icons (Inno Setup, WiX Burn, NSIS stock icons; `Resources/GenericSetupIcons.txt`) are recognised by a 16x16 thumbnail and never used. |
| `BatchPackager.cs` | Batch packaging of several applications of the database with shared settings, N+1 background installer prefetching, CSV export and `.j365batch.json` deployment kits. |
| `IntuneAppStatus.cs` | The install status of a published app (2.8, expanded in 3.0.7): the app, its assignments (with saved Entra group labels) and supersedence, and the device install report, read page by page from the report functions of Intune (`@odata.nextLink` included), or exported (`DeviceInstallStatusByApp`) when no function answers, with interactive filtering and CSV export. |
| `SecurityAuditor.cs` | Script check: rules J365-SEC001 to SEC007 over PowerShell text (the code of a *PowerShell script* action, a generated script, `--audit`) for what antivirus engines treat as malicious (`Invoke-Expression`, encoded commands, changes to Defender or App Control, downloads run as code), what fails under SYSTEM (`HKCU` outside `Invoke-ADTAllUsersRegistryAction`) and passwords in clear text. The text is only read, never run, and comments and here-strings are told apart from code the way the tokenizer of PowerShell does. |
| `PackageSigner.cs` | Signing of the package scripts: lists the code-signing certificates of the Windows store, creates a self-signed one (RSA 3072, non-exportable CNG key), exports the `.cer` with a guide for Intune, and signs every script that runs on the devices (deployment, detection, requirement, per-user cleanup) before the `.intunewin` is created (`Set-AuthenticodeSignature` of Windows PowerShell, SHA-256, with a timestamp; a signature that got none is told, with the day it stops counting). |
| `ArchiveHelper.cs` | `.zip` and `.7z` extraction (SharpCompress; a solid `.7z` such as the templates of PSAppDeployToolkit 4.2 in one pass) that rejects entries escaping the destination; with 7-Zip installed on the computer, the program inside NSIS, 7z, Squirrel or Burn installers, for its icon. |

## How a package is generated

1. `PackageBuilder.Validate` checks the settings (the same result is shown on the review step).
2. The official PSADT template is copied to `Package\`; the installer goes to `Files\`, extra files to `SupportFiles\`.
3. `ScriptGenerator.DeployScript` keeps the header and the tail of the template's `Invoke-AppDeployToolkit.ps1` and replaces the middle (`$adtSession` and the Install / Uninstall / Repair functions) with generated code. Every user value is written as a single-quoted PowerShell literal (`ScriptGenerator.Lit`).
4. Actions are rendered by `ActionCatalog.Generate` in their phase (before/after install or uninstall).
5. The script is parsed by Windows PowerShell 5.1. A syntax error stops the build.
6. Branding is applied (`config.psd1`, `strings.psd1`, `Assets`), the detection script (and the requirement script of a package that only updates) is written in pure ASCII and parsed. The scripts are signed when the package asks for it.
7. `IntuneWinBuilder` creates the `.intunewin` and immediately validates it (HMAC, decryption, SHA256).
8. Instructions, `intune-app.json`, `Publish-ToIntune.ps1` and `Sandbox-Test.ps1` are written; `project.json` is saved last, so an incomplete folder is never listed as a package. A failed build removes its folder.

## Detection and the package mark

Intune runs the detection rule **before** a Win32 app: when it already says "installed", the package never runs. A rule that only looks at the program name and version also matches a copy installed some other way (by hand, by another tool), so on those devices nothing was removed or installed. Since 2.2 the generated package writes a mark when it finishes:

```
HKLM\SOFTWARE\J365\IntunePSApp\Apps\<application>     (HKCU for packages installed per user; 64-bit view)
    Version, Name, Vendor, PackageVersion, InstalledUtc, Generator
```

The detection script first applies the rule (name/version, product code or file) and then requires the mark. Since 2.4 a mark of any version counts: the version is checked on the installed application, which may have updated itself since an older package wrote the mark (requiring the version of the mark made Intune downgrade such applications). A copy without the mark is reported as not installed (the script writes `Not detected: ...` and exits 1), so Intune runs the package, which removes an older copy and installs its own version (a newer or, since 2.7, the same version of the same product is kept and only marked, see below). The mark is written at the end of *Post-Install* (a failed step leaves none) and of *Repair*, and removed after the uninstallation. Every package of an application writes the same key (`Apps\<database id or name>`), so a device where an earlier package installed the application counts as installed and a new package never runs there. Since 3.0.3 *Reinstall also where the app is already installed* (`PackageSettings.ForceReinstall`) writes the round it started (`ReinstallRound`, UTC) in the mark and the detection asks for it (`$RequiredRound`): Intune runs the package once on every device, which removes the installed versions as chosen and installs again; packages generated again with the same round do not reinstall again. The batch uses one round for all its packages (`--reinstall` on the command line). It can be turned off per package (*Require the mark of this package*).

Two guards around it (2.4): at the start of *Pre-Install*, a version newer than the package already installed is kept (the package writes its mark and returns; `PackageSettings.KeepNewerVersion`, the choice *Remove older versions and the same one; keep a newer version*); after the uninstallation, anything still registered with the name makes the deployment fail and keeps the mark, so Intune never shows "uninstalled" for a program that is still there.

Since 3.0 a newer version is the only copy a package keeps. Since 3.0.1 one choice, *Versions already installed on the device* (`ExistingVersions` in `Core/Models.cs`, for the package, the company defaults, the batch and `--existing` of the command line), sets `RemovePreviousVersions` and `KeepNewerVersion` together, so projects keep their format: *Remove any installed version* (`RemoveAll`, not even a newer copy is kept: the script has no `Test-J365NewerVersion`), *Remove older versions and the same one; keep a newer version* (`KeepNewer`, the default) and *Do not remove* (`InstallOver`). Shared components (Edge, WebView2, the Visual C++ and .NET runtimes, `neverRemove` in `catalog/curated.json`) are never removed; an application the database advises not to remove (`removePrevious: false`) is removed only with `RemoveAll`, and the analysis says so. 2.7 also kept the same version installed some other way (`KeepSameVersion`); that option is gone, so every device ends with the copy the package installs. The removal is written once, as functions at the top of the generated script (`ScriptGenerator.RemovalHelpers`), and used by the installation and by the uninstallation: `Get-J365InstalledCopies` (the programs with the name, MSI and EXE, plus the MSI with the product code of the package), `Remove-J365InstalledCopy` (an MSI by its product code; an .exe with the switches of the package, or the silent command it registered, or the switches of its setup technology: Inno Setup by its key `…_is1`, NSIS by the manifest of the uninstaller; an .exe nobody knows how to silence is not started, because as SYSTEM its window would wait forever) and `Wait-J365CopiesRemoved` (what is still installed, after up to 30 seconds for uninstallers that finish in the background). Before the installation, a copy that is still there stops the deployment with an error that names it (`PackageSettings.InstallIfRemovalFails` false, the default) or is logged and installed over (true). `Release30Tests` runs these functions in Windows PowerShell 5.1 against stand-ins of the toolkit.

Exit codes (3.0.6). PSAppDeployToolkit keeps 60000-68999 for itself and ends any unhandled error with 60001 (which does not replace the exit code a failed process already set); it recommends 69000-69999 for a deployment script. A copy still installed after the removal ends the installation with `ScriptGenerator.ExitRemovalFailed` (69001), and one left by the uninstallation with `ExitUninstallLeftCopy` (69002), through `Exit-J365Deployment` (logged, then `Close-ADTSession -ExitCode`). An `.exe` setup runs with `-WaitForMsiExec` (the toolkit waits for the `Global\_MSIExecute` mutex and ends with 1618 when it stays busy; `Uninstall-ADTApplication` already did so for uninstallers), and when it fails while Windows Installer is busy or another copy of the setup runs (`Test-J365InstallerBusy`) the deployment ends with 1618, which the default return codes of Intune retry. The notes of the app carry `J365 package mark: <mark path>` (`ScriptGenerator.MarkNote`): the publishing dialog (`IntuneConnection.FindRelatedAppsAsync`) and `Publish-ToIntune.ps1` (`Find-AppsWithMark`, when no app has the name) find by it an app of the same product under another name.

### Packages that only update (3.2)

`PackageSettings.UpdateOnly` adds `Requirement_<App>_<Version>.ps1`, a requirement rule of Intune: `ScriptGenerator.RequirementScript` answers `Installed` when any version of the application is found, by the names of the removal and of the detection, the product code, the upgrade family of the MSI or the file. Intune runs it before anything else and shows *Not applicable* where it answers `NotInstalled`. It is refused when nothing tells the installed versions apart, and in a batch when the name also matches other applications of the database.

The earlier version is removed before the new one is installed, so an installer that fails in between leaves the device without the application, and the rule alone would then answer `NotInstalled` for good. The package therefore writes a note when it starts (`ScriptGenerator.PendingRoot`, one value per application in the hive of the mark) and removes it when the installation ends well, when it stops with a version still installed (`Clear-J365UpdateNote` looks for what the rule looks for) or when the application is uninstalled: while the note is there the rule answers `Installed`, and Intune tries the update again. The note repeats the time of the package mark, so it says nothing once a package that does not know it, of an earlier version, gives the mark another time or takes it away: an application that package uninstalled does not come back. One case is left on purpose: an update cut short before it removed anything (the computer was turned off, or Intune stopped waiting) keeps its note, because nothing tells it from one that had already removed the earlier version. Somebody who uninstalls the application by hand before the next attempt gets it once more; the opposite choice would leave devices without it.

### One order of versions (3.2)

Every comparison of versions uses `VersionUtil.Key`: a text that sorts as the version does (eight numbers of eighteen digits, then a preview, the release or a patch of it). The numbers decide first; the name of an architecture or of an edition says nothing (`1.2.3 (64-bit)` is 1.2.3); a preview comes before the release; a service pack, a patch letter or a build comes after it. `ScriptGenerator.VersionKeyFunction` writes the same rules in PowerShell with the same regular expressions, `Publish-ToIntune.ps1` carries that function and `tools/CatalogBuilder` compiles `VersionUtil.cs`. The tests run the two languages against the same list of versions.

## Updating the packages already made (3.2)

`PackageUpdater.Plan` takes the packages of the output folder (`PackageHistory`) that have a newer version in the database, and `BatchPackager.RunAsync` runs them like any batch. Each new package starts from the `project.json` of the earlier one, so only the installer, the version and what follows from them (hash, product code, companion files, names that carry the version) change. `PickInstaller` asks for the architecture, the format and the scope of the earlier package; a version that only exists as another format, for another kind of user or with a name the detection would not find is skipped with the reason. With the publication on, the app is the one written in the `publish-result.json` of the earlier package, by its ID and only in the tenant where it was published: `IntuneConnection.IsHere` compares the ID of the tenant (`tenantGuid`) and, in results of earlier versions, the domain; a package of another tenant, or of one that is not known, is generated and not published. *My packages > Update all* and `--update-packages` are two faces of the same class.

A new package that was not published yet would forget which app it updates. `IntunePublisher.KeepOrigin` writes it in the package before the publication (`Intune\publish-origin.json`: the result of the earlier package, and whether this one was to be published). `PackageHistoryItem.Origin` reads its own result first and then this one, and a package that an update left out of Intune (`AwaitsPublication`: the publication failed, was refused or was cancelled) is published by the next run that publishes (`PackageUpdater.Pending`), without generating it again.

## Silent or with notification

A package is installed one of two ways (`DeployModes`, 3.0): *With notification* (`Notify`) or *Silent*. PSAppDeployToolkit 4.1 resolves `-DeployMode Auto` at the start of the session: silent with nobody signed in, during OOBE/ESP, and also when `AppProcessesToClose` lists applications and none of them is running. That last rule made the branded dialogs disappear for most deployments, so a package that notifies writes `NoProcessDetection = $true` in `$adtSession` (passed to `Open-ADTSession`) and needs no switch on the command line: its dialogs are shown whenever a user is signed in. *Silent* goes on the command line (`-DeployMode Silent`), leaves out what it never shows (countdown, messages, restart prompt) and hides the toasts of Intune. Nothing is deferred in either: the welcome dialog only warns that an open application is about to be closed. The four modes of 2.x (`Auto`, `WhenNeeded`, `Interactive`, `Silent`) are read through `DeployModes.Normalize`: everything that is not `Silent` notifies.

## Batch packaging (2.6)

`Core/BatchPackager.cs` packages several applications of the database with the same `BatchOptions` (company, owner, silent or with notification). `Plan` picks the installer the editor would choose (`CatalogService.PickInstaller`); `RunAsync` handles one application after the other: download and SHA256 check, `InstallerAnalyzer.Analyze`, `CatalogService.Apply`, company defaults (`AppConfig.NewPackage`) plus the batch options, `PackageBuilder.Validate`, then `PackageBuilder.BuildAsync` (the same build gate as the editor). `Blockers` skips what needs a person: validation errors, an `.exe` without silent switches, and a program name that also matches other applications of the database. With `BatchOptions.Publish`, each package is published right after its build the way the editor publishes inside the application (`IntunePublisher.LaunchInApp`, the session or the certificate of this computer, `-Force` with the chosen `IfExists` and assignment); a failed publication is retried alone. `PublishTexts` (Core) turns the lines and the result of the script into texts for the editor and the batch. `Views/BatchWindow` shows each `BatchItem`; the catalog keeps the ticked applications (`CatalogApp.IsQueued`) and opens a skipped one in the editor. `--batch` (with `--publish`) runs the same from the command line, and `--snapshot` renders the window with sample items so the interface checks of the build cover it.

## Applications of the Microsoft Store (2.6)

The database is built from winget-pkgs, which does not contain the msstore source of winget. `Core/StoreApps.cs` searches the Store live with the same public service winget uses (`storeedgefd.dsx.mp.microsoft.com/v9.0`: `manifestSearch` by keyword, or exactly by product id; `packageManifests/{id}` for scopes and links) and the catalog of the Store (`displaycatalog.mp.microsoft.com`) for the localized description and the official logo. Results are `CatalogApp` objects with `IsStore` (one object per product id). They are not packaged: `StorePublisher` creates a `winGetApp` ("Microsoft Store app (new)") with Graph, using the session or the certificate of the connection (`packageIdentifier`, `installExperience.runAsAccount`: system for UWP/MSIX apps, user for a Win32 app of the Store that only installs per user; the logo as `largeIcon`), keeps or refreshes an app of the same product id, waits until Intune has read it from the Store and assigns it with `winGetAppAssignmentSettings` (the toasts of the batch). The catalog appends Store results after the database; the batch publishes them (`--batch <product id> --publish` on the command line).

## Intune notifications and restarts

`PackageBuilder.IntuneNotifications` gives the toasts of the assignment: `hideAll` for a silent package and `showAll` for one that notifies (since 3.0 the type of installation decides; there is no separate choice). `PackageBuilder.RestartBehavior` is `suppress` for a silent package and `basedOnReturnCode` otherwise. Both go to `intune-app.json` (`notifications`, `restartBehavior`), which `Publish-ToIntune.ps1` reads when it creates the app and its assignment.

## Supersedence and the install status (2.8)

`Publish-ToIntune.ps1 -IfExists Supersede` creates the new version as a new app and, once its content is active and before its assignment, posts its relationships (`updateRelationships` with one `mobileAppSupersedence`: the earlier app, `update` or `replace`), as the Intune admin center does. The earlier app is the one given with `-AppId` (the application passes the version chosen in the publishing dialog) or the newest app of the same name by version. A refused link does not undo the publication: `publish-result.json` records it (`supersedence`), with the superseded app and the type; the application reads it into `PublishResult`.

Which app is the same one (3.2). `Test-SameTarget`, and its twin `RelatedApp.IsFor` for the publication window, leave out an app for other devices (ARM64 beside x64) or for another kind of user (each user beside the whole computer): it is named and left as it is, and never overwritten nor superseded by itself. An app given with `-AppId` is not filtered.

What an update keeps (3.2). The script compares the app with what the last publication from this computer asked for (`Get-LastSent`: the results and `intune-app.json` of this package, of the one it came from and of the ones beside it). A text that is different was written by a person in the admin center and stays, as do the lines added to the notes, the minimum Windows, the restart behavior, a longer installation time, ARM64 added to the devices, the return codes, the requirement rules and the disk space; each one is named in the output. What the package itself changed goes to the app.

The result is written as soon as it is true: `publish-result.json` says `published` right after the content is active, with `finishing` while the supersedence and the assignment are still to be made, so a window closed in the middle leaves the ID of the app. `unsure` (`created` or `updated`) says that the connection fell before Intune answered. After a cancel the application gives the script 90 seconds to stop, and up to 20 minutes when the result says `finishing`. `IntuneAppStatus` reads the status of a published app for the status window (`Views/AppStatusWindow.cs`), with the same permission; the report functions of Intune are not documented and were renamed once, so it tries them newest first and falls back to the documented export job.

## The assignment of a publication (3.2)

`IAssignmentDetails` holds the start, the deadline, the clock, the filter and the automatic update; `PublishOptions` (one publication) and `BatchOptions` (a batch, a kit, the command line) implement it next to the intent, the target and the excluded group. `Views/AssignmentFields.cs` draws them in both windows, and `IntunePublisher.CheckAssignment` answers for all of them. They become `installTimeSettings`, `deviceAndAppManagementAssignmentFilterId` / `...FilterType` and `autoUpdateSettings` of Microsoft Graph. What the type of the app does not have (a start time in a Store app) stops that app instead of being dropped.

## The command line (3.2)

`CommandLine` knows the options of each command. `Normalize` accepts the names of earlier documents and `--option=value`, and joins a list that PowerShell split at the commas. An option that does not exist, that the command does not use, that has no value, that is given twice or that would have no effect (`--filter-mode` without a filter, `--supersedence` without *Supersede*) ends the call with exit code 2 and, for a misspelled name, the closest one; so does a command written wrong, which used to open the window. Nothing is ignored in silence, and a kit follows the same rule for its fields (`BatchPackager.LoadManifest`; a name that starts with `$`, `_` or `/` is a note). A test reads every command line of the documents against this list.

The exit code of a batch and of an update of packages is `1` when something that was asked for did not happen (`BatchPackager.ExitCode`), and `10` when `--check` found something to do.

## The work of the window (3.2)

- `RecoveryDraft` writes the open package to `recovery\` in the data folder every 20 seconds while it has changes that exist nowhere else, one file per session, and the next start offers it (opening the project itself offers its own draft). The draft knows when its project was last saved: when the project is newer, the question says so and the draft opens without a place to save, so `Ctrl+S` cannot put the older one over it.
- `LongWork` marks a build, a batch, a publication, a download or the deletion of a package: the computer does not go to sleep by itself, Windows shows what a sign-out would stop, and closing the window asks.
- `SingleInstance` hands the file of a second start (a project, a kit, an installer) over to the window that is open.
- Whatever may live on a server (packages, kits, checks, the summary, the logo) is read outside the thread of the window, and the longer readings can be cancelled.
- `Views/AccessibleNames.cs` names every control and every row of a list for screen readers from the texts on the screen, by a binding, so a new control or list needs nothing special and the name follows what is shown and the language. The style `Hint` marks an explanation and the style `Initials` a drawing: neither is a name.

## Updating the application

`AppUpdater.GetLatestAsync` finds the latest release in three places, in turn: the `SHA256SUMS.txt` of the latest release (`github.com/<AppInfo.GitHubRepo>/releases/latest/download/SHA256SUMS.txt`, which names `J365-IntunePSApp-<version>-win-x64.zip`), the API (`api.github.com/repos/<repo>/releases/latest`) and the page of the latest release (it redirects to `…/releases/tag/v<version>`). The first one is not the API, so it is not subject to the 60 unauthenticated requests an hour per public address that a company network shares (copies up to 2.6.0 asked only the API and reported "up to date" whenever that limit was reached). `J365_UPDATE_API` points to a mirror that answers alone. Every check is logged with its source; a check that read nothing is shown as a failure, never as "up to date". The update takes `J365-IntunePSApp-<version>-win-x64.zip` and `SHA256SUMS.txt` of that release, downloads the zip with progress and checks its SHA256, extracts `J365.IntunePSApp.exe` next to the running one (`….exe.new`) and checks its version. A running executable cannot be overwritten but can be renamed: the current file becomes `….exe.old`, the new one takes its name, the application restarts with `--updated <previous version>` and the new process removes the `.old` file. On failure the original stays in place. The documents that come beside the executable (`AppUpdater.CompanionFiles`) are embedded in it too: a file is refreshed only when it is byte for byte the one of the running version, so a `README` or a policy of the company stays (3.2). The same rename lets the portable copy update an installed copy that is open. `--update [--check]` does the same from the command line.

## The Windows Sandbox test

`SandboxService.Prepare` writes the current `Sandbox-Test.ps1` and a `.wsb` file with two mapped folders: the package, read-only, at `C:\J365Package`, and `Sandbox\Results`, writable, at `C:\J365Results`. At logon the script:

1. turns off QuickEdit in its console (a click would otherwise pause it); Smart App Control stays as the sandbox starts it (3.0.8 stopped changing `CI\Policy` and calling `CiTool.exe`, which antivirus engines flag), so an installer, an MSI above all, may take a few minutes there;
2. copies the package to `C:\J365Test`, runs the detection script, then the install command line of `intune-app.json`, waiting for that process only, with a time limit, while showing the elapsed time and the last entry of the PSAppDeployToolkit log;
3. runs the detection script again and writes `result.json` and the logs to `C:\J365Results`.

The editor polls `Sandbox\Results\result.json` and shows each step (install, uninstall) on the result card. `SandboxService.State` decides what *Test in Sandbox* does before that: start, ask to close the open sandbox, offer to enable the Windows feature (`dism /Online /Enable-Feature /FeatureName:Containers-DisposableClientVM /All`, elevated), or explain that the edition has no sandbox.

## Themes and look

`App.xaml` merges, in this order, the WPF Fluent control styles (`Fluent.Light.xaml` or `Fluent.Dark.xaml`), the colors of the theme (`Themes/Light.xaml` or `Themes/Dark.xaml`, the same keys in both) and `Styles.xaml`. Every color is referenced with `DynamicResource`, and colors set in code use `SetResourceReference`, so `Views/ThemeManager.cs` swaps the first two dictionaries and every open page follows at once. The theme dictionaries also give the Fluent controls the brand accent (`SystemAccentColor*`, `AccentFillColor*`) instead of the Windows accent color. *System* follows `AppsUseLightTheme` and listens to Windows changes. Dialog windows (`DialogWindow`) draw their title bar in the theme (`DialogWindowStyle`); `ThemeManager.ApplyWindowFrame` asks Windows 11 for rounded corners and a dark frame. `--theme light|dark` forces a theme for the screenshots.

## The connection window

`Views/ConnectWindow.xaml` drives the three ways to connect (automatic setup, connection code or IDs, Azure Cloud Shell). `IntuneConnection.CreateRegistrationAsync` reports each `SetupStep`; the window adds the activation wait, the user sign-in and a read of one Intune app, and maps the failure (`AuthException.Code`, for example `cancel` for `access_denied` + `error_subcode=cancel`, or `insufficient_privileges` for HTTP 403 of Graph) to its likely causes and actions. `Core/ConnectScripts.cs` holds the Azure CLI commands of the Cloud Shell way; both they and *Copy connection code* produce `J365-CONNECT tenant=... client=...`, read by `IntuneConnection.TryParseConnectionCode`. `--snapshot` also draws the pages of this window with sample content.

## Responsive layout

The window never opens larger than the work area and remembers its size. `MainWindow.ApplyResponsiveLayout` switches the sidebar to icons only under 1180 px of width and hides its database card under 760 px of height; `HomeView` and `EditorView` have their own thresholds (indicator columns, stacked cards, dialog preview). `--snapshot <folder> --snapshot-size 900x580` renders every page at a given window size to check them.

## The `.intunewin` format

```
IntuneWinPackage/Contents/IntunePackage.intunewin   [HMAC-SHA256 (32 bytes)][IV (16 bytes)][AES-256-CBC(zip of the package folder)]
IntuneWinPackage/Metadata/Detection.xml             encryption key, MAC key, IV, MAC, SHA256 of the unencrypted zip, setup file
```

The outer file is a zip stored without compression. The HMAC covers IV + ciphertext.

### Progress

A build is one bar (`BuildProgress`): each step weighs the seconds it should take and says how far it is. The `.intunewin` step follows the real work of the tool that makes it. IntuneWinAppUtil.exe 1.8.7 draws its own bar only in a console window; with the output redirected it prints one line as each of its six passes over the package begins: the content compressed into a zip (Fastest), the zip encrypted into a second file, the HMAC of that file, the SHA256 of the zip (both managed code of .NET Framework), the encrypted file copied over the zip, and the package folder stored in the `.intunewin` through System.IO.Packaging, which writes the content to a buffer before the file. `IwauProgress` (in `IntuneWinBuilder.cs`) turns those lines into passes, measures each pass by the bytes the process has read since its line (`GetProcessIoCounters`: the two hashes only read, so the files alone would leave the bar still for about 40% of the time) and gives each pass its share of the time; without the counters it measures the files the tool writes, and a version whose lines it does not recognise is followed by what it writes (about three times the content). The built-in packager weighs its three passes (zip, encryption, outer file) by their cost: a byte to compress (Optimal) about ten times a byte stored as it is, so an installer stored as it is makes each pass about a third (`NativeShares`). It deletes the zip as soon as it is encrypted. In the batch window each item shows the percentage of the step it is in (download, build, upload) and the time left at the pace so far (`BatchItem.Estimate`).

### Disk space (3.2)

A package needs room for a copy of its content, for two compressed copies in the temporary folder (the zip and its encryption) and then for the `.intunewin`. `PackageBuilder.RequireSpace` compares that with the free space before anything is copied. `DiskSpace.RequireForPackage` counts only what no packager makes much smaller (`IntuneWinBuilder.DenseBytes`: installers and archives over 8 MB), and a compressed copy for nine tenths of it, so a package that would fit is only refused when its installer is one of the few that get much smaller and the disk is almost full; when both folders report the same free space, they are on one disk and the needs add up.

## Application database

`tools/CatalogBuilder` streams the `microsoft/winget-pkgs` tarball (nothing is cloned), keeps the four newest versions of each package and writes the newest one in a compact JSON (short keys, see the classes at the end of `Program.cs`) merged with `catalog/curated.json`. The result is published to the `catalog` release. The application first reads `catalog-meta.json` and downloads the database only when `generated` is newer than its local copy.

Since 3.0.5 the builder also asks every installer link the application can package whether it still gives the file (`LinkChecker.cs`: HEAD, then a GET of one byte; a few requests per host). Only 404, 410 or a host name that no longer resolves counts against a link; a refusal (403, 429), a server error or a timeout says nothing about the file. A gone link is written on its installer (`"g": "404"`); when every link of the newest version is gone, the newest of the three earlier versions whose link works takes its place (`"fb"`: the version it replaces). With more than 15% of the links gone the run is suspect and nothing is marked. `catalog-meta.json` reports the counts (`links`). The application does not offer an installer whose link is gone: *Supported only* hides the application, the batch skips it with the reason, and a link that dies between two checks fails at once (404 and 410 are not retried) with the vendor's page offered. In November 2026, 334 of 16,723 links were gone: 16 packages fell back to an earlier version and 275 had no working link (Autodesk DWG TrueView 2027 among them).

Every copy of the application takes a new database within a day, so `catalog.yml` refuses to publish one with fewer than 5,000 applications or more than 10% smaller than the one in use (*Run workflow* with `allow_smaller` accepts it). The count comes from the `catalog` release. Since 3.2.0 a failure to read it refuses the publication too, after three attempts, while a file that an interrupted upload left out of the release is told apart from a failure of the network and repaired by the next run.

## Localization

- Texts live in `Resources/Strings.en.json` and `Strings.pt-BR.json` (flat key/value, embedded in the executable).
- XAML uses `{l:T Key}`: a binding to `Loc.Instance[Key]`, so the interface changes language without restarting.
- Code uses `T("Key", args)`. Texts built in code are refreshed through `ILocalized.OnLanguageChanged`.
- Values saved in projects are language-neutral codes; labels are resolved when shown.
- Dynamic keys follow conventions: `Act_<Type>`, `ActD_<Type>`, `ActF_<Type>_<Field>`, `ActO_<Type>_<Field>_<Option>`, `Phase_<Phase>`, `Setup_Item_<key>`.
- Tests fail when a key is missing in a language, when placeholders differ, or when the code uses an undefined key.

## Data folder

| Mode | Data folder |
|---|---|
| Portable (default) | `IntunePSApp-Data` next to the executable |
| Installed per user, or read-only folder | `%LOCALAPPDATA%\J365\IntunePSApp` |
| `J365_INTUNEPSAPP_DATA` set | That folder (used by tests and automation) |

It holds `config.json`, `catalog\`, `tools\` (PSADT templates, IntuneWinAppUtil), `downloads\`, `branding\`, `recovery\`, `logs\` and, in portable mode, `Packages\`.

## Project consistency (since 2.5.1)

`Core/PackageRevision.cs` fingerprints normalized package settings, excluding the output location, and persists `build-revision.json` for new builds. The editor distinguishes saved state from built state; changing settings blocks publish/test actions until rebuilding. Corrupt or mismatched revision records prevent reopening an old result. Legacy packages without a record remain readable. `PackageDirectory` reserves output paths across processes; a process-wide semaphore protects the shared build log and tool state. See the [quality review](QUALITY.md).
