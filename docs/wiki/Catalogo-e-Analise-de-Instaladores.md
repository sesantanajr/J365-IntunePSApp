<p align="center">
  <a href="Catalog-and-Installer-Analysis.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 2: Catálogo e Análise de Instaladores**

# 2. Catálogo e Análise de Instaladores

<table><tr><td width="50%"><b>16.700+ Apps Winget e 338 Curados</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/catalog.png" alt="Catálogo e parâmetros curados" width="100%"></td><td width="50%"><b>Etapa 1 — Inspeção Automática do Instalador</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/installer.png" alt="Análise do instalador" width="100%"></td></tr></table>

> [!IMPORTANT]
> **Zero Palpites em Contexto SYSTEM:** Quando um instalador `.exe` não possui parâmetro silencioso comprovado (curadoria, manifesto winget ou assinatura binária), o J365 IntunePSApp deixa o campo explícito para validação em vez de arriscar uma janela travada nos dispositivos gerenciados.

---

O J365 IntunePSApp combina três camadas de inteligência sempre que você escolhe um aplicativo no catálogo ou arrasta um arquivo `.msi` / `.exe` local:

1. **Inspeção profunda de binários e tabelas MSI (`MsiReader` e `InstallerAnalyzer`)**
2. **Banco de dados diário do Winget (`CatalogBuilder` — 16.700+ apps)**
3. **Curadoria corporativa do Jornada 365 (`catalog/curated.json` — 338 apps)**

---

## 1. Inspeção Profunda de MSI (`MsiReader.Inspect`)

Na versão **3.0.10**, o leitor nativo consulta diretamente as tabelas internas do Windows Installer via `msi.dll`:

- **`Property` e Summary Information:** lê `ProductName`, `ProductVersion`, `Manufacturer`, `ProductCode`, `UpgradeCode`, `ARPURLINFOABOUT`, `ALLUSERS`, `MSIINSTALLPERUSER` e `ARPSYSTEMCOMPONENT`, além da arquitetura (`x64`, `Arm64`, `Intel` -> `x86`).
- **Tabelas `Directory` + `Component` + `File` + `Shortcut`:**
  - Percorre a árvore de diretórios até as pastas padrão do Windows (`ProgramFiles64Folder` -> `%ProgramFiles%`, `ProgramFilesFolder` -> `%ProgramFiles(x86)%`, `LocalAppDataFolder` -> `%LocalAppData%`, `CommonAppDataFolder` -> `%ProgramData%`).
  - Identifica os executáveis principais apontados pelos atalhos (ignorando utilitários de `uninstall`, `updater`, `crashreporter`) para preencher automaticamente os **Processos a fechar** e o **Caminho sugerido de detecção por arquivo**.
- **Proteções automáticas de escopo e visibilidade:**
  - **MSI de escopo duplo** (`ALLUSERS=2` + `MSIINSTALLPERUSER=1`): adiciona `ALLUSERS=1 MSIINSTALLPERUSER=""` para garantir instalação para todos os usuários sob `SYSTEM`.
  - **MSI somente por usuário** (sem `ALLUSERS`): altera automaticamente para o contexto **Usuário**.
  - **Componente oculto** (`ARPSYSTEMCOMPONENT=1`): muda a detecção para **Código do produto**, já que o Windows oculta o aplicativo da lista *Aplicativos instalados*.

---

## 2. Detecção de Tecnologias `.exe` (`InstallerAnalyzer`)

O `InstallerAnalyzer` inspeciona os primeiros **16 MB** e os últimos **512 KB** (alinhados em offset par para UTF-16LE) do executável em busca de assinaturas binárias e metadados PE:

| Tecnologia | Parâmetros de Instalação | Parâmetros de Desinstalação | Destaque na 3.0.10 |
| --- | --- | --- | --- |
| **NSIS (Padrão)** | `/S` | `/S` | `/S` maiúsculo (case-sensitive) |
| **Electron Builder NSIS (Máquina)** | `/S /allusers` | `/allusers /S` | Impede que a conta `SYSTEM` instale em `systemprofile\AppData\Local\Programs` |
| **Electron Builder NSIS (Usuário)** | `/S /currentuser` | `/currentuser /S` | Altera automaticamente para contexto `Usuário` |
| **Inno Setup** | `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART` | `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART` | Acrescenta `/ALLUSERS` ou `/CURRENTUSER` conforme o escopo |
| **WiX Burn Bundle** | `/quiet /norestart` | `/uninstall /quiet /norestart` | Reconhece `.wixburn`, `WixBurnManifest`, `WixBundleProviderKey` |
| **InstallShield (com MSI)** | `/s /v"/qn REBOOT=ReallySuppress"` | Pelo ProductCode MSI | Diferenciado de instaladores InstallScript puros |
| **InstallShield (InstallScript)** | `/s` | Resposta (`setup.iss`) | Orienta a gravação do arquivo de resposta com `setup.exe /r` |
| **Advanced Installer** | `/exenoui /qn /norestart` | Pelo ProductCode MSI | Reconhece pacotes Caphyon |
| **BitRock InstallBuilder** | `--mode unattended --unattendedmodeui none` | `--mode unattended --unattendedmodeui none` | Usado pelo PostgreSQL e agentes corporativos |
| **Install4j** | `-q` | `-q` | Comum em IDEs Java e ferramentas de segurança |
| **Qt Installer Framework** | `install --accept-licenses --default-answer --confirm-command` | `--default-answer --confirm-command purge` | Reconhece `QtInstallerFramework` / `QInstaller::` |
| **Velopack / Squirrel** | `--silent` | `--uninstall --silent` / `--uninstall -s` | Instaladores por usuário com auto-atualização |
| **7-Zip SFX** | Lido do cabeçalho | Depende do app interno | Lê `;!@Install@!UTF-8! ... ;!@InstallEnd@!`; configura Adobe Reader SFX sozinho |

