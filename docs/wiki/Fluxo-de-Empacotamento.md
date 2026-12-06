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
- Ao soltar uma versão nova do mesmo aplicativo no editor, o aplicativo pergunta se deseja **Manter minhas personalizações** (preservando mensagens, ações, marca visual e método de detecção).

## Etapa 2 — Aplicativo
- Revisa **Nome**, **Fabricante**, **Versão**, **Arquitetura** (`x64`, `x86`, `arm64` ou `Qualquer`), **Parâmetros silenciosos** e **Instalar para** (`Sistema` vs `Usuário`).
- **Aplicativos que precisam estar fechados:** executáveis separados por vírgula sem `.exe` (com **Escolher entre os abertos...**).
- **Informações para o Intune:** Descrição, Site, Política de Privacidade, Desenvolvedor, Proprietário, **Ícone** (extraído do instalador, resgatado de dentro de arquivos NSIS/7z ou da cópia instalada, ou gerado com as iniciais — descartando ícones genéricos de instalador), **SO mínimo** (até `W11_25H2`), `-WaitForChildProcesses` e **Códigos extras de sucesso** (levados ao PSADT, `intune-app.json`, Intune e Sandbox).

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

## Etapa 6 — Detecção
- Escolha entre **Programa instalado, pelo nome**, **Código do produto / chave de desinstalação**, **Arquivo no disco** ou **Composta: Nome nos aplicativos instalados E arquivo no disco** (`RegistryAndFile`).
- Use o botão **Procurar...** no caminho do arquivo para selecionar um `.exe`/`.dll` local e converter automaticamente o caminho para `%ProgramFiles%`, `%ProgramFiles(x86)%`, `%LocalAppData%`, etc.
- Valide na hora com **Testar neste computador** e veja o script ASCII puro em **Ver o script**.

## Etapa 7 — Identidade Visual (Visual)
- Configure **Estilo das janelas** (`Fluent` ou `Clássico`), **Nome da empresa**, **Logo**, **Cor de destaque** e **Idioma**, com prévia ao vivo nos estados *Programa aberto* e *Programa fechado*.

## Etapa 8 — Revisar, Gerar e Testar
- Executa `PackageBuilder.Validate`, mostra prévia do `Invoke-AppDeployToolkit.ps1`, assina os scripts opcionalmente com Authenticode e gera o `.intunewin` com porcentagem e tempo restante reais.
- Entregas geradas:
  - `Package\` — estrutura completa do PSAppDeployToolkit v4.
  - `Intune\` — `.intunewin`, `Detection_<App>.ps1`, `AppIcon.png`, `Intune-Instructions.html` e `.txt`, `intune-app.json`, `Publish-ToIntune.ps1`, `Sandbox-Test.ps1`.
  - `project.json` e `build-revision.json` — protege contra publicação de pacotes alterados sem nova geração.

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 2. Catálogo e Análise de Instaladores](Catalogo-e-Analise-de-Instaladores.md) | [Início da Wiki](Inicio-PT.md) | [4. Motor de Instalação e Desinstalação →](Motor-de-Instalacao-e-Desinstalacao.md) |
