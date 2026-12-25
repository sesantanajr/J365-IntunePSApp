<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Inicio-PT.md">🇧🇷 Português (Brasil)</a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/assets/wiki-hero-en.svg" alt="J365 IntunePSApp Official Technical Wiki" width="100%">
</p>

<p align="center">
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.2.0/J365-IntunePSApp-3.2.0-win-x64.zip"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/assets/download-en.svg" alt="Download J365 IntunePSApp 3.2.0 — Windows x64" width="360"></a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/assets/metrics-en.svg" alt="J365 IntunePSApp Key Metrics" width="100%">
</p>

> [!TIP]
> **New to J365 IntunePSApp?** Start with **[Chapter 1 — Getting Started & First Run](Getting-Started.md)** to set up the portable ~70 MB workspace in under a minute, or jump straight to **[Chapter 4 — Install & Uninstall Engine](Install-and-Uninstall-Engine.md)** to see how silent installations and clean upgrades are guaranteed under `NT AUTHORITY\SYSTEM`.

## New in 3.2.0

| | |
| --- | --- |
| **Update every package at once** | One button (or `--update-packages`) generates and publishes the new version of every package that has one, each with its own messages, actions, and detection: [chapter 7](Batch-Packaging-and-Kits.md). |
| **Only where the app already exists** | An update can be assigned to every device: Intune answers *Not applicable* where there is nothing to update: [chapter 5](Detection-Rules-and-Package-Mark.md). |
| **When, and for which devices** | Start, deadline, assignment filter, and the automatic update of who installed from the Company Portal: [chapter 8](Publishing-to-Intune-and-Supersedence.md). |
| **What you changed in Intune stays** | An update keeps the texts, the return codes, and the requirements changed in the admin center, and never puts an x64 package over the ARM64 app: [chapter 8](Publishing-to-Intune-and-Supersedence.md#what-an-update-keeps-320). |
| **One order of versions** | `1.2.3 (64-bit)` or `5.0 (Build 1234)` no longer make an installed application look missing (`0x87D1041C`): [chapter 5](Detection-Rules-and-Package-Mark.md). |
| **Nothing is lost** | Downloads resume, the open package is kept aside, and the publication survives a line that falls: [chapter 3](Packaging-Workflow.md). |
| **A command line you can trust** | An option that does not exist, is repeated, or has no effect stops the command and suggests the right one; `--status` reads a published app: [chapter 10](CLI-and-Automation.md). |

Every change, one by one: [Changelog](https://github.com/sesantanajr/J365-IntunePSApp/blob/main/CHANGELOG.md).

---

## Complete Technical & Administration Manual (13 Chapters)

<table>
  <tr>
    <td width="50%" valign="top">
      <h3>1. <a href="Getting-Started.md">Getting Started &amp; First Run</a></h3>
      System requirements, portable vs per-user mode, automatic PSAppDeployToolkit 4 &amp; <code>IntuneWinAppUtil</code> verification, folder layout, and your first Win32 package.
    </td>
    <td width="50%" valign="top">
      <h3>2. <a href="Catalog-and-Installer-Analysis.md">Catalog &amp; Deep Installer Analysis</a></h3>
      17,500+ winget apps with daily link checks, downloads that resume, <b>338 curated enterprise profiles</b>, live Microsoft Store search, <code>MsiReader.Inspect</code> table walking, and 15+ EXE installer families.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>3. <a href="Packaging-Workflow.md">8-Step Packaging Workflow</a></h3>
      Complete tour of Steps 1–8: installer switches, Company Portal metadata, notification vs silent UX, actions, uninstall policy, detection, branding, pre-build checks, Windows Sandbox testing, and the library of packages.
    </td>
    <td width="50%" valign="top">
      <h3>4. <a href="Install-and-Uninstall-Engine.md">Install &amp; Uninstall Engine</a></h3>
      Electron NSIS <code>/S /allusers</code> vs <code>/currentuser</code> scope handling, <code>.mst</code> transform resolution, hidden MSI ARP removal, <code>1618</code> mutex retry, and strict <code>69001</code>/<code>69002</code> exit codes.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>5. <a href="Detection-Rules-and-Package-Mark.md">Detection Rules &amp; Package Mark</a></h3>
      <code>Registry</code>, <code>MSI ProductCode</code>, <code>File</code>, and composite <code>RegistryAndFile</code> detection, one order of versions, packages that only update, blank <code>DisplayVersion</code> rescue, and <code>ReinstallRound</code>.
    </td>
    <td width="50%" valign="top">
      <h3>6. <a href="Ready-Made-Actions.md">23 Ready-Made PSADT 4 Actions</a></h3>
      Machine &amp; all-user <code>HKCU</code> registry actions, Windows services, TCP/UDP firewall rules, certificates, locked-font upgrades, AppX removal, dependencies, and static script auditing.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>7. <a href="Batch-Packaging-and-Kits.md">Batch Packaging &amp; Kits</a></h3>
      Unattended multi-app builds across winget &amp; Microsoft Store, reusable <code>.j365batch.json</code> kits, the update of every package at once, N+1 background installer prefetching, and CSV reports.
    </td>
    <td width="50%" valign="top">
      <h3>8. <a href="Publishing-to-Intune-and-Supersedence.md">Publishing to Intune &amp; Supersedence</a></h3>
      4 Entra ID authentication modes (including hardware TPM app certificates), encrypted Azure chunk upload, start and deadline, assignment filters, group exclusions, phased supersedence, and live device status.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>9. <a href="Script-Signing-and-App-Control.md">Script Signing &amp; App Control</a></h3>
      Pre-seal SHA-256 Authenticode signing with RFC 3161 timestamps for <code>AllSigned</code>, AppLocker, and WDAC, plus Intune Trusted Root &amp; Trusted Publishers OMA-URI deployment.
    </td>
    <td width="50%" valign="top">
      <h3>10. <a href="CLI-and-Automation.md">CLI &amp; CI/CD Automation</a></h3>
      Headless automation with <code>--analyze</code>, <code>--build</code>, <code>--batch</code>, <code>--update-packages</code>, <code>--status</code>, <code>--audit</code>, <code>--catalog-search</code>, exit codes, and CI/CD recipes.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>11. <a href="Architecture-and-Security.md">Architecture &amp; Security Model</a></h3>
      UI-independent <code>Core/</code> engine, PowerShell 5.1 AST validation, pure 7-bit ASCII companion scripts, Zip-Slip protection, CET shadow stacks, and zero telemetry.
    </td>
    <td width="50%" valign="top">
      <h3>12. <a href="Troubleshooting-and-Error-Codes.md">Troubleshooting &amp; Error Codes</a></h3>
      Complete dictionary of J365 (<code>69001</code>–<code>69002</code>), PSADT 4 (<code>60001</code>–<code>60012</code>), Windows Installer (<code>1601</code>–<code>1639</code>, <code>3010</code>), and IME (<code>0x87D1041C</code>, <code>0x87D30065</code>, <code>0x87D30067</code>) codes, and what each message of the application asks for.
    </td>
  </tr>
  <tr>
    <td colspan="2" valign="top">
      <h3>13. <a href="FAQ.md">Frequently Asked Questions (FAQ)</a></h3>
      Answers on zero vendor lock-in, portable ~70 MB architecture, Windows PowerShell 5.1 compatibility, Electron per-user vs machine installs, supersedence vs in-place updates, and Smart App Control.
    </td>
  </tr>
</table>

---

## End-to-End Packaging &amp; Deployment Pipeline

```mermaid
flowchart LR
  A["1. Source Input
MSI / EXE · Winget · Store"] --> B["2. Core Analyzer
MsiReader · PE/SFX · 338 Curated"]
  B --> C["3. 8-Step Editor or CLI
23 Actions · Branding · Audit"]
  C --> D["4. Seal & Sign
PSADT 4 · Authenticode · .intunewin"]
  D --> E["5. Verify & Publish
Sandbox · Graph API · Status"]
```

---

## Quick Links &amp; Other Languages

- **🇧🇷 Português (Brasil):** **[Início da Wiki em Português](Inicio-PT.md)** — manual técnico completo em 13 capítulos em português.
- **Latest Release (`v3.2.0`):** [Download Portable ZIP (~70 MB)](https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.2.0/J365-IntunePSApp-3.2.0-win-x64.zip) · [Release Notes](https://github.com/sesantanajr/J365-IntunePSApp/releases/tag/v3.2.0) · [SHA256SUMS.txt](https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.2.0/SHA256SUMS.txt)
- **Repository Docs:** [README (EN)](https://github.com/sesantanajr/J365-IntunePSApp) · [README (PT-BR)](https://github.com/sesantanajr/J365-IntunePSApp/blob/main/README.pt-BR.md) · [Changelog](https://github.com/sesantanajr/J365-IntunePSApp/blob/main/CHANGELOG.md) · [Report an Issue](https://github.com/sesantanajr/J365-IntunePSApp/issues)
