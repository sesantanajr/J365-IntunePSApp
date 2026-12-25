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
Instaladores Electron Builder NSIS assumem `/currentuser` quando recebem apenas `/S` sob a conta `SYSTEM`. Desde a **3.0.10**, o aplicativo inspeciona o binário: quando há suporte por máquina, aplica `/S /allusers` (e preserva `/allusers` na desinstalação); quando o instalador é exclusivo por usuário (`onlyCurrentUser`), altera o pacote para o contexto **Usuário** com `/S /currentuser`.

### O que acontece onde o aplicativo já foi instalado manualmente ou por outra ferramenta?
Com **Exigir a marca deste pacote** ativo (padrão), uma cópia manual não possui a marca `J365` no registro, fazendo o Intune executar o pacote. Antes de instalar, o pacote remove as versões existentes conforme a etapa 5 (*Remover qualquer versão* ou *Manter mais nova*), aguardando processos filhos e conferindo se saíram. Componentes compartilhados (`Edge`, `WebView2`, `VC++`, `.NET`) são protegidos por `neverRemove` e nunca são desinstalados.

### Como atualizar um aplicativo só onde ele já está instalado?
Ative **Instalar só onde o app já existe (apenas atualizar)** na etapa 5 (`--update-only` na linha de comando) *(3.2.0)*. O pacote leva uma regra de requisito: um dispositivo sem nenhuma versão do aplicativo responde **Não aplicável** e nada é instalado nele, então a atualização pode ser atribuída a todos os dispositivos.

### Como manter todos os meus pacotes atualizados?
**Meus pacotes** mostra quais têm uma versão mais nova, e o **Atualizar todos** *(3.2.0)* gera e publica todos de uma vez, cada um com as próprias mensagens, ações, parâmetros e detecção. O mesmo roda sem janela com `--update-packages all`, que serve para uma tarefa agendada ([capítulo 10](Linha-de-Comando-e-Automacao.md)). Uma versão que já não é como a anterior (outro formato, outro nome no Windows) é pulada com o motivo, em vez de ser empacotada errado.

### Uma atualização apaga o que eu mudei no centro de administração do Intune?
Desde a *3.2.0*, não. A publicação compara o app com o que a última feita neste computador pediu: o nome, a descrição, os códigos de retorno, os requisitos e os outros ajustes que uma pessoa mudou desde então ficam, e a saída diz quais são. O que o próprio pacote mudou vai para o app ([capítulo 8](Publicacao-no-Intune-e-Substituicao.md#o-que-uma-atualização-mantém-320)).

### Tenho no Intune a edição x64 e a ARM64 do mesmo aplicativo. Qual delas é atualizada?
A que é para os mesmos dispositivos do pacote *(3.2.0)*. A outra é informada e fica como está, e o mesmo vale para a edição do computador inteiro ao lado da de cada usuário. Na janela de publicação, as outras vêm por último, dizendo para quem são, e nunca vêm selecionadas.

### A instalação pode esperar a noite ou uma janela de manutenção?
Pode *(3.2.0)*. Em uma atribuição obrigatória, o **prazo** é quando o Intune instala: o conteúdo é baixado antes, e a instalação acontece nessa hora, no relógio de cada dispositivo ou em UTC. O **início** é quando o app fica disponível. Os dois são opcionais.

### Preciso gerar de novo os pacotes feitos nas versões anteriores?
Eles continuam funcionando, e um `project.json` de qualquer versão anterior abre como estava. Gere de novo, e atualize o app no Intune, os que caem em um destes casos, corrigidos na 3.2.0:
- O Intune mostra `0x87D1041C` (não detectado) para um aplicativo que está instalado.
- O pacote tem uma ação que inicia um programa, e o instalador pede um reinício (`3010`) ou uma dependência já está instalada (`1638`): o resultado da ação tomava o lugar do resultado do instalador.
- Uma ação *Script PowerShell* usa `return`: as ações seguintes e a marca do pacote eram puladas.
- O pacote instala um MSI, e o *Status no Intune* mostra `60001` em dispositivos onde o Windows Installer ficou ocupado com outra coisa por muito tempo.
- Os scripts são assinados e o servidor de carimbo de data/hora não estava acessível quando o pacote foi gerado.

### Como forçar a reinstalação onde um pacote anterior do J365 já instalou o aplicativo?
Na etapa 5 (**Desinstalação**), ative **Reinstalar também onde o app já está instalado**, gere novamente e atualize o app no Intune. Isso grava um novo identificador `ReinstallRound` exigido pela detecção, executando a reinstalação limpa uma única vez em cada dispositivo atribuído.

### E se o `IntuneWinAppUtil.exe` da Microsoft falhar em caminhos longos ou redes restritas?
O aplicativo aciona automaticamente seu **empacotador `.intunewin` interno** (`IntuneWinBuilder`), que gera exatamente o formato AES-256-CBC + HMAC-SHA256 + `Detection.xml` esperado pelo Intune, sem o limite de 260 caracteres.

### Por que o SmartScreen ou o Smart App Control avisam ao abrir o executável?
As releases públicas são compiladas pelo GitHub Actions com builds determinísticos, `SHA256SUMS.txt` e atestado criptográfico de procedência do GitHub enquanto o processo gratuito de assinatura de código aberto na SignPath Foundation está em aprovação. No SmartScreen, confira o SHA-256 e clique em *Mais informações › Executar assim mesmo*; para detalhes sobre App Control, consulte [Assinatura de Scripts e App Control](Assinatura-de-Scripts-e-App-Control.md).

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 12. Solução de Problemas e Códigos de Erro](Solucao-de-Problemas-e-Codigos-de-Erro.md) | [Início da Wiki](Inicio-PT.md) | — |
