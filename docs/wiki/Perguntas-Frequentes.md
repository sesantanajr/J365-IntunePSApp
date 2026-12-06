<p align="center">
  <a href="FAQ.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 13: Perguntas Frequentes (FAQ)**

# 13. Perguntas Frequentes (FAQ)

<table><tr><td width="50%"><b>Identidade Visual Corporativa</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/company.png" alt="Padrões da empresa" width="100%"></td><td width="50%"><b>Políticas Padrão de Novos Pacotes</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/defaults.png" alt="Padrões de pacotes" width="100%"></td></tr></table>

> [!NOTE]
> Tem alguma dúvida ou cenário corporativo específico? [Abra uma issue no GitHub](https://github.com/sesantanajr/J365-IntunePSApp/issues) anexando a saída de `J365.IntunePSApp.exe --analyze <instalador>`.

---

### O J365 IntunePSApp precisa de administrador no computador do técnico?
**Não.** Analisar instaladores, usar o catálogo, gerar arquivos `.intunewin`, assinar scripts com certificado do usuário e publicar no Microsoft Intune funcionam sem elevação. Direitos de administrador só são pedidos se você clicar em *Testar instalação / desinstalação* na própria máquina ou instalar o recurso opcional Windows Sandbox.

### Por que existem apenas dois modos (*Com notificação* e *Silenciosa*) e não há botão de adiar?
Nos modos antigos (`Auto`, `Interactive`), o PSAppDeployToolkit ocultava as janelas personalizadas quando nenhum processo da lista estava aberto, e adiamentos atrasavam correções críticas de segurança. Desde a 3.0, **Com notificação** exibe as janelas sempre que há usuário conectado (permanecendo silencioso na tela de bloqueio e durante o Autopilot OOBE/ESP), e **Silenciosa** oculta todas as janelas e notificações do Intune.

### Por que um instalador `.exe` Electron instalava em `systemprofile` pelo Intune?
Instaladores Electron Builder NSIS assumem `/currentuser` quando recebem apenas `/S` sob a conta `SYSTEM`. A versão **3.0.10** inspeciona o binário automaticamente: quando há suporte por máquina, aplica `/S /allusers` (e preserva `/allusers` na desinstalação); quando o instalador é exclusivo por usuário (`onlyCurrentUser`), altera o pacote para o contexto **Usuário** com `/S /currentuser`.

### O que acontece onde o aplicativo já foi instalado manualmente ou por outra ferramenta?
Com **Exigir a marca deste pacote** ativo (padrão), uma cópia manual não possui a marca `J365` no registro, fazendo o Intune executar o pacote. Antes de instalar, o pacote remove as versões existentes conforme a etapa 5 (*Remover qualquer versão* ou *Manter mais nova*), aguardando processos filhos e conferindo se saíram. Componentes compartilhados (`Edge`, `WebView2`, `VC++`, `.NET`) são protegidos por `neverRemove` e nunca são desinstalados.

### Como forçar a reinstalação onde um pacote anterior do J365 já instalou o aplicativo?
Na etapa 5 (**Desinstalação**), ative **Reinstalar também onde o app já está instalado**, gere novamente e atualize o app no Intune. Isso grava um novo identificador `ReinstallRound` exigido pela detecção, executando a reinstalação limpa uma única vez em cada dispositivo atribuído.

### E se o `IntuneWinAppUtil.exe` da Microsoft falhar em caminhos longos ou redes restritas?
O aplicativo aciona automaticamente seu **empacotador `.intunewin` interno** (`IntuneWinBuilder.cs`), que gera exatamente o formato AES-256-CBC + HMAC-SHA256 + `Detection.xml` esperado pelo Intune, sem o limite de 260 caracteres.

### Por que o SmartScreen ou o Smart App Control avisam ao abrir o executável?
As releases públicas são compiladas pelo GitHub Actions com builds determinísticos, `SHA256SUMS.txt` e atestado criptográfico de procedência do GitHub enquanto o processo gratuito de assinatura de código aberto na SignPath Foundation está em aprovação. No SmartScreen, confira o SHA-256 e clique em *Mais informações › Executar assim mesmo*; para detalhes sobre App Control, consulte [Assinatura de Scripts e App Control](Assinatura-de-Scripts-e-App-Control.md).

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 12. Solução de Problemas e Códigos de Erro](Solucao-de-Problemas-e-Codigos-de-Erro.md) | [Início da Wiki](Inicio-PT.md) | — |
