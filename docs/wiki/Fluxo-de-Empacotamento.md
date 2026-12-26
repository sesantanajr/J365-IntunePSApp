<p align="center">
  <a href="Packaging-Workflow.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 3: Fluxo de Empacotamento em 8 Etapas**

# 3. Fluxo de Empacotamento em 8 Etapas

<table><tr><td width="50%"><b>Etapa 2 — Aplicativo e Contexto</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/application.png" alt="Etapa Aplicativo" width="100%"></td><td width="50%"><b>Etapa 3 — Experiência e Prévia</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/experience.png" alt="Etapa Experiência" width="100%"></td></tr><tr><td width="50%"><b>Etapa 7 — Identidade Visual</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/branding.png" alt="Identidade visual" width="100%"></td><td width="50%"><b>Etapa 8 — Pacote Gerado e Pronto</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/generated.png" alt="Pacote pronto" width="100%"></td></tr></table>

> [!NOTE]
> **Proteção contra Pacote Desatualizado:** Qualquer alteração após gerar o pacote marca imediatamente o resultado como desatualizado (`build-revision.json`) e bloqueia **Testar** e **Publicar** até que você clique em **Gerar** novamente.

---

O editor visual conduz cada pacote Win32 por **8 etapas claras**, monitorando qualquer alteração para impedir que um `.intunewin` desatualizado seja publicado por engano.

## Etapa 1 — Instalador
- Arraste um `.msi` ou `.exe` em qualquer lugar da janela, clique em **Procurar arquivo...** ou em **Escolher no catálogo**.
- Ative **Incluir todos os arquivos da pasta do instalador** quando o instalador precisar de arquivos `.cab`, `.mst`, `.ini` ou subpastas externas (com proteção contra empacotar acidentalmente pastas como `Downloads`, `Área de Trabalho` ou a pasta de saída).
- Ao soltar outra versão do mesmo aplicativo, o editor pergunta o que fazer: **Manter minhas personalizações** (só mudam o instalador, a versão, a arquitetura e o código do produto), **Começar do zero** ou Esc, que deixa tudo como estava. Na etapa dos arquivos extras, um instalador solto na janela também pode ser incluído como arquivo extra.
- O que você digitou antes de escolher o instalador continua onde o instalador e o banco de dados não têm nada a dizer.

## Etapa 2 — Aplicativo
- Revisa **Nome**, **Fabricante**, **Versão**, **Arquitetura** (`x64`, `x86`, `arm64` ou `Qualquer`), **Parâmetros silenciosos** e **Instalar para** (`Sistema` vs `Usuário`).
- **Aplicativos que precisam estar fechados:** executáveis separados por vírgula sem `.exe` (com **Escolher entre os abertos...**).
- **Informações para o Intune:** Descrição, Site, Política de Privacidade, Desenvolvedor, Proprietário, **Ícone** (extraído do instalador, resgatado de dentro de arquivos NSIS/7z ou da cópia instalada, ou gerado com as iniciais — descartando ícones genéricos de instalador), **SO mínimo** (até `W11_25H2`), `-WaitForChildProcesses` e **Códigos extras de sucesso** (levados ao PSADT, `intune-app.json`, Intune e Sandbox).
- **Tempo para a instalação (minutos)** e **Espaço livre exigido em disco (MB)** *(3.2.0)*: o Intune desiste depois de 60 minutos se você não disser outra coisa (até 1440, para aplicativos grandes) e não baixa o aplicativo em um dispositivo com menos espaço livre do que o pedido. A revisão avisa quando a espera para fechar os aplicativos usaria a maior parte desse tempo.

## Etapa 3 — Experiência
- Dois modos objetivos (sem adiamentos que prendam implantações):
  - **Com notificação (`Notify`):** mostra janelas modernas (`Fluent`) ou clássicas do PSAppDeployToolkit v4 para quem está conectado ao Windows (aviso de fechamento de apps com contagem regressiva, progresso, conclusão e reinicialização) e ativa notificações no Intune (`showAll`). Sem usuário conectado ou durante o Autopilot (ESP/OOBE), roda silenciosamente.
  - **Silenciosa (`Silent`):** não exibe nenhuma janela, oculta notificações do Intune (`hideAll`) e define reinicialização como `suppress`.

