<p align="center"><a href="README.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong></p>

<p align="center"><img src="docs/assets/hero-pt-BR.svg" alt="J365 IntunePSApp 3.2.0 — do instalador ao Intune, com controle em cada etapa" width="100%"></p>

<p align="center"><b>Menos tarefas repetitivas. Mais consistência nos seus pacotes.</b><br>Um ambiente visual e CLI 100% autossuficiente para analisar, empacotar, testar, assinar e publicar aplicativos Windows no Microsoft Intune com <b>PSAppDeployToolkit 4</b>.</p>

<p align="center">
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.2.0/J365-IntunePSApp-3.2.0-win-x64.zip"><img src="docs/assets/download-pt-BR.svg" alt="Baixar J365 IntunePSApp 3.2.0 — Windows x64" width="380"></a>
  &nbsp;
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Inicio-PT"><img src="docs/assets/open-wiki-pt-BR.svg" alt="Abrir Wiki Oficial Bilíngue e Manual de Uso" width="360"></a>
</p>

<p align="center">
  <a href="#novidades-320">Novidades da 3.2.0</a> ·
  <a href="#wiki-oficial-e-manual"><b>Wiki e Manual (PT / EN)</b></a> ·
  <a href="#recursos">Conheça os recursos</a> ·
  <a href="#cli-e-automacao">CLI e Automação</a> ·
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/tag/v3.2.0">Notas da versão (v3.2.0)</a>
</p>

<p align="center">
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/build.yml"><img alt="Build and tests" src="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/build.yml/badge.svg"></a>
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/codeql.yml"><img alt="CodeQL" src="https://github.com/sesantanajr/J365-IntunePSApp/actions/workflows/codeql.yml/badge.svg"></a>
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/latest"><img alt="Última Release" src="https://img.shields.io/github/v/release/sesantanajr/J365-IntunePSApp?style=flat-square&color=315CF5&label=release"></a>
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/license-MIT-10B981?style=flat-square"></a>
  <img alt="Windows 10 | 11 x64" src="https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0A5CA8?style=flat-square">
  <img alt=".NET 10 Self-Contained" src="https://img.shields.io/badge/.NET%2010-Self--Contained-6366F1?style=flat-square">
  <img alt="PSAppDeployToolkit 4" src="https://img.shields.io/badge/PSADT-v4-D99B26?style=flat-square">
</p>

<p align="center"><img src="docs/assets/metrics-pt-BR.svg" alt="Métricas do J365 IntunePSApp v3.2.0: 17.500+ Apps, 338 Apps Curados, 23 Ações, 1.293 Testes, ~70 MB Portátil" width="100%"></p>

---

## Seu próximo pacote começa aqui

Transforme qualquer instalador `.msi` ou `.exe` — ou qualquer aplicativo dos **mais de 17.500 itens do catálogo do winget** e da **Microsoft Store** — em um pacote padronizado e pronto para produção no Microsoft Intune. O **J365 IntunePSApp** reúne inspeção profunda de instaladores, inteligência assertiva de instalação e desinstalação silenciosa, experiência do usuário, 23 ações prontas, detecção resiliente, assinatura Authenticode de scripts e publicação via Microsoft Graph em um fluxo guiado sobre o **PSAppDeployToolkit 4**.

| Prepare com assertividade | Padronize a experiência | Mantenha controle total |
| --- | --- | --- |
| Inspeção de tabelas MSI (`Directory`/`File`/`Shortcut`), reconhecimento de Electron/NSIS/Inno/Burn/BitRock/7z-SFX, **338 perfis corporativos curados**, validação diária de links, deploy em lote e **todos os pacotes atualizados de uma vez**. | Instalação silenciosa ou com janelas personalizadas, logo, cores de destaque, fechamento de apps em uso, **23 ações prontas do PSADT 4** e padrões reutilizáveis da empresa. | Validação pré-build, auditoria de scripts, testes locais e no Windows Sandbox, assinatura de scripts antes de lacrar o `.intunewin`, substituição (*supersedence*), atribuição com início, prazo e filtro e status ao vivo no Intune. |

<table>
  <tr>
    <td width="50%"><b>Ambiente Inicial — Tema Escuro</b><br><a href="docs/screenshots/pt-BR/home-dark.png"><img src="docs/screenshots/pt-BR/home-dark.png" alt="J365 IntunePSApp 3.2.0 no tema escuro: banco de dados, pacotes, toolkit e conexão com o Intune" width="100%"></a></td>
    <td width="50%"><b>Ambiente Inicial — Tema Claro</b><br><a href="docs/screenshots/pt-BR/home.png"><img src="docs/screenshots/pt-BR/home.png" alt="J365 IntunePSApp 3.2.0 no tema claro: banco de dados, pacotes, toolkit e conexão com o Intune" width="100%"></a></td>
  </tr>
</table>

**Um fluxo completo:** catálogo ou instalador → aplicativo → experiência → ações → desinstalação → detecção → visual → geração → teste → publicação.

---

<a id="wiki-oficial-e-manual"></a>
## Wiki Oficial Bilíngue e Manual de Uso

