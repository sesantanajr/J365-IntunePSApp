<p align="center"><a href="README.md">English</a> · <strong>Português (Brasil)</strong></p>

<p align="center"><img src="docs/assets/hero-pt-BR.svg" alt="J365 IntunePSApp 3.0.10 — do instalador ao Intune, com controle em cada etapa" width="100%"></p>

<p align="center"><b>Menos tarefas repetitivas. Mais consistência nos seus pacotes.</b><br>Uma interface visual para preparar, personalizar, testar e publicar aplicativos Windows no Microsoft Intune.</p>
<p align="center"><a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.0.10/J365-IntunePSApp-3.0.10-win-x64.zip"><img src="docs/assets/download-pt-BR.svg" alt="Baixar J365 IntunePSApp 3.0.10 — Windows x64" width="400"></a></p>
<p align="center"><a href="#novidades-3010">Novidades da 3.0.10</a> · <a href="#recursos">Conheça os recursos</a> · <a href="docs/USER-GUIDE.pt-BR.md"><b>Manual de uso</b></a> · <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki"><b>Wiki (PT / EN)</b></a> · <a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/tag/v3.0.10">Notas da versão</a></p>
<p align="center"><a href="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/build.yml"><img alt="Build and tests" src="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/build.yml/badge.svg"></a> <a href="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/codeql.yml"><img alt="CodeQL" src="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/codeql.yml/badge.svg"></a> <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/license-MIT-315CF5?style=flat-square"></a> <img alt="Windows x64" src="https://img.shields.io/badge/Windows-x64-0A5CA8?style=flat-square"></p>

## Seu próximo pacote começa aqui

Transforme um instalador MSI ou EXE — ou qualquer aplicativo do catálogo do winget e da Microsoft Store — em um pacote organizado para o Microsoft Intune. O **J365 IntunePSApp** reúne a configuração da instalação, a experiência do usuário, as ações, a detecção e a publicação em um fluxo guiado baseado no **PSAppDeployToolkit**.

| Prepare com mais agilidade | Padronize a experiência | Mantenha o controle |
| --- | --- | --- |
| Catálogo do winget e da Microsoft Store, análise de instaladores, sugestões de parâmetros silenciosos e deploy em lote. | Instalação silenciosa ou com notificação, logo, cores, mensagens e padrões reutilizáveis da sua empresa. | Revisão antes de gerar, testes, logs e proteção contra publicação de pacotes desatualizados. |

<a href="docs/screenshots/pt-BR/home-dark.png"><img src="docs/screenshots/pt-BR/home-dark.png" alt="J365 IntunePSApp 3.0.10: banco de dados, pacotes, toolkit e conexão com o Intune num relance" width="100%"></a>

**Um fluxo completo:** catálogo ou instalador → aplicativo → experiência → ações → desinstalação → detecção → visual → geração → teste → publicação. Cada tela está explicada no **[manual de uso](docs/USER-GUIDE.pt-BR.md)**.

## Manual de uso e Wiki Oficial

**[Abra o manual de uso](docs/USER-GUIDE.pt-BR.md)**: todas as telas, passo a passo e com capturas — instalação e primeira execução, catálogo (winget e Microsoft Store), as oito etapas do editor, testes, conexão e publicação no Intune, substituição de versões, status da instalação, deploy em lote, configurações, atualização do aplicativo, linha de comando e solução de problemas. *In English: [User manual](docs/USER-GUIDE.md).*

