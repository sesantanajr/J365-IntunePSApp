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
   - **Publish each package to Intune as soon as it is generated:** supports *Update*, *Supersede* (`Update` or `Replace`), *Create new*, or *Skip*, plus assignments (`available`, `required`, `uninstall`) and group exclusions.
3. **Background N+1 Prefetching:** while package $N$ is building its `.intunewin`, installer $N+1$ is already downloading and verifying its SHA-256 hash in the background.
4. **Zero Guessing Policy:** if an `.exe` in the public catalog lacks documented silent switches, or if its wildcard name would collide with another product in the catalog, the batch safely marks it **Skipped** with a clear reason and a one-click **Open in the editor** button.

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

Run from PowerShell or a scheduled task:

```powershell
J365.IntunePSApp.exe --batch "@Standard-Workstation.j365batch.json" --out "C:\J365\Packages"
```

After a batch finishes, export the full audit trail with **Copy report** (TSV for tickets/sheets) or **Export CSV** (RFC 4180 CSV).

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 6. 23 Ready-Made Actions & Script Audit](Ready-Made-Actions.md) | [Wiki Home](Home.md) | [8. Publishing to Intune & Supersedence →](Publishing-to-Intune-and-Supersedence.md) |
