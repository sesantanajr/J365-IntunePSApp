# Microsoft Store Publishing Guide (MSIX) / Guia de Publicação na Microsoft Store

*English below · Português primeiro.*

---

## Português (Brasil)

A partir da versão **3.0.8**, o **J365 IntunePSApp** já é entregue com **empacotamento MSIX nativo** (`J365-IntunePSApp-<versão>-win-x64.msix`), detecção automática de container MSIX (`AppPaths.IsMsixPackaged` com dados gravados em `%LOCALAPPDATA%\J365\IntunePSApp`) e workflow de publicação automatizada via GitHub Actions (`.github/workflows/msstore.yml`) usando a **Microsoft Store Developer CLI (`msstore`)**.

### O que já está automatizado vs. o que requer sua conta pessoal (1 única vez)

A Microsoft exige verificação de identidade KYC pessoal (documento oficial + selfie) do desenvolvedor no **Microsoft Partner Center** — ninguém além do proprietário pode criar essa conta. A boa notícia: desde 2025, **contas individuais na Microsoft Store são 100% gratuitas (\$0, sem cartão de crédito)**!

### Passo a passo único (10 minutos)

1. **Crie sua conta gratuita de desenvolvedor individual (\$0):**
   - Acesse [https://storedeveloper.microsoft.com](https://storedeveloper.microsoft.com) com sua conta Microsoft pessoal e conclua a verificação de identidade.
2. **Reserve o nome do aplicativo no Partner Center:**
   - Em *Apps and games > New product > MSIX or PWA app*, reserve **`J365 IntunePSApp`**.
   - Abra *Product management > Product identity* e anote:
     - `Package/Identity/Name` (ex.: `12345Jornada365.J365IntunePSApp`)
     - `Package/Identity/Publisher` (ex.: `CN=XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX`)
     - `Store ID / App ID` (ex.: `9NXXXXXXXXXX`)
3. **Configure o GitHub para publicar automaticamente a cada versão:**
   - Em **Settings > Secrets and variables > Actions** no repositório `sesantanajr/J365-IntunePSApp`:
     - **Variables:**
       - `MSSTORE_IDENTITY_NAME` = seu `Package/Identity/Name`
       - `MSSTORE_PUBLISHER` = seu `Package/Identity/Publisher`
       - `MSSTORE_APP_ID` = seu `Store ID`
     - **Secrets** (gerados em *Partner Center > Account settings > User management > Microsoft Entra applications*):
       - `MSSTORE_SELLER_ID`
       - `MSSTORE_TENANT_ID`
       - `MSSTORE_CLIENT_ID`
       - `MSSTORE_CLIENT_SECRET`
4. **Dispare a publicação (1 clique):**
   - No GitHub, abra **Actions > Publish to Microsoft Store > Run workflow**, informe a tag (ex.: `v3.0.8`) e o `.msix` já compilado na release será enviado automaticamente para revisão da Microsoft Store!
   - *(Ou envie manualmente o arquivo `J365-IntunePSApp-3.0.8-win-x64.msix` da aba Releases direto no portal do Partner Center!)*

### Notas prontas para os revisores da Microsoft Store (`runFullTrust`)

Ao enviar pela primeira vez, cole o texto abaixo em **Submission options > Notes for certification**:

> J365 IntunePSApp is an open-source Windows IT administrator tool (MIT License, source at https://github.com/sesantanajr/J365-IntunePSApp) that builds Microsoft Intune Win32 deployment packages (`.intunewin`) using PSAppDeployToolkit v4, PowerShell 7, and WiX Toolset. It declares `runFullTrust` because it inspects local `.msi`/`.exe` installers, creates `.intunewin` archives in user-selected folders, runs PowerShell syntax/security auditing (`PSScriptAnalyzer`), signs generated scripts with user-chosen Authenticode certificates, and optionally launches Windows Sandbox (`.wsb`). All outbound connections go exclusively to user-initiated endpoints (GitHub, winget vendor URLs, Microsoft Graph / Entra ID). No telemetry is collected.

---

## English

Starting with **v3.0.8**, **J365 IntunePSApp** ships with full **Microsoft Store MSIX packaging** (`store/Package.appxmanifest`, `tools/Build-Msix.ps1`, MSIX runtime container awareness via `GetCurrentPackageFullName`, and `.github/workflows/msstore.yml`).

### Building the MSIX locally (Windows 10/11 with Windows SDK)

```powershell
dotnet publish src/IntunePSApp -c Release -r win-x64 -o publish -p:Version=3.0.8
./tools/Stage-Bundle.ps1 -PublishDir publish -Version 3.0.8 -OutSbom dist/sbom.spdx.json
./tools/Build-Msix.ps1 -PublishDir publish -OutMsix dist/J365-IntunePSApp-3.0.8-win-x64.msix -Version 3.0.8 `
  -IdentityName '<PartnerCenter-Identity-Name>' -Publisher '<PartnerCenter-Publisher>'
```

### Automated Submission via GitHub Actions

1. Register a free (\$0) individual developer account at [storedeveloper.microsoft.com](https://storedeveloper.microsoft.com).
2. Reserve **`J365 IntunePSApp`** in Partner Center and copy `Identity/Name`, `Identity/Publisher`, and `App ID`.
3. Add repository variables (`MSSTORE_IDENTITY_NAME`, `MSSTORE_PUBLISHER`, `MSSTORE_APP_ID`) and Partner Center Entra app secrets (`MSSTORE_SELLER_ID`, `MSSTORE_TENANT_ID`, `MSSTORE_CLIENT_ID`, `MSSTORE_CLIENT_SECRET`).
4. Run **Actions > Publish to Microsoft Store** with the release tag (e.g., `v3.0.8`).

### Ready-to-Use Store Listing Copy

- **Title:** J365 IntunePSApp
- **Short description (EN):** Package any Windows app for Microsoft Intune in minutes, zero scripting. Built on PSAppDeployToolkit 4 with offline PowerShell 7.7, Defender Shield & WiX MSI Wrapper.
- **Descrição curta (PT-BR):** Empacote qualquer aplicativo Windows para o Microsoft Intune em minutos, sem scripts. Baseado em PSAppDeployToolkit 4 com PowerShell 7.7 offline, Defender Shield e conversor MSI.
- **Category:** Developer tools > Utilities & tools
- **Privacy policy URL:** `https://github.com/sesantanajr/J365-IntunePSApp/blob/main/SECURITY.md`
