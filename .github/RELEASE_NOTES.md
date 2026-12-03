## J365 IntunePSApp 3.0.8 — Major Enterprise Suite Update

### Português

A maior evolução da história do **J365 IntunePSApp**: agora distribuído como uma **Suíte Corporativa Offline Completa (~255 MB compactada, 100% Open Source OSI)** com runtime PowerShell 7.7 embarcado, PSAppDeployToolkit 4.1.8 + 4.2.0-rc2 (`.7z`), **Defender Shield & Assinatura Authenticode**, conversor **Portable → MSI** via WiX Toolset, **23 ações prontas**, **254 apps curados**, **5 Starter Kits**, **20 Proactive Remediations**, upload paralelo no Intune e empacotamento **MSIX para a Microsoft Store**.

- **Suíte Offline Completa (~255 MB, 100% Open Source):** embarca **PowerShell 7.7.0** (assinado Microsoft, MIT), **PSScriptAnalyzer 1.25.0** (MIT), **Pester 5.7.1** (Apache-2.0), **PSAppDeployToolkit 4.1.8 Estável + 4.2.0-rc2 Preview** (LGPL-3.0, assinados Patch My PC), **WiX Toolset 3.14.1** (MS-RL), **7-Zip 26.06** (LGPL-2.1), **lessmsi 2.12.9** (MIT) e o **catálogo offline com 16.500+ apps**. Funciona offline desde o primeiro segundo em ambientes isolados (air-gapped).
- **Defender Shield, Assinatura Authenticode & Zero Falsos Positivos:** removidos gatilhos heurísticos de antivírus (alteração de `CI\Policy`/`CiTool.exe` no `Sandbox-Test.ps1` e loop `cmd/ping` no `InstallService.cs`); habilitados `<CETCompat>true</CETCompat>`, build determinístico e `app.manifest` sincronizado (`3.0.8.0`). Novo painel **Confiança do Windows & Defender Shield** em Configurações com criação em 1 clique de certificado Code Signing RSA-3072, exportação de `.cer` + guia Intune Trusted Publishers, assinatura automática dos scripts gerados (`enforceSignatureCheck = $true` no Intune) e auditoria ao vivo via **PSScriptAnalyzer**.
- **PSAppDeployToolkit 4.2 (`.7z`) nativo + Seletor de Canal:** suporte nativo a arquivos `.7z` via `SharpCompress` (com proteção zip-slip) para o novo formato da série 4.2 do PSADT e troca imediata entre **4.1.8 Estável** e **4.2.0-rc2 Preview** em Configurações.
- **Conversor Portable / Pasta → MSI Corporativo (WiX 3.14):** converta qualquer `.exe` portátil, `.zip` ou pasta em um instalador `.msi` por máquina com `UpgradeCode` determinístico e atalhos antes de gerar o `.intunewin`.
- **Evolução de Instalação, Desinstalação, Detecção e Deploy no Intune:**
  - **Detecção Composta (`Registry + File`)**, correção do fallback `0.0.0.0` (`ProductVersion`) na detecção por arquivo, lookup $O(1)$ por `ProductCode` e fechamento seguro de handles de registro (`$base.Close()`).
  - **Desinstalação mais inteligente:** varredura ASCII + UTF-16LE (início e fim do binário) para InstallShield, Advanced Installer (`Caphyon`), Squirrel, Velopack, Inno, NSIS, WiX Burn e Install4j + tratamento de lock `1618` na desinstalação.
  - **Intune 4× mais rápido e corporativo:** upload paralelo em 4 blocos no PowerShell 7 (fallback PS 5.1), consulta Graph OData com `$select` (~90% menos tráfego), intenção **`uninstall`**, **Grupo de Exclusão (`-ExcludeGroupId`)**, prioridade **Delivery Optimization (`foreground`)**, **`-EnforceSignatureCheck`**, suporte completo ao **Windows 11 25H2** no editor e geração automática de `Tests\Package.Tests.ps1` + `PackageHashManifest.json`.
- **23 ações prontas, Editor PowerShell com AvalonEdit, 254 apps curados, 5 Starter Kits e 20 Proactive Remediations:** adicionadas **Regra de Firewall (Add/Remove)**, **Instalar Certificado (`.cer`)**, **Instalar Fonte (`.ttf`/`.otf`)** e **Remover AppX/Store**; realce de sintaxe PowerShell com `AvalonEdit`; novos comandos `--doctor`, `--audit`, `--sign` e `--catalog-search`.
- **Pronto para a Microsoft Store (MSIX) & Cadeia de Suprimentos Segura:** pacote `J365-IntunePSApp-3.0.8-win-x64.msix`, SBOM **SPDX 2.3** (`sbom.spdx.json`), workflow `msstore.yml`, **CodeQL** e **Dependabot**.

