<p align="center">
  <strong>🇺🇸 English</strong> · <a href="Regras-de-Deteccao-e-Marca-do-Pacote.md">🇧🇷 Português (Brasil)</a>
</p>

> [Wiki Home](Home.md) › **Chapter 5: Detection Rules & Package Mark**

# 5. Detection Rules & Package Mark

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/en/detection.png" alt="Step 6 — Detection rules, Browse path generalization, and local verification" width="100%"></p>

> [!TIP]
> **Test Before Building:** Use the **Test on this computer** button on Step 6 (and **Browse...** to automatically generalize `C:\Program Files\...` into `%ProgramFiles%\...`) to validate your rule instantaneously against your workstation.

---

Intune Win32 apps rely completely on their detection rule to decide whether to run an installation, report success after installing, or trigger an uninstallation. J365 IntunePSApp generates **100% pure-ASCII PowerShell 5.1 detection scripts** (`Detection_<App>.ps1`) so Windows PowerShell 5.1 never misreads accented characters (`ã`, `ç`, `é`) regardless of system ANSI code pages.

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

## Unified Version Comparison (`VersionUtil` & `Test-VersionOk`)

C# (`VersionUtil.Compare`, `CatalogBuilder`) and PowerShell (`Test-VersionOk`, `Test-J365NewerVersion`, `Publish-ToIntune.ps1` `Get-VersionKey`) share identical version comparison rules:

- **Win32 Comma Versions:** `"2, 5, 1, 0"` normalizes to `"2.5.1.0"` (`== 2.5.1`).
- **SemVer Build Metadata (`+build`):** `"1.2.3+20261206"` strips `+20261206` -> `"1.2.3"` (equal to `"1.2.3"`, never misclassified as a pre-release older than `"1.2.3"`).
- **Underscore Update Numbers:** `"21.0.5_11"` normalizes to `"21.0.5.11"` (`> "21.0.5_9"`).
- **Natural Pre-Release Ordering:** pre-releases sort below final releases (`"1.0-rc2" < "1.0"`), and numeric tokens inside suffixes are zero-padded so `"1.0-rc10" > "1.0-rc2"`.

---

## The J365 Package Mark & `ReinstallRound`

When **Require the mark of this package** (recommended, enabled by default) is active:

1. At the very end of `Install-ADTDeployment` (after the installer **and** all `PostInstall` actions succeed), the script writes:
   - `HKLM:\SOFTWARE\J365\IntunePSApp\Apps\<AppId>` (for `System` packages, 64-bit view)
   - `HKCU:\Software\J365\IntunePSApp\Apps\<AppId>` (for `User` packages)
   - Values: `Version`, `Name`, `Vendor`, `PackageVersion`, `InstalledUtc`, `Generator`, and optional `ReinstallRound`.
2. **Why this matters:** If a user or legacy tool installed the app manually without your corporate policies/actions, the device has **no mark**. Intune sees the app as *not detected*, runs your package, cleans up the unmanaged copy according to Step 5, applies your corporate actions, and writes the mark.
3. **Forced Reinstall Across Managed Devices (`ReinstallRound`):** Turning on *Reinstall also where the app is already installed* on Step 5 stamps a UTC timestamp (`ReinstallRound = '2026-12-06T...'`) in both the package mark and `$RequiredRound` in `Detection_<App>.ps1`, causing every assigned device to execute a one-time clean reinstall.

---

| Previous | Home | Next |
| :--- | :---: | ---: |
| [← 4. Install & Uninstall Core Engine](Install-and-Uninstall-Engine.md) | [Wiki Home](Home.md) | [6. 23 Ready-Made Actions & Script Audit →](Ready-Made-Actions.md) |
