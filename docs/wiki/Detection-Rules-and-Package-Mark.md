<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Regras-de-Deteccao-e-Marca-do-Pacote.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 5: Detection Rules & Package Mark**

# 5. Detection Rules & Package Mark

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/detection.png" alt="Step 6 — Detection rules, Browse path generalization, and local verification" width="100%"></p>

> [!TIP]
> **Test Before Building:** Use the **Test on this computer** button on Step 6 (and **Browse...** to automatically generalize `C:\Program Files\...` into `%ProgramFiles%\...`) to validate your rule instantaneously against your workstation.

---

Intune Win32 apps rely completely on their detection rule to decide whether to run an installation, report success after installing, or trigger an uninstallation. J365 IntunePSApp generates **100% pure-ASCII PowerShell 5.1 detection scripts** (`Detection_<App>_<Version>.ps1`) so Windows PowerShell 5.1 never misreads accented characters (`ã`, `ç`, `é`) regardless of system ANSI code pages.

---

## Four Detection Methods

| Method | Code | What It Verifies | Best For |
| --- | --- | --- | --- |
| **Installed program, by name** | `Registry` | Searches 64-bit `HKLM`, 32-bit `WOW6432Node`, and `HKCU` `Uninstall` keys using wildcard `DisplayName` matching (skipping `SystemComponent = 1`). | Most MSI & EXE applications whose `ProductCode` changes on updates. |
| **Composite: Name AND File** | `RegistryAndFile` | Requires **both** the matching ARP registry entry (and version) **and** the target executable on disk (`Test-Path -PathType Leaf`). | Enterprise gold standard — eliminates false positives from orphaned registry keys left by broken uninstallers. |
| **Product code / uninstall key** | `ProductCode` | Direct $O(1)$ subkey lookup under `Uninstall\<KeyOrGuid>` across 64-bit, 32-bit, and `HKCU` views. | Hidden MSIs (`ARPSYSTEMCOMPONENT=1`) or pinned MSI builds. |
| **File on disk** | `File` | Verifies file existence on disk and compares `FileVersionInfo` (`FileMajorPart..FilePrivatePart`, `FileVersion`, and `ProductVersion` when major numbering differs). | Self-updating browsers (`Google Chrome`) or standalone binaries. |

> **Accented paths & names in pure ASCII:** In `DetectionScript`, non-ASCII characters in file paths or registry keys are emitted as `[char]0xXXXX` expressions (e.g., `('%ProgramFiles%\Sped Cont' + [char]0x00E1 + 'bil\sped.exe')`), preserving exact Unicode matching while keeping the `.ps1` file 100% 7-bit ASCII.

---

## Blank `DisplayVersion` Rescue (New in 3.0.10)

Some installers create an ARP `Uninstall` entry with `DisplayName` and `DisplayIcon` populated, but leave **`DisplayVersion` empty**. Previously, enabling *Require version >= X* caused detection to fail with `0x87D1041C` after a successful install.

In **3.0.10**, `Registry`, `ProductCode`, and `RegistryAndFile` detection automatically rescue a blank `DisplayVersion`:
1. In `RegistryAndFile`, it reads the PE file version of `$FilePath`.
2. Next, `Get-J365IconVersion` extracts the `.exe` path from the ARP entry's `DisplayIcon` (ignoring uninstaller helpers) and reads its `FileVersionInfo`!

---

## Product Code Detection That Accepts a Newer Version (New in 3.1.0)

A major upgrade of an MSI changes its `ProductCode`. With *Keep newer version* on, a device that already has version 5 keeps it, and a detection that looks for the product code of version 4 would answer "not installed" forever, so Intune would retry the installation at every cycle.

When the MSI declares a **major upgrade** (its versions replace each other) and the project knows its `UpgradeCode`, the `ProductCode` detection script gets `Find-FamilyApplication` (MSIs that share an upgrade code to be installed side by side are not versions of each other, so they get the plain detection): if the exact product code is not installed, it reads the products Windows Installer registered under the upgrade code and accepts one **whose version is at least the version of the package**. An older member of the family is never accepted (the package still has to install), and the package mark is checked as usual when it is required. The validation warning about *Keep newer version* with product-code detection no longer appears for these packages; `--analyze` reports it as `detectsUpgradeFamily`.

---

## Install Only Where the App Already Exists (New in 3.2.0)