---

### English

The biggest release in **J365 IntunePSApp** history — now delivered as a **Complete Offline Enterprise Suite (~255 MB zipped, 100% OSI Open Source)** bundling PowerShell 7.7, PSAppDeployToolkit 4.1.8 + 4.2.0-rc2 (`.7z`), **Defender Shield & Authenticode Signing**, **WiX Portable-to-MSI Wrapper**, **23 ready-made actions**, **254 curated apps**, **5 Starter Kits**, **20 Intune Proactive Remediations**, parallel Intune uploads, and **Microsoft Store MSIX packaging**.

- **Complete Offline Enterprise Suite (~255 MB, 100% OSI Open Source):** bundles Microsoft-signed **PowerShell 7.7.0** (MIT), **PSScriptAnalyzer 1.25.0** (MIT), **Pester 5.7.1** (Apache-2.0), Patch My PC-signed **PSAppDeployToolkit 4.1.8 Stable + 4.2.0-rc2 Preview** (LGPL-3.0), **WiX Toolset 3.14.1** (MS-RL), **7-Zip 26.06** (LGPL-2.1), **lessmsi 2.12.9** (MIT), and the **offline 16,500+ app database**. Works completely offline on air-gapped packaging VMs from launch.
- **Defender Shield, Authenticode Signing & Anti-False-Positive Hardening:** eliminated AV heuristic triggers (removed `CI\Policy`/`CiTool.exe` tampering in `Sandbox-Test.ps1` and `cmd/ping` cleanup loop in `InstallService.cs`); enabled `<CETCompat>true</CETCompat>`, deterministic builds, and synced `app.manifest` (`3.0.8.0`). Built-in **Windows Trust & Defender Shield** creates RSA-3072 code-signing certificates, exports `.cer` + Intune Trusted Publisher guides, signs generated package scripts (`enforceSignatureCheck = $true`), and runs live **PSScriptAnalyzer** audits.
- **Native PSAppDeployToolkit 4.2 (`.7z`) & Channel Switcher:** safe `SharpCompress` `.7z` extraction with zip-slip guards and instant offline switching between **4.1.8 Stable** and **4.2.0-rc2 Preview**.
- **Portable / Folder → Enterprise MSI Wrapper (WiX 3.14):** wrap any portable `.exe`, `.zip`, or folder into a clean per-machine `.msi` with deterministic `UpgradeCode` and shortcuts straight from Step 1.
- **Install, Uninstall, Detection & Intune Deploy Upgrades:**
  - **Composite `Registry + File` detection**, `File` detection `0.0.0.0` → `ProductVersion` fallback, $O(1)$ `ProductCode` lookup, and leak-free registry handle disposal (`$base.Close()`).
  - **Smarter EXE uninstaller recognition:** ASCII + UTF-16LE head/tail scanning for InstallShield, Advanced Installer (`Caphyon`), Squirrel, Velopack, Inno, NSIS, WiX Burn, and Install4j, plus MSI `1618` busy handling.
  - **Faster, richer Intune publishing:** PowerShell 7 4-way parallel chunked Azure Blob upload (PS 5.1 fallback), OData `$select` Graph optimization (~90% smaller payloads), **`uninstall` intent**, **Exclusion Group (`-ExcludeGroupId`)**, **Delivery Optimization (`foreground`)**, **`-EnforceSignatureCheck`**, **Windows 11 25H2** in the UI, and automatic `Tests\Package.Tests.ps1` + `PackageHashManifest.json`.
- **23 Ready-Made Actions, AvalonEdit PowerShell Studio, 254 Curated Apps, 5 Starter Kits & 20 Proactive Remediations:** added Firewall Rules (`Add`/`Remove`), Install Certificate, Install Font, and Remove AppX; PowerShell syntax highlighting with `AvalonEdit`; headless `--doctor`, `--audit`, `--sign`, and `--catalog-search` CLI flags.
- **Microsoft Store Ready (MSIX) & Supply-Chain Trust:** attaches `J365-IntunePSApp-3.0.8-win-x64.msix`, SPDX 2.3 SBOM (`sbom.spdx.json`), automated `msstore.yml`, **CodeQL**, and **Dependabot**.

### Download

- `J365-IntunePSApp-3.0.8-win-x64.zip`: complete offline portable suite (~255 MB) — extract and run `J365.IntunePSApp.exe`.
- `J365-IntunePSApp-3.0.8-win-x64.msix`: Microsoft Store / MSIX package.
- `J365-IntunePSApp-3.0.8-source.zip`: exact commit source code.
- `sbom.spdx.json` & `SHA256SUMS.txt`: SPDX 2.3 Software Bill of Materials and SHA-256 verification checksums.