**[Acesse a Wiki Oficial Bilíngue (Português e Inglês)](https://github.com/sesantanajr/J365-IntunePSApp/wiki)** — documentação técnica aprofundada para administradores e automação:

| Guias da Wiki em Português | English Wiki Guides |
| --- | --- |
| [Início Rápido](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Inicio-Rapido) · [Catálogo e Análise](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Catalogo-e-Analise-de-Instaladores) · [Fluxo em 8 Etapas](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Fluxo-de-Empacotamento) · [Motor de Instalação e Remoção](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Motor-de-Instalacao-e-Desinstalacao) · [Detecção e Marca do Pacote](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Regras-de-Deteccao-e-Marca-do-Pacote) · [23 Ações Prontas](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Acoes-Prontas) · [Lote e Kits](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Empacotamento-em-Lote-e-Kits) · [Publicação e Substituição](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Publicacao-no-Intune-e-Substituicao) · [Assinatura e App Control](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Assinatura-de-Scripts-e-App-Control) · [Linha de Comando](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Linha-de-Comando-e-Automacao) · [Arquitetura e Segurança](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Arquitetura-e-Seguranca) · [Solução de Problemas e Erros](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Solucao-de-Problemas-e-Codigos-de-Erro) · [FAQ](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Perguntas-Frequentes) | [Getting Started](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Getting-Started) · [Catalog & Installer Analysis](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Catalog-and-Installer-Analysis) · [8-Step Workflow](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Packaging-Workflow) · [Install & Uninstall Engine](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Install-and-Uninstall-Engine) · [Detection & Package Mark](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Detection-Rules-and-Package-Mark) · [23 Ready-Made Actions](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Ready-Made-Actions) · [Batch & Kits](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Batch-Packaging-and-Kits) · [Intune Publishing & Supersedence](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Publishing-to-Intune-and-Supersedence) · [Script Signing & App Control](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Script-Signing-and-App-Control) · [CLI & Automation](https://github.com/sesantanajr/J365-IntunePSApp/wiki/CLI-and-Automation) · [Architecture & Security](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Architecture-and-Security) · [Troubleshooting & Error Codes](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Troubleshooting-and-Error-Codes) · [FAQ](https://github.com/sesantanajr/J365-IntunePSApp/wiki/FAQ) |

<a id="recursos"></a>
## Conheça o que você pode fazer

Capturas reais do fluxo da **3.0.10** com uma empresa demonstrativa (Contoso) e o MSI do 7-Zip, empacotado de verdade. Clique nas imagens para ampliar. A conexão com o Intune é um exemplo: nada foi publicado em um tenant.

### 01 · Encontre qualquer aplicativo

Pesquise mais de 16,5 mil aplicativos do winget pelo nome, fabricante ou ID — com filtros rápidos (**Todos**, **Curados**, **MSI**, **EXE**), cada instalador, os parâmetros silenciosos que serão usados e **338 aplicativos corporativos curados pelo Jornada 365** — além da Microsoft Store ao vivo, pelo nome ou ID do produto. **Baixar e empacotar** confere o instalador pelo SHA256 e o abre no editor já preenchido.

<a href="docs/screenshots/pt-BR/catalog.png"><img src="docs/screenshots/pt-BR/catalog.png" alt="Busca no catálogo com instaladores, parâmetros silenciosos e curadoria" width="100%"></a>

### 02 · Apresente melhor seus aplicativos no Intune

O instalador é analisado e reconhecido; nome, versão, arquitetura, contexto e ícone são preenchidos. Descrição, fabricante, desenvolvedor, proprietário e links de informações e privacidade vão para o Intune nos campos próprios.

<table><tr><td width="50%"><b>Aplicativo, arquitetura e contexto</b><br><a href="docs/screenshots/pt-BR/application.png"><img src="docs/screenshots/pt-BR/application.png" alt="Etapa Aplicativo" width="100%"></a></td><td width="50%"><b>Informações exibidas no Intune e no Portal da Empresa</b><br><a href="docs/screenshots/pt-BR/metadata.png"><img src="docs/screenshots/pt-BR/metadata.png" alt="Informações do aplicativo para o Intune" width="100%"></a></td></tr></table>

### 03 · Cuide da experiência de quem recebe a instalação

Escolha entre a instalação **com notificação** (as janelas do pacote e as notificações do Intune) e a **silenciosa** (nada aparece), defina o fechamento de aplicativos e as mensagens, com a prévia ao vivo da janela real do PSAppDeployToolkit. A instalação não pode ser adiada. Adicione ações antes e depois da instalação — 23 prontas, para arquivos, registro, serviços, regras de firewall, certificados, fontes, dependências e comandos — com realce de PowerShell e verificação do código dos seus scripts.

<table><tr><td width="50%"><b>Instalação silenciosa ou com notificação</b><br><a href="docs/screenshots/pt-BR/experience.png"><img src="docs/screenshots/pt-BR/experience.png" alt="Instalação silenciosa ou com notificação" width="100%"></a></td><td width="50%"><b>Ações prontas e arquivos extras</b><br><a href="docs/screenshots/pt-BR/actions.png"><img src="docs/screenshots/pt-BR/actions.png" alt="Ações prontas e arquivos extras" width="100%"></a></td></tr></table>

### 04 · Planeje a atualização e a detecção

Escolha o que cada pacote faz com as versões já instaladas: **remover qualquer versão** (mais antiga, a mesma ou mais nova) e instalar de novo, **manter uma versão mais nova** ou **instalar por cima**. Componentes compartilhados (runtimes do Visual C++ e do .NET, WebView2, Edge) nunca são removidos e, se uma cópia não puder ser removida, a instalação para em vez de deixar duas versões lado a lado. Com **Reinstalar também onde o app já está instalado**, o Intune executa o pacote uma vez em cada dispositivo, inclusive onde um pacote anterior já instalou o app. Detecte por nome/versão, código do produto, arquivo ou nome e arquivo juntos, com a marca do pacote, e teste a regra no seu computador.

<table><tr><td width="50%"><b>Versões anteriores e versões mantidas</b><br><a href="docs/screenshots/pt-BR/uninstall.png"><img src="docs/screenshots/pt-BR/uninstall.png" alt="Tratamento de versões anteriores" width="100%"></a></td><td width="50%"><b>Regras de detecção e testes locais</b><br><a href="docs/screenshots/pt-BR/detection.png"><img src="docs/screenshots/pt-BR/detection.png" alt="Regras de detecção e testes locais" width="100%"></a></td></tr></table>

### 05 · Dê aos pacotes a identidade da sua empresa

Use o nome, o logo e a cor de destaque da sua empresa nas janelas do PSAppDeployToolkit, salve tudo como padrão da empresa e trabalhe no tema claro, escuro ou igual ao Windows.

<table><tr><td width="50%"><b>Identidade visual e cores</b><br><a href="docs/screenshots/pt-BR/branding.png"><img src="docs/screenshots/pt-BR/branding.png" alt="Identidade visual e cores" width="100%"></a></td><td width="50%"><b>Aparência do editor</b><br><a href="docs/screenshots/pt-BR/appearance.png"><img src="docs/screenshots/pt-BR/appearance.png" alt="Aparência do editor" width="100%"></a></td></tr></table>

### 06 · Gere, teste e saiba quando gerar de novo

Um clique monta o pacote do PSAppDeployToolkit, o script de detecção e o `.intunewin`, com os comandos e as instruções para o Intune, mostrando a porcentagem real e o tempo restante enquanto gera. Teste aqui ou no Windows Sandbox. Configurações alteradas marcam o resultado como desatualizado e desligam publicação e testes até você gerar de novo.

<table><tr><td width="50%"><b>Pacote pronto para o Intune</b><br><a href="docs/screenshots/pt-BR/generated.png"><img src="docs/screenshots/pt-BR/generated.png" alt="Pacote pronto para o Intune" width="100%"></a></td><td width="50%"><b>Pacote desatualizado: gere novamente</b><br><a href="docs/screenshots/pt-BR/needs-rebuild.png"><img src="docs/screenshots/pt-BR/needs-rebuild.png" alt="Aviso de pacote desatualizado" width="100%"></a></td></tr></table>

### 07 · Conecte, publique e acompanhe a instalação

Conecte com a sua conta, com um certificado do aplicativo guardado no TPM, com um registro que já existe ou pelo Azure Cloud Shell. Crie ou atualize o app no Intune com a porcentagem e o tempo restante do envio, o ícone, a detecção, os requisitos e uma atribuição opcional (disponível, obrigatória ou desinstalação, com um grupo excluído) — ou, novidade da 2.8, publique a versão nova como um app novo que **substitui** o anterior e implante grupo a grupo. Depois, o **Status no Intune** mostra os dispositivos instalados, com falha e pendentes, com cada código de erro explicado. [Guia de publicação](docs/INTUNE-PUBLISH.md).

<table><tr><td width="50%"><b>Formas de conectar</b><br><a href="docs/screenshots/pt-BR/connection.png"><img src="docs/screenshots/pt-BR/connection.png" alt="Opções de conexão com o Microsoft Intune" width="100%"></a></td><td width="50%"><b>Publicar no Intune</b><br><a href="docs/screenshots/pt-BR/publish.png"><img src="docs/screenshots/pt-BR/publish.png" alt="Janela de publicação" width="100%"></a></td></tr><tr><td width="50%"><b>Uma versão nova que substitui a anterior</b><br><a href="docs/screenshots/pt-BR/publish-supersede.png"><img src="docs/screenshots/pt-BR/publish-supersede.png" alt="Atualizar uma versão anterior, substituí-la ou criar outro app" width="100%"></a></td><td width="50%"><b>Status no Intune</b><br><a href="docs/screenshots/pt-BR/status.png"><img src="docs/screenshots/pt-BR/status.png" alt="Dispositivos instalados, com falha e pendentes, com os códigos de erro explicados" width="100%"></a></td></tr></table>

### 08 · Implante vários aplicativos de uma vez

Marque aplicativos do catálogo (winget ou Microsoft Store), defina o que eles têm em comum e gere — e, se quiser, publique — todos. As escolhas em comum incluem o que fazer com as versões já instaladas e a reinstalação onde o app já está; cada aplicativo mostra a etapa, a porcentagem e o tempo restante. O que precisaria de um palpite é pulado com o motivo e pode ser terminado no editor.

<a href="docs/screenshots/pt-BR/batch.png"><img src="docs/screenshots/pt-BR/batch.png" alt="Geração e deploy em lote com o estado de cada aplicativo" width="100%"></a>

### 09 · Encontre seus pacotes e retome o trabalho

Reabra projetos, pesquise pelo nome ou fabricante, ordene por data, nome ou atualizações disponíveis e saia de uma busca vazia com um clique.

<table><tr><td width="50%"><b>Biblioteca de pacotes e ordenação</b><br><a href="docs/screenshots/pt-BR/packages.png"><img src="docs/screenshots/pt-BR/packages.png" alt="Biblioteca de pacotes e ordenação" width="100%"></a></td><td width="50%"><b>Busca sem resultados com ação de recuperação</b><br><a href="docs/screenshots/pt-BR/no-results.png"><img src="docs/screenshots/pt-BR/no-results.png" alt="Busca sem resultados com ação de recuperação" width="100%"></a></td></tr></table>

### 10 · Trabalhe do seu jeito

Português ou inglês, claro ou escuro, portátil ou instalado para o seu usuário, atualizações sem sair do aplicativo e padrões que todo pacote novo segue.

<table><tr><td width="50%"><b>Configurações gerais, atualizações e pastas</b><br><a href="docs/screenshots/pt-BR/settings.png"><img src="docs/screenshots/pt-BR/settings.png" alt="Configurações gerais" width="100%"></a></td><td width="50%"><b>Configurações e estado da conexão</b><br><a href="docs/screenshots/pt-BR/intune.png"><img src="docs/screenshots/pt-BR/intune.png" alt="Configurações e estado da conexão" width="100%"></a></td></tr></table>

## O que você leva ao gerar um pacote

| Entrega | Para que serve |
| --- | --- |
| **Arquivo `.intunewin`** | Conteúdo preparado para o upload ao Microsoft Intune. |
| **Pacote PSAppDeployToolkit** | Estrutura de implantação com instalação, desinstalação, ações e experiência do usuário. |
| **Script de detecção** | Regra para verificar se o aplicativo está instalado conforme a configuração. |
| **Comandos e instruções** | Referência para instalação, desinstalação e preenchimento dos campos do Intune. |
| **Metadados e projeto** | Informações do aplicativo e configurações para reabrir e evoluir o pacote. |
| **Scripts assinados (opcional)** | Com o seu certificado de assinatura de código, o script do pacote e o script de detecção são assinados antes de o `.intunewin` ser fechado. |

O teste pode ser executado localmente ou no **Windows Sandbox**, quando disponível, com resultados e logs. Também há comandos de linha para automação. [Consulte a documentação](docs/BUILDING.md).

<a id="comecar"></a>
## Comece em três passos

1. Use o botão de download no topo e extraia o ZIP para uma pasta.
2. Abra **`J365.IntunePSApp.exe`** e conclua a preparação das ferramentas. O runtime está incluído; não é necessário instalar o SDK .NET.
3. Escolha um instalador ou um aplicativo do catálogo, configure o projeto e revise antes de gerar — ou marque vários aplicativos (winget ou Microsoft Store) e faça o deploy de todos juntos. Valide em um grupo piloto antes de distribuir. O [manual de uso](docs/USER-GUIDE.pt-BR.md) percorre cada tela.

<a id="novidades-3010"></a>
## Novidades da 3.0.10 (Core mais assertivo e Wiki bilíngue)

A 3.0.10 aprofunda a precisão dos motores de **instalação, desinstalação e detecção** para instaladores corporativos reais, mantendo o formato portátil de arquivo único (~70 MB):

- **Inspeção profunda de tabelas MSI (`MsiReader.Inspect`):** lê as tabelas `Directory`, `Component`, `File` e `Shortcut` para preencher sozinho os **processos a fechar** e o **caminho portátil de detecção** (`%ProgramFiles%\...`), ajusta MSIs de escopo duplo (`ALLUSERS=1 MSIINSTALLPERUSER=""`), detecta MSIs por usuário e muda pacotes ocultos (`ARPSYSTEMCOMPONENT=1`) para detecção por *Código do produto*.
- **Inteligência ampliada para instaladores `.exe`:** detecta o escopo de instaladores **Electron Builder NSIS** (`/S /allusers` para pacotes *Sistema* — impedindo que a instalação silenciosa caia no perfil `systemprofile` — e `/S /currentuser` + contexto *Usuário* para pacotes somente por usuário), diferencia **InstallShield MSI** de **InstallScript**, reconhece **BitRock InstallBuilder** (`--mode unattended --unattendedmodeui none`), **Qt Installer**, **Setup Factory**, **InstallAware** e **Wise**, e analisa cabeçalhos **7-Zip SFX** (`RunProgram` e Adobe Reader SFX).
- **Resolução automática de transformações `.mst`:** resolve arquivos `.mst` relativos em `TRANSFORMS="corp.mst"` nas pastas `Files\` e `SupportFiles\` via `Start-ADTMsiProcess -Transforms`, eliminando o erro `1624` do Windows Installer.
- **Desinstalação assertiva nos endpoints:** reconhece entradas MSI ocultas no registro (sem `WindowsInstaller = 1`, mas chamando `msiexec.exe {GUID}` no `UninstallString`), preserva `/allusers` e `/currentuser` na remoção de apps Electron NSIS (eliminando falhas `69001`/`69002` onde `/S` sozinho deixava a cópia em `HKLM`), reconhece **WiX Burn**, **BitRock**, **Qt**, **Install4j**, **Velopack**, **Squirrel** e **Chromium (`--force-uninstall`)**, e isola cópias `HKLM` em pacotes de contexto *Usuário*.
- **Detecção resiliente e comparação unificada de versões:** trata de forma idêntica em C# e PowerShell versões Win32 com vírgula (`2, 5, 1, 0`), atualizações `21.0.5_11`, metadados SemVer (`1.2.3+2026` == `1.2.3`) e pré-lançamentos numéricos naturais (`1.0-rc10` > `1.0-rc2`); resgata `DisplayVersion` vazio no registro lendo a versão do executável em `DisplayIcon` ou do arquivo composto; adiciona o botão **Procurar...** na etapa 6 generalizando caminhos locais para `%ProgramFiles%`.
- **Validação pré-build, CLI `--analyze`, diagnósticos do Intune, 338 apps curados e Wiki bilíngue:** bloqueia `msiexec /i` colado em propriedades MSI, alerta `.mst` ausente e divergências `x86`/`x64` vs `ProgramFiles`; adiciona `J365.IntunePSApp.exe --analyze <instalador>` em JSON e novas flags no `--build`; explica os códigos `0x87D30065`, `1601`, `1624`, `1625` e `1639` no *Status no Intune*; amplia a curadoria para **338 aplicativos corporativos verificados**; e estreia a **[Wiki bilíngue no GitHub](https://github.com/sesantanajr/J365-IntunePSApp/wiki)**.

<a id="novidades-309"></a>
## Novidades da 3.0.9 (ajuste fino)

A 3.0.9 mantém o que a 3.0.8 trouxe para os pacotes e para o Intune e retira o que não cabia numa ferramenta de empacotamento.

- **O download volta a ser o aplicativo (cerca de 70 MB):** a suíte offline da 3.0.8 (um zip de 250 MB com PowerShell 7, PSScriptAnalyzer, Pester, WiX, 7-Zip, lessmsi, um toolkit de pré-lançamento e uma cópia do banco de dados) saiu. O PSAppDeployToolkit e o banco de dados são baixados no primeiro uso, como na 3.0.7, e as pastas que a 3.0.8 deixou ao lado do executável são removidas na primeira abertura.
- **Saíram:** os cinco kits prontos (*Kits Corporativos Prontos*) e a biblioteca de 20 Proactive Remediations da tela inicial, os dois fora do trabalho de empacotar um aplicativo; o conversor de portátil para MSI (WiX); o canal de pré-lançamento do PSAppDeployToolkit (4.2.0-rc2); o pacote MSIX e o workflow da Microsoft Store; os testes Pester e o manifesto de hashes gravados em todo pacote; a nota e o nome "Defender Shield" da verificação de scripts; as opções `--doctor` e `--sign`. Os seus kits de lote (`.j365batch.json`) continuam.
- **O PSAppDeployToolkit 4.1.8 volta a ser 4.1.8:** a 3.0.8 lia uma linha de exemplo que o toolkit deixa comentada no manifesto e chamava a 4.1.8 estável de "4.1.8-alpha1"; as cópias salvas com esse nome recebem o nome certo. Só versões estáveis são baixadas, e um modelo `.7z` (4.2) é extraído de uma só vez.
- **Assinatura de scripts que vale no Intune:** com um certificado de assinatura de código escolhido em *Configurações › Componentes*, o script do pacote e o script de detecção são assinados antes de o `.intunewin` ser fechado (a 3.0.8 assinava o script de detecção depois de copiá-lo, e o Intune o recebia sem assinatura), com carimbo de data/hora quando o serviço responde. A verificação de assinatura do Intune nunca é ligada sozinha: a janela *Publicar* a oferece só para um script de detecção assinado. *Exportar .cer e guia do Intune* grava um guia com perfis que existem no Intune (Raiz confiável e, para Editores Confiáveis, o OMA-URI do CSP RootCATrustedCertificates).
- **Publicação de novo pelo Windows PowerShell 5.1**, como na 3.0.7 (a 3.0.8 dependia do PowerShell 7 que carregava). Uma atribuição de *desinstalação* para todos os usuários ou todos os dispositivos agora pede confirmação, como a *obrigatória* já pedia, e o lote aplica a assinatura, o grupo excluído e a substituição salvos num kit.
- **Verificação de scripts sem alarmes falsos:** `HKCU` dentro de `Invoke-ADTAllUsersRegistryAction` ou com `-SID`, pacotes instalados para o usuário, comentários e o módulo do próprio toolkit não são mais apontados, e cada ponto mostra a sua linha. `--audit <script|pasta>` faz a verificação pela linha de comando.
- **Correções:** as regras de firewall aceitam portas e intervalos TCP/UDP (a 3.0.8 descartava a porta com o protocolo *Any*, o que abria a regra para todas as portas, e filtrava a porta local nas regras de saída) e são removidas pelo nome exato; uma fonte com o arquivo em uso é instalada com outro nome em vez de falhar; a detecção por arquivo só usa a versão do produto quando a versão do arquivo segue outra numeração; parâmetros que eram palpites (desinstalação do InstallShield e do Advanced Installer, instalação do 7-Zip SFX) saíram; remover a instalação por usuário espera o aplicativo fechar; *Configurações* mantém um certificado escolhido que sumiu em vez de apagá-lo; o Dependabot abre um pull request agrupado por mês.

## Novidades da 3.0.8

- **23 ações prontas do PSAppDeployToolkit 4:** novas **Adicionar/Remover regra do Firewall do Windows**, **Instalar certificado**, **Instalar fonte** e **Remover pacote AppX/MSIX**, com realce de PowerShell no visualizador de scripts e no editor de ações.
- **Detecção por nome e arquivo juntos** (`RegistryAndFile`), código de produto do MSI lido direto e nova tentativa no 1618 (outra instalação em andamento) também na remoção.
- **Publicação:** intenção de *desinstalação*, grupo do Entra ID excluído da atribuição, prioridade da Otimização de Entrega, Windows 11 25H2 como sistema mínimo e verificação de assinatura opcional para scripts de detecção assinados.
- **Instaladores:** parâmetros silenciosos do Velopack e do Qt Installer, 7-Zip SFX reconhecido, marcas do instalador encontradas também em texto UTF-16 e ícones do programa de dentro de instaladores NSIS e 7z quando o 7-Zip está instalado no computador.
- **254 aplicativos corporativos curados**, builds determinísticos compatíveis com CET (pilha de sombra), análise **CodeQL** e atestado de procedência dos arquivos da release.

## Novidades da 3.0.7 (Big Update)

- **18 ações prontas do PSAppDeployToolkit 4:** adicionadas **Definir valor no registro de todos os usuários** via `Invoke-ADTAllUsersRegistryAction` (`HKCU` de contas conectadas, perfis descarregados e perfil padrão para novos logins), **Iniciar serviço** (com modo de inicialização) e **Extrair arquivo `.zip`**, além de busca instantânea na janela de ações, edição com duplo clique e correção do `CopyFile` para arquivo específico.
- **175 aplicativos corporativos curados** (mais que o dobro dos 84 anteriores), validados contra o banco de dados ao vivo do winget com processos a fechar, padrões em *Aplicativos instalados*, parâmetros silenciosos de instalação e desinstalação, regras `neverRemove`/`removePrevious` e notas bilíngues, acompanhados de filtros **Todos / Curados / MSI / EXE** e busca com pontuação por prefixo de palavras.
- **Kits de deploy em lote (`.j365batch.json`), pré-download paralelo e exportação CSV:** salve e recarregue seleções e opções em comum (**Salvar kit** / **Carregar kit** ou `--batch @kit.j365batch.json`), baixe o próximo instalador em segundo plano enquanto o pacote atual é gerado e exporte os relatórios em **CSV**.
- **Publicação direta em *Meus pacotes*, grupos salvos do Entra ID e códigos de retorno personalizados:** publique pacotes prontos direto da biblioteca, reutilize grupos do Entra ID com nomes amigáveis na publicação, no lote e no status, e leve os códigos extras de sucesso (`ExtraSuccessCodes`) automaticamente para o `intune-app.json`, os `returnCodes` do Intune e o teste no Windows Sandbox.
- **Status no Intune interativo e suporte ampliado a instaladores e versões:** clique nos cartões de resumo ou pesquise para filtrar dispositivos, exporte CSV, veja novas dicas (`0x87D30067`, `1638`, `3010`, `60008`, `60012`), exija **Windows 11 24H2 / 25H2**, detecte parâmetros silenciosos de **WiX Burn** e **Install4j** e compare versões pré-lançamento (`1.0-beta1` < `1.0`) com precisão na detecção, remoção e substituição.

## Novidades da 3.0.1 à 3.0.6

- **Remover qualquer versão instalada** (3.0.1): uma escolha só, no editor, nos padrões da empresa e no lote. O pacote remove a versão mais antiga, a mesma e a mais nova antes de instalar, no modo silencioso ou com notificação; componentes compartilhados nunca são removidos.
- **Reinstalar também onde o app já está instalado** (3.0.3): o Intune executa o pacote uma vez em cada dispositivo, mesmo onde um pacote anterior do mesmo app já o instalou (antes, a marca desse pacote fazia o Intune considerar o app instalado).
- **Porcentagem real e tempo restante** (3.0.2 e 3.0.4): na criação do `.intunewin` (as seis passagens da ferramenta da Microsoft, medidas pelo trabalho real), em cada aplicativo do lote, no envio ao Intune (antes informado a cada 10%) e nos downloads.
- **Todo aplicativo do catálogo baixa** (3.0.5): o banco de dados confere os links dos instaladores todos os dias. Quando a versão mais nova do winget está com o link quebrado (cerca de 2% deles, o Autodesk DWG TrueView 2027 entre eles), a versão anterior que funciona entra no lugar; quando nenhuma funciona, o aplicativo fica marcado como *Link indisponível*, o *Somente compatíveis* o esconde, o lote o pula com o motivo e o site do fabricante é oferecido.
- **Instalações que colidem são tentadas de novo** (3.0.6): um instalador `.exe` espera o Windows Installer, e um que falha enquanto outra instalação roda termina com 1618, que o Intune repete, em vez de falhar. Uma cópia que não pôde ser removida termina com um código próprio (69001), explicado no *Status no Intune*, e a publicação encontra um app do mesmo produto com outro nome pela marca do pacote (gravada nas observações do app) antes de criar um segundo.
- **Lote mais claro** (3.0.1): a barra do catálogo numa linha, com a contagem, e os textos no singular quando há um só aplicativo.

## Novidades da 3.0

- **Instalação silenciosa ou com notificação:** os quatro modos de exibição, a escolha das notificações do Intune e os adiamentos viraram uma escolha só. *Com notificação* mostra as janelas do pacote e as notificações do Intune; *Silenciosa* não mostra nada. Projetos antigos continuam abrindo.
- **Sem adiamento:** a opção de o usuário adiar a instalação (3 vezes, por padrão) foi removida.
- **Remoção garantida antes de instalar:** tudo o que estiver instalado sai antes, inclusive a mesma versão. MSI pelo código do produto; .exe pelos parâmetros do pacote, pelo comando silencioso registrado ou pelos parâmetros do Inno Setup e do NSIS, reconhecidos no dispositivo. Se uma cópia continuar instalada, a instalação para com erro (ou instala por cima, se você permitir).
- **Menos motivos para o antivírus desconfiar:** o executável não é mais comprimido e o aplicativo não remove mais a "marca da web" dos arquivos que baixa. O Controle Inteligente de Aplicativos continua exigindo a release assinada ([como assinar](docs/SIGNING.md)).

A 2.8 trouxe a substituição (uma versão nova, grupo a grupo) e o status de instalação no Intune; a 2.7, a verificação de atualizações que funciona em redes corporativas e o [manual de uso](docs/USER-GUIDE.pt-BR.md). Todas as mudanças: [CHANGELOG](CHANGELOG.md).

## Evolução com qualidade

Cada release passa por **584 testes automatizados** no Windows (scripts gerados validados pelo Windows PowerShell 5.1, empacotamento, detecção incluindo `RegistryAndFile` e resgate de `DisplayVersion` vazio, comparação de versões SemVer/Win32/pré-lançamento, códigos de retorno personalizados, transformações `.mst`, as 23 ações prontas, a assinatura e a verificação de scripts, a extração segura de `.zip`/`.7z`, a publicação de ponta a ponta contra um Microsoft Graph simulado, o status de instalação e a exportação CSV, a leitura da Microsoft Store, o planejamento do lote e os kits `.j365batch.json`, as 338 entradas curadas, os idiomas), além da análise **CodeQL** e da renderização do editor, das configurações, da conexão, da publicação, do status e do lote nos dois idiomas e temas. Veja a [revisão de qualidade](docs/QUALITY.md).

Projetos antigos continuam legíveis. Atualizar o editor não altera automaticamente aplicativos já publicados no tenant. A identificação da revisão acompanha novos pacotes; regenere os antigos para recebê-la.

**Compatibilidade:** editor WPF/.NET 10 para Windows x64. A arquitetura ARM64 nos pacotes não equivale a um editor nativo ARM64. Parâmetros silenciosos, detecção e reinício dependem do instalador e precisam de teste. A publicação em tenant real (pacotes e apps da Microsoft Store) deve ser validada com um grupo piloto.

**Assinatura:** as releases ainda não têm assinatura Authenticode (a 3.0.10 também não). Consulte a [política de assinatura de código](#política-de-assinatura-de-código-code-signing-policy) abaixo e as [orientações de assinatura](docs/SIGNING.md) se uma política do Windows bloquear a execução; o mesmo guia mostra como assinar os scripts dos seus pacotes com o seu próprio certificado.

## Política de assinatura de código (Code signing policy)

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org) — assinatura de código gratuita fornecida pelo SignPath.io, com certificado da SignPath Foundation.

- **O que é assinado:** somente o executável de release compilado pelo GitHub Actions a partir deste repositório público, depois de os testes passarem. Cada pedido de assinatura é aprovado à mão.
- **Commits e revisão (*committers and reviewers*):** [Sérgio Sant'Ana Junior](https://github.com/sesantanajr). **Aprovação (*approvers*):** [Sérgio Sant'Ana Junior](https://github.com/sesantanajr).
- **Política de privacidade:** este programa não transfere nenhuma informação para outros sistemas em rede, a não ser quando solicitado especificamente pelo usuário ou por quem o instala ou opera.

As releases assinadas começam na primeira versão publicada depois que o projeto for aceito pela fundação; até lá, as releases não são assinadas. A política completa: [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md).

## Documentação e comunidade

[Manual de uso](docs/USER-GUIDE.pt-BR.md) · [Wiki (PT / EN)](https://github.com/sesantanajr/J365-IntunePSApp/wiki) · [Novidades por versão](CHANGELOG.md) · [Análise técnica](docs/QUALITY.md) · [Publicação no Intune](docs/INTUNE-PUBLISH.md) · [Compilar](docs/BUILDING.md) · [Arquitetura / Architecture](docs/ARCHITECTURE.md)

[Contribuir](CONTRIBUTING.md) · [Relatar um problema](https://github.com/sesantanajr/J365-IntunePSApp/issues) · [Security](SECURITY.md) · [SHA256SUMS.txt](https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.0.10/SHA256SUMS.txt)

---

<p align="center"><b>Criado por <a href="https://www.linkedin.com/in/sergiosantanacloud/">Sérgio Sant'Ana Junior</a></b><br><a href="https://jornada365.cloud">Jornada 365</a> · Sua jornada começa aqui.</p>
<p align="center"><a href="https://jornada365.cloud"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/assets/j365-blog-logo-dark.png"><img src="docs/assets/j365-blog-logo.png" alt="Jornada 365" width="220"></picture></a></p>

Baseado no [PSAppDeployToolkit](https://psappdeploytoolkit.com), com catálogo derivado de [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs). Projeto independente, sem afiliação com a Microsoft.

[MIT License](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Code signing policy](CODE_SIGNING_POLICY.md)