## Etapa 4 — Ações e Arquivos Extras
- Inclua **Dependências** declaradas pelo manifesto do winget com um clique (baixadas, conferidas pelo SHA-256, copiadas para `SupportFiles\` e configuradas em `PreInstall`).
- Adicione qualquer uma das **[23 Ações Prontas](Acoes-Prontas.md)** em `PreInstall`, `PostInstall`, `PreUninstall` ou `PostUninstall` sem escrever código, ou edite PowerShell com realce de sintaxe e **Verificar script** (`SecurityAuditor`).

## Etapa 5 — Versões Anteriores e Desinstalação
- Defina como tratar versões já presentes no dispositivo:
  1. **Remover qualquer versão instalada** (mais antiga, a mesma ou mais nova) e instalar do zero.
  2. **Remover versões mais antigas e a mesma; manter uma versão mais nova** (padrão — evita downgrade de perfis).
  3. **Não remover: instalar por cima do que existir.**
- **Ver correspondências neste PC** lista o que seria removido na sua máquina e informa o método silencioso reconhecido (`Sim (MSI)`, `Sim (Inno Setup)`, `Sim (NSIS)`, etc.).
- **Reinstalar também onde o app já está instalado** grava uma nova rodada `ReinstallRound` para forçar a reinstalação única mesmo onde um pacote anterior já deixou a marca.
- **Instalar só onde o app já existe (apenas atualizar)** *(3.2.0)*: o pacote leva uma regra de requisito. Em um dispositivo sem nenhuma versão do aplicativo, o Intune responde *Não aplicável* e não instala nada; assim, a atualização pode ser atribuída a todos os dispositivos. Veja o [capítulo 5](Regras-de-Deteccao-e-Marca-do-Pacote.md).

## Etapa 6 — Detecção
- Escolha entre **Programa instalado, pelo nome**, **Código do produto / chave de desinstalação**, **Arquivo no disco** ou **Composta: Nome nos aplicativos instalados E arquivo no disco** (`RegistryAndFile`).
- Use o botão **Procurar...** no caminho do arquivo para selecionar um `.exe`/`.dll` local e converter automaticamente o caminho para `%ProgramFiles%`, `%ProgramFiles(x86)%`, `%LocalAppData%`, etc.
- Valide na hora com **Testar neste computador** e veja o script ASCII puro em **Ver o script**. Em um pacote que apenas atualiza, o teste também diz quando este computador ficaria de fora.

## Etapa 7 — Identidade Visual (Visual)
- Configure **Estilo das janelas** (`Fluent` ou `Clássico`), **Nome da empresa**, **Logo**, **Cor de destaque** e **Idioma**, com prévia ao vivo nos estados *Programa aberto* e *Programa fechado*.

## Etapa 8 — Revisar, Gerar e Testar
- Executa `PackageBuilder.Validate`, mostra prévia do `Invoke-AppDeployToolkit.ps1`, assina os scripts opcionalmente com Authenticode e gera o `.intunewin` com porcentagem e tempo restante reais.
- Entregas geradas:
  - `Package\` — estrutura completa do PSAppDeployToolkit v4.
  - `Intune\` — `<App>_<Versão>.intunewin`, `Detection_<App>_<Versão>.ps1`, `Requirement_<App>_<Versão>.ps1` (só quando o pacote apenas atualiza), `AppIcon.png`, `Intune-Instructions.html` e `.txt`, `intune-app.json`, `Publish-ToIntune.ps1`.
  - `Sandbox\` — `Sandbox-Test.ps1`, que instala o pacote no Windows Sandbox e executa a regra de detecção como o Intune a lê: uma regra que já responde "instalado" antes da instalação, ou texto em `STDERR`, reprova o teste.
  - `project.json` e `build-revision.json` — protege contra publicação de pacotes alterados sem nova geração.

## Meus Pacotes

<table><tr><td width="50%"><b>Pacotes com versão nova</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/packages.png" alt="Biblioteca de pacotes com o botão Atualizar todos" width="100%"></td><td width="50%"><b>Atualizar todos os pacotes de uma vez</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/update.png" alt="Janela que atualiza todos os pacotes" width="100%"></td></tr></table>

- **Atualizar** abre a versão nova de um pacote no editor; **Atualizar todos** *(3.2.0)* gera a versão nova de cada pacote que tem uma e pode publicá-las. As regras estão no [capítulo 7](Empacotamento-em-Lote-e-Kits.md).
- Um projeto que não pode ser lido aparece na lista com o motivo, e a atualização é oferecida só no pacote mais novo de cada aplicativo. **F5** lê a lista de novo.
- Excluir um pacote o envia para a Lixeira. Na rede ou em uma unidade removível, onde o Windows não tem Lixeira, o aplicativo diz antes de perguntar que o pacote não poderá ser restaurado.

## Salvar, Fechar e Recuperar

- Fechar a janela ou abrir outro pacote pergunta sobre o que não foi salvo. Mudar de página não pergunta nada: o que foi digitado, no pacote e nas Configurações, continua lá na volta.
- Depois de uma queda de energia ou de um travamento, a próxima abertura oferece o pacote aberto de volta como **rascunho de recuperação**, com no máximo 20 segundos de atraso. Um rascunho mais antigo que o projeto dele é apresentado como tal e abre como um pacote à parte.
- Fechar a janela enquanto um pacote é gerado pergunta antes, e o que não foi salvo é oferecido na próxima abertura.
- Um arquivo que não é um projeto do aplicativo é recusado (outro JSON seria substituído pelo próximo `Ctrl+S`), e um kit de lote abre no catálogo.
- Um logo, um instalador, um projeto, um kit ou uma pasta de saída em um servidor que não responde não trava mais a janela: o arquivo é lido à parte, e uma leitura longa pode ser cancelada.

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 2. Catálogo e Análise de Instaladores](Catalogo-e-Analise-de-Instaladores.md) | [Início da Wiki](Inicio-PT.md) | [4. Motor de Instalação e Desinstalação →](Motor-de-Instalacao-e-Desinstalacao.md) |
