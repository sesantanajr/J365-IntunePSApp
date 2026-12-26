<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Empacotamento-em-Lote-e-Kits.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 7: Batch Packaging & Reusable Kits**

# 7. Batch Packaging & Reusable Kits

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/batch.png" alt="Batch packaging and publishing across multiple catalog applications" width="100%"></p>

> [!TIP]
> **Version-Control Your Standard Workstation Stack:** Save your batch selection and fleet settings to a `.j365batch.json` kit file so your team or CI runner can rebuild updated versions anytime via `J365.IntunePSApp.exe --batch @kit.j365batch.json`.

---

When onboarding a new tenant or refreshing standard workstation software, **Batch Packaging** builds — and optionally publishes to Intune — dozens of applications in one unattended run.

## How Batch Mode Works

1. In **App catalog**, tick multiple applications (both winget Win32 apps and Microsoft Store apps can be mixed) and click **Batch package**.
2. Choose shared fleet settings:
   - **Type of installation:** *With notification* (`Notify`) or *Silent* (`Silent`)
   - **Versions already installed:** *Remove any installed version* (`RemoveAll`), *Keep a newer version* (`KeepNewer`), or *Install over* (`InstallOver`) — shared runtimes marked `neverRemove` (`Edge`, `WebView2`, `VC++`, `.NET`) stay protected automatically!
   - **Reinstall also where the app is already installed:** stamps a fresh `ReinstallRound` on every package.
   - **Install only where the app already exists (update only)** *(3.2.0)*: every package takes the requirement rule of [chapter 5](Detection-Rules-and-Package-Mark.md). A name that also matches other applications, and any Microsoft Store app, is left out with the reason.
   - **Publish each package to Intune as soon as it is generated:** supports *Update*, *Supersede* (`Update` or `Replace`), *Create new*, or *Skip*, plus assignments (`available`, `required`, `uninstall`), an excluded group and, since 3.2.0, a start, a deadline, an assignment filter and the automatic update of [chapter 8](Publishing-to-Intune-and-Supersedence.md).
3. **Background N+1 Prefetching:** while package $N$ is building its `.intunewin`, installer $N+1$ is already downloading and verifying its SHA-256 hash in the background.
4. **Zero Guessing Policy:** if an `.exe` in the public catalog lacks documented silent switches, or if its wildcard name would collide with another product in the catalog, the batch safely marks it **Skipped** with a clear reason and a one-click **Open in the editor** button. The same happens to an app of the Store when a choice of the batch does not exist for it in Intune (a start time, *update only*): it is never sent to everyone instead.

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/batch-assignment.png" alt="Batch options: publication, assignment, start, deadline and filter" width="100%"></p>

## Update Every Package at Once (New in 3.2.0)

**My packages › Update all** generates the new version of each package of the list that has one in the database. It is not a batch with default choices: each new package starts from the project of the earlier one.

| What | In the new package |
| --- | --- |
| Messages, actions, extra files, branding, silent switches, detection method, uninstall, requirements | As you left them |
| Installer, version, product code | Those of the new version, from its official link and checked against its SHA-256 |
| Architecture, format (MSI or EXE) and user (computer or one user) | The same as before: the installer is chosen to match |
| A name pattern that carried the old version (`Java 8 Update 513*`) | Corrected, so the new version is found |

The earlier package stays in the folder. A new version that is **not like the earlier one** is skipped with the reason and opens in the editor, where you decide: it comes in another format, only for another kind of user, or with a name in Windows that the detection of the package would never find. When the database suggests silent switches that the package does not have, the package keeps its own and says so.

**With the publication on**, the app that the earlier package became is updated or superseded **by its ID**, whatever it is called in Intune now; an app deleted from Intune is looked up by name. An updated app keeps its assignments and [what was changed in the admin center](Publishing-to-Intune-and-Supersedence.md#what-an-update-keeps-320): the assignment of the window is for the apps that are created.

- **A package never changes tenant by itself.** One published in another tenant, or in one that cannot be confirmed, is generated and not published. Connect to its tenant, or publish it from *My packages*.
- **An update that was generated and not published** (the network, a refusal of Intune, a cancel) remembers which app it belongs to. Publish it from *My packages*, or let the next `--update-packages ... --publish` do it: it is not generated again.

On the command line, and in a scheduled task:

```powershell
# What is behind (JSON; exit code 10 when there is any)
J365.IntunePSApp.exe --update-packages all --check | Out-Host

# Generate every new version, and create apps that supersede the earlier ones for a pilot group
J365.IntunePSApp.exe --update-packages all --publish --if-exists Supersede --assign required --group 00000000-0000-0000-0000-000000000000 | Out-Host
```

The exit code is `0` when everything was updated, `1` when a package was skipped, failed or is not in Intune as asked (its line says why) and `2` for a call that is not right.

## Reusable Batch Kits (`.j365batch.json`)

Save any batch selection and its shared deployment/publishing settings as a `.j365batch.json` manifest via **Save kit**, reload it anytime via **Load kit** in the catalog, or execute it headlessly in CI/CD:

```json
{
  "Schema": 1,
  "Name": "Standard Corporate Workstation",
  "Apps": [
    "7zip.7zip",
    "Google.Chrome",
    "Adobe.Acrobat.Reader.64-bit",
    "Mozilla.Firefox.ESR",
    "VideoLAN.VLC"
  ],
  "CompanyName": "Contoso",
  "DeployMode": "Notify",
  "ExistingVersions": "KeepNewer",
  "SignScripts": true,
  "Publish": true,
  "IfExists": "Supersede",
  "SupersedenceType": "Update",
  "AssignIntent": "required",
  "AssignTo": "Group",
  "GroupId": "00000000-0000-0000-0000-000000000000"
}
```

The other fields a kit understands:

| Field | Values |
| --- | --- |
| `Owner`, `Description` | Free text |
| `PerUserCopies` | `ActiveUser`, `AllUsers` or `Ignore` |
| `ForceReinstall` | `true` reinstalls also where the application already is |
| `ExcludeGroupId` | Object ID of the group left out |
| `UpdateOnly` *(3.2.0)* | `true` installs only where the application already exists |
| `MaxInstallMinutes`, `MinimumFreeDiskMB` *(3.2.0)* | Time for the installation (1 to 1440) and free disk space |
| `FilterId`, `FilterMode` *(3.2.0)* | ID of the assignment filter; `include` or `exclude` |
| `AutoUpdate` *(3.2.0)* | `true` updates by itself who installed the earlier version from the Company Portal |

A start and a deadline belong to one publication, so a kit does not keep them: type them in the window, or use `--available-time` and `--deadline`. Since 3.2.0 a value that does not exist (`"AssignTo": "Grupo"`) stops the kit and shows the choices, and so does a field that does not exist (`"ExcludeGroup"`: *Did you mean "ExcludeGroupId"?*). Before, the first assigned the applications to **all users** and the second was ignored, with the excluded group receiving them too. For a note of your own, start the name with `_`, `$` or `/`: `"_note": "Approved by the service desk"`.

Run from PowerShell or a scheduled task:

```powershell
J365.IntunePSApp.exe --batch "@Standard-Workstation.j365batch.json" --out "C:\J365\Packages" | Out-Host
```

After a batch finishes, export the full audit trail with **Copy report** (TSV for tickets/sheets) or **Export CSV** (RFC 4180 CSV, with the list separator of the country so that Excel opens it in columns).

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 6. 23 Ready-Made Actions & Script Audit](Ready-Made-Actions.md) | [Wiki Home](Home.md) | [8. Publishing to Intune & Supersedence →](Publishing-to-Intune-and-Supersedence.md) |