An update is often meant for every device that *has* the application, and nobody keeps a group of them. With **Install only where the app already exists (update only)** on step 5 (or `--update-only`), the package takes a **requirement rule** with it: `Requirement_<App>_<Version>.ps1` writes `Installed` where any version of the application is found, and Intune installs only there. Every other device shows *Not applicable*, so the update can be assigned to all of them.

The application is found by what the package already knows, whatever the installed version:

- the names of the removal and of the detection, in the 64-bit and 32-bit views of the computer; a `User` package looks only at what is installed for its user, because it leaves a copy of the computer alone;
- the MSI product code, and the upgrade family when the MSI declares a major upgrade;
- the file of a detection by file;
- the copies installed for the users who are signed in, when the package removes them;
- the note of an update that started and did not finish. The old version is removed before the new one is installed: when that installation fails, the device no longer has the application, and without the note (`SOFTWARE\J365\IntunePSApp\PendingUpdates`, one value per application) it would show *Not applicable* from then on. With it, Intune tries again.

Publishing sends the rule. To add it by hand in the admin center: **Requirements › Configure additional requirement rules › Script**:

| Field | Value |
| --- | --- |
| Script file | `Requirement_<App>_<Version>.ps1` |
| Run script as 32-bit process on 64-bit clients | No |
| Run this script using the logged on credentials | Yes for a `User` package, No for a `System` one |
| Output data type · Operator · Value | String · Equals · `Installed` |

- An update of the app replaces only the rule that came from an earlier package; the rules created in the admin center stay. A package without the option takes its own rule away and says so.
- The option is refused when nothing tells the installed versions apart, and in a batch when the name also matches other applications. Microsoft Store apps have no such rule in Intune: they are left out with the reason.

---

## One Order of Versions (Rewritten in 3.2.0)

Until 3.1 any text after the numbers made a version *older*, so an application that registers `1.2.3 (64-bit)` never reached the version of its own package: Intune showed `0x87D1041C` at every check, with the application installed. The application, the package, the detection, `Publish-ToIntune.ps1` and the builder of the database now share one rule (`VersionUtil.Key`): **the numbers decide first, and only then what follows them.**

| What follows the numbers | Meaning | Examples |
| --- | --- | --- |
| An architecture or an edition | Nothing: the same version | `1.2.3 (64-bit)` = `1.2.3 x64` = `1.2.3`; `9.8.3 (Standard Edition)` = `9.8.3` |
| A preview | Before the release | `1.0-alpha` < `1.0-beta` < `1.0-rc2` < `1.0-rc10` < `1.0` |
| A service pack, a patch letter or a build | After the release | `1.1.1` < `1.1.1a` < `1.1.1w` |

- **How numbers are joined:** `2, 5, 1, 0` is `2.5.1.0`, which is `2.5.1`; `21.0.5_11` is `21.0.5.11`; `2026-12-23` is `2026.12.23`. SemVer build metadata (`1.2.3+20261206`) says nothing.
- **What is installed on the device** gets one tolerance more: the same numbers with a patch or a build named **on one side only** are the same release, because many applications register `5.0 (Build 1234)` for the version `5.0`, and others only `2.0.1` for the version `2.0.1-1`.
- A version without a number (`latest`) says nothing about what is installed.

---

## The J365 Package Mark & `ReinstallRound`

When **Require the mark of this package** (recommended, enabled by default) is active:

1. At the very end of `Install-ADTDeployment` (after the installer **and** all `PostInstall` actions succeed), the script writes:
   - `HKLM:\SOFTWARE\J365\IntunePSApp\Apps\<AppId>` (for `System` packages, 64-bit view)
   - `HKCU:\Software\J365\IntunePSApp\Apps\<AppId>` (for `User` packages)
   - Values: `Version`, `Name`, `Vendor`, `PackageVersion`, `InstalledUtc`, `Generator`, and optional `ReinstallRound`.
2. **Why this matters:** If a user or legacy tool installed the app manually without your corporate policies/actions, the device has **no mark**. Intune sees the app as *not detected*, runs your package, cleans up the unmanaged copy according to Step 5, applies your corporate actions, and writes the mark.
3. **Forced Reinstall Across Managed Devices (`ReinstallRound`):** Turning on *Reinstall also where the app is already installed* on Step 5 stamps a UTC timestamp (`ReinstallRound = '2026-12-06T...'`) in both the package mark and `$RequiredRound` in the detection script, causing every assigned device to execute a one-time clean reinstall.

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 4. Install & Uninstall Core Engine](Install-and-Uninstall-Engine.md) | [Wiki Home](Home.md) | [6. 23 Ready-Made Actions & Script Audit →](Ready-Made-Actions.md) |
