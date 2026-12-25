# Changelog

All notable changes to J365 IntunePSApp. Versions follow [Semantic Versioning](https://semver.org).

## 3.2.0 - 2026-12-25

The largest update of the application so far. Half of it is about trust: the order of versions, the names of the applications, the downloads, the publication, the command line and the window were checked one by one, and what used to fail in silence now works or says why. The other half is new reach: every package with a newer version is updated at once, an update can go only to the devices that already have the application, and an assignment has a start, a deadline and a filter.

### Added

- **Update every package at once (`PackageUpdater`, `--update-packages`):** *My packages* has an **Update all** button that generates the new version of each package that has one in the database. Each new package starts from the project of the earlier one: messages, actions, branding, switches, detection, uninstall and requirements stay, only the installer and the version change, and the earlier package stays in the folder. A version that is not like the earlier one (another format, only for another kind of user, a name in Windows that the detection would not find) is skipped with the reason and opens in the editor. With the publication on, the app the earlier package became is updated or superseded **by its ID**, whatever it is called in Intune now, and only in the tenant where it was published. An update that was generated and not published (the network, a refusal of Intune, a cancel) remembers the app it belongs to. On the command line, `--update-packages <all|id1,id2,...>` does the same, publishes what an earlier run left out, and `--check` only lists what is behind (JSON, exit code `10`), for a scheduled task.
- **Packages that only update (`UpdateOnly`, `--update-only`):** the package takes a requirement script (`Requirement_<App>_<Version>.ps1`) that answers `Installed` where any version of the application is found (by the names of the removal and of the detection, the product code, the upgrade family of the MSI, or the file). Intune shows *Not applicable* on every other device, so an update can be assigned to all of them. On step 5, in the batch window, in a kit and on the command line; the publication sends the rule, and *Test on this computer* says when this computer would be left out. The old version is removed before the new one is installed, so the package notes that it started: a device that loses the application to an update that fails is tried again, and does not become *Not applicable*. The option is refused when nothing tells the installed versions apart, and in a batch when the name also matches other applications.
- **Time for the installation and free disk space (`--install-time`, `--disk-space`):** 1 to 1440 minutes (Intune gives 60) and the megabytes Intune requires before it downloads, on step 2, in a kit and on the command line. A warning tells when the wait to close the applications would use most of that time.
- **Start, deadline, filter and automatic update of an assignment:** date and time read on the clock of each device or as UTC (`--available-time`, `--deadline`, `--utc`); an assignment filter that includes or excludes devices (`--filter`, `--filter-mode`; the address of the filter or of a group copied from the admin center can be pasted); and *update who installed the earlier version from the Company Portal* (`--auto-update`) for an available app that supersedes another one. In the publication window, in the batch, on the command line and in `Publish-ToIntune.ps1`.
- **`--status <package folder|project.json|app id>`:** assignments, supersedence, the count of devices and each failure with what its code means, as JSON. Here and in the window, an assignment says its filter, its start and its deadline (with the clock they follow) and the automatic update.
- **`--exclude-group`**, and `--output`, `--reinstall-mark` and `--remove-previous`, which the documentation named and the application never read.
- **Downloads that resume (`Http.DownloadAsync`):** an interrupted download goes on from where it stopped (`Range` + `If-Range`) as many times as the line falls while it makes progress, the SHA-256 is computed while the file arrives, `Retry-After` is respected, the free disk space is checked first, and a sign-in page of a proxy is not taken for an installer. A large file gets up to eight attempts, further and further apart, and what an interrupted session left in the temporary folder is removed.
- **A sign-out, a power cut or a second start do not cost the work of the window:** the open package is kept aside every 20 seconds while it has changes that exist nowhere else and is offered at the next start, or when its project is opened; one that is older than its project says so and opens as a package of its own, so the newer project stays; Windows shows what it is waiting for when it is asked to sign out during a build, a batch, a publication or the deletion of a package; the computer does not go to sleep by itself while one of them runs; a project or an installer opened while the application is already open opens in that window.
- **Screen readers and keyboard:** every control has a name taken from the text on the screen (86 of 142 had none), every row of a list and every card is read with the texts it shows, a button repeated in each row says which row it is of, notices are read aloud, and the cards of the home page, the recent packages, the tiles of the status window and the accent colours are buttons that work from the keyboard.
- **Microsoft Store applications:** the excluded group, the *uninstall* intent, the deadline and the assignment filter reach Intune. What Intune does not have for them (a start time, the rule *only where the app already exists*) leaves them out with the reason, instead of sending them to everyone.
- **The help of the command line** explains each option on a line of its own and the exit codes (`0` everything was done, `1` something was not, `2` nothing was started), and an unknown option suggests the right one.

### Fixed

**Packages on the devices**

- **Applications reported as not installed at every check (`0x87D1041C`):** any text after the numbers made a version older, so an application that registers `1.2.3 (64-bit)`, `5.0 (Build 1234)` or `9.8.3 (Standard Edition)` never reached the version of its own package. `VersionUtil.Key` orders the numbers first and then says what the suffix means: an architecture or an edition says nothing, a preview comes before the release, a service pack, a patch letter or a build after it. The package, the detection, `Publish-ToIntune.ps1` and the database builder share the rule.
- **Names that carry the version:** `HeavyLoad V4.0`, `ELAN_7.1` or `Java 8 Update 513` kept the version in the pattern, so the next version (or an application that updated itself) was never found. A version glued to the name becomes "any number" (`ELAN_[0-9]*`), and projects that carry the old version in the pattern are corrected when they are updated.
- **Ready-made actions and the result of the installer:** an action that starts a program no longer replaces the exit code of the installer: the restart it asked for (`3010`) was lost, and a dependency already installed (`1638`) became the failure of the package.
- **`return` in a PowerShell action** ends that script only, and so does `break` outside a loop. They used to skip the next actions and the package mark, and Intune reported the application as not detected.
- **Restarts and a busy Windows Installer:** the uninstallation reports the restart (`3010`) that any of the copies or an `.exe` uninstaller asked for, not only the last one; and an MSI that waits more than 10 minutes for Windows Installer ends with `1618`, so Intune tries again, instead of `60001`, a failure.
- Files with `[ ]` in the name are copied and extracted; `QWord` values above `0x7FFFFFFF` no longer become negative; an environment variable that refers to another one (`%ProgramFiles%\App`) is written with the type Windows expands; `HKEY_LOCAL_MACHINE:\` is understood; a here-string in an action no longer breaks a package that keeps newer versions.
- **Windows Sandbox test:** a detection rule that already answers "installed" before the installation fails the test, text in `STDERR` is "not installed" as Intune reads it, and the extra success codes of the package count for the uninstallation too.

**Publication in Microsoft Intune**

- **A package of more than 2 GB never reached Intune** (since 2.1.2): the upload stopped after the first block with *"Value was either too large or too small for an Int32"*, because PowerShell worked out its percentage in 32 bits. A package of that size is now part of the tests.
- **Supersede overwrote the app** when there was only one earlier version, in Windows PowerShell 5.1. A newer version in Intune is no longer superseded by an older one (going back is asked first), and the same version published again updates its app instead of adding another.
- **`--assign-to group` in lower case, `--group` alone or a misspelled target in a kit assigned the application to all users.** Unknown values are refused with the choices that exist, and a group alone is the target. A field of a kit that does not exist is refused too, with the closest name: `"ExcludeGroup"` was ignored, and the group received the application.
- **An update wrote over what someone had changed in the admin center.** The publication compares the app with what the last one from this computer asked for, and keeps what a person changed since: name, description and the other texts, lines added to the notes, return codes, requirements, restart behavior, installation time, ARM64 devices added to an x64 app. The output names what was kept.
- **An x64 package updated the ARM64 app of the same name** (and the one of the whole computer, the one of each user), and took it away from its devices. Only an app for the same devices and the same kind of user is an earlier version now; the others are named and left as they are, and the publication window shows them last, with what they are for.
- When the search for an earlier app of the same product failed, a second app was created with a note about it. Now nothing is created, and the search by name reads every page of the answer.
- A line that falls while the app is created no longer leaves an empty app behind, nor removes one that is not of this publication; when Intune does not say whether something was changed, the result says that. The result is saved as soon as the content is active, so closing the window in the last steps does not leave an app the package knows nothing about, and a cancel at that point waits for the supersedence and the assignment.
- A line that falls after the upload no longer throws the upload away; cancelling removes the app that was created even when Intune asks to wait, and names what could not be removed; the result says when the assignment or the supersedence failed, and when the updated app has no assignment at all. An app that already has assignments is no longer told to be assigned to a pilot group: the new version is on its way to who has them.
- Large packages travel four blocks at a time in Windows PowerShell 5.1 too (it was one).
- A chain of supersedence that already has the 10 apps Intune accepts is told before anything is created.
- **Roles activated with Privileged Identity Management after the sign-in** count from the next request (they were refused for up to an hour), and *Disconnect* during the renewal of the session no longer writes the new session back to the disk.
- The sign-in in the browser could stop with a message about a file in use: another program had just taken the port the answer comes to. Another port is tried.
- The size of an upload is written as the language of the window writes it (`48,2 MB` in Portuguese).

**Application**

- **The command line stops at an option it does not know**, that the command does not use, that has no value, that is given twice or that would have no effect (exit code `2`), and at a misspelled command, which opened the window. It used to ignore it: `--output`, as the documentation wrote it, sent the packages to the default folder. `--batch 7zip.7zip,Google.Chrome` without quotes, in PowerShell, packaged only the first application.
- `config.json` held by another program for a moment is read when it is free, and the first save no longer replaces the settings of the company and the connection to Intune with the default ones. When it cannot be read at all, `--build`, `--batch`, `--update-packages` and `--status` stop with exit code `2` and the reason: with the default settings, `--update-packages` looked for the packages in another folder and answered that there was nothing to update.
- *My packages* lists a project that cannot be read (with the reason), offers the update only on the newest package of each application and deletes without freezing the window. A package on the network or on a removable drive, where Windows has no Recycle Bin, asks first with that said. An output folder out of reach is told, instead of *No package created yet*.
- A server that does not answer no longer stops the window for about 20 seconds: packages, projects, kits, checks, the summary, the logo and a folder opened in the Explorer are read aside, and the longer readings can be cancelled.
- **A package that does not fit on the disk is refused before anything is copied**, with the space it needs. It took minutes, and filled the disk twice (IntuneWinAppUtil, then the built-in packager), to end in an error of Windows. The built-in packager also keeps one copy less while it works, a quarter of the space.
- Any JSON opened as a project, and `Ctrl+S` then replaced it: a file that is not a project is refused, and a kit opens in the catalog.
- What was typed before the installer was chosen, in Settings before visiting another page, or in the package when another version of the application was dropped on it is not lost any more; closing asks about it.
- The choices of a publication and of a batch stayed enabled while Intune was asked: one changed meanwhile was shown and not published.
- **The script check reads code and not comments**, and a script signed without the timestamp that was asked for (server out of reach) is told, with the day the signature stops counting.
- Texts that were cut are read whole: the choices of the batch window, on a screen of 1024 px too (a long one goes on in a second line), and the titles and labels of the table of installers, which now fits in the window (at its default size the switches were outside it). A text that still ends with an ellipsis, such as a long folder, is shown whole when the mouse is over it. PowerShell code can be read in the dark theme; the CSV reports open in columns with the separator of the country, and a device or user name is never run as a formula.
- An update of the application replaces only the files that came with it, recognised by their content (it replaced any `README`, `LICENSE` or `CHANGELOG` beside the executable), and a renamed copy still checks the publisher.
- With 7-Zip installed, an encrypted installer made it wait for a password, and the package waited with it, without a limit.
- **The daily database** ended with "exit code 134" when GitHub answered `429 Too Many Requests` (three runs of December), and everyone kept the one of the day before. The builder now waits for as long as the server asks and tries again, up to five times.
- **Security:** YamlDotNet 18.1.2 (CVE-2026-142212), used by the database builder. A *delete* action that names a drive, Windows, Program Files, a profile or a key such as `HKLM\SOFTWARE` is refused.

### Changed

- The project keeps the schema 4. The new settings are written only when they are used, so packages of 3.1.0 are not taken for outdated.
- In a PowerShell pipeline, `J365.IntunePSApp.exe` needs `| Out-Host` to be waited for: it is a program with a window. The help, the README and the wiki say so.
- `Publish-ToIntune.ps1`: `-GroupId` alone means *a group*; new parameters `-AvailableTime`, `-DeadlineTime`, `-UtcTime`, `-FilterId`, `-FilterMode` and `-AutoUpdate`; `-AppId` says when the app is not in Intune any more. What would have no effect is refused before the sign-in: `-AppId` with `CreateNew` or `Fail`, `-SupersedenceType` without `Supersede`, `-FilterMode` without a filter. `publish-result.json` also has `tenantGuid`, `unsure`, `finishing` and `package` (what the package asked for).
- The exit code of `--batch` and of `--update-packages` is `1` also when an app was published without the supersedence or the assignment that was asked for.
- The daily database is built again when the connection falls in the middle of the source, and is not published when it could not be compared with the one in use. A file that an interrupted upload left out of the release is told apart from a failure of the network, and the next run puts it back.
- The tests open the real screens on a desktop nobody sees, and run the publishing script against more answers of a simulated Microsoft Graph.

## 3.1.0 - 2026-12-14

The package now knows what it installs and what it has to remove. The setup technology is read from the structure of the file instead of from loose text; an MSI tells its upgrade family, its external cabinets and its launch conditions; the removal reaches the copies installed for a single user, the MSI entries the toolkit skips and the entries a broken uninstallation left behind; the installation asks each setup for a log of its own, reports a pending restart as a soft reboot and updates an MSI that keeps its product code; the detection by product code accepts a newer version of the same product. Every generated command was checked against the source of PSAppDeployToolkit 4.1.8.

### Added

- **Setup technology read from the structure of the file (`PeInspector`, `InstallerAnalyzer.InspectExeStub`):** the PE section table and the overlay decide before any text does: a `.wixburn` section is WiX Burn, the NSIS first header (`0xDEADBEEF` + `NullsoftInst`) where the overlay starts is NSIS, the `JR.Inno.Setup` manifest plus the `Inno Setup Setup Data (x.y.z)` header is Inno Setup (with the version of its engine), a 7-Zip or RAR signature where the overlay starts is a self-extracting archive. Manifest markers are searched only in the program image, never in the payload, so a setup that carries another setup is no longer mistaken for it. The analysis shows the **confidence** (`High` from structure, `Medium` from text) and the **evidence**. New technologies: **IExpress** (`/Q:A /R:N`), **WinRAR SFX**, **InstallAnywhere** (`-i silent`) and the **installer of 7-Zip itself** (`/S`, recognised by its manifest; a 7-Zip self-extracting archive has no silent switch of its own).
- **What an MSI says about itself (`MsiReader.Inspect`):** the `Upgrade` table tells whether the package removes its earlier versions (major upgrade); the `Media` table lists the **cabinets kept outside the `.msi`**; the `LaunchCondition` table is shown in the analysis, and an InstallShield MSI that refuses to run outside its `setup.exe` gets `ISSETUPDRIVEN=1`. The upgrade code, the major upgrade and the companion files are stored in the project.
- **Removal by upgrade family:** for an MSI that declares a major upgrade, every product registered under its `UpgradeCode` (per-machine and per-user roots of Windows Installer) is removed with the copies found by name, so a product that was renamed between versions no longer stays next to the new one. With "keep a newer version", a newer product of the family is kept whatever name it registered: the package never downgrades it.
- **Copies installed for one user (`PerUserCopies`: `ActiveUser`, `AllUsers`, `Ignore`):** a package that runs as `SYSTEM` does not see what a user installed only for themselves (the "user" setups of Chrome, Zoom, Teams or VS Code). The package now finds those copies in every loaded user hive and removes them with `J365-UserCleanup.ps1`, a plain ASCII script without the toolkit that runs **as the user who is signed in** (`Start-ADTProcessAsUser`), honours "keep a newer version" and always ends with `0`. With `AllUsers`, Active Setup runs it once for every other user at their next sign-in, on installation and on uninstallation. New option on step 5, `--peruser Ignore|ActiveUser|AllUsers` on `--build` and `--batch`, and `PerUserCopies` in a batch kit. The default is `ActiveUser`; packages that install for the user are not affected. Active Setup starts the script detached (`-Detach`), so an uninstaller never holds the sign-in of a user, and the script is kept as `J365.UserCleanup.<id>.ps1`, a name no file of the package has.
- **A second chance for a copy that stays (`SmartRemoval`, on by default):** when an uninstaller ends and its copy is still registered, the package closes what still runs **from the folder of that copy** (never from Windows, Program Files itself, a profile root or a drive root) and runs the uninstaller once more. An entry whose uninstaller and folder are both gone is an **orphan entry**: it is taken out of the list of installed programs instead of stopping every deployment with `69001`. Nothing is closed for a copy whose uninstaller was never started (no silent command, no product code, a command that names another product), nor from a folder where another installed application is registered too (a component of a suite never closes the programs of the suite), nor from `Common Files` or `WindowsApps`.
- **A log of the setup itself and exit codes with a meaning (`NativeInstallerLog`, on by default):** Inno Setup (`/LOG="..."`), WiX Burn (`/log "..."`), Advanced Installer (`/L*V "..."`) and BitRock InstallBuilder (`--debugtrace "..."`) write their own log next to the log of the toolkit (`<InstallName>_Setup.log`), so a failure can be read from the Intune diagnostics. Inno Setup with `/NORESTART` also gets `/RESTARTEXITCODE=3010`: a restart the setup needs is reported to Intune as a soft reboot instead of success. When Inno Setup or NSIS fails, the log says what the exit code means. Arguments that already name a log or a restart code are left as they are.
- **Minor update of an MSI:** when the product code of the package is installed with an older version, the installation runs `REINSTALL=ALL REINSTALLMODE=vomus` (with `-SkipMSIAlreadyInstalledCheck`). Before, the toolkit skipped the MSI as "already installed" and the old version stayed while the deployment reported success.
- **Detection by product code that accepts a newer version:** for an MSI that declares a major upgrade, the detection script also accepts another product of the same family whose version is at least the version of the package. "Keep a newer version" and detection by product code now work together, and the validation warning about that combination is gone for these packages. Products that share an upgrade code to be installed side by side are not versions of each other and are not accepted.
- **Validation of external cabinets:** an MSI whose cabinets are next to it is not packaged without "Include every file of the installer folder" (errors `1311`/`2356` on the devices); a cabinet that is missing from the folder is a warning with its name.
- **`--analyze` says more:** `technologyConfidence`, `technologyEvidence`, `engineVersion`, `msiMajorUpgrade`, `companionFiles`, `launchConditions`, `perUserCopies`, `removesUpgradeFamily`, `detectsUpgradeFamily` and `setupLog`.
- **Project schema 4:** projects of 3.0 open with the new defaults, and the technology, the upgrade code and the companion files are read again from the installer the project names.

### Fixed

- **MSI with `TRANSFORMS=`:** the generated command wrote `-Transforms @((if ...))`, which PowerShell runs as a command named `if`: the installation stopped with *"The term 'if' is not recognized"*. It is now `$(if ...)`, covered by a test that runs the command.
- **MSI entries the toolkit skips:** PSAppDeployToolkit reports a custom `Uninstall` key whose command runs `msiexec` as a Windows Installer entry without a product code, and `Uninstall-ADTApplication` skips it; the branch written for it in 3.0.10 was never reached. These entries are now removed with `msiexec /x {GUID} /qn REBOOT=ReallySuppress`, with the code that follows `msiexec` in `UninstallString` or `QuietUninstallString`. A command that names a product registered under another name (an add-in whose command changes the suite it belongs to) is not started, and a restart Windows Installer asks for ends the package with `3010`.
- **Packages installed for the user:** the filter that keeps a user package away from the copies of the computer read a property the toolkit does not have; it now reads `PSPath`, and a user package really leaves `HKLM` alone.
- **Technology of a setup carried inside another:** text of the payload (an NSIS setup inside an Inno Setup, for example) could name the wrong technology and the wrong silent switches. The text of the program itself is now read before the text of what it carries, and the header of Inno Setup data inside a payload only confirms the manifest of the program.

### Changed

- `PackageSettings.CurrentSchema` is `4`. New settings: `InstallerTechnology`, `InstallerCompanions`, `MsiUpgradeCode`, `MsiMajorUpgrade`, `PerUserCopies`, `SmartRemoval`, `NativeInstallerLog`.
- An `.exe` whose technology is not recognised generates the same installation command as 3.0.10.

## 3.0.10 - 2026-12-06

A core accuracy and reliability overhaul across installation, uninstallation, detection, installer inspection, catalog switch synthesis, package validation, CLI automation, Intune error diagnostics, and the curated enterprise database (now 338 verified applications), accompanied by a complete bilingual GitHub Wiki (English and Português).

### Added

- **Deep MSI layout inspection (`MsiReader.Inspect`):** reads the `Directory`, `Component`, `File`, and `Shortcut` tables of `.msi` packages to automatically populate **processes to close** (filtering out uninstaller/updater helpers) and **portable detection file paths** (`%ProgramFiles%\...`, `%ProgramFiles(x86)%\...`, `%LocalAppData%\...`) for `File` and `RegistryAndFile` rules. Automatically handles dual-scope MSIs (`ALLUSERS=2` + `MSIINSTALLPERUSER=1` -> `ALLUSERS=1 MSIINSTALLPERUSER=""`), per-user MSIs (switches to `User` context), and `ARPSYSTEMCOMPONENT=1` hidden packages (switches detection to `ProductCode`).
- **Expanded EXE framework intelligence (`InstallerAnalyzer` & `Get-J365SilentSwitches`):**
  - **Electron Builder NSIS scope awareness:** inspects binary stubs for `/allusers` vs `/currentuser` (`onlyCurrentUser`), applying `/S /allusers` for `System` packages (preventing silent installs from landing in `C:\Windows\System32\config\systemprofile\AppData\Local\Programs`) and switching per-user-only Electron packages to `User` context with `/S /currentuser`.
  - **InstallShield MSI vs InstallScript differentiation:** distinguishes MSI-backed InstallShield wrappers (`/s /v"/qn REBOOT=ReallySuppress"`) from pure InstallScript setups (`/s` with `setup.iss` guidance).
  - **BitRock InstallBuilder** (`--mode unattended --unattendedmodeui none` for install and uninstall), **Qt Installer Framework**, **Setup Factory**, **InstallAware**, **Wise Installer**, and **Chromium `--force-uninstall`** recognition.
  - **7-Zip SFX header parser:** reads `;!@Install@!UTF-8! ... ;!@InstallEnd@!` configuration blocks, automatically applies silent switches for Adobe Reader SFX archives, and displays the inner `RunProgram`/`ExecuteFile` command in analysis notes.
- **MSI `.mst` transform path resolution (`ScriptGenerator.SplitMsiTransforms`):** extracts relative `TRANSFORMS="corp.mst;region.mst"` entries from MSI arguments and passes them via `Start-ADTMsiProcess -Transforms @(...)`, resolving each `.mst` in `Files\` or `SupportFiles\` so transforms added under *Extra files* never fail with Windows Installer error `1624`.
- **Headless `--analyze` CLI command & richer `--build` flags:**
  - `J365.IntunePSApp.exe --analyze <installer.msi|installer.exe> [--out <file>]` inspects an installer and outputs technology, hashes, catalog match, install/uninstall commands, processes, detection settings, package mark, notes, warnings, and validation errors as JSON.
  - `--build` now accepts `--mode Silent|Notify`, `--company <name>`, `--existing RemoveAll|KeepNewer|InstallOver`, and `--reinstall` directly for single-installer CI/CD runs.
- **Step 6 Detection File browser & auto-suggestion:** added a **Browse...** button on Step 6 that automatically generalizes local paths to `%ProgramFiles%`, `%ProgramFiles(x86)%`, `%LocalAppData%`, `%ProgramData%`, etc., and auto-suggests the installed main executable when switching to `File` or `RegistryAndFile` detection. Step 5 *Show matches on this PC* now shows the exact silent removal method recognized (`Yes (MSI)`, `Yes (Inno Setup)`, `Yes (NSIS)`, `Yes (BitRock InstallBuilder)`, etc.).
- **Pre-build validation safeguards (`PackageBuilder.Validate`):** blocks pasted `msiexec /i` commands inside MSI property fields, catches missing `.mst` transform files referenced in `TRANSFORMS=`, rejects wildcards/slashes in `ProductCode` detection keys, and warns when an EXE's filename is repeated in `InstallArgs` or when `x86`/`x64` architecture conflicts with `%ProgramFiles%` vs `%ProgramFiles(x86)%`.
- **Expanded *Status in Intune* error hints (`IntuneAppStatus`):** actionable bilingual explanations for `0x87D30065` (staging download timeout), `1601` (`0x80070641` Windows Installer service unavailable), `1624` (`0x80070658` `.mst` transform error), `1625` (`0x80070659` blocked by policy/AppLocker), and `1639` (`0x80070667` invalid MSI argument).
- **Curated catalog expanded to 338 verified enterprise applications (`catalog/curated.json`):** removed 16 stale/renamed winget IDs and added 100+ verified enterprise packages (PostgreSQL 14–17, Cursor, Tableau, Posit RStudio/Positron/Quarto, R, JetBrains CLion/PhpStorm/RustRover, AWS/Azure agents, Citrix LTSR, Podman, Rancher Desktop, Grafana Alloy, OEM fleet tools, security/VPN clients) with zero dead IDs and zero ARP display-name mismatches.
- **Bilingual GitHub Wiki (English & Português):** comprehensive documentation covering getting started, the 8-step packaging workflow, the install/uninstall/detection core engine, ready-made actions, batch kits, Intune publishing & supersedence, script signing, CLI automation, error codes, and architecture.

### Fixed

- **Assertive uninstallation on endpoints (`RemovalHelpers`):**
  - **Hidden MSI ARP entries:** custom `Uninstall` keys without `WindowsInstaller = 1` whose `UninstallString` invokes `msiexec.exe` with `{GUID}` are now recognized and removed cleanly via `Start-ADTMsiProcess -Action 'Uninstall' -ProductCode`.
  - **Electron Builder NSIS machine uninstalls:** `Remove-J365InstalledCopy` and `Get-J365SilentSwitches` preserve `/allusers` and `/currentuser` from `UninstallString` when running `.exe` uninstallers — fixing `69001`/`69002` failures where `/S` alone looked in `SYSTEM`'s `HKCU` and left the `HKLM` installation intact.
  - **Per-user package `HKLM` isolation:** `Get-J365InstalledCopies` filters out machine-wide `HKLM` entries when `InstallBehavior` is `User` so non-elevated user deployments do not fail attempting to uninstall administrator-owned copies.
  - **Adaptive removal polling:** `Wait-J365CopiesRemoved` uses progressive backoff (`1s -> 2s -> 4s -> 5s`) instead of fixed 2-second polling.
- **Assertive version comparison across C# and PowerShell (`VersionUtil`, `CatalogBuilder`, `DetectionScript`, `DeployScript`, `Publish-ToIntune.ps1`):**
  - Normalizes Win32 comma-separated versions (`"2, 5, 1, 0"` -> `"2.5.1.0"`), Java/vendor `digit_digit` updates (`"21.0.5_11"` > `"21.0.5_9"`), strips SemVer `+build` metadata (`"1.2.3+2026"` == `"1.2.3"` instead of being misread as a pre-release older than `"1.2.3"`), and compares pre-release suffixes with natural numeric ordering (`"1.0-rc10"` > `"1.0-rc2"`).
- **Blank `DisplayVersion` rescue in detection (`DetectionScript`):** when an installer registers an ARP entry with an empty `DisplayVersion`, `Registry`, `ProductCode`, and `RegistryAndFile` detection automatically rescue the version from the composite `$FilePath` or the main executable in `DisplayIcon` instead of failing version checks.
- **Catalog switch synthesis (`CatalogService`):** uses `NestedInstallerType` (`nt`) when `InstallerType == "exe"`, falls back to `SilentWithProgress` (`swp`) when `Silent` (`sw`) is empty, strips pasted `msiexec /i <file>` tokens from winget MSI manifests, and returns `/uninstall /quiet /norestart` for WiX `burn` packages in `UninstallArgsFor`.
- **Dependencies updated:** `Microsoft.NET.Test.Sdk` 18.12.0, `xunit.runner.visualstudio` 4.0.1, `YamlDotNet` 18.1.0, and GitHub Actions (`checkout@v7`, `setup-dotnet@v6`, `upload-artifact@v7`, `attest-build-provenance@v4`, `codeql-action@v4`).

## 3.0.9 - 2026-12-03

A fine-tuning of 3.0.8: it keeps what 3.0.8 added to packages and to Intune (the five new actions, name-and-file detection, the publishing options, the script check, script signing, the 254 curated applications), takes back what did not belong in a packaging tool, and fixes script signing, the version of the toolkit and the firewall actions.

### Removed

- **The offline suite** (`bundled/` and `runtime/`, a 250 MB zip): PowerShell 7.7, PSScriptAnalyzer, Pester, WiX 3.14, 7-Zip, lessmsi, PSAppDeployToolkit 4.2.0-rc2 and the copy of the database. The release zip is the application again (about 70 MB); the toolkit and the database download on first use, as in 3.0.7. At start, the folders, `bundle-manifest.json` and `LICENSES` that 3.0.8 left next to the executable are removed (`AppUpdater.RemoveOfflineSuite`: only items with exactly what 3.0.8 put in them).
- ***Enterprise Starter Kits* and *Proactive Remediations (20)* of the home screen** (`assets/kits`, `assets/remediations`, `RemediationsService`): presets and remediation scripts are outside the job of packaging an application. Batch kits of your own (`.j365batch.json`) stay.
- **The portable-to-MSI wrapper** (`MsiWrapperBuilder`, WiX), **the preview channel of PSAppDeployToolkit**, **the `Tests\Package.Tests.ps1` and `PackageHashManifest.json` written into every package** (and their step in the Sandbox test), **the score, the Trust Diagnostics window and the "Defender Shield" name** of the script check, and **`--doctor` and `--sign`**.
- **MSIX and the Microsoft Store workflow** (`store/`, `tools/Build-Msix.ps1`, `msstore.yml`, `docs/MICROSOFT-STORE.md`): the package was unsigned and its Store identity never reserved. Also the SBOM of the suite (`tools/Stage-Bundle.ps1`) and the 200-300 MB size check of the release.

### Changed

- **Script signing:** with *Sign the scripts of new packages* and a certificate chosen in *Settings › Components*, `Invoke-AppDeployToolkit.ps1` and the detection script are signed after the detection check and before the `.intunewin` is created (3.0.8 signed the detection script of the package folder after copying it to the Intune folder, so Intune received it unsigned). The timestamp (RFC 3161) is kept for self-signed certificates and left out only when the service fails. Success is a signature of the chosen certificate with status `Valid` or `UnknownError` (not trusted on the signing computer); `NotTrusted` is a failure. Nothing turns `enforceSignatureCheck` on by itself: *Publish* offers it only when the detection script is signed.
- ***Export .cer and Intune guide*:** the guide uses profiles that exist in Intune: a *Trusted certificate* profile (Computer certificate store - Root) for a self-signed certificate, and for Trusted Publishers a custom profile with the OMA-URI `./Device/Vendor/MSFT/RootCATrustedCertificates/TrustedPublisher/<thumbprint>/EncodedCertificate` (the trusted-certificate profile has no Trusted Publishers store).
- **Publication with Windows PowerShell 5.1** again, as in 3.0.7 (3.0.8 ran it with the bundled PowerShell 7). The parallel upload of `Publish-ToIntune.ps1` still applies when the script is run by hand with PowerShell 7.
- **Script check:** rules J365-SEC001 to SEC007 with texts in both languages and the line of each finding; `HKCU\` of the toolkit's registry functions is recognised, and nothing is reported inside `Invoke-ADTAllUsersRegistryAction` blocks, on lines with `-SID`, for packages installed for the user, or in comments. `--audit <script|folder>` takes `--user` and `--out`, and skips the toolkit's own module in a package folder.
- **Batch:** a kit applies `SignScripts`, `ExcludeGroupId`, `SupersedenceType` and an *uninstall* assignment, and the confirmation of the batch is marked as risky for *uninstall* as for *required*. In the publish dialog an *uninstall* assignment to all users or all devices asks for confirmation, as a *required* one did.
- **Firewall actions:** ports and ranges (`443, 8080-8090`) become a list, a port requires TCP or UDP, outbound rules filter the remote port, and rules are removed by their exact display name (`-DisplayName` of the cmdlet takes wildcards). TCP is the first protocol of the list.
- **Dependabot:** one grouped pull request a month for NuGet and one for GitHub Actions.

### Fixed

- **PSAppDeployToolkit 4.1.8 shown as "4.1.8-alpha1":** the version was read from the commented example `# Prerelease = 'alpha1'` of the manifest. Comment lines are ignored, folders saved under the wrong name are renamed, and pre-releases are never picked for a package or downloaded.
- **`.7z` templates** are extracted in one pass of the solid archive (once per file before).
- **Font action:** a font file in use is installed under a name with its hash instead of failing, and the registry points to the file actually written.
- **File detection:** the product version is used only when the file version has another major version than the minimum and the product version has the same one (the fallback of 3.0.8 could compare unrelated numbers). The summary describes *name and file* detection as it works: the registry entry and the file.
- **Installer switches:** no guessed uninstall switches for InstallShield (`/s /sms`) and Advanced Installer (`/x // /qn`), and no `-y` for 7-Zip SFX (it answers the extraction, not the setup it starts).
- **Uninstaller scan of the detection script:** the UTF-16 tail starts at an even offset.
- **Signing certificates:** one unreadable certificate no longer hides the others, and a chosen certificate that is missing or expired stays selected in *Settings* (the build warns) instead of being cleared on save.
- **Removing the per-user installation** waits for the application to exit (up to two minutes) before deleting its folder.
- **Intune lookups:** a cancelled search stops instead of trying again without the type filter.
- **Sandbox test:** Smart App Control is left as the sandbox starts it, and the message says so.

## 3.0.8 - 2026-12-03

A major enterprise milestone expanding J365 IntunePSApp into a self-contained ~255 MB 100% OSI open-source offline packaging suite with Defender Shield & Authenticode script signing, PSAppDeployToolkit 4.2 (`.7z`), Portable-to-MSI WiX wrapping, 23 ready-made actions, 254 curated apps, 5 Starter Kits, 20 Intune Proactive Remediations, parallel Intune uploads, Microsoft Store MSIX packaging, and SPDX 2.3 SBOM supply-chain transparency.

### Added

- **Complete Offline Enterprise Open-Source Suite (`runtime/` & `bundled/`):** ships Microsoft-signed PowerShell 7.7.0 (MIT), PSScriptAnalyzer 1.25.0 (MIT), Pester 5.7.1 (Apache-2.0), Patch My PC-signed PSAppDeployToolkit 4.1.8 Stable + 4.2.0-rc2 Preview (LGPL-3.0), WiX Toolset 3.14.1 (MS-RL), 7-Zip 26.06 (LGPL-2.1), lessmsi 2.12.9 (MIT), and the pre-built 16,500+ offline winget catalog — zero mandatory downloads on first launch.
- **Defender Shield, Authenticode Signing & Trust Center (`PackageSigner`, `SecurityAuditor`):** 1-click RSA-3072 code-signing certificate creation in `Cert:\CurrentUser\My`, `.cer` export with Intune Trusted Publishers rollout guide, automatic SHA-256 Authenticode signing of generated package scripts (`Invoke-AppDeployToolkit.ps1`, `Detection_*.ps1`, `Publish-ToIntune.ps1`, `Sandbox-Test.ps1`, `Tests\Package.Tests.ps1`), live `PSScriptAnalyzer` + static anti-false-positive script audits, and Trust Diagnostics panel.
- **Native PSAppDeployToolkit 4.2 `.7z` support & Channel Switcher:** `ArchiveHelper` powered by `SharpCompress 0.50.12` (with zip-slip path traversal protection) parses and extracts PSADT 4.2 `.7z` templates; switch between `4.1.8` Stable and `4.2.0-rc2` Preview offline in Settings.
- **Portable / Folder to Enterprise MSI Converter (`MsiWrapperBuilder`):** wraps standalone `.exe`, `.zip`/`.7z`, or portable folders into upgradeable per-machine `.msi` packages with deterministic `UpgradeCode` and shortcuts via bundled WiX Toolset 3.14.
- **Five new ready-made actions (23 total):** `AddFirewallRule`, `RemoveFirewallRule`, `InstallCertificate`, `InstallFont`, and `RemoveAppxPackage`.
- **Composite `Registry + File` Detection (`RegistryAndFile`):** verifies both ARP registry entry/version AND target binary existence on disk.
- **Enterprise Starter Kits (5) & Intune Proactive Remediations Library (20):** browseable directly from Home (`assets/kits/*.j365batch.json` and 20 pure-ASCII `Detect.ps1`/`Remediate.ps1` Endpoint Analytics packs).
- **Automated Package Verification Suite (`Tests\Package.Tests.ps1` + `PackageHashManifest.json`):** generated in every package and automatically runnable in Windows Sandbox (`Test-PackageSuite`).
- **Syntax-Highlighted PowerShell Studio (`AvalonEdit 6.3.1.120`):** live PowerShell syntax highlighting, line numbers, and inline Defender Shield audit in script previews and `RunPowerShell` action editing.
- **Microsoft Intune Deploy Upgrades:** 4-way parallel Azure Blob chunked upload on PowerShell 7 (automatic PS 5.1 fallback), `uninstall` assignment intent, Exclusion Group (`-ExcludeGroupId`), Delivery Optimization priority (`-DeliveryOptimizationPriority foreground`), and `-EnforceSignatureCheck`.
- **Headless DevOps CLI commands:** `--doctor`, `--audit <file|folder>`, `--sign <folder> --thumbprint <tp>`, and `--catalog-search <query>` with `--json` and `--out <file>`.
- **Microsoft Store MSIX & Supply-Chain Hardening:** `store/Package.appxmanifest`, `tools/Build-Msix.ps1`, MSIX runtime container awareness (`GetCurrentPackageFullName`), `.github/workflows/msstore.yml`, `docs/MICROSOFT-STORE.md`, SPDX 2.3 SBOM (`sbom.spdx.json`), CodeQL workflow, and Dependabot.
- **Curated catalog expanded from 175 to 254 enterprise applications.**

### Fixed

- **Eliminated AV / Defender heuristic false-positive triggers:** removed `HKLM:\...\CI\Policy` (`VerifiedAndReputablePolicyState`) & `CiTool.exe` modification from `Sandbox-Test.ps1`, replaced hidden `cmd.exe /c ... ping 127.0.0.1` self-delete loop in `InstallService.cs`, added `<CETCompat>true</CETCompat>` and `<Deterministic>true</Deterministic>`, and synchronized `app.manifest` version (`3.0.8.0`).
- **Windows 11 25H2 (`W11_25H2`)** added to `PackageBuilder.MinimumOsOptions` so it is selectable in the UI.
- **File detection `0.0.0.0` version bug:** `DetectionScript` now falls back to `$fv.FileVersion` / `$fv.ProductVersion` when numeric `FileMajorPart..FilePrivatePart` are all zero; closed all `RegistryKey` base handles in `try/finally` and optimized `ProductCode` detection to $O(1)$ subkey lookup.
- **Smarter EXE uninstaller detection & deep icon rescue:** `Get-J365SilentSwitches` and `InstallerAnalyzer` now scan head + tail in ASCII and UTF-16LE (recognizing InstallShield, Advanced Installer/`Caphyon`, Squirrel, Velopack, Qt Installer, and 7-Zip SFX); `ImageTools` rescues 256px inner `.exe` icons from archive/NSIS installers via bundled 7-Zip.
- **Unsigned 32-bit dependency exit codes:** `EditorView.IncludeDependencyAsync` now normalizes unsigned NTSTATUS/HRESULT codes to signed `Int32`.
- **Graph bandwidth optimization:** OData type-cast `$select` query (`/mobileApps/microsoft.graph.win32LobApp?$select=...`) in `Publish-ToIntune.ps1` and `IntuneConnection.FindRelatedAppsAsync` with graceful fallback.
- **Full `.j365batch.json` persistence:** batch kits now round-trip `Publish`, `IfExists`, `SupersedenceType`, `AssignIntent`, `AssignTo`, `GroupId`, `ExcludeGroupId`, and `SignScripts`.

## 3.0.7 - 2026-12-02

A major update across PSAppDeployToolkit v4 actions, curated database coverage (175 applications), reusable batch deployment kits, Intune publishing & status diagnostics, installer analysis and UI/UX polish.

### Added

- **Three new ready-made actions (18 total):**
  - **Set user registry value (all users)** (`SetUserRegistry`): sets a `HKCU` value across every signed-in account, unloaded user profile and the Default profile for future sign-ins via `Invoke-ADTAllUsersRegistryAction` (or directly in `HKCU` for per-user packages).
  - **Start a service** (`StartService`): starts a Windows service and optionally sets its startup type (*Automatic* or *Manual*).
  - **Extract a `.zip` archive** (`ExtractArchive`): extracts an archive from `SupportFiles` into an expanded destination directory, validated alongside `ExtraFiles`.
- **Curated application database expanded from 84 to 175 enterprise applications** (`catalog/curated.json`), validated against the live winget database with processes to close, *Installed apps* name patterns, silent install/uninstall arguments, `neverRemove`/`removePrevious` rules and bilingual notes.
- **Catalog filter pills and search ranking:** filter results by **All**, **Curated**, **MSI** or **EXE**; click the winget ID badge to copy it; rank word-prefix matches above mid-word substrings and normalize punctuation (`7-zip`, `notepad++`, `vs code`).
- **Reusable batch deployment kits (`.j365batch.json`):** save and reopen batch selections and shared options via **Save kit** / **Load kit** in the UI or run them headlessly with `--batch @kit.j365batch.json`.
- **Background N+1 installer prefetching in batch mode:** while a package is being built, the next item's installer already downloads and verifies its SHA-256 in the background.
- **Direct one-click *Publish* from *My packages*,** without needing to reopen the project in the editor first.
- **Saved Entra ID group presets:** group IDs used during publishing can be saved locally with friendly labels for instant selection in the publishing dialog and batch window, and are resolved in *Status in Intune* assignments.
- **Interactive *Status in Intune* filtering and CSV exports:** click any summary outcome card (*Installed*, *Failed*, *Pending*, *Not installed*, *Not applicable*) or type in the live search box to filter devices; export device reports and batch results as RFC 4180 **CSV** files; added hints for `0x87D30067` / `0x87D1041E`, `1638`, `3010`, `60008` and `60012`.
- **Custom success return codes end to end:** `ExtraSuccessCodes` configured on a package are written to `intune-app.json`, added to Intune `returnCodes` by `Publish-ToIntune.ps1`, accepted by `Sandbox-Test.ps1` and shown in the Intune instructions.
- **Windows 11 24H2 and 25H2** minimum OS targets (`W11_24H2` in the editor and `W11_24H2`/`W11_25H2` in `Publish-ToIntune.ps1`), **WiX Burn** silent uninstallation (`/uninstall /quiet /norestart`) and **Install4j** installer/uninstaller recognition (`-q`).
- **Productivity & UI enhancements:** live search in the action picker, double-click to edit an action, `Ctrl+1..5` page navigation, `Delete` key support, full-window and step-aware drag-and-drop, one-click SHA-256 copy on generated packages, item removal (`✕`) in the batch queue before starting, and high-DPI Microsoft Store logos.

### Fixed

- **Pre-release version ordering (`1.0-beta1` < `1.0`):** `Test-J365NewerVersion`, `Test-VersionOk` (detection) and `Get-VersionKey` (`Publish-ToIntune.ps1`) now rank pre-release suffixes below final releases of the same numeric version, matching `VersionUtil.Compare`.
- **`CopyFile` with a file path destination** (for example `%ProgramFiles%\WinRAR\rarreg.key`) now creates the parent directory instead of creating a folder named `rarreg.key`.
- **`InstallDependency`** now passes `-WaitForMsiExec` for `.exe` dependencies and accepts `0, 1638, 3010, 1641` by default; `Wait` validates `1..3600` seconds.
- **Catalog & builder accuracy:** `CatalogService.Merge` merges all 10 curated fields; unsigned 32-bit `SuccessCodes` from winget are converted to signed `int32` for PSAppDeployToolkit; `elevationProhibited` selects *User* context and `upgradeBehavior: deny` enables clean removal; ARM64 falls back to `x64` before `x86`; `LinkChecker` acquires the per-host semaphore before the global semaphore so slow hosts cannot starve other checks.
- **Intune & Entra resilience:** `ParseReport` matches schema properties case-insensitively (`AppVersion` and `DisplayVersion` included) and stops paginating cleanly when `TotalRowCount` is absent; `@odata.nextLink` is followed across report pages; `Publish-ToIntune.ps1` guards `-IfExists Supersede` against duplicate-version supersedence, preserves `deviceRestartBehavior` and `maxRunTimeInMinutes` when `runAsAccount` is locked on update, retries HTTP 502, ignores `/favicon.ico` on the PKCE listener and disposes X509/RSA handles; single-flight token refresh and `CreateNew` Store anti-hijack guard.
- **Layout, DPI & theme fixes:** eliminated text clipping in the catalog silent-switch column, batch summary footer, Company/Intune settings cards and status bar; sticky footer in the publishing dialog; full `Styles.xaml` reload on live theme switches; DPI-aware snapshot captures; fixed desktop shortcut visibility in portable mode.

### Tests & Documentation

- **527 automated tests** on Windows (517 before), including `Release307Tests` and zero compiler warnings.
- Refreshed **3.0.7** screenshots (`1440x900`, English and Portuguese), SVG badges, READMEs, user manuals, publishing guide, architecture and quality review.

## 3.0.6 - 2026-11-24

### Fixed

- **Installations that collide are tried again instead of failing.** An `.exe` setup now runs with `-WaitForMsiExec` (PSAppDeployToolkit waits for Windows Installer, and ends with 1618 when it stays busy), and a setup that fails while Windows Installer is busy or another copy of it runs ends the deployment with 1618, which Intune retries in 5 minutes. Seen with Adobe Acrobat Reader: a device failed with 0x80070002 (the setup ended with 2) while another app of the same product was installing.
- **A copy that cannot be removed ends with a code of its own.** The installation that stops because a copy is still installed after the removal ends with **69001**, and an uninstallation that leaves the application with **69002** (the range PSAppDeployToolkit leaves to a deployment script), instead of the generic 60001 (0x8007EA61). While something else installs, they end with 1618. *Status in Intune* explains 60001, 69001, 69002 and 0x80070002.
- **Two apps of the same product.** The notes of the app in Intune carry its package mark (`J365 package mark: ...`). The publishing dialog lists the apps of the same product under another name and asks before creating a second one; `Publish-ToIntune.ps1` (batch, command line, PowerShell window) finds such an app when none has the name, updates or supersedes it as asked, and says that two apps of one product compete when one is created anyway.

### Documentation

- Screenshots of 3.0.5 at 1440x900, rendered on GitHub by the *Documentation screenshots* workflow.

## 3.0.5 - 2026-11-24

### Fixed

- **Every application the catalog offers downloads.** About 2% of the installer links of winget answer 404: vendors take files off their servers and time-limited links expire long before the manifest changes (Autodesk DWG TrueView 2027 failed with "404 (Not Found)"). The database builder now asks every link the application can package whether it still gives the file (HEAD, then a GET of one byte, a few requests per host; only 404, 410 or a host that no longer exists counts against a link, and a run with more than 15% gone marks nothing). A gone link is written on its installer; when every link of the newest version is gone, the newest earlier version whose link works takes its place. In a full run, 334 of 16,723 links were gone: 16 packages fell back to an earlier version and 275 are marked.
- The application never offers an installer whose link is gone: *Supported only* hides the application, the list says *Link unavailable*, the details say why and the batch skips it with the reason. An installer whose link works comes before a preferred one that is gone.
- A download that answers 404 or 410 is no longer retried twice (it waited 6 seconds for nothing), and the message offers the vendor's site. A file whose SHA256 differs from the one winget registered is still never used, now with an explanation instead of the two hashes; in a batch it is skipped with the reason.

## 3.0.4 - 2026-11-24

### Fixed

- **The upload to Intune shows its percentage.** The publishing script said how far the upload was every 10%, so the bar of a large package (770 MB) stood still for a minute at a time with no number. It now says it every point, at most once a second, and the publishing window shows the percentage beside the bar and the time left at the pace so far. The same window shows them for the download of an installer and of an update of the application; the items of the batch follow each point too.
- While a publication runs inside the application, the editor no longer says to follow a PowerShell window that is not there.

## 3.0.3 - 2026-11-24

### Added

- **Reinstall also where the app is already installed** (off by default), in the editor (step 5), the batch window and `--reinstall` on the command line. Every package of an application writes the same mark, so where an earlier package had installed the application in the required version Intune reported it as installed and never ran a new package there: *Remove any installed version* was never applied (a device kept the Adobe Acrobat installed the day before). On, the package writes the round it started in its mark and the detection asks for that round: Intune runs the package once on every device of the assignment, which removes the installed versions as chosen and installs again, silently or with notification. Generating the package again keeps the round; turning the option off and on starts a new one. The local detection test and the review say so.

### Fixed

- The hint of the package mark (step 6) named an option that left in 3.0.1 and did not say that a copy installed by an earlier package of the same application counts as installed.

## 3.0.2 - 2026-11-24

### Fixed

- **A real percentage while the `.intunewin` is created.** With Microsoft's IntuneWinAppUtil.exe the bar followed only the files the tool writes: it stood still while the tool computed its two hashes (about 40% of its time) and while it wrote the outer file to a buffer, then jumped. The application now follows the six passes the tool makes over the package, from the line it prints as each one begins and the bytes the process reads, each pass with its share of the time. The built-in packager gave 70% of the bar to the zip, which for an installer stored as it is takes about a third of the time: each pass now weighs the time it takes.
- **Batch window**: each application shows the percentage of the step it is in (download, build, upload) beside the bar, and the time left at the pace so far. Analysing, signing in and the other steps without a percentage of their own show no number instead of 0%.
- The status bar said "Gerando 1 pacotes em lote" for one application.

## 3.0.1 - 2026-11-24

### Added

- **Remove any installed version and install again.** What a package does with the copies already on the device is one choice, the same in the editor (step 5), the company defaults and the batch window, and `--existing` on the command line:
  - **Remove any installed version (older, the same or newer) and install this one** — a clean reinstall, silent or with notification. Until now a newer version was always kept, and the batch window and the company defaults had no way to change that.
  - **Remove older versions and the same one; keep a newer version** — the behaviour of 3.0.0, still the default.
  - **Do not remove: install over what is there.**
- **Shared components are never removed.** The database marks the Visual C++ and .NET runtimes, WebView2 and Edge (`neverRemove`): no choice removes their installed copies, which other applications use or Windows needs, and the analysis says so. An application the database only advises not to remove (self-updating browsers, OneDrive, Adobe Acrobat 64-bit, whose name is also the name of Acrobat Pro) is removed when *remove any version* is chosen, with a note on the analysis and on the item of the batch. The database builder carries the new field.

### Fixed

- **The *Batch package* button of the catalog** stretched to the height of the list of names, which wrapped over several lines with many applications ticked. The bar keeps one line: a badge with the count, the names trimmed (all of them in the tooltip), *Clear* and *Batch package* centered.
- **Counts of one in the singular**: "Gerar 1 pacote", "1 aplicativo selecionado", "1 aplicativo pronto para gerar" (and in English "Generate 1 package"), instead of the plural.

## 3.0.0 - 2026-11-23

Two ways to install instead of four modes and a deferral count; whatever is installed is removed before the installation, and the package says so when it cannot; a release that gives security products less to doubt. **Breaking:** packages generated from now on behave differently (below), and `--notifications` left the command line.

### Changed

- **Type of installation: silent or with notification.** The four display modes (*Automatic*, *Discreet*, *Interactive*, *Silent*), the separate choice of Intune toasts and the deferrals became one choice of two:
  - **With notification**: the windows of the package (the notice that an application will be closed, progress, completion) for whoever is signed in, and every toast of Intune. Silent with nobody signed in and during Autopilot (OOBE/ESP).
  - **Silent**: no window, no toast of Intune, no restart asked by Intune.
  - Projects and settings saved by earlier versions open as they are: *Automatic*, *Discreet* and *Interactive* are read as *With notification*. `--mode Auto|WhenNeeded|Interactive` on the command line is accepted as `Notify`.
- **No deferral.** The option to let the user defer the installation a number of times (3 by default) is gone from the editor, the company defaults, the batch window and the generated script (`AllowDefer`, `DeferTimes`). The welcome dialog only appears to warn that an open application is about to be closed, with the countdown of the package.
- **The toasts of Intune follow the type of installation** (`hideAll` when silent, `showAll` otherwise). `--notifications` is refused with an explanation instead of being ignored.
- **Whatever is installed is removed before the installation, the same version included.** *Also keep the same version already installed* (2.7) is gone: the one copy a package keeps is a newer version (*Keep a newer version already installed*, still a switch).
- **A copy that cannot be removed stops the installation.** After the removal the package looks again (an uninstaller that finishes in the background gets up to 30 seconds). If something is still installed, the installation ends with an error and the log names the copy, so the new version is never installed next to the old one and Intune reports the failure. *If the removal fails, install over the existing copy anyway* (off by default; editor, company defaults) restores the behaviour of 2.x.
- **More copies can be removed without a window.** The removal now goes copy by copy: an MSI by its product code; an .exe with the switches of the package, or with the silent command it registered, or, when it registered none, with the switches of its setup technology: Inno Setup (by its uninstall key `…_is1`) and NSIS (by the manifest of the uninstaller). Until now an .exe without a registered silent command was skipped. The uninstallation of the package (the uninstall command of Intune) removes the same way.
- The retry button of the batch window reads *Run the N left* (it read *Try again (N)*, where N was a number of applications, not of attempts).
- `project.json` schema 3. Packages generated by earlier versions are marked as needing a rebuild when their project is opened and changed, as with any change of settings.

### Security products (Smart App Control, Defender, other antivirus)

- **Nothing in the program can open it under Smart App Control**: Windows asks for a signature of a trusted certificate authority, or for a program its cloud service already knows. The workflow has signed releases since 2.4 as soon as a signing identity is configured (`docs/SIGNING.md`: SignPath Foundation, free for open source; Azure Artifact Signing; Certum). This release does not change that; it removes what made heuristic engines look twice:
  - The single-file executable is **no longer compressed** (`EnableCompressionInSingleFile`): a compressed bundle looks like a packed program to machine-learning engines, and had to be unpacked in memory at every start. The executable is larger on disk (about 127 MB); the zip of the release is about the same size (56 MB).
  - The application **no longer removes the "mark of the web"** (`Zone.Identifier`) of the tools it downloads. They never carried one (they are downloaded by the application and verified by signature and hash), so nothing changes in practice, and a behaviour typical of droppers is gone.

### Tests

- 456 tests (437 before). The new ones run the generated removal in Windows PowerShell 5.1 against stand-ins of the toolkit: each kind of copy removed its own way, the installation stopped when a copy stays, the package that installs over, the uninstallation that fails when a copy stays; and projects of 2.8 opened by 3.0.

## 2.8.0 - 2026-11-23

A new version can be rolled out group by group (supersedence), and the install status of a published app is read from Intune.

### Added

- **Supersedence.** A new version can be published as a new Intune app that supersedes the earlier one, instead of replacing the content of that app at once. Intune moves to it only the devices where the new app is assigned (a pilot group first, then wider), and the earlier app stays for a rollback. *Update* (default) installs over the earlier version, and J365 packages remove earlier versions themselves; *Uninstall first* makes Intune run the uninstall command of the earlier app before, even where it is not assigned.
  - Publishing dialog: the list of apps of the same name offers *New app that supersedes* the newest earlier version, and *If an app with this name already exists* has *Create a new app that supersedes it*, with the type and what to expect.
  - Batch window: *Create a new app that supersedes it*. Command line: `--if-exists Supersede [--supersedence Update|Replace]`.
  - `Publish-ToIntune.ps1`: `-IfExists Supersede` (the newest app of the same name, by version) or with `-AppId`, and `-SupersedenceType Update|Replace`. The link is made as the Intune admin center makes it (`updateRelationships` of the new app, once its content is active, before its assignment). A refused link leaves the new app published and says why; `publish-result.json` records the superseded app, the type and a failure.
- **Status in Intune.** On the result card of a published package, and *Status* in *My packages*: how many devices have the app installed, failed, pending, not installed or not applicable; its assignments and supersedence; and every device, problems first, with the error code and what it usually means (`0x87D1041C`, `0x80070642`, `0x80070652`, `0x80070643`, and the text of Windows for any other `0x8007xxxx`). *Copy report* gives a tab-separated table. It is read with the permission the connection already has (`DeviceManagementApps`): the report functions of Intune (`retrieveDeviceAppInstallationStatusReport`, or the older `getDeviceInstallStatusReport`), page by page, or else an export of the documented report `DeviceInstallStatusByApp`. A refused report still shows the app, its assignments and supersedence. Nothing is changed in the tenant.
- **The publication is tested end to end:** `Publish-ToIntune.ps1` runs in the tests, in Windows PowerShell 5.1, against a local stand-in of Microsoft Graph (creation, upload to "Azure Storage", commit, supersedence, assignment, a refused link). The interface checks of every build render the publishing dialog with the supersedence and the status window.

### Fixed

- The Portuguese summary of the batch window read "1 pulados · 1 publicados"; it now agrees with any number ("Gerados: 4 de 6 · com avisos: 1 · pulados: 1 · com falha: 0 · publicados: 1"). The sample states of the capture mode count as generated.
- An unknown `--if-exists` on the command line became an update; it is now refused with the usage (choices in any case: `supersede`, `createnew`).
- `tools/Render-Screenshots.ps1` stops at once under Windows PowerShell 5.1, which wrote dates the application could not read.

### Documentation

- User guide (English and Portuguese), README and `docs/INTUNE-PUBLISH.md`: supersedence (when to update and when to supersede, the rules of Intune, the limit of 10 apps per chain) and the status, with new captures.

## 2.7.0 - 2026-11-23

Updates that work on company networks, faster and safer packages, and a review of the whole code (packaging, publishing, settings, installation and interface), driven by the logs of a real deployment.

### Fixed

- **"You have the latest version" while a newer one existed.** The check asked the GitHub API, which allows 60 requests an hour per public address without sign-in. Behind a company proxy everyone shares that address, so the limit was often reached, and copies up to 2.6.0 then reported "up to date" (2.6.1 already said that the check failed). The latest version is now read from the `SHA256SUMS.txt` of the latest release on github.com (`releases/latest/download/SHA256SUMS.txt`): it has no such limit and names the zip of the application. The API and the page of the latest release are the fallbacks; a reached limit says when it frees up; every check is logged with its source; the size of the update comes from the download server. The PSAppDeployToolkit check also falls back to the page of its latest release. **Copies of 2.6.0 or older still ask only the API: if one keeps saying "up to date", download this release once.**
- **Apps of the Microsoft Store could not be published.** Intune's `winGetApp` ("Microsoft Store app (new)") exists only in the beta endpoint of Microsoft Graph, and the publication called v1.0. It now uses beta, like the rest of the publishing.
- **No duplicates after a lost answer.** A request that creates something (a Store app, the app registration of the automatic setup) is no longer sent again after a timeout or a 5xx answer: the Store app of the same product id is looked for instead, and a setup run again reuses the registration. A consent or role assignment that was already applied counts as done; a waiting Store app is not reported as failed when one read of its state fails.
- **The list of earlier versions could preselect an unrelated app.** Publishing "Git" offered to update "GitHub Desktop" first. Apps are matched by whole word ("Git 2.45" yes; "GitHub Desktop", or "Notepad++" for "Notepad", no), the app with exactly this name comes first and is the only one preselected (otherwise "Create a new app"), and "same version" is told by the version.
- **Rebuilds failed in IntuneWinAppUtil on long paths.** A second build of the same package went to a folder with a 32-character GUID in its name; in a Documents folder moved into OneDrive the files of the toolkit passed 260 characters, and Microsoft's tool failed after compressing for minutes (100 s lost with Adobe Acrobat Reader). The folder now gets the date and time only (`App_1.0_20261123-080610`), long names are shortened, the longest path is checked before the tool runs (the built-in packager takes over at once), and the Windows Sandbox file has a short name.
- **The built-in packager no longer compresses installers again**: an installer is compressed already, so it is stored as it is (seconds instead of about 100 s for 770 MB, for 0.6% more size). IntuneWinAppUtil blocked by App Control or an antivirus no longer fails the build.
- **Two windows overwrote each other's settings.** Starting the application again opened a second window, and the last one closed wrote its copy of the settings over the other (the Intune connection, for example). A second start now brings the open window to the front.
- **config.json could be lost.** It is flushed to the disk before it replaces the previous one (a power cut could leave a file of zeros), and a damaged file is kept aside (`config.json.bad-…`) instead of being silently replaced by the defaults.
- **Batch:** a second click on Start while signing in started a second batch over the same items, and closing the window during the sign-in ran the batch without a window. Enter in a field no longer starts the batch; publishing states have their colors.
- **Catalog:** a double-click on the scroll bar or on the tick of a row downloaded the selected application; after the database was updated the list kept the old versions (and downloaded them); packaging while another package was being generated downloaded the installer for nothing; the buttons of the details wrap instead of being cut at 1024-1366 px.
- **Settings:** clicking the Intune card while on Settings reloaded the form and threw away what was typed; a refused save (a missing logo) still changed the settings in memory. Home shows its four indicators in two columns below 1150 px, where values like "Not connected" were cut.
- **Kept versions and the detection:** a newer version is looked for with the name the detection uses, so the detection finds what the package kept (a broader name made Intune report a failure at every check). Keeping a newer version with a detection by product code is warned.
- Exit codes above 2147483647 are refused when typed (PowerShell refused them when the package ran). Accented texts of the publishing script arrive intact (Windows PowerShell wrote them in the code page of the console). *Validate* says when it timed out instead of opening an empty window. A cancel interrupts the waits of the publishing script within a second.
- **Uninstall > Remove everything** keeps the packages stored inside the data folder (the "Pacotes" folder of 1.x) and removes the certificate this computer used to connect to Intune.

### Added

- **Keep the same version already installed** (Uninstall step, on by default). A device that already has this exact version of the same product (the same MSI product code, or the same architecture), installed some other way, is not uninstalled and installed again: the package applies its post-install actions and records its mark. In a real deployment of Adobe Acrobat Reader 26.003.22110 the package had removed the identical version for 4 minutes and installed it again for 5, after asking the user to close it. Turn it off to reinstall (to repair a copy, or to apply the switches of the package). The post-install actions also apply to a newer version that is kept.
- **A packages folder inside OneDrive is pointed out** in Settings > General > Folders: every package (the installer and its .intunewin, hundreds of MB for large apps) is uploaded to the cloud.
- **Checks while the window stays open:** every 4 hours the checks of a new version and of the database run again when they are due.
- **Diagnostics in the log:** the environment at start (installed or portable copy, Windows build, culture, proxy to GitHub), the full stack of background failures, and the result of every update check.
- **The publishing script** explains the certificate and session errors (AADSTS700027, 700024, 7000112, 700082) and notes when the app it updates by name was not created by J365 IntunePSApp.
- The application database only comes over HTTPS (it gives the installers and their SHA256); a copy that cannot be read is downloaded again at once. Esc closes the dialogs; the detection test shows that it is running.

### Changed

- pt-BR texts: references to buttons that no longer exist ("Configurar automaticamente"), the command line texts with their accents, "tenant" everywhere, Entra role names, "Aplicativo da Microsoft Store (novo)" and agreement fixes. Labels of the light theme have more contrast.
- Release workflow: a version followed within minutes by a documentation-only push is still published, "Run workflow" on main publishes a skipped version, and the version is read with XPath. Catalog workflow: a 45-minute limit, and no publication of a database with more than 10% fewer applications than the one in use.

### Documentation

- SECURITY (certificate connection, Store catalog, update check), code signing policy, notices, contributing (application log, live tests), building (complete pt-BR), architecture (update check, kept versions), README in both languages and the issue template (application log).

## 2.6.2 - 2026-11-23

### Fixed

- **The batch window hid its applications and its buttons** on ordinary screens: the shared settings took the whole height, so the list and *Generate*/*Close* were out of reach (seen in the interface checks of 2.6.1). The settings now scroll on the left, beside the list of applications, and the actions stay at the bottom at any size of window.

### Documentation

- README in both languages, screenshots of 2.6, the quality review (`docs/QUALITY.md`, 349 automated tests), the publishing guide (batch deploy, apps of the Microsoft Store, notifications), building and security notes brought up to date. Files nothing used any more were removed (`README.en.md`, unused images).

## 2.6.1 - 2026-11-23

The 2.6.0 published first (commit 52a670f) did not have the applications of the Microsoft Store nor the fixes of the update check, which were added to 2.6.0 when it was published again. A copy of the first 2.6.0 does not see a release with the same number as an update: 2.6.1 is that same content with a new number, so **Settings > General > Check now** offers it.

- **Applications of the Microsoft Store:** live search by name or product id (`9PM860492SZD`, Microsoft PC Manager), published to Intune as *Microsoft Store app (new)*, alone, in a batch or with `--batch <product id> --publish`.
- **Nothing seems missing:** the count of matches hidden by "Only supported", and *Search this app in the Microsoft Store* for an application that cannot be packaged.
- **Update check:** a check that could not reach GitHub says why instead of "up to date"; the releases page is used when the GitHub API is blocked or limited.

## 2.6.0 - 2026-11-23

### Added

- **Applications of the Microsoft Store.** The catalog also searches the Microsoft Store live (the msstore source of winget, which the database built from winget-pkgs does not contain), by name or by product id: `9PM860492SZD` finds Microsoft PC Manager, `XPDP273C0XHQH2` finds Adobe Acrobat Reader DC. They are published to Intune as **Microsoft Store app (new)** (Graph `winGetApp`): Intune installs them from the Store and keeps them current, with no package, no detection rule and no download. The details show the description of the Store in the language of the interface and its official logo, which also becomes the icon of the app in the Company Portal. UWP/MSIX apps install in the system context (as Microsoft recommends for the Company Portal), a Win32 app of the Store that only installs per user in the user context. Publishing uses the same connection and choices as packages (an app with the same product id is kept, refreshed or created again; assignment; toasts hidden for silent deployments), alone or in a batch, and from the command line (`--batch 9PM860492SZD --publish`).
- **Nothing seems missing any more.** A search says how many applications "Only supported" hides (MSIX, ZIP, portable), and an application of the database that cannot be packaged offers to search the Microsoft Store for it.
- **Batch packaging.** Tick several applications in the catalog (or use *Add to batch* on the details) and generate their packages at once with the same settings: company name, owner, display mode, Intune notifications and deferral. Logo, colors, dialog style, language and author come from the company defaults. Each installer is downloaded from its official link, checked against its SHA256, analysed and built as in the editor; the window shows the state and progress of each application and can be cancelled. A package that would need a decision is skipped with the reason instead of guessed: an `.exe` whose silent switches the database does not know, or a program name that also matches other applications of the database (they would be uninstalled). Notes are kept for the person who publishes: detection names estimated from the database and dependencies not included. Command line: `--batch id1,id2 [--mode Silent] [--notifications hideAll] [--company <name>] [--out <folder>] [--native]`.
- **Batch deploy to Intune.** The batch can publish each package as soon as it is generated, with the connection of this computer and the same choices for all: what to do with an app of the same name (update it as a new version, create another one, or leave it) and the assignment of the apps it creates (available or required, for a group, all users or all devices). The tenant and the assignment are confirmed before it starts; a failed publication is tried again alone, without rebuilding. Command line: `--publish [--if-exists Update|CreateNew|Fail] [--assign none|available|required] [--assign-to AllUsers|AllDevices|Group] [--group <id>]`.
- **Skipped applications open in the editor** with the installer the batch already downloaded, and **the batch report** (application, version, state, package, details) can be copied as a table.
- **Intune notifications per package and as a company default** (*Automatic*, *Show all*, *Restarts only*, *Hide all*). *Automatic* hides them for silent packages.

### Changed

- **Silent packages no longer block the applications** while they install: PSAppDeployToolkit shows a dialog to whoever starts a blocked application, in every display mode. The applications in use are still closed before the installation.
- **Silent mode no longer notifies the user.** The assignment created by the publication used `notifications = showAll` for every package, so Intune still announced silent installations. It now follows the package (`hideAll` for silent packages by default), and a silent package sets the device restart behavior to *No specific action*. The generated script of a silent package no longer writes deferral, countdown, messages or restart prompt (they were never shown), and the Experience step disables them in silent mode. The manual instructions list the restart behavior and the end user notifications.
- **Fewer repeated fields.** The switch that uninstalls earlier versions was shown on step 1 and on step 5; it now lives on the Uninstall step, and step 1 explains the order with a link there. The detection name and the minimum version follow the Uninstall and Application steps until they are changed on the Detection step.

### Fixed

- **Generic installer icons.** Inno Setup and WiX Burn installers without an icon of their own (WinMerge, .NET runtimes, Visual C++ Redistributable) carry the generic setup icon, which went to Intune and the Company Portal. It is recognised now, with the stock icons of NSIS and the default icon of Inno Setup (22 fingerprints, in the installer, the MSI icon table, the programs read from the cabinet and the installed copy), and the icon of the installed program or the initials tile is used instead. The icon cache is renewed.
- **Switches found in the installer were discarded.** When the database row of an application is a plain `exe` without switches, the switches the analysis found in the file itself (NSIS, Inno Setup, InstallShield, Advanced Installer, Squirrel) were replaced by nothing, so the package (and the batch) treated the installer as unknown. They are kept now, with the custom switches of the row. In a sample of those rows, a third were such installers.
- **Per-user Inno Setup installers** get `/CURRENTUSER`, as winget does: without it, an installer that offers both modes started in administrative mode and failed (or asked for elevation) in the user context. 432 applications of the database pick such a row.
- **.NET Desktop Runtime 10** registers "Microsoft Windows Desktop Runtime 10.x (x64)" (without the " - " of earlier versions): its curated name matched nothing, so the detection never found it. The database builder now warns when a curated name matches none of the names the installers register.
- **"You have the latest version" after a check that read nothing.** When GitHub could not be reached (proxy, the limit of 60 API requests an hour per address, a timeout), the check still recorded its time and Settings said the application was up to date. A failed check now says why, keeps the automatic check of the next start, and offers the releases page. *Up to date* names the version found.
- **Updates where the API of GitHub is blocked or limited.** When `api.github.com` does not answer, the latest version is read from the page of the latest release (`github.com/.../releases/latest`, the address the download button uses), and the files are taken by the names every release has; the SHA256 and the version are still checked before the executable is replaced. The requests ask past the caches of the network.

## 2.5.1 - 2026-11-20

- Track the settings used to generate each new package; block publishing/testing stale output after edits, saving and reopening.
- Save to the current project with Ctrl+S; Save As and Ctrl+Shift+S create another copy. Show the current file and project state.
- Reserve independent output directories, serialize builds within the process, pause editing during builds and release cancellation resources.
- Load package history asynchronously with cancellation, sort by date/name/updates and explain empty search results with a clear-filters action.
- Separate app name/version in package cards; use a warning title and disable publishing/testing when rebuilding is required.
- Reject invalid numeric input before saving or generating; invalidate superseded catalog searches immediately.
- Validate with 292 automated tests and interface regression checks. Documentation includes fresh 2.5.1 screenshots in both languages and direct download buttons.

Live-tenant validation remains pending. See [the quality review](docs/QUALITY.md) for scope and limitations.

## 2.5.0 - 2026-11-20

- Intune names no longer append the version: the application name and version go to separate fields. Generated installation titles and previews use the app name only. Package filenames still contain the version.
- Editable developer, owner and privacy-policy URL, persisted in projects and included in metadata and manual instructions. Developer defaults to publisher, owner to company. The catalog builder imports the manifest PrivacyUrl when present; no URL is invented.
- HTTP(S) URL validation before generation. Old projects remain readable; optional fields absent from older packages do not overwrite tenant metadata.
- Editor header separates version into a badge. Improved dark surface contrast, consistent input backgrounds, visible input focus, and explicit name/version/owner fields in the review step. Ctrl+S, Ctrl+O and Ctrl+N operate in the editor, guarded during builds and modal overlays.
- Atomic JSON saving uses unique staging files and serializes replacements within the process; concurrent saves no longer share a temporary file. Failed staging files are cleaned up.
- Regression coverage for metadata generation, invalid URLs, old project compatibility and concurrent saves.

Existing apps in a tenant are not renamed by installing this release. Regenerate the package and explicitly select the existing Intune app to update it, or edit its name in Intune. Review the target before publishing: older apps may still have a version in their name.

## 2.4.5 - 2026-11-20

### Why this version

A test of the Adobe Acrobat Reader package in a real tenant raised three points. The preview of the welcome dialog did not show what a required installation shows: its sentences were the application's own, it listed every program of the package, and its buttons were in the wrong order. The generation of a package showed no progress, only a bar that moved without saying how far it was. And the publication failed again, now with the subscription checked: the Intune subscription of the tenant had expired or been suspended, and the application did not say which plan it found. This version shows the dialog the toolkit draws, the progress of every step, and the plans of the tenant with how to reactivate them. It also lets the package be validated in Windows Sandbox the way Intune runs it, and lets the validity of the certificate of the connection be chosen (at least six months).

### Added

- **Progress of the generation.** One bar for the whole build, with the step, the percentage, the time spent and an estimate of the time left. It also shows on the status bar and on the button of the application in the taskbar. The copy of the installer, the creation of the .intunewin (by the bytes for the built-in packager, by the files written for IntuneWinAppUtil), the check of the package and its hash say how far they are. When IntuneWinAppUtil fails, the built-in packager carries the bar on from where it stopped. A cancel waits for IntuneWinAppUtil to end before its files are removed.
- **The preview is the dialog of the toolkit.** Its texts come from the string table of PSAppDeployToolkit, in the language of the dialogs. Its layout is the toolkit's:
  - the accent sidebar and the card;
  - one row per application (the toolkit groups the programs of an application), with the program under its name;
  - *Remaining Deferrals 3*;
  - the accent button on the left and *Defer* on the right.
  Three moments of a required installation can be shown: an application of the list open; none open (in the automatic mode the dialog still appears, to install now or defer); and the last notice after the deferrals (no *Defer*, the countdown, then the programs are closed). When the dialog does not appear, the preview says why: the silent mode, the discreet mode with nothing open, or nothing to close and no deferral. The note says what happens in a required installation:
  - the dialog appears at the bottom right of the screen, over the other windows, for the user signed in;
  - with nobody signed in, the installation is silent;
  - no answer within 55 minutes counts as a deferral.
- **Test in Windows Sandbox like Intune.** The package of an app installed for the device runs as SYSTEM, through a scheduled task as the Intune Management Extension does. PSAppDeployToolkit then shows its dialogs to the signed-in user exactly as in a required installation, deferrals included. The task runs at normal priority, like the Intune Management Extension. A run stopped at the time limit ends with its installer and everything it started. `Test-Install -AsUser` runs it as the administrator of the sandbox, as before.
- **The plans behind *Check the subscription*.** The result lists the plans of Intune found in the tenant, with their status and date, for example *Microsoft Intune Plan 1: suspended (assigned on 21/10/2026)*. It then says how to fix it: *Billing > Your products* for a subscription that ended (the button becomes *Reactivate in Microsoft 365*), and the *Marketplace* for a tenant without Intune. It also notes that a trial that ended usually cannot start again, and that the users of the devices need an Intune license as well. Settings and the publishing dialog say what was found.
- **Validity of the certificate.** The connection window offers 6, 12 or 24 months for the certificate of the application, right under its option (12 by default, as before). The choice is remembered and used again to renew it. When a policy of the tenant limits how long the credentials of applications may last, Entra ID's refusal is explained, with a shorter validity to choose, and the certificate made for it does not stay on the computer.

### Changed

- **Publishing (`Publish-ToIntune.ps1`)**, after an independent review against Microsoft Graph and the IntuneWin32App module:
  - The upload to Azure Storage retries up to 8 times, 5 to 30 s apart (or what Retry-After asks), and renews the upload address when it is old or refused. A renewal that fails counts as a failed attempt.
  - The block list, which ends the upload, is retried the same way instead of failing the whole publication.
  - Reads of Microsoft Graph are retried after a dropped network or an HTTP 500/502. A failed sign-in is reported at once instead, and a cancel is honoured while a retry waits.
  - The *error* state of the content ends the wait at once.
  - The creation of the app is not sent again after a time-out, which could create a second app. After a time-out or a service error, an app it created anyway is found and removed; a refusal created nothing, so then nothing is looked for.
  - An update keeps the icon of the app when the package has none.
  - The assignment waits until Intune reports the app as published.
  - Delivery optimization is only set in the global cloud.
  - When Intune keeps the install context of an existing app, the rest is still updated.
- **Faster checks of large packages.** The check of the .intunewin reads its content once (HMAC, decryption and digest together), and the built-in packager encrypts in one pass.

### Fixed

- **Texts the package never shows.** The preview showed sentences of its own (*"Os seguintes aplicativos precisam ser fechados..."*, *"Você pode adiar a instalação mais 3 vez(es)"*).
- **Every program of the package was listed.** The preview showed *Adobe Acrobat Reader (AcroRd32)* and four more rows, where the toolkit shows one row.
- **The buttons were in the wrong order.**
- **The preview did not follow the language of the dialogs or the countdown.**

## 2.4.4 - 2026-11-20

### Why this version

Two reports from a real tenant. An Adobe Acrobat Reader package (an .exe) was generated with the warning *"No uninstall switches for the .exe"* and a question before generating, although the catalog knows that this installer puts an MSI on the computer and how to remove it. And publishing with the app certificate failed with *HTTP 401 (UnknownError)*: the message showed the raw JSON of Intune cut in the middle, the dialog said *"Could not connect to Microsoft Intune"* although the connection worked, and the causes were a guess. Intune answers 401 to every request of a tenant without an active Intune subscription, whatever the connection: the application now checks that for certain.

### Added

- **Does the tenant have Intune?** The administrator's sign-in of the setup also reads the subscriptions of the tenant (`Organization.Read.All`, read only, nothing kept): Microsoft Intune active, only *Basic Mobility and Security* (every Microsoft 365 tenant has it, and it does not deploy Win32 apps), an Intune subscription that expired or was suspended (a trial that ended), or none. When Intune is missing, the connection window says so at once, instead of retrying for two minutes, with *Activate Intune in Microsoft 365*. For a connection set up before, **Check the subscription** (in Settings, the publishing dialog, the card of a package and the connection window) signs in an administrator in the browser and reads it; it is offered whenever Intune refuses. Intune answering a request proves the subscription too, until Intune refuses again (a trial may have ended since); a reading of the plans stands over a refusal for a day (a grant may still be on its way). Plans of the Intune service that the application does not know leave the answer open instead of guessing.
- **The state shows everywhere:** the sidebar and the home page say *Tenant without Intune* or *Intune refused the access* instead of a green *connected*; Settings explains it, with *Check again* and *Activate Intune in Microsoft 365*; the card of a package says before the upload that Intune will refuse the publication.
- **A setup program that installs an MSI is removed by its product code.** When the catalog gives the product code of the MSI an .exe installs (Adobe Acrobat Reader, InstallShield setups), the package removes it with `Uninstall-ADTApplication -ProductCode ... -ApplicationType 'MSI'` (msiexec /x) before the removal by name, in the uninstallation and in the removal of existing versions. No uninstall switches are needed, so the warning and the question before generating are gone; the analysis, the *Uninstall* step and the log say how it is removed. Only a Windows Installer product with that code is touched; bundles (burn), NSIS, Inno Setup and Squirrel never count as one, by the catalog or by the file itself. Before installing, the product is found by its code as well as by its name. Outside the catalog, a code typed for the detection keeps the warning about switches. Detection keeps the name and version, since some vendors change the code with each version.

### Changed

- **A refusal of Intune says what happened, in the language of the application.** The publishing dialog no longer says *"Could not connect"* when the connection worked: its card says *Intune refused this connection*, with the cause (one, for certain, when the subscriptions are known) and what identifies the request for Microsoft support (the request and its Activity ID). The card of a failed publication says *Intune refused the request (HTTP 401)* with the same explanation, instead of the English text of the script. When Intune says more than *An error has occurred* (a missing scope, for example), its sentence is shown as well.
- Only an answer of Microsoft Graph counts as a refusal of Intune: an HTTP 403 of the upload (an expired storage link, a proxy) keeps its own message. The HTTP 400 *Request not applicable to target tenant* that Microsoft Graph gives a tenant without Intune counts as one.
- The causes of a refusal follow what is known of the tenant: without Intune nothing about the connection matters; with Intune active and the permission in the token, only time is left (a permission or a subscription activated a moment ago).
- *Ask*, in the publishing dialog, says what it does (it shows the Intune apps with the same name first) instead of *"Ask in the PowerShell window"*.
- `Publish-ToIntune.ps1` puts what to check on its own line, the subscription of the tenant first.

### Fixed

- **The error of Intune came as raw JSON cut in the middle.** Intune can nest its error twice (`{"ErrorCode":...,"Message":"{\"_version\":3,\"Message\":\"...\"}"}`): every level is opened now, in the application and in the script, without the empty operation id and the internal address of Intune. A message cut short is still read.
- **A package of Adobe Acrobat Reader (64-bit) could uninstall Acrobat Pro or Acrobat 2020.** Its name in the database was `Adobe Acrobat*`, which also matches Acrobat 2020, Acrobat Pro and the 32-bit Reader (the *Uninstall* step warned about it): with *Uninstall any version already installed* on, they were removed before the installation. The name is now `Adobe Acrobat (64-bit)`, the name of the 64-bit application, and the package no longer removes earlier versions, since Adobe's installer updates the 64-bit Reader in place. It applies with the database built when this version is published.

## 2.4.3 - 2026-11-19

### Why this version

After the app registration was deleted in Entra ID, the application could neither sign in nor be disconnected: Entra ID showed its error in the browser and never came back to the application, which waited five minutes with every button disabled, and *Sign out* only appeared with an open session, so the saved registration could not be cleared to start over. The connection also had too many ways to be changed (the connection window, a card to type the registration, a certificate button, the fields of the publishing dialog), each with its own rules. This version makes the connection one thing, with one way in and one way out.

### Changed

- **One connection at a time, changed only when the new one works.** The automatic setup with an account, a connection code and Azure Cloud Shell try the registration and keep it once the sign-in worked; a cancel or a failure leaves the connection in use as it was, the session included. The certificate takes over after its first token. Replacing the certificate with a connection of an account asks first, and the certificate goes only when the new connection can read Intune: if Intune refuses the account (no active role, no license), the certificate stays in use and the window says so. A connection being tried lives in memory only, so a save in the middle of it, or the application closed, never writes it, and a problem found while trying a registration never shows on the connection put back.
- **Settings > Microsoft Intune is one card with clear states:** not connected (*Connect to Intune*); a registration without a session (*Sign in*); connected with an account (*Test connection*, *Switch account*, *Copy connection code*, *Change connection*) or with the certificate (*Test connection*, *Copy connection code*, *Change connection*, *Renew the certificate* near its end); something wrong with the registration or the certificate (*Connect again*). **Disconnect** is there whenever anything is saved: it deletes the session, the certificate with its key and the registration saved on this computer, so a new connection starts from the beginning (the registration in Entra ID is not changed). While a sign-in waits for the browser, **Cancel**.
- **Removed as redundant:** the card to type the registration in Settings (the connection window has *Use an existing registration*, with a code or the IDs), the *Connect with a certificate* and *Use the certificate of this PC* buttons (the certificate is the first way of the connection window), and the tenant, application ID and device code fields of the publishing dialog (it uses the connection of this computer; *Copy command* and *Run in a PowerShell window* stay).
- The connection window shows three ways (with an app certificate, with my account, an existing registration); Azure Cloud Shell is a link under them, for tenants that block the automatic setup.

### Added

- **A deleted registration is found before a browser opens:** a quick question to Entra ID (a device code request that is not used) answers *"application not found"* at once, so the sign-in stops with the explanation instead of waiting on the error page of Entra ID.
- **A check at start-up:** when the registration was deleted or disabled in Entra ID, or the certificate is no longer registered, Settings says *The connection needs attention* (with *Connect again* and *Disconnect*) and the card on the sidebar says *Check the connection*. A failure of the moment (network, proxy, a busy server) never drops a session. The publishing dialog and the card of a generated package offer *Connect again* in the same cases. A certificate that 2.4.2 kept beside a user connection (*Use the certificate of this PC*) is removed, since nothing reaches it any more.

### Fixed

- After the registration was deleted in Entra ID, there was no way to disconnect or to set the connection up again.
- A sign-in started in Settings could not be cancelled.
- A delegated setup whose sign-in was cancelled left a registration saved without a session.

## 2.4.2 - 2026-11-19

### Why this version

Publishing from the application failed in a real tenant. First, the search for earlier versions of the app asked Intune for a property that only Windows (Win32) apps have, and the dialog stopped with *"Could not connect to Microsoft Intune: ... Could not find a property named 'displayVersion' on type 'microsoft.graph.mobileApp'"*. Then Intune refused the account itself (HTTP 401 *"Forbidden"*): Microsoft Graph accepted the sign-in, but the account had no active Intune role (PIM) or no Intune license, and the message pointed at the app registration instead. The connection also depended on the sign-in of a user (delegated permission). This version fixes the search, explains every refusal of Intune and adds a modern connection with no user and no secret: an app certificate.

### Added

- **Connect with an app certificate** (*Connect to Intune > Automatic with an app certificate*, recommended; also *Settings > Microsoft Intune > Connect with a certificate*). The registration *J365 IntunePSApp* gets `DeviceManagementApps.ReadWrite.All` as an **application permission** too, granted by the administrator during the setup (an app role assignment of Microsoft Graph; it takes a Global Administrator or Privileged Role Administrator), and the public part of a **certificate created on this computer**: RSA 2048, one year, its key in the **TPM** when there is one (otherwise in the Windows key store), never exportable, for the current Windows user only. Every token request is a short assertion signed with that key (PS256 with the SHA-256 thumbprint, as Microsoft recommends; the signature is checked before it is sent, and a key that signs PSS another way, such as some TPMs, uses RS256). Publishing then needs no sign-in and does not depend on the role, the PIM activation or the Intune license of an account. The setup keeps every other permission and key of the registration and removes expired keys it added. A new certificate becomes the connection only once it obtained a token: a renewal keeps the certificate in use working until then, *Try again* after a slow activation retries the sign-in only, and a cancelled or abandoned setup removes the new certificate. Then the application proves the connection by reading Intune. The delegated permission stays, so technicians can still connect with their own accounts.
- **`Publish-ToIntune.ps1 -CertificateThumbprint`**: the script signs in as the application with the certificate of the current Windows user (read through .NET, no dependency on the `Cert:` drive), renews the token by itself during long uploads, and the application passes it for publications inside the app, *Copy command* and *Run in a PowerShell window*. Checked in Windows PowerShell 5.1 against a stand-in that verifies the signature, and a full publication (create, upload, commit) with the certificate against the local Intune stand-in.
- **The publish card of a generated package**: *Publish to Microsoft Intune*, highlighted, with the connection it will use and *Publish now* (or *Connect and publish*, which opens the connection first when nothing is set up). *Open folder* and the tests moved below it.
- **Publish to Intune when done** (next to *Generate package*, remembered): the publication opens as soon as the package is generated.
- **Refusals of Intune explained.** When Intune refuses a request that Microsoft Graph accepted (HTTP 401 or 403 *"Forbidden"*), the connection window, *Test connection*, the publishing dialog and the result of a publication list what to check, read from the token in use: the delegated permission, an active Intune role (with a shortcut to PIM), an Intune license or *Allow access to unlicensed admins*, the Intune subscription of the tenant, and the certificate as the way around; for the certificate, the application permission and the tenant. The script prints the same causes.
- *Settings > Microsoft Intune* shows the certificate in use (thumbprint, expiry, TPM or key store), warns a month before it expires, and *Remove the certificate from this PC* deletes it with its key (after a confirmation); a certificate whose key is gone (a cleared TPM) shows as not usable. Switching to a user connection (a code, your account, another registration) never deletes the certificate: *Use the certificate of this PC* goes back to it without an administrator. In the publishing dialog the tenant and the registration come from the certificate. The permission is shown as delegated or application.

### Changed

- *Publish to Intune* is no longer labelled preview (dialog, card, script, summary).
- The connection window offers four ways: *Automatic with an app certificate* (recommended), *Automatic with my account* (delegated), an existing registration, Azure Cloud Shell. The roles asked for before the setup follow the way chosen.
- The error of Intune keeps its sentence and the ids for support but no longer its internal address; errors of the script show the request without its query string and with the error code (`HTTP 401 (Forbidden)`). Toasts of a publication are short; the card keeps the whole text.
- The security notes of *Settings > Microsoft Intune* describe both connections.

### Fixed

- **The search for earlier versions** asked for `displayVersion` on the list of every app, which Intune refuses; it now reads the Win32 apps without a selection. A search that fails for another reason no longer stops the publication: the dialog asks what to do with an app of the same name.
- A network failure while renewing the session signed the user out (since 2.4.1 the network error carries a code that the renewal treated as an expired session).
- The row of *Generate package* wraps on narrow windows instead of cutting the switches off.

## 2.4.1 - 2026-11-19

### Why this version

Smart App Control (Windows 11) blocked 2.4.0 with *"we couldn't verify its publisher"*. It asks Microsoft's cloud service about every program and, when the file is unknown, accepts it only with a valid digital signature; every new version is a new, unknown file. No change inside the program can get past it: the releases have to be signed. This version makes signing possible with the identities an individual open-source author can actually obtain, and makes the rest of the application behave well on computers with such policies.

### Added

- **Release signing with SignPath** (free for open-source projects through SignPath Foundation): the workflow uploads the executable, waits up to an hour for the manual approval, checks the signature and only then zips, hashes and attests. Enabled by the repository variables `SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG`, `SIGNPATH_SIGNING_POLICY_SLUG`, `SIGNPATH_EXE_CONFIGURATION` and the secret `SIGNPATH_API_TOKEN`. Azure Artifact Signing stays available.
- **The companion scripts are signed too** (`Publish-ToIntune.ps1`, `Sandbox-Test.ps1`; SignPath with `SIGNPATH_SCRIPTS_CONFIGURATION`, or Azure Artifact Signing) before the build embeds them, so they keep full PowerShell where App Control restricts unsigned scripts. The application writes them into the packages byte for byte, so the signature stays valid (checked with a throw-away certificate: identical bytes, and a single changed character breaks it); a fork that changes their text drops the signature block instead of leaving an invalid one.
- **`tools/Assert-Signature.ps1`**: a release with signing configured stops unless the executable and the scripts carry a valid, timestamped signature.
- **Release notes say who signed** the executable (or that it is not signed yet, with the link to `docs/SIGNING.md`), link the code signing policy, and carry the SignPath attribution when SignPath signed it. The release zip includes `CODE_SIGNING_POLICY.md`.
- **`tools/Sign-Release.ps1`**: signs a published release (or a local zip) with a certificate of the signer's computer: a Certum "Open Source Developer" certificate in SimplySign, any OV/EV token, or a `.pfx` of a company's internal authority for App Control allow-lists (key loaded in memory only). It checks the downloaded files against `SHA256SUMS.txt`, signs with SHA-256 and an RFC 3161 timestamp (`signtool` when the Windows SDK is installed, otherwise Windows' own signing API), checks the signature, rebuilds the zip and the checksums and, with `-Upload`, replaces them in the release. Run end to end on a local zip with a throw-away certificate and DigiCert's timestamp server.
- `CODE_SIGNING_POLICY.md` (what is signed, roles, privacy; linked from the README and every release, as SignPath Foundation asks), and `docs/SIGNING.md` rewritten: how Smart App Control decides, a comparison of the ways to sign (SignPath Foundation, Certum, Azure Artifact Signing, Microsoft Store), step by step for each, the answers for the SignPath application, example artifact configurations, signing for a company's App Control policy, and what to do until a release is signed.
- Settings > About shows whether the executable carries a valid signature, and whose.
- The local tests, the detection test and publishing inside the application detect a Windows PowerShell restricted by App Control (Constrained Language Mode, where unsigned scripts cannot call .NET) and say so, instead of failing with an obscure error; the restriction is written once in the log.

### Changed

- The update inside the application accepts a new version signed by any publisher of the project (SignPath Foundation, the author, Jornada 365), compared without accents and punctuation, so the signing service can change without breaking *Update now*; a foreign or missing signature is still refused once the running copy is signed.

### Fixed

Found reviewing the 2.4.0 changes:

- **"Keep a newer version" compared with the wrong version** when the minimum version of the detection was lower than the package's (package 2.5.0, minimum 2.0): a copy older than the package (2.3) counted as newer and was kept instead of updated. It now compares with the version the package installs. Checked inside PSAppDeployToolkit 4.1.8: 2.3 installed by hand is updated to 2.5.0.
- **Connecting with a code, IDs or Azure Cloud Shell no longer ends a working connection** before the new one works: the new registration is saved only after its sign-in succeeds, so a wrong code, a cancel or a failure leaves the previous registration and session as they were. The same for *Sign in* in Settings with IDs typed by hand; *Save* in Settings with another registration ends the session of the old one, as the rest of the application does.
- **No package with unsaved changes is replaced without a question** by *Update to the newest version* (Packages) or by an installer of another application (dropped, picked or from the catalog). New defaults saved in Settings, or another output folder, no longer mark the open package as changed.
- **Closing for an update, an installation or an uninstall** asks about unsaved changes and waits for a running build before the step starts, instead of asking while the application was already closing (when the answer no longer mattered); the window size and position are always kept.
- **Connection failures**: a timeout of Microsoft Graph is reported as a failure, with the network as the likely cause, instead of looking like a cancel; the network cause is offered only for network failures (no answer, timeout, HTTP 429 and 5xx), not for refusals such as HTTP 400 or 403; a failure at the very start of the automatic setup marks the right step.
- **A toolkit copy that fails the signature check before a build** (changed or damaged on disk) is removed and installed again from the official release, instead of making every build fail.
- **Environment variables** set by a package (PATH entries too) reach the signed-in user's Explorer and the rest of the deployment right away (`Update-ADTEnvironmentPsProvider`, `Update-ADTDesktop`), not only after the next sign-in. Checked inside PSAppDeployToolkit 4.1.8.
- The icons of the quick actions in the editor follow a change of theme.

## 2.4.0 - 2026-11-19

### Added

- **Connection window.** *Connect to Intune* (Settings, sidebar, publishing dialog) offers three ways: the automatic setup, a registration that already exists (a *connection code* `J365-CONNECT tenant=... client=...` that an administrator copies in Settings, or the two IDs) and **Azure Cloud Shell** (a Bash or PowerShell command that creates the same registration with the Azure CLI, already authorised in every tenant, and prints a connection code). Every step is listed with its state; a failure names the step and lists the likely causes with their action (try again, activate a role in PIM, try another account, use Azure Cloud Shell, open or copy the consent link, copy the details). The administrator account can be typed beforehand (login hint).
- **Themes.** Light, dark or same as Windows (*Settings > Appearance*, or the sidebar button), applied live. The WPF Fluent controls use the brand accent instead of the Windows accent colour; dialog windows draw their title bar in the theme; Windows 11 rounded corners and a dark frame in the dark theme.
- **Redesign.** New palette and typography, sidebar with the Intune connection and a compact database card, catalog search from any page (Ctrl+K), Home with clickable indicators, Settings in sections (General, Appearance, Company, Defaults, Microsoft Intune, Components, About), toasts as cards.
- *Keep a newer version that is already installed* (step 5, on by default): a package that finds a newer version of the application keeps it, writes its mark and returns success, instead of downgrading it.
- The editor asks before *New*, *Open project*, a dropped project or *Reopen* replace a package with changes that were neither saved nor generated, and so does closing the application.
- Publishing: *Cancel* asks the script to stop at its next safe point (`-CancelFile`); it is killed only if it does not stop within 90 seconds.

### Fixed

- **Microsoft's "sign-in cancelled" answer during the setup was a dead end.** `access_denied` with `error_subcode=cancel` is recognised and explained (closed consent screen, account without an active administrator role, tenant that blocks or saturated Microsoft Graph Command Line Tools); a sign-in that may not create applications is reported as such (HTTP 403 of Microsoft Graph); AADSTS7000112 is explained. The page the browser shows after the sign-in says what to do.
- **Downgrade of applications that updated themselves.** The detection accepted only a package mark whose version reached the minimum, so Firefox 134 with the mark of package 132 was "not detected" for package 133, which then removed 134 and installed 133. A mark of any version now counts (the version is checked on the installed application).
- **False "uninstalled".** An `.exe` that registers no silent uninstaller was skipped by the toolkit, the mark was removed and the package returned 0. The uninstallation now checks that nothing matching the name is left (with a short wait) and fails otherwise, keeping the mark.
- **Updating an app in Intune changed it before its new content existed.** The settings and the detection were sent first, then the content; a failure in between left the old content with the new detection. The new content is now uploaded and committed first, and one change switches settings, detection, version and content together.
- **Cancelling a publication** killed the script, which could leave a half-created app; the script now removes it.
- "Set environment variable" with *Path* (or *PSModulePath*, *PATHEXT*, or a value that refers to the variable itself) replaced the whole value with the literal text (for example `%PATH%;C:\Tools`) and could drop System32 from the PATH of the devices. The entries are now appended, and the value keeps its variables (REG_EXPAND_SZ).
- The PSAppDeployToolkit template had to be signed only in theory (a warning was logged). The module and the launcher must now have a valid signature of the toolkit publisher, checked when the template is installed and before every build.
- Typographic double quotes in the company name cut it short in the dialogs (PowerShell takes them as quotes when the toolkit expands its config).
- A failed removal of the previous version left its exit code behind and made the installation report a failure.
- The *Uninstall application* action did not wait for uninstallers that run from a copy of themselves (`-WaitForChildProcesses`).
- Publishing behind a proxy that asks for the Windows sign-in (NTLM or Kerberos) failed with HTTP 407.
- The *Website* button of the catalog opened any scheme; only http and https now.

## 2.3.0 - 2026-11-19

### Added

- **Connection to the tenant, with the app registration created automatically.** *Settings > Microsoft Intune > Set up automatically* (also in the publishing dialog): an administrator signs in in the browser (Microsoft Graph Command Line Tools, `Application.ReadWrite.All` and `DelegatedPermissionGrant.ReadWrite.All`, for this setup only) and the application creates the registration *J365 IntunePSApp*: single tenant, public client with `http://localhost`, no secret, only the delegated `DeviceManagementApps.ReadWrite.All`; then the enterprise application (retrying through the replication delay) and the admin consent for the organisation. A registration from an earlier setup is found and repaired. Without the right to consent, the registration is kept and the admin consent link is shown. Manual registration keeps working.
- **Session remembered.** Sign-in with authorization code and PKCE on a loopback port; the refresh token is stored encrypted with DPAPI for the Windows user (`intune-session.dat`); *Test connection* and *Sign out*. Sign-in errors are explained in plain words (consent, redirect URI, public client, Conditional Access, wrong tenant...).
- **Publishing inside the application.** With the session open, *Publish to Intune* runs the package's script without a window: the session goes in an environment variable of that process only, the steps are shown translated, with the upload progress, and can be cancelled. The script gained `-AppId` and reads the session from `J365_GRAPH_REFRESH_TOKEN`.
- **A new version updates the app already in Intune.** The dialog lists the Win32 apps whose name starts with the name of the application ("7-Zip 25.01" for a "7-Zip 26.06" package): update one of them (its assignments are kept) or create a new app.
- **Display modes:** *Automatic* (dialogs whenever a user is signed in; generated with `NoProcessDetection`), *Discreet* (the toolkit's own Auto), *Interactive*, *Silent*.
- **Live preview of the dialog in Settings**, in the Fluent or the Classic style, and the Classic style in the editor preview. Accent colour swatches in Settings.
- Home: the Intune connection is one of the indicators (opens Settings > Microsoft Intune).
- Release workflow: optional code signing with Azure Trusted Signing before zipping, hashing and attesting ([docs/SIGNING.md](docs/SIGNING.md)); `SECURITY.md` goes into the release zip.

### Fixed

- **The branded PSAppDeployToolkit dialogs did not appear when the package ran from Intune** (only Intune's notification). In the toolkit's Auto mode, a list of applications to close with none of them running turns the deployment silent; *Automatic* now keeps the dialogs whenever a user is signed in, and stays silent with nobody signed in and during OOBE/ESP.
- **Dialog style and accent colour in Settings had no visible effect**: they only applied to new packages. Saving Settings now updates the package open in the editor wherever it still had the previous defaults (what was changed in it is kept), and the preview shows the result.
- Side-by-side products (.NET 8 / 9 / 10 desktop runtime, .NET runtime, ASP.NET Core, Visual C++ 2015+ per architecture, VC++ 2013) have their own uninstall pattern, and the package mark of a database package is keyed by its database id, so one version no longer satisfies the detection of another or gets uninstalled with it.
- Two rows of a database entry with the same file name (x64 and ARM64 of Zoom) no longer overwrite each other in the download folder.
- Updating or importing the database while Settings is open no longer throws away what was typed and not saved.
- The output folder of Settings is used by every package (projects kept the folder they were first built in, or a folder of another computer).
- Per-user packages: shortcuts go to the user's own desktop and Start menu and environment variables to the user scope; actions that need an administrator (services, scheduled tasks, HKLM, all profiles, dependencies, .reg) are flagged.
- "Check the free disk space" works when no welcome dialog is generated.
- "Show a message" that waits for OK no longer ends the deployment when nobody answers (`-NoExitOnTimeout`).
- "Save as the company default" in the editor validates the colour and the logo before saving.
- Opening a project while a package is being generated says so instead of doing nothing.
- MSI read errors are in the language of the interface; the installer language preferred by default follows Windows.
- The application refuses an update not signed by the same publisher once releases are signed.

## 2.2.0 - 2026-11-19

### Added

- **Update from inside the application.** Home and *Settings* offer **Update now** when a new version is out: the release zip is downloaded with progress (it can be cancelled), checked against `SHA256SUMS.txt` of the release, the new executable is checked for its version, put in place of the running one and the application restarts in the new version ("updated to 2.2.x, it was 2.2.0"). A running executable cannot be overwritten but can be renamed: the current one becomes `….exe.old` and is removed at the next start; on failure nothing changes. Works for the portable copy and the installed copy (*Installed apps* shows the new version). README and other files that came with a portable copy are refreshed too. Command line: `--update` and `--update --check` (exit code 10 when a newer version exists). `J365_UPDATE_API` points the check to another server (internal mirror, tests).
- **Package mark.** A generated package writes `HKLM\SOFTWARE\J365\IntunePSApp\Apps\<application>` (HKCU for per-user packages; 64-bit view) when the installation (or repair) finishes, and removes it after the uninstallation. The detection script requires the mark with a version equal to or higher than the minimum. On by default (*Require the mark of this package*, Detection step); the review step warns when it is off and existing versions are removed.
- *Test on this computer* tells "installed here, but not by this package" (Intune would run the package) apart from "not installed".
- Home tells when the installed copy is older than the copy you are running, and updates it with one click.

### Fixed

- **Intune reported the application as installed and the copy already on the device was never removed** (reported with 7-Zip). Intune runs the detection rule before the package; a rule by name and version also matched a copy installed some other way, so the package, and its removal of existing versions, never ran on those devices. The package mark fixes it.
- **Removing an existing version did not wait for uninstallers that hand the work to a copy of themselves** in `%TEMP%` and exit at once (7-Zip, NSIS): the new version could be installed while the old one was still being removed. EXE removals now wait for the child processes.
- **Generic icon for MSI files without an icon of their own** (7-Zip). The program the package installs (the target of its shortcuts, otherwise its largest program) is read from the cabinet, embedded in the MSI or next to it, with `expand.exe`; nothing is installed. When even that has none, the icon of the copy installed on the computer (its *DisplayIcon*) is used before the tile with the initials. Icons are cached, and the editor reads them in the background.
- **Updating the installed copy failed while it was open** ("the installed copy is in use"). It is now replaced by renaming the running file; the open window is asked to close first and keeps the old version until it closes. The installed copy also fixes the version shown in *Installed apps* when it starts.
- The Windows Sandbox test window printed "Detected: Detected: ...".

### Changed

- Home banner: the Jornada 365 logo in its version for dark backgrounds, transparent, without the white box. The README uses the dark version of the logo in GitHub's dark theme.
- Packages generated by 2.2 run once more on devices where the application came from an older package (no mark yet): they reinstall the same version and write the mark. Turn the mark off for an application that is already deployed everywhere if you do not want that.

## 2.1.3 - 2026-11-19

### Added

- **Look-alike applications.** The Uninstall step shows which other applications of the database the program name also matches ("7-Zip*" also matches 7-Zip ZS; "KeePass*" would match KeePassXC). Where one of them is installed it would be uninstalled before the installation and would count for the detection rule.

### Fixed

- The built-in packager keeps its two working copies in the application's temporary folder instead of next to the package (often a synchronised OneDrive folder), stops as soon as the build is cancelled, and writes zip entries with "/" like Microsoft's tool.
- A download that fails for good, or is cancelled, no longer leaves a `.part` file; a server that never answers fails after 60 seconds instead of waiting forever.
- "Remove desktop shortcut" and "Delete file" treat names with brackets (`App [x64].lnk`) literally, unless the name uses `*` or `?` on purpose.

### Changed

- README cover images show the current application.

## 2.1.2 - 2026-11-19

### Publish to Intune, rewritten

- **The script talks to Microsoft Graph directly.** The community module it depended on is gone: nothing is installed on the administrator's computer. That module failed on Windows set to day-first dates (pt-BR, en-GB...), reported a failed sign-in as "connected" and could leave an empty app in the tenant.
- **Truthful outcome.** The script writes `publish-result.json` on every exit path and the result card shows it, with an *Open in Intune* link. Exit codes: 0 published, 1 failed, 2 cancelled.
- **No orphan apps.** If anything fails after the app was created, the incomplete app is deleted again.
- **An app with the same name** is detected before anything is created: ask, stop, update the existing app (assignments kept) or create another one.
- **Optional assignment** when publishing: available or required, for all users, all devices or a group. Off by default; a tenant-wide required assignment asks twice.
- **Validate package** button and a clear explanation for the usual sign-in errors (consent, redirect URI, public client, Conditional Access).
- Only one permission is requested (`DeviceManagementApps.ReadWrite.All`); sign-in is authorization code with PKCE in the browser, or a device code.
- Windows 11 23H2 can be chosen as the minimum operating system.
- Packages generated by older versions get the new script the next time *Publish to Intune* is used.
- Still labelled **preview**: every step was run against a local stand-in for Entra ID, Graph and Azure Storage that verifies what is sent (including MAC, IV and digest of the uploaded content), but not against a real tenant.

### Application icons

- **Every package has an icon**, in `Intune\AppIcon.png`, and nothing has to be downloaded for it: the icon chosen in the editor (new field on the Application step), the icon inside the installer, or a generated tile with the initials of the application.
- **Icons are now read from MSI installers** too (the product icon of the Icon table).
- The icon is shown in the editor header and in the package lists, used by the publishing script and, when there is no company logo, by the PSAppDeployToolkit dialogs.
- Changed: when the installer has no icon, the company logo is no longer used as the application icon in Intune (every app looked the same in the Company Portal); the generated tile is used instead.

### Interface

- Home: the banner shows the Jornada 365 logo. Sidebar: the credits card is back to text only. *Settings > About*: photo of the author, who he is and his LinkedIn.

### Fixed: generated packages

- **Detection never matched names or paths with accents** ("Aplicação" was written as "Aplicacao"). Name patterns now use a one-character wildcard for such letters and file paths are written as exact characters.
- **"Run PowerShell" action:** code is written exactly as typed; here-strings no longer break the script and multi-line strings keep their content. Valid code with braces inside strings is no longer rejected.
- **"Continue on error" really continues:** a failed program in an action no longer makes the whole deployment report a failure to Intune.
- Pre-install actions run before the removal of the versions already installed, so they can help it.
- A company name with `$` or a backtick is shown as typed in the dialogs.
- The syntax check no longer reports "valid" when PowerShell could not run the check at all.
- Validation now reports: a registry number that is not a number (it became 0), success codes written as a range (they were dropped), HKCU registry actions in a System package, a welcome message that would never be shown, and "include the installer folder" with the installer inside the output folder (the installer was left out of the package).
- Updating a package to a new version that changed from `.exe` to `.msi` (or back) no longer keeps the switches of the old installer.
- Temporary files of another running instance are no longer deleted at start.

### Fixed: application database

- **A file listed for several architectures or scopes** (Google Drive, Bitwarden, KeePass and about 80 others) could produce an ARM64-only or per-user package. The row chosen in the catalog now decides, and a lookup by hash prefers the machine-wide x64 row.
- **MSI properties declared by the manifest are kept** (licence acceptance of the Microsoft ODBC and OLE DB drivers, VeraCrypt and others); only the quiet and log switches are dropped.
- **An installer matched by name no longer inherits the pattern of a sibling** (a Python 3.12 installer got "Python 3.13*": never detected, and 3.13 would be removed).
- An older MSI that shares its product code with the newest version keeps its own version; an installer the target cannot run (ARM64 on x64) is never picked; `/ALLUSERS` is not added twice.
- **Search** ranks a whole word and the winget moniker above a piece of a longer word ("edge" finds Microsoft Edge before EdgeEver).
- Database generator: versions with a prefix (`v2.7.6`, `b12532`) are compared by their number (25 packages were stuck on an old version); the English description is used when the default language of a package is another one; one malformed translation no longer drops the package; curated ids that match nothing are reported.
- Curated list: 84 applications (was 63). Fixed patterns for SQL Server Management Studio, Firefox ESR, KeePass and TeamViewer; AnyDesk's id corrected; new entries for OneDrive, WebView2, Remote Desktop, OpenVPN, WireGuard, WinMerge, draw.io, PDF-XChange Editor, Temurin 8/17/25, Python 3.12/3.14 and more runtimes.
- Exit codes a manifest declares as success are applied to the package.

### Not done

- Application icons from the database: no package of the winget repository carries an icon today, so there is nothing to download; the icon comes from the installer.
- Supersedence of the previous version when publishing.

## 2.1.1 - 2026-11-19

### Added

- A reopened package shows the result of its last Windows Sandbox test on the result card.

### Changed

- Documentation: new screenshots made with 2.1 (both languages) and README sections about the Windows Sandbox test, screen sizes and troubleshooting. The README shipped inside the release package is now the current one.
- Capture mode (`--snapshot`): steps taller than the window get a second capture of their last part.

## 2.1.0 - 2026-11-19

### Fixed

- **The Windows Sandbox test looked frozen on "Installing".** Two causes, both measured inside Windows Sandbox with the 7-Zip MSI package:
  - Windows Sandbox starts with *Smart App Control* in evaluation mode, and a 2 MB MSI took about two minutes to install. The test now turns that evaluation off inside the sandbox before installing (`-KeepSmartAppControl` skips it); the same installation takes seconds.
  - One click on the PowerShell window put it in selection mode (QuickEdit), which pauses whatever is writing to it. QuickEdit is now turned off for the test window.
- The test waited for the package **and every process it left behind**; it now waits for the package only, with a time limit (60 minutes, Intune's default) and a clear message when it is reached.
- The local detection test and the script syntax check could wait forever on a process that filled its error stream; both streams are now read while the process runs and the time limit is enforced.

### Added

- **Windows Sandbox not installed? The application says so and installs it.** *Test in Sandbox* now tells apart: feature turned off (offers to install it with DISM, asking for administrator permission, and tells you to restart), edition without the feature (Home, Server), a sandbox already open, and virtualization that looks disabled in the firmware.
- **Live progress and result of the sandbox test.** While the package runs, the test window shows the elapsed time and the last entry of the PSAppDeployToolkit log. The result (exit code, detection, time) and the logs come back to `Sandbox\Results` of the package and are shown on the result card, with an *Open logs* button. New command in the test window: `Show-Log`.
- **"Versions already installed on the device"** on the first step of the editor: the switch *Uninstall any version already installed before installing the new one* is now where it is seen first (it stays on step 5 with its details) and spells out the order on the device: close the application, uninstall what is there, install. The generated script lists what it found, removes MSI and EXE installations, checks again and logs anything that survived. No detection is consulted before uninstalling.
- **Warning when the detection rule would hide an old version**: without the version check, Intune considers an older version "installed" and never runs the package, so nothing is replaced.
- **Jornada 365 logo** (the one of the blog) on the sidebar, the home page and *Settings > About*.
- `--sandbox <package folder>` on the command line, and `--snapshot-size <width>x<height>` for layout checks.

### Changed

- **The window adapts to the screen.** Minimum size reduced from 1120 x 720 to 900 x 580; the first size never exceeds the work area and the window starts maximized where the default does not fit (small notebooks, 125-150 % scaling, remote sessions); size and maximized state are remembered. On narrow windows the sidebar keeps only its icons, the home page and the catalog reflow, the editor steps wrap and the dialog preview gives its room to the form. Dialogs never open larger than the screen.
- Packages generated by 2.0 get the new test script automatically the next time *Test in Sandbox* is used.

## 2.0.0 - 2026-11-19

### Added

- **English and Portuguese interface.** Switch at any time in the sidebar or in Settings; "Automatic" follows Windows. The generated instructions use the same language; generated scripts are commented in English.
- **Automatic first-run setup.** The application downloads and verifies its dependencies by itself (application database, PSAppDeployToolkit template, Microsoft IntuneWinAppUtil) and shows the progress. *Settings > Dependencies* verifies and repairs them later. `--setup` does the same from the command line.
- **Optional per-user installation** (no administrator rights): Start menu shortcut, entry in *Installed apps*, clean uninstall. The portable mode remains the default. `--install` / `--uninstall`.
- **Dependencies.** The database now carries the package dependencies declared by winget manifests (per installer). The catalog shows them and the editor downloads, ships and installs them first with one click.
- **New actions:** *Install a dependency*, *Uninstall another application*, *Remove Start menu shortcut*, *Import .reg file* (20 actions in total).
- **Package update tracking.** *My packages* and the home page show which packages have a newer version in the database; *Update* replaces the installer and keeps every customisation. Dropping a new version of the same application on an open package offers the same.
- **Test in Windows Sandbox.** One click opens a disposable Windows, installs the package and runs the detection rule.
- **Publish to Intune (preview).** Every package includes `Publish-ToIntune.ps1` and `intune-app.json`; the application starts the script with your tenant and app registration. Uses the community module IntuneWin32App and your own sign-in.
- **Notices** on the home page: new application version, new PSAppDeployToolkit version, missing dependencies, outdated packages.
- **Minimum operating system** per package (used by the instructions and by the publishing script).
- **Source package** (`J365-IntunePSApp-<version>-source.zip`), **build provenance attestation** and a smoke test of the published executable in every release.
- **Unit tests** (125) run on every push.
- Command line: `--help`, `--version`, `--lang`, `--setup`, `--update-catalog`, `--install`, `--uninstall`.
- Documentation: building, forking, architecture, publishing to Intune, security policy, changelog.

### Changed

- **The database is only downloaded when it changed** (a 200-byte metadata file is checked first) and is checked daily by default.
- Downloads retry transient failures, fail after 60 seconds without data instead of hanging, and only appear at their destination when complete and verified.
- Package folders and files use English names: `Package`, `Detection_*.ps1`, `Intune-Instructions.html`, `project.json`, `build.log`. Packages and projects created by 1.x are still listed, opened and migrated automatically.
- Action options are stored as language-neutral codes; projects saved by 1.x are converted when opened.
- Application dialogs are drawn by the application (in its language) instead of Windows message boxes.
- A failed or cancelled build removes its incomplete folder; builds can be cancelled.
- A new PSAppDeployToolkit template is validated before it replaces the working one.
- Reopening a project inside a package folder restores its result (commands, tests, publishing).
- Deleting a package sends it to the Recycle Bin.
- Stack traces and generated files no longer carry the local build path.

### Fixed

- Packages that install in the **user context** no longer ask PSAppDeployToolkit to block application execution (it needs administrator rights and failed).
- *Include every file of the installer folder* silently produced a package without the installer when the installer came from the catalog; shared folders (Downloads, Desktop, a drive root...) are now refused with a clear message.
- Two extra files with the same name overwrote each other; actions pointing to a file that is not in the package are reported before building.
- Detection by file with a per-user path in a System-context package now warns that the path will not be the user's.
- The installer technology is no longer shown as "unknown" after a database match.

## 1.0.0 - 2026-11-18

First public release: portable WPF application, application database generated daily from winget-pkgs, package wizard (experience, actions, uninstall, detection, branding), `.intunewin` creation with Microsoft's tool or the built-in packager, Intune instructions.
