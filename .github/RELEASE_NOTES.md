## J365 IntunePSApp 3.0.10 — Core mais assertivo, catálogo expandido e Wiki bilíngue / Core Accuracy Overhaul & Bilingual Wiki

### Português

A **3.0.10** traz uma evolução profunda no motor principal de **instalação, desinstalação e detecção**, mantendo o executável portátil leve (~70 MB) e tornando cada pacote gerado muito mais assertivo em frotas reais do Microsoft Intune:

- **Instalação mais assertiva:**
  - **Inspeção profunda de MSI (`MsiReader.Inspect`):** lê as tabelas `Directory`, `Component`, `File` e `Shortcut` do MSI para preencher sozinho os **processos a fechar** e o **caminho portátil de detecção** (`%ProgramFiles%\...`), ajusta MSIs de escopo duplo (`ALLUSERS=1 MSIINSTALLPERUSER=""`), detecta MSIs por usuário e muda pacotes ocultos (`ARPSYSTEMCOMPONENT=1`) para detecção por *Código do produto*.
  - **Reconhecimento avançado de instaladores `.exe`:** diferencia **Electron Builder NSIS** por máquina (`/S /allusers`, evitando instalação silenciosa presa no perfil da conta `SYSTEM`) de por usuário (`/S /currentuser`), separa **InstallShield MSI** de **InstallScript**, reconhece **BitRock InstallBuilder** (`--mode unattended --unattendedmodeui none`), **Qt Installer**, **Setup Factory**, **InstallAware**, **Wise** e lê cabeçalhos **7-Zip SFX** (`RunProgram` e Adobe Reader SFX).
  - **Transformações `.mst` resolvidas automaticamente:** arquivos `.mst` relativos em `TRANSFORMS=` são passados em `-Transforms` resolvendo `Files\` e `SupportFiles\`, eliminando o erro `1624` do Windows Installer.
  - **Síntese aprimorada do catálogo:** aproveita `NestedInstallerType` (`nt`), usa `SilentWithProgress` quando `Silent` está vazio e limpa comandos `msiexec /i` colados em manifestos.
- **Desinstalação sem pontas soltas:**
  - Reconhece entradas MSI ocultas no registro (sem `WindowsInstaller = 1`, mas com `msiexec.exe {GUID}` no `UninstallString`) e remove via código do produto.
  - Preserva `/allusers` e `/currentuser` do `UninstallString` ao desinstalar apps Electron NSIS (eliminando falhas `69001`/`69002` onde `/S` sozinho deixava a cópia em `HKLM`).
  - Reconhece desinstaladores **WiX Burn**, **BitRock**, **Qt**, **Install4j**, **Velopack**, **Squirrel** e **Chromium (`--force-uninstall`)**, e ignora entradas `HKLM` em pacotes de contexto *Usuário*.
- **Detecção e comparação de versões à prova de falhas:**
  - Normaliza versões Win32 com vírgula (`2, 5, 1, 0`), atualizações `21.0.5_11`, metadados SemVer (`1.2.3+2026` = `1.2.3`) e pré-lançamentos numéricos naturais (`1.0-rc10` > `1.0-rc2`) de forma idêntica no C#, no script de detecção, na manutenção de versões mais novas e na publicação.
  - Resgata versões em branco no registro (`DisplayVersion` vazio) lendo automaticamente a versão do executável em `DisplayIcon` ou do arquivo da detecção composta.
  - Botão **Procurar...** na etapa 6 (generalizando caminhos locais para `%ProgramFiles%`, etc.) e sugestão automática do executável instalado.
- **Validação, CLI, Status no Intune, 338 apps curados e Wiki bilíngue:**
  - Novas validações antes de gerar (bloqueio de `msiexec /i` colado em propriedades MSI, verificação de `.mst` ausente, alerta de arquitetura `x86`/`x64` vs `ProgramFiles`), novos diagnósticos no *Status no Intune* (`0x87D30065`, `1601`, `1624`, `1625`, `1639`), novo comando **`--analyze <instalador>`** em JSON e novas opções no `--build`.
  - **338 aplicativos corporativos curados** validados contra o catálogo ao vivo e **nova [Wiki bilíngue no GitHub](https://github.com/sesantanajr/J365-IntunePSApp/wiki)** (Português e Inglês).

---

### English

**3.0.10** delivers a deep overhaul of the core **installation, uninstallation, and detection** engines while keeping the clean ~70 MB portable single-file architecture:

- **Smarter, more accurate installation:**
  - **Deep MSI layout inspection (`MsiReader.Inspect`):** walks `Directory`, `Component`, `File`, and `Shortcut` tables to auto-fill **processes to close** and **portable detection file paths** (`%ProgramFiles%\...`), configures dual-scope MSIs (`ALLUSERS=1 MSIINSTALLPERUSER=""`), detects per-user MSIs, and switches `ARPSYSTEMCOMPONENT=1` packages to *Product code* detection.
  - **Expanded `.exe` framework intelligence:** distinguishes machine-wide **Electron Builder NSIS** (`/S /allusers`, preventing silent `SYSTEM` installs into `systemprofile`) from per-user Electron setups (`/S /currentuser`), separates MSI-backed **InstallShield** from **InstallScript**, recognizes **BitRock InstallBuilder**, **Qt Installer**, **Setup Factory**, **InstallAware**, and **Wise**, and parses **7-Zip SFX** headers (`RunProgram` & Adobe Reader SFX).
  - **Automatic `.mst` transform path resolution:** resolves relative `.mst` files in `TRANSFORMS=` across `Files\` and `SupportFiles\` via `-Transforms`, preventing MSI error `1624`.
  - **Catalog switch synthesis:** leverages `NestedInstallerType` (`nt`), falls back to `SilentWithProgress`, and strips pasted `msiexec /i` tokens from manifests.
- **Reliable uninstallation on endpoints:**
  - Detects hidden MSI registry entries (`UninstallString` invoking `msiexec.exe {GUID}` without `WindowsInstaller = 1`), preserves `/allusers` and `/currentuser` during Electron NSIS uninstalls (eliminating `69001`/`69002` leftovers in `HKLM`), recognizes **WiX Burn**, **BitRock**, **Qt**, **Install4j**, **Velopack**, **Squirrel**, and **Chromium (`--force-uninstall`)**, and filters out `HKLM` copies in *User*-context packages.
- **Resilient detection & version comparison:**
  - Synchronized comparison across C# and PowerShell for Win32 comma versions (`2, 5, 1, 0`), `21.0.5_11` updates, SemVer `+build` metadata (`1.2.3+2026` == `1.2.3`), and natural pre-releases (`1.0-rc10` > `1.0-rc2`).
  - Automatically rescues blank ARP `DisplayVersion` values from `DisplayIcon` or the composite detection file, plus a new **Browse...** button on Step 6 that generalizes local paths to `%ProgramFiles%`.
- **Validation, CLI `--analyze`, Intune diagnostics, 338 curated apps & Bilingual Wiki:**
  - Pre-build checks for pasted `msiexec /i`, missing `.mst` files, and `x86`/`x64` `ProgramFiles` mismatches; new *Status in Intune* hints (`0x87D30065`, `1601`, `1624`, `1625`, `1639`); headless **`--analyze <installer>`** JSON inspection and richer `--build` flags; **338 verified curated enterprise apps**; and a complete **[Bilingual GitHub Wiki](https://github.com/sesantanajr/J365-IntunePSApp/wiki)** (English & Portuguese).

### Download

- `J365-IntunePSApp-3.0.10-win-x64.zip`: extraia e execute `J365.IntunePSApp.exe` / extract and run the portable application.
- `J365-IntunePSApp-3.0.10-source.zip`: código-fonte / source code.
- `SHA256SUMS.txt`: verificações SHA-256 / SHA-256 checksums.

Já tem o J365 IntunePSApp? Em **Configurações > Geral > Verificar agora** ele baixa e instala esta versão. / Already using it? **Settings > General > Check now** downloads and installs this version.

Baseado no PSAppDeployToolkit. Criado por Sérgio Sant'Ana Junior — Jornada 365.