- **[Wiki Técnica Oficial em Português (`Início`)](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Inicio-PT)** · **[Official Technical Wiki — English (`Home`)](https://github.com/sesantanajr/J365-IntunePSApp/wiki)** — 13 capítulos aprofundados com diagramas de arquitetura, capturas reais de tela, regras do motor, automação CLI e diagnóstico de códigos de erro do Intune.
- **[Manual de Uso Passo a Passo (PT-BR)](docs/USER-GUIDE.pt-BR.md)** · **[Screen-by-Screen User Manual (EN)](docs/USER-GUIDE.md)** — guia visual em documento único dentro do repositório.

<table>
  <tr>
    <td width="50%" valign="top">
      <b>1. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Inicio-Rapido">Início Rápido e Primeira Execução</a></b><br>
      Uso portátil ou instalado por usuário, download automático do PSADT 4 e <code>IntuneWinAppUtil</code>, estrutura de pastas e primeiro pacote.
    </td>
    <td width="50%" valign="top">
      <b>2. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Catalogo-e-Analise-de-Instaladores">Catálogo e Análise de Instaladores</a></b><br>
      Mais de 17.500 apps winget, 338 perfis curados, busca na Microsoft Store, downloads que continuam de onde pararam, <code>MsiReader.Inspect</code> e 15+ famílias de instaladores EXE.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>3. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Fluxo-de-Empacotamento">Fluxo em 8 Etapas no Editor</a></b><br>
      Cada etapa do editor visual, metadados do Portal da Empresa, validação pré-build, <b>Atualizar todos</b>, o rascunho de recuperação e testes no Windows Sandbox.
    </td>
    <td width="50%" valign="top">
      <b>4. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Motor-de-Instalacao-e-Desinstalacao">Motor de Instalação e Desinstalação</a></b><br>
      Proteção de escopo Electron <code>/S /allusers</code>, transformações <code>.mst</code>, remoção de MSI oculto, espera de mutex <code>1618</code> e códigos <code>69001</code>/<code>69002</code>.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>5. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Regras-de-Deteccao-e-Marca-do-Pacote">Regras de Detecção e Marca do Pacote</a></b><br>
      Registro, MSI, Arquivo e regra composta <code>RegistryAndFile</code>, uma só ordem de versões, pacotes que só atualizam e <code>ReinstallRound</code>.
    </td>
    <td width="50%" valign="top">
      <b>6. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Acoes-Prontas">23 Ações Prontas do PSADT 4</a></b><br>
      Registro <code>HKCU</code> para todos os usuários, serviços, firewall TCP/UDP, certificados, fontes em uso, remoção de AppX, dependências e auditoria.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>7. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Empacotamento-em-Lote-e-Kits">Empacotamento em Lote e Kits</a></b><br>
      Geração em lote de apps winget e Store, kits reutilizáveis <code>.j365batch.json</code>, todos os pacotes atualizados de uma vez, pré-download N+1 em segundo plano e relatórios CSV.
    </td>
    <td width="50%" valign="top">
      <b>8. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Publicacao-no-Intune-e-Substituicao">Publicação no Intune e Substituição</a></b><br>
      4 modos de autenticação Entra ID (incluindo certificado no TPM), upload criptografado em blocos, início, prazo e filtro de atribuição, <i>supersedence</i> e status por dispositivo.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>9. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Assinatura-de-Scripts-e-App-Control">Assinatura de Scripts e App Control</a></b><br>
      Assinatura Authenticode de todos os scripts que rodam nos dispositivos, carimbo RFC 3161 e implantação de Editores Confiáveis via OMA-URI no Intune.
    </td>
    <td width="50%" valign="top">
      <b>10. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Linha-de-Comando-e-Automacao">Linha de Comando e Automação CI/CD</a></b><br>
      Execução sem interface com <code>--analyze</code> JSON, <code>--build</code>, <code>--batch</code>, <code>--update-packages</code>, <code>--status</code>, <code>--audit</code>, tarefa agendada e pipelines GitHub Actions / Azure DevOps.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <b>11. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Arquitetura-e-Seguranca">Arquitetura e Segurança</a></b><br>
      Executável único <code>.NET 10</code>, proteção de pilha CET, defesa contra Zip Slip e injeção PowerShell, e zero telemetria.
    </td>
    <td width="50%" valign="top">
      <b>12. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Solucao-de-Problemas-e-Codigos-de-Erro">Solução de Problemas e Erros</a></b> · <b>13. <a href="https://github.com/sesantanajr/J365-IntunePSApp/wiki/Perguntas-Frequentes">FAQ</a></b><br>
      Tabela completa de códigos do Intune, MSI (<code>1601</code>–<code>1639</code>, <code>3010</code>), PSADT (<code>60001</code>–<code>60012</code>) e J365 (<code>69001</code>–<code>69002</code>) e dúvidas frequentes.
    </td>
  </tr>
</table>

---

<a id="recursos"></a>
## Conheça o que você pode fazer

### Navegação pelo teclado

Use **Ctrl+1** a **Ctrl+5** para alternar entre Início, Catálogo, Editor, Pacotes e Configurações, e **Ctrl+K** para pesquisar no catálogo (**Esc** volta para onde você estava). No editor, **Ctrl+N**, **Ctrl+O**, **Ctrl+S** e **Ctrl+Shift+S** criam, abrem, salvam e salvam um projeto com outro nome. Use o botão de procurar em vez de arrastar um instalador e os botões de mover ações para reordená-las. Nos resultados do catálogo, **Enter** empacota o aplicativo selecionado e **Espaço** altera sua seleção para o lote.

- **F6** vai da barra lateral, da barra de título ou das etapas para a parte principal da página, e dali volta para a barra lateral. **Shift+F6** faz o caminho inverso e para nas etapas, seções ou filtros da página.
- **Alt+1**, **Alt+2** e assim por diante escolhem as etapas do editor (1 a 8), as seções das Configurações (1 a 7), os filtros do catálogo (1 a 4), o método de conexão e o aplicativo correspondente ao publicar.
- **Ctrl+Shift+1**, **Ctrl+Shift+2** e assim por diante escolhem as opções dentro de uma página: modo de implantação (1 e 2) e momento da prévia (3 e 4) na etapa Experiência, método de detecção (1 a 4) e tema (1 a 3).
- **Ctrl+Shift+E** e **Ctrl+Shift+P** mudam a interface para inglês ou português.

Um atalho leva o foco até o botão e o escolhe, para que o leitor de tela anuncie o resultado.

A acessibilidade com leitores de tela e alto contraste ainda está sendo aprimorada; a aplicação não foi avaliada quanto à conformidade com as WCAG.

Capturas reais do fluxo da **3.2.0** com uma empresa demonstrativa (Contoso) e o MSI oficial do Google Chrome, empacotado de verdade. Clique em qualquer imagem para ampliar. A conexão com o Intune é demonstrativa: nada foi publicado em um tenant real.

### 01 · Encontre qualquer aplicativo

Pesquise mais de 17.500 aplicativos do winget pelo nome, fabricante ou ID — com filtros rápidos (**Todos**, **Curadoria Jornada 365**, **MSI**, **EXE**), arquiteturas disponíveis, parâmetros silenciosos exatos, verificação diária de links e **338 aplicativos corporativos curados pelo Jornada 365** — além de busca ao vivo na Microsoft Store pelo nome ou ID do produto. **Baixar e empacotar** continua de onde um download interrompido parou, valida o hash SHA-256 e já abre o instalador preenchido no editor.

<a href="docs/screenshots/pt-BR/catalog.png"><img src="docs/screenshots/pt-BR/catalog.png" alt="Busca no catálogo com instaladores, parâmetros silenciosos e curadoria" width="100%"></a>

### 02 · Análise profunda do instalador e metadados ricos no Intune

Solte qualquer `.msi` ou `.exe` e o analisador inspeciona tabelas MSI (`Property`, `Directory`, `Component`, `File`, `Shortcut`) ou recursos PE, manifestos, overlays e cabeçalhos 7-Zip SFX — preenchendo automaticamente nome, versão, arquitetura, contexto (`Sistema` vs `Usuário`), parâmetros silenciosos, processos a fechar, caminho portátil de detecção e ícone. Descrição, fabricante, desenvolvedor, proprietário e links de informações/privacidade vão direto para os campos próprios do Intune e do Portal da Empresa.

<table><tr><td width="50%"><b>Aplicativo, arquitetura e contexto</b><br><a href="docs/screenshots/pt-BR/application.png"><img src="docs/screenshots/pt-BR/application.png" alt="Etapa Aplicativo" width="100%"></a></td><td width="50%"><b>Informações exibidas no Intune e no Portal da Empresa</b><br><a href="docs/screenshots/pt-BR/metadata.png"><img src="docs/screenshots/pt-BR/metadata.png" alt="Informações do aplicativo para o Intune" width="100%"></a></td></tr></table>

### 03 · Experiência de instalação e 23 ações prontas

Escolha entre a instalação **com notificação** (janelas personalizadas do PSAppDeployToolkit e avisos do Intune) e a **silenciosa** (sem interface), configurando o fechamento de aplicativos em uso e mensagens com prévia ao vivo. Adicione ações de pré e pós-instalação — **23 ações prontas do PSAppDeployToolkit 4** para arquivos, pastas, `.zip`, registro de máquina e `HKCU` de todos os usuários, serviços, regras TCP/UDP do Firewall, certificados, fontes, remoção de AppX, dependências e scripts PowerShell — com realce de sintaxe e verificação estática por linha. O que quer que uma ação faça, o Intune recebe o código de saída do instalador e o reinício que ele pediu.

<table><tr><td width="50%"><b>Instalação silenciosa ou com notificação</b><br><a href="docs/screenshots/pt-BR/experience.png"><img src="docs/screenshots/pt-BR/experience.png" alt="Instalação silenciosa ou com notificação" width="100%"></a></td><td width="50%"><b>23 ações prontas e arquivos extras</b><br><a href="docs/screenshots/pt-BR/actions.png"><img src="docs/screenshots/pt-BR/actions.png" alt="Ações prontas e arquivos extras" width="100%"></a></td></tr></table>

### 04 · Desinstalação assertiva e detecção resiliente

Defina como o pacote trata cópias já instaladas: **remover qualquer versão** (mais antiga, igual ou mais nova) antes de instalar de forma limpa, **manter uma versão mais nova** ou **instalar por cima**. Com **instalar só onde o app já existe**, o pacote vira uma atualização que pode ser atribuída a todos os dispositivos. Runtimes compartilhados (Visual C++, .NET, WebView2, Edge) nunca são removidos; escopos `/allusers` vs `/currentuser` de apps Electron NSIS e GUIDs de MSI ocultos são tratados automaticamente; e, se uma cópia antiga não puder sair, a execução para com código dedicado (`69001`) em vez de duplicar entradas. Detecte por **Registro**, **Código MSI**, **Arquivo** ou **Registro + Arquivo (`RegistryAndFile`)** — com uma ordem de versões que entende `1.2.3 (64-bit)` e `5.0 (Build 1234)`, resgate de `DisplayVersion` vazio, botão **Procurar...** generalizando caminhos (`%ProgramFiles%\...`), marca do pacote e teste local imediato.

<table><tr><td width="50%"><b>Versões anteriores e versões mantidas</b><br><a href="docs/screenshots/pt-BR/uninstall.png"><img src="docs/screenshots/pt-BR/uninstall.png" alt="Tratamento de versões anteriores" width="100%"></a></td><td width="50%"><b>Regras de detecção e testes locais</b><br><a href="docs/screenshots/pt-BR/detection.png"><img src="docs/screenshots/pt-BR/detection.png" alt="Regras de detecção e testes locais" width="100%"></a></td></tr></table>

### 05 · Identidade visual da sua empresa

Aplique o nome, o logo e a cor de destaque da sua organização nas janelas do PSAppDeployToolkit, salve como padrão corporativo para todos os próximos pacotes e trabalhe no tema claro, escuro ou sincronizado com o Windows.

<table><tr><td width="50%"><b>Identidade visual e cores</b><br><a href="docs/screenshots/pt-BR/branding.png"><img src="docs/screenshots/pt-BR/branding.png" alt="Identidade visual e cores" width="100%"></a></td><td width="50%"><b>Aparência do editor</b><br><a href="docs/screenshots/pt-BR/appearance.png"><img src="docs/screenshots/pt-BR/appearance.png" alt="Aparência do editor" width="100%"></a></td></tr></table>

### 06 · Validação pré-build, geração, testes e proteção contra pacote desatualizado

Antes de gerar, o motor valida propriedades MSI, existência de transformações `.mst`, coerência entre arquitetura e `ProgramFiles` e formato de `ProductCode`. Um clique monta a estrutura PSAppDeployToolkit 4, o script de detecção, assinaturas Authenticode opcionais e o `.intunewin` com porcentagem real e tempo restante. Teste na máquina local ou no **Windows Sandbox**, onde uma regra de detecção que responde "instalado" antes de qualquer instalação reprova o teste. Qualquer edição posterior marca o pacote como desatualizado e bloqueia a publicação até que seja gerado novamente.

<table><tr><td width="50%"><b>Pacote pronto para o Intune</b><br><a href="docs/screenshots/pt-BR/generated.png"><img src="docs/screenshots/pt-BR/generated.png" alt="Pacote pronto para o Intune" width="100%"></a></td><td width="50%"><b>Pacote desatualizado: gere novamente</b><br><a href="docs/screenshots/pt-BR/needs-rebuild.png"><img src="docs/screenshots/pt-BR/needs-rebuild.png" alt="Aviso de pacote desatualizado" width="100%"></a></td></tr></table>

### 07 · Conecte, publique, substitua versões e acompanhe o status

Conecte com sua conta Entra ID, certificado de aplicativo protegido no **TPM**, registro próprio ou Azure Cloud Shell. Crie ou atualize apps Win32 e da Microsoft Store no Intune com progresso real do upload criptografado, ícone, detecção, requisitos mínimos (até Windows 11 25H2), tempo de instalação, espaço livre em disco e códigos de retorno personalizados — ou publique uma nova versão que **substitui (*supersedes*)** o app anterior para implantação em ondas. Atribua como *Disponível*, *Obrigatória* ou *Desinstalação*, com **início**, **prazo**, **filtro de atribuição** e um grupo do Entra ID excluído. O **Status no Intune** exibe dispositivos instalados, com falha e pendentes com filtro interativo, exportação CSV e explicação clara de cada código de erro. [Guia de publicação](docs/INTUNE-PUBLISH.md).

<table><tr><td width="50%"><b>Formas de conectar</b><br><a href="docs/screenshots/pt-BR/connection.png"><img src="docs/screenshots/pt-BR/connection.png" alt="Opções de conexão com o Microsoft Intune" width="100%"></a></td><td width="50%"><b>Publicar no Intune</b><br><a href="docs/screenshots/pt-BR/publish.png"><img src="docs/screenshots/pt-BR/publish.png" alt="Janela de publicação" width="100%"></a></td></tr><tr><td width="50%"><b>Início, prazo, filtro e grupos</b><br><a href="docs/screenshots/pt-BR/publish-assignment.png"><img src="docs/screenshots/pt-BR/publish-assignment.png" alt="Atribuição com início, prazo, filtro de atribuição e grupo excluído" width="100%"></a></td><td width="50%"><b>Substituição de versão anterior (Supersedence)</b><br><a href="docs/screenshots/pt-BR/publish-supersede.png"><img src="docs/screenshots/pt-BR/publish-supersede.png" alt="Atualizar uma versão anterior, substituí-la ou criar outro app" width="100%"></a></td></tr></table>

<a href="docs/screenshots/pt-BR/status.png"><img src="docs/screenshots/pt-BR/status.png" alt="Dispositivos instalados, com falha e pendentes, com os códigos de erro explicados" width="100%"></a>

### 08 · Implante vários aplicativos de uma só vez

Marque múltiplos aplicativos do winget ou da Microsoft Store, defina as políticas compartilhadas (experiência, remoção de versões, marca de reinstalação, apenas atualizar, assinatura, substituição e a atribuição inteira), salve ou carregue **kits `.j365batch.json`** reutilizáveis e gere — ou gere e publique — todo o catálogo de uma vez com pré-download N+1 em segundo plano e relatório CSV. Qualquer item que exigiria adivinhar parâmetros silenciosos é pulado com segurança informando o motivo.

<table><tr><td width="50%"><b>O estado de cada aplicativo</b><br><a href="docs/screenshots/pt-BR/batch.png"><img src="docs/screenshots/pt-BR/batch.png" alt="Geração e deploy em lote com o estado de cada aplicativo" width="100%"></a></td><td width="50%"><b>Uma atribuição para todos eles</b><br><a href="docs/screenshots/pt-BR/batch-assignment.png"><img src="docs/screenshots/pt-BR/batch-assignment.png" alt="Atribuição de um lote: intenção, destino, início, prazo, filtro e grupo excluído" width="100%"></a></td></tr></table>

### 09 · Gerencie sua biblioteca e atualize tudo de uma vez

Reabra qualquer pacote, pesquise por nome ou fabricante, ordene por data, nome ou atualizações disponíveis e publique direto da biblioteca. **Atualizar todos** gera a versão nova de cada pacote que tem uma no banco de dados, com as mensagens, as ações, o visual, os parâmetros e a detecção do próprio projeto, e pode publicá-la no lugar (ou como substituta) do app do pacote anterior. Uma versão nova diferente da anterior é pulada com o motivo, pronta para abrir no editor.

<table><tr><td width="50%"><b>Biblioteca com versões novas</b><br><a href="docs/screenshots/pt-BR/packages.png"><img src="docs/screenshots/pt-BR/packages.png" alt="Biblioteca de pacotes com os que têm versão nova e o botão Atualizar todos" width="100%"></a></td><td width="50%"><b>Atualizar todos os pacotes de uma vez</b><br><a href="docs/screenshots/pt-BR/update.png"><img src="docs/screenshots/pt-BR/update.png" alt="Janela que atualiza todos os pacotes, com a versão de cada um antes e depois" width="100%"></a></td></tr></table>

### 10 · Portátil ou instalado por usuário, em Português ou Inglês

Execute de forma portátil em qualquer pasta ou instale no seu perfil de usuário, alterne instantaneamente entre Português e Inglês, trabalhe com o teclado ou com um leitor de tela, inspecione os componentes e certificados de assinatura e atualize o aplicativo com verificação SHA-256 sem sair da tela. Se a energia cair, o pacote em que você trabalhava é oferecido de volta na próxima abertura.

<table><tr><td width="50%"><b>Configurações gerais, atualizações e pastas</b><br><a href="docs/screenshots/pt-BR/settings.png"><img src="docs/screenshots/pt-BR/settings.png" alt="Configurações gerais" width="100%"></a></td><td width="50%"><b>Configurações e estado da conexão</b><br><a href="docs/screenshots/pt-BR/intune.png"><img src="docs/screenshots/pt-BR/intune.png" alt="Configurações e estado da conexão" width="100%"></a></td></tr></table>

---

## O que você leva ao gerar um pacote

Cada pacote é uma pasta com tudo o que o Intune pede e tudo o que é preciso para abri-lo de novo:

| Entrega | Para que serve |
| --- | --- |
| **`Intune\<App>_<Versão>.intunewin`** | Pacote criptografado pronto para upload ao Microsoft Intune. |
| **`Intune\Detection_<App>_<Versão>.ps1`** | Script PowerShell resiliente de detecção: a sua regra, a comparação de versões e a marca do pacote. |
| **`Intune\Requirement_<App>_<Versão>.ps1`** | Só nos pacotes que apenas atualizam: diz ao Intune se o dispositivo já tem o aplicativo. |
| **`Intune\Intune-Instructions.html`, `.txt` e `intune-app.json`** | Todos os campos do formulário do Intune prontos para copiar (comandos, códigos de retorno, requisitos) e os mesmos dados para scripts. |
| **`Intune\Publish-ToIntune.ps1`** | Publica este pacote pelo Microsoft Graph, também sem o aplicativo. |
| **`Package\`** | Estrutura completa do PSAppDeployToolkit 4 (`Invoke-AppDeployToolkit.ps1`, `Files\`, `SupportFiles\`, identidade visual, ações pré/pós, instalação e remoção). |
| **`project.json`** | Projeto com controle de revisão para reabrir, atualizar a versão e gerar de novo sem retrabalho. |
| **Scripts assinados (opcional)** | Com seu certificado de assinatura configurado, todos os scripts que rodam nos dispositivos são assinados e carimbados *antes* de lacrar o `.intunewin`. |

---

<a id="comecar"></a>
## Comece em três passos

1. **[Baixe o ZIP portátil](https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.2.0/J365-IntunePSApp-3.2.0-win-x64.zip)** (~70 MB) e extraia para qualquer pasta.
2. Abra **`J365.IntunePSApp.exe`** e conclua a preparação automática do PSAppDeployToolkit 4, `IntuneWinAppUtil.exe` e catálogo diário. O runtime `.NET 10` já vem embutido — nenhum SDK é necessário.
3. Escolha um aplicativo no catálogo ou solte seu próprio `.msi` / `.exe`, revise as etapas preenchidas, clique em **Gerar**, teste localmente ou no **Windows Sandbox** e publique em um grupo piloto no Microsoft Intune.

---

<a id="cli-e-automacao"></a>
## Linha de comando e automação CI/CD

Automatize a análise de instaladores, a geração e a atualização de pacotes, a auditoria de scripts, os kits em lote, a publicação e o status dos dispositivos pelo PowerShell, por uma tarefa agendada ou em pipelines de CI/CD (consulte o **[Capítulo 10 da Wiki — Linha de Comando e Automação](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Linha-de-Comando-e-Automacao)**):

```powershell
# Inspeciona qualquer MSI ou EXE e retorna JSON estruturado (tipo, parâmetros, escopo, processos, detecção)
J365.IntunePSApp.exe --analyze "C:\Instaladores\7z2409-x64.msi"

# Pesquisa nos 17.500+ apps do catálogo (incluindo parâmetros silenciosos curados)
J365.IntunePSApp.exe --catalog-search "Notepad++"

# Gera um pacote a partir de um instalador, ou de novo a partir do project.json de um pacote anterior
J365.IntunePSApp.exe --build "C:\Instaladores\app.exe" --out "C:\Saida" --existing RemoveAll --reinstall

# Gera um kit de aplicativos e publica para um grupo piloto
J365.IntunePSApp.exe --batch "@C:\Kits\padrao-corporativo.j365batch.json" --out "C:\Saida" --publish --assign required --group "<ID do grupo>"

# Quais pacotes têm versão nova no banco de dados? Depois, atualiza e publica todos eles
J365.IntunePSApp.exe --update-packages all --check
J365.IntunePSApp.exe --update-packages all --publish

# Dispositivos, falhas e o significado de cada código de erro, em JSON
J365.IntunePSApp.exe --status "C:\Saida\Contoso_App_2.0"

# Verificação estática para o contexto SYSTEM/Intune em um script ou em todos os scripts de uma pasta
J365.IntunePSApp.exe --audit "C:\Scripts"
```

O aplicativo é um programa com janela, e o PowerShell não espera por ele sozinho: em um pipeline, termine a linha com `| Out-Host` e leia `$LASTEXITCODE`.

---

<a id="novidades-320"></a>
## Novidades da 3.2.0 (todos os pacotes atualizados de uma vez, com resultado em que se pode confiar)

A 3.2.0 é a maior atualização até agora. Metade dela é alcance novo; a outra metade é confiança: o que falhava em silêncio agora funciona ou diz o motivo.

- **Atualize todos os pacotes de uma vez:** **Atualizar todos**, em *Meus pacotes*, gera a versão nova de cada pacote que tem uma, a partir do projeto do pacote anterior (mensagens, ações, visual, parâmetros, detecção e desinstalação continuam), e pode publicá-la: o app do pacote anterior é atualizado ou substituído **pelo ID**, seja qual for o nome dele hoje no Intune. `--update-packages all` faz o mesmo em uma tarefa agendada, e `--check` só lista o que ficou para trás.
- **Pacotes que só atualizam:** *Instalar só onde o app já existe* leva uma regra de requisito no pacote, e a atualização pode ser atribuída a todos os dispositivos: o Intune responde *Não aplicável* onde o aplicativo não existe.
- **Atribuição completa:** início, prazo (na hora de cada dispositivo ou em UTC), filtro de atribuição, grupo excluído e atualização automática de quem instalou a versão anterior pelo Portal da Empresa, além do tempo que o Intune dá à instalação (até 1440 minutos) e do espaço livre em disco que ele exige.
- **Uma só ordem de versões:** um aplicativo que se registra como `1.2.3 (64-bit)` ou `5.0 (Build 1234)` não é mais relatado como não detectado (`0x87D1041C`), e um nome que carrega a versão (`HeavyLoad V4.0`) encontra a próxima.
- **Publicação que faz o que diz:** um pacote com mais de 2 GB é enviado inteiro (parava depois do primeiro bloco), substituir não sobrescreve mais o app anterior no Windows PowerShell 5.1, um destino escrito errado não chega mais a *todos os usuários* e uma queda da rede depois do envio não joga mais o envio fora.
- **O que você mudou no Intune fica:** atualizar um app mantém o nome, a descrição, os códigos de retorno e os requisitos que alguém alterou no centro de administração, e diz quais. O pacote x64 nunca toma o lugar do app ARM64, nem um pacote o lugar de um app em outro tenant.
- **Ações prontas que preservam o resultado do instalador:** o código de saída dele e o reinício que ele pediu chegam ao Intune, um `return` em uma ação PowerShell encerra só aquele script, e *excluir* recusa unidades, pastas do Windows, perfis e chaves como `HKLM\SOFTWARE`.
- **Uma linha de comando que recusa o que não conhece**, o que está repetido e o que não teria efeito, em vez de ignorar, com `--status` (dispositivos, falhas e o significado de cada código, em JSON) e uma ajuda com uma opção por linha.
- **Nada se perde no caminho:** os downloads continuam de onde pararam, o pacote aberto volta depois de uma queda de energia, o Windows avisa antes de encerrar a sessão no meio de uma publicação, e cada controle, linha e cartão tem nome para o leitor de tela.

A lista completa está no [changelog](CHANGELOG.md).

<details>
<summary><b>Versões anteriores (3.0.0 – 3.1.0)</b> — clique para expandir</summary>

<a id="novidades-310"></a>
### Novidades da 3.1.0 (o pacote sabe o que instala e o que remove)

A 3.1.0 é o maior salto do motor desde a 3.0. Cada comando gerado foi conferido com o código-fonte do PSAppDeployToolkit 4.1.8:

- **Cópias instaladas só para um usuário finalmente são removidas:** um pacote que roda como `SYSTEM` não enxerga os instaladores "de usuário" do Chrome, Zoom, Teams ou VS Code. Agora o pacote encontra essas cópias e as remove **como o usuário conectado** (`J365-UserCleanup.ps1` via `Start-ADTProcessAsUser`); com *todos os usuários*, o Active Setup atende os demais no próximo logon. Opção nova na etapa 5 e `--peruser Ignore|ActiveUser|AllUsers` na linha de comando.
- **Remoção que se recupera sozinha:** uma cópia ainda registrada depois do desinstalador ganha uma **segunda chance** (o que ainda roda da pasta daquela cópia é fechado e o desinstalador roda mais uma vez); uma **entrada órfã** (desinstalador e pasta já não existem) é retirada da lista de programas em vez de travar toda implantação com `69001`; entradas MSI que o toolkit ignora são removidas com `msiexec /x {GUID}`; um MSI que declara major upgrade remove **todo produto do seu `UpgradeCode`**, seja qual for o nome registrado. E com cuidado: nada é fechado em pasta compartilhada com outro aplicativo instalado (um componente de uma suíte nunca fecha os programas da suíte), a versão mais nova da família é preservada quando *manter versão mais nova* está ativo, e um comando de desinstalação que aponta para outro produto não é executado.
- **Tecnologia do instalador lida da estrutura do arquivo:** a tabela de seções do PE e o overlay decidem antes de qualquer texto (`.wixburn`, cabeçalho NSIS no overlay, manifesto e versão do motor do Inno Setup, assinaturas 7-Zip/RAR), com **confiança** e **evidências** na análise. Novos: **IExpress**, **WinRAR SFX**, **InstallAnywhere** e o **instalador do próprio 7-Zip**.
- **Comando de instalação que conta o que aconteceu:** Inno Setup, WiX Burn, Advanced Installer e BitRock gravam **o próprio log** ao lado do log do toolkit; Inno Setup com `/NORESTART` recebe `/RESTARTEXITCODE=3010`, então reinício pendente vira soft reboot; os códigos de saída do Inno Setup e do NSIS são explicados no log.
- **MSI do jeito certo:** o mesmo código de produto com versão mais antiga recebe uma **atualização menor** (`REINSTALL=ALL REINSTALLMODE=vomus`) em vez de ser pulado como "já instalado"; gabinetes fora do `.msi` são validados antes de gerar; `ISSETUPDRIVEN=1` para MSIs do InstallShield; e `TRANSFORMS=` não para mais a instalação com *"The term 'if' is not recognized"*.
- **A detecção por código de produto aceita uma versão mais nova** da mesma família de upgrade, então *manter versão mais nova* e detecção por código de produto funcionam juntas.

Mais no [capítulo 4 da Wiki](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Motor-de-Instalacao-e-Desinstalacao).

<a id="novidades-3010"></a>
### Novidades da 3.0.10 (Core mais assertivo e Wiki bilíngue)

- **Inspeção profunda de tabelas MSI (`MsiReader.Inspect`):** lê as tabelas `Directory`, `Component`, `File` e `Shortcut` para preencher sozinho os **processos a fechar** e o **caminho portátil de detecção** (`%ProgramFiles%\...`), ajusta MSIs de escopo duplo (`ALLUSERS=1 MSIINSTALLPERUSER=""`), detecta MSIs por usuário e muda pacotes ocultos (`ARPSYSTEMCOMPONENT=1`) para detecção por *Código do produto*.
- **Inteligência ampliada para instaladores `.exe`:** detecta o escopo de instaladores **Electron Builder NSIS** (`/S /allusers` para pacotes *Sistema* — impedindo que a instalação silenciosa caia no perfil `systemprofile` — e `/S /currentuser` + contexto *Usuário* para pacotes somente por usuário), diferencia **InstallShield MSI** de **InstallScript**, reconhece **BitRock InstallBuilder** (`--mode unattended --unattendedmodeui none`), **Qt Installer**, **Setup Factory**, **InstallAware** e **Wise**, e analisa cabeçalhos **7-Zip SFX** (`RunProgram` e Adobe Reader SFX).
- **Resolução automática de transformações `.mst`:** resolve arquivos `.mst` relativos em `TRANSFORMS="corp.mst"` nas pastas `Files\` e `SupportFiles\` via `Start-ADTMsiProcess -Transforms`, eliminando o erro `1624` do Windows Installer.
- **Desinstalação assertiva nos endpoints:** reconhece entradas MSI ocultas no registro (sem `WindowsInstaller = 1`, mas chamando `msiexec.exe {GUID}` no `UninstallString`), preserva `/allusers` e `/currentuser` na remoção de apps Electron NSIS (eliminando falhas `69001`/`69002` onde `/S` sozinho deixava a cópia em `HKLM`), reconhece **WiX Burn**, **BitRock**, **Qt**, **Install4j**, **Velopack**, **Squirrel** e **Chromium (`--force-uninstall`)**, e isola cópias `HKLM` em pacotes de contexto *Usuário*.
- **Detecção resiliente e comparação unificada de versões:** trata de forma idêntica em C# e PowerShell versões Win32 com vírgula (`2, 5, 1, 0`), atualizações `21.0.5_11`, metadados SemVer (`1.2.3+2026` == `1.2.3`) e pré-lançamentos numéricos naturais (`1.0-rc10` > `1.0-rc2`); resgata `DisplayVersion` vazio no registro lendo a versão do executável em `DisplayIcon` ou do arquivo composto; adiciona o botão **Procurar...** na etapa 6 generalizando caminhos locais para `%ProgramFiles%`.
- **Validação pré-build, CLI `--analyze`, diagnósticos do Intune, 338 apps curados e Wiki bilíngue:** bloqueia `msiexec /i` colado em propriedades MSI, alerta `.mst` ausente e divergências `x86`/`x64` vs `ProgramFiles`; adiciona `J365.IntunePSApp.exe --analyze <instalador>` em JSON e novas flags no `--build`; explica os códigos `0x87D30065`, `1601`, `1624`, `1625` e `1639` no *Status no Intune*; amplia a curadoria para **338 aplicativos corporativos verificados**; e lança a **[Wiki Oficial Bilíngue no GitHub](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Inicio-PT)**.

<a id="novidades-309"></a>
### Novidades da 3.0.9 (ajuste fino)

- **Download portátil enxuto (~70 MB):** PSAppDeployToolkit e banco de dados baixados no primeiro uso, mantendo o executável leve e direto.
- **Assinatura Authenticode antes de fechar o `.intunewin`:** assina `Invoke-AppDeployToolkit.ps1` e `Detection_*.ps1` (com carimbo de data/hora RFC 3161) antes da compactação, e exporta guia de implantação de certificados para o Intune (Raiz Confiável + OMA-URI de Editores Confiáveis).
- **Leitura exata do PSADT 4.1.8 e auditoria sem falsos positivos:** ignora exemplos comentados no manifesto, reconhece `Invoke-ADTAllUsersRegistryAction` / `-SID` e oferece `--audit <script|pasta>`.
- **Refinamentos em firewall, fontes e publicação:** preserva intervalos de portas TCP/UDP, atualiza fontes com arquivos em uso, pede confirmação em atribuições amplas de *Desinstalação* e publica via Windows PowerShell 5.1.

### Novidades da 3.0.8

- **23 ações prontas do PSAppDeployToolkit 4:** regras do Firewall do Windows, instalação de certificados, instalação de fontes e remoção de pacotes AppX/MSIX, com realce de sintaxe PowerShell.
- **Detecção composta `RegistryAndFile`**, leitura direta de `ProductCode` MSI e nova tentativa no código `1618` também durante a desinstalação.
- **Recursos de publicação:** intenção de *Desinstalação*, grupo Entra ID excluído, prioridade da Otimização de Entrega, Windows 11 25H2 como sistema mínimo e verificação opcional de assinatura.
- **Compatibilidade CET (pilha de sombra)**, análise CodeQL e atestado de procedência da release.

### Novidades da 3.0.7

- **Ação de registro `HKCU` para todos os usuários (`Invoke-ADTAllUsersRegistryAction`)**, controle de inicialização de serviços e extração de `.zip`.
- **Kits de deploy em lote (`.j365batch.json`)**, pré-download paralelo N+1, filtro interativo e exportação CSV no *Status no Intune*, grupos Entra ID salvos e códigos de retorno personalizados.

### Novidades da 3.0.0 à 3.0.6

- **Experiência simplificada (*Com notificação* vs *Silenciosa*)**, remoção garantida antes de instalar (`RemovePrevious`), marca de pacote com `ReinstallRound`, porcentagem real e tempo restante na criação do `.intunewin` e no upload ao Graph, checagem diária de links do winget com fallback automático e repetição em colisões `1618`. Histórico completo: [CHANGELOG.md](CHANGELOG.md).

</details>

---

## Evolução com qualidade

Cada release passa por **1.293 testes automatizados** no Windows: os scripts gerados rodam no Windows PowerShell 5.1 (instalação, remoção, detecção incluindo `RegistryAndFile` e resgate de `DisplayVersion` vazio, regra de requisito, códigos de retorno personalizados, transformações `.mst`, as 23 ações prontas), uma só ordem de versões vale para o aplicativo, o pacote e o banco de dados, downloads são interrompidos de propósito, o `Publish-ToIntune.ps1` roda de ponta a ponta contra um Microsoft Graph simulado, as telas de verdade são abertas em uma área de trabalho que ninguém vê, e são conferidos o lote, os kits `.j365batch.json`, as 338 entradas curadas, os dois idiomas e os links desta documentação. O **CodeQL** analisa cada pull request, e todas as telas são renderizadas nos dois idiomas e temas. Veja a [revisão de qualidade](docs/QUALITY.md).

Projetos antigos continuam legíveis. Atualizar o editor não altera automaticamente aplicativos já publicados no tenant. **Compatibilidade:** editor WPF/.NET 10 para Windows x64. Parâmetros silenciosos, detecção e reinício dependem do instalador — valide sempre com um grupo piloto antes da distribuição ampla.

**Assinatura:** as releases ainda não têm assinatura Authenticode (a 3.2.0 também não). Consulte a [política de assinatura de código](#política-de-assinatura-de-código-code-signing-policy) abaixo e as [orientações de assinatura](docs/SIGNING.md) se uma política do Windows bloquear a execução; o mesmo guia mostra como assinar os scripts dos seus pacotes com o seu próprio certificado.

## Política de assinatura de código (Code signing policy)

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org) — assinatura de código gratuita fornecida pelo SignPath.io, com certificado da SignPath Foundation.

- **O que é assinado:** somente o executável de release compilado pelo GitHub Actions a partir deste repositório público, depois de os testes passarem. Cada pedido de assinatura é aprovado à mão.
- **Commits e revisão (*committers and reviewers*):** [Sérgio Sant'Ana Junior](https://github.com/sesantanajr). **Aprovação (*approvers*):** [Sérgio Sant'Ana Junior](https://github.com/sesantanajr).
- **Política de privacidade:** este programa não transfere nenhuma informação para outros sistemas em rede, a não ser quando solicitado especificamente pelo usuário ou por quem o instala ou opera.

As releases assinadas começam na primeira versão publicada depois que o projeto for aceito pela fundação; até lá, as releases não são assinadas. A política completa: [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md).

## Documentação e comunidade

[Wiki Oficial (PT-BR)](https://github.com/sesantanajr/J365-IntunePSApp/wiki/Inicio-PT) · [Official Wiki (EN)](https://github.com/sesantanajr/J365-IntunePSApp/wiki) · [Manual de uso](docs/USER-GUIDE.pt-BR.md) · [Novidades por versão](CHANGELOG.md) · [Análise técnica](docs/QUALITY.md) · [Publicação no Intune](docs/INTUNE-PUBLISH.md) · [Compilar](docs/BUILDING.md) · [Arquitetura](docs/ARCHITECTURE.md)

[Contribuir](CONTRIBUTING.md) · [Relatar um problema](https://github.com/sesantanajr/J365-IntunePSApp/issues) · [Segurança](SECURITY.md) · [SHA256SUMS.txt](https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.2.0/SHA256SUMS.txt)

---

<p align="center"><b>Criado por <a href="https://www.linkedin.com/in/sergiosantanacloud/">Sérgio Sant'Ana Junior</a></b><br><a href="https://jornada365.cloud">Jornada 365</a> · Sua jornada começa aqui.</p>
<p align="center"><a href="https://jornada365.cloud"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/assets/j365-blog-logo-dark.png"><img src="docs/assets/j365-blog-logo.png" alt="Jornada 365" width="220"></picture></a></p>

Baseado no [PSAppDeployToolkit](https://psappdeploytoolkit.com), com catálogo derivado de [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs). Projeto independente, sem afiliação com a Microsoft.

[MIT License](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Code signing policy](CODE_SIGNING_POLICY.md)