---

## 3. Primeiro a Estrutura, Depois o Texto (Novidade na 3.1.0)

Marcadores de texto sozinhos podem enganar: um instalador que carrega outro instalador dentro contém o nome dos dois. Desde a 3.1.0 o `PeInspector` lê a **tabela de seções do PE** e descobre onde começa o **overlay** (o conteúdo depois da última seção), e o `InstallerAnalyzer.InspectExeStub` decide nesta ordem:

| Evidência | Tecnologia | Confiança |
| --- | --- | --- |
| Seção `.wixburn` no PE | WiX Burn | Alta |
| Primeiro cabeçalho do NSIS (`0xDEADBEEF` + `NullsoftInst`) no início do overlay, ou manifesto `Nullsoft.NSIS.exehead` na imagem | NSIS | Alta |
| Manifesto `JR.Inno.Setup` na imagem; o cabeçalho `Inno Setup Setup Data (x.y.z)` dá então a **versão do motor** (sozinho, dentro de um payload, não decide nada) | Inno Setup | Alta |
| Manifesto `7-Zip.7-Zip.7zipInstall` na imagem (o instalador do próprio 7-Zip, silencioso com `/S`) | 7-Zip Installer | Alta |
| Assinatura 7-Zip ou bloco `;!@Install@!UTF-8!` no início do overlay | 7-Zip SFX | Alta |
| Assinatura `Rar!` no início do overlay | WinRAR SFX | Alta |
| Marcadores de texto no próprio programa (recurso de versão e imagem) e, depois, em qualquer ponto (o método da 3.0.10) | qualquer | Média |

As notas da análise e o `--analyze` mostram a confiança e as evidências (`technologyConfidence`, `technologyEvidence`, `engineVersion`). Novas tecnologias: **IExpress** (`/Q:A /R:N`), **WinRAR SFX** (sem parâmetro silencioso universal: a nota diz o que conferir), **InstallAnywhere** (`-i silent`) e **7-Zip Installer** (`/S` para instalar e para desinstalar). A tecnologia fica gravada no projeto (`InstallerTechnology`) e orienta o comando de instalação (veja o [capítulo 4](Motor-de-Instalacao-e-Desinstalacao.md)).

Para um MSI, mais três tabelas são lidas:
- **`Upgrade`:** uma linha que remove o próprio `UpgradeCode` do pacote é um **major upgrade** (`msiMajorUpgrade`): o pacote remove e detecta pela família de upgrade.
- **`Media`:** gabinetes cujo nome não começa com `#` ficam **fora do `.msi`** (`companionFiles`). A validação não deixa gerar sem *Incluir todos os arquivos da pasta do instalador* quando eles estão ao lado do instalador, e avisa com os nomes quando faltam (erros `1311`/`2356` nos dispositivos).
- **`LaunchCondition`:** mostradas na análise; um MSI do InstallShield que exige `ISSETUPDRIVEN` recebe `ISSETUPDRIVEN=1` para instalar sem o `setup.exe`.

---

## 4. Catálogo Diário, Verificação de Links e 338 Apps Curados

- **Saúde diária dos links:** todos os dias o `CatalogBuilder` testa os ~16.700 links de instaladores. Se a versão mais recente responder `404`/`410`, ele recua automaticamente para a versão anterior funcional mais recente; se nenhuma funcionar, marca o item como *Link indisponível*.
- **Síntese inteligente (`CatalogService`):** aproveita `NestedInstallerType` (`nt`) quando `Type == "exe"`, usa `SilentWithProgress` (`swp`) quando `Silent` (`sw`) está em branco e limpa comandos `msiexec /i` colados em manifestos.
- **338 Aplicativos Curados (`catalog/curated.json`):** conferidos contra os nomes reais em *Aplicativos instalados* — trazendo processos a fechar, curingas validados, parâmetros de aceite de licença (Adobe Reader, Tableau, PostgreSQL), `removePrevious: false` para apps auto-atualizáveis e `neverRemove: true` para runtimes compartilhados (`Edge`, `WebView2`, `VC++`, `.NET`).
- **Microsoft Store ao vivo:** pesquise pelo nome ou ID da Store (`9PM860492SZD`) para publicar direto no Intune como *Aplicativo da Microsoft Store (novo)* (`winGetApp` via Graph beta).

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 1. Início Rápido e Primeira Execução](Inicio-Rapido.md) | [Início da Wiki](Inicio-PT.md) | [3. Fluxo de Empacotamento em 8 Etapas →](Fluxo-de-Empacotamento.md) |
