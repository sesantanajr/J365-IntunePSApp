# Third-party notices

J365 IntunePSApp is distributed under the MIT License. Every component bundled inside the 3.0.8+ offline suite is 100% OSI-approved open source, listed below with its upstream repository, version, and licence, and also recorded with SHA-256 checksums in the release's SPDX 2.3 SBOM (`sbom.spdx.json`).

*(Português: o J365 IntunePSApp é distribuído sob a licença MIT. Todos os componentes embarcados na suíte offline 3.0.8+ são 100% open source com licenças aprovadas pela OSI e auditáveis via SBOM `sbom.spdx.json`.)*

## Bundled Open-Source Suite Components (shipped in `runtime/` and `bundled/`)

### PowerShell 7.7.0 (`runtime/pwsh/`)
- **Project:** https://github.com/PowerShell/PowerShell
- **Licence:** MIT License
- **Use:** Microsoft-signed open-source PowerShell 7 runtime powering dual PowerShell 5.1/7 syntax validation, `PSScriptAnalyzer` security auditing, `Pester` package verification, and parallel Azure Blob uploads to Microsoft Intune.

### PSScriptAnalyzer 1.25.0 (`runtime/modules/PSScriptAnalyzer/`)
- **Project:** https://github.com/PowerShell/PSScriptAnalyzer
- **Licence:** MIT License
- **Use:** Static security and best-practice analysis for generated PSAppDeployToolkit scripts and custom PowerShell actions (*Defender Shield*).

### Pester 5.7.1 (`runtime/modules/Pester/`)
- **Project:** https://github.com/pester/Pester
- **Licence:** Apache License 2.0 (`Apache-2.0`)
- **Use:** PowerShell test framework supporting automated post-build verification suites (`Tests\Package.Tests.ps1`).

### PSAppDeployToolkit 4.1.8 (Stable) & 4.2.0-rc2 (Preview) (`bundled/psadt/`)
- **Project:** https://github.com/PSAppDeployToolkit/PSAppDeployToolkit — https://psappdeploytoolkit.com
- **Licence:** GNU Lesser General Public License v3.0 (`LGPL-3.0-only`)
- **Use:** Official v4 templates signed by Patch My PC, bundled unmodified for offline packaging and verified by Authenticode signature before every build. The PSAppDeployToolkit source code is available at the link above.

### WiX Toolset 3.14.1 RTM (`bundled/tools/wix314/`)
- **Project:** https://github.com/wixtoolset/wix3
- **Licence:** Microsoft Reciprocal License (`MS-RL`, OSI-approved)
- **Use:** Powers the built-in Portable/Folder-to-MSI converter (`candle.exe`, `light.exe`) and WiX Burn bundle inspection (`dark.exe`).

### 7-Zip 26.06 (`bundled/tools/7zip/`)
- **Project:** https://github.com/ip7z/7zip
- **Licence:** GNU LGPL v2.1+ with unRAR restriction / BSD-3-Clause (`LGPL-2.1-or-later`)
- **Use:** Non-destructive deep archive inspection for NSIS, 7z-SFX, Squirrel and Burn wrappers (inner executable icon rescue and `.7z` extraction).

### lessmsi 2.12.9 (`bundled/tools/lessmsi/`)
- **Project:** https://github.com/activescott/lessmsi
- **Licence:** MIT License
- **Use:** Fast MSI table and embedded cabinet inspection without executing `msiexec`.

### Windows Package Manager Community Repository (`bundled/catalog/catalog.json.gz`)
- **Project:** https://github.com/microsoft/winget-pkgs
- **Licence:** MIT License
- **Use:** Pre-built offline application database (16,000+ Windows applications) derived from public winget manifests and enriched with 254 Jornada 365 curated enterprise profiles.

## .NET Libraries Compiled into `J365.IntunePSApp.exe`

- **.NET 10 Runtime & WPF** (https://github.com/dotnet) — MIT License
- **AvalonEdit 6.3.1.120** (https://github.com/icsharpcode/AvalonEdit) — MIT License — PowerShell syntax-highlighted viewer & editor
- **SharpCompress 0.50.12** (https://github.com/adamhathcock/sharpcompress) — MIT License — native `.7z` / `.zip` extraction with zip-slip protection
- **YamlDotNet** (https://github.com/aaubry/YamlDotNet) — MIT License — used by `tools/CatalogBuilder` only
- **xUnit** (https://github.com/xunit/xunit) — Apache-2.0 — used by automated tests only

## Optional Runtime Downloads (NOT Redistributed)

### Microsoft Win32 Content Prep Tool (`IntuneWinAppUtil.exe`)
- **Project:** https://github.com/microsoft/Microsoft-Win32-Content-Prep-Tool
- **Licence:** Microsoft Software License Terms
- **Use:** **Not redistributed** by this project. Optionally downloaded at run time from Microsoft's official repository and used only after verifying its Microsoft Authenticode signature; otherwise J365 IntunePSApp's built-in `.intunewin` builder is used automatically.

### Microsoft Store Catalog
- **Service:** Public Microsoft Store catalog (`storeedgefd.dsx.mp.microsoft.com`, `displaycatalog.mp.microsoft.com`)
- **Use:** Queried only when searching or publishing Store apps by reference. Nothing from the Store is redistributed.

## Trademarks

Microsoft, Windows, Intune, PowerShell and Microsoft 365 are trademarks of Microsoft Corporation. The Jornada 365 name and logo belong to Jornada 365 (https://jornada365.cloud). This project is independent and not affiliated with Microsoft or PSAppDeployToolkit.
