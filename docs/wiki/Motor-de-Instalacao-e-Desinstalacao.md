<p align="center">
  <a href="Install-and-Uninstall-Engine.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 4: Motor de Instalação e Desinstalação**

# 4. Motor de Instalação e Desinstalação

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/uninstall.png" alt="Etapa 5 — Versões anteriores e política de desinstalação" width="100%"></p>

> [!IMPORTANT]
> **Por que Apps Electron Falhavam em Contexto SYSTEM:** Instaladores Electron Builder NSIS usam `/currentuser` por padrão quando chamados apenas com `/S` — instalando dentro de `C:\Windows\System32\config\systemprofile\AppData\Local` quando o Intune roda como `SYSTEM`! Na `3.0.10`, o J365 IntunePSApp detecta o suporte multiusuário no binário e aplica `/S /allusers` na instalação, preservando `/allusers` também na remoção.

---

O núcleo gerador de scripts (`ScriptGenerator.cs`) produz scripts **PSAppDeployToolkit v4** (`Invoke-AppDeployToolkit.ps1`) determinísticos e defensivos, projetados para rodar sob `NT AUTHORITY\SYSTEM` ou no contexto `Usuário` sem travamentos.

---

## Ordem de Execução na Instalação

```mermaid
flowchart TD
    A["Fase Pre-Install"] --> B{"Manter versão mais nova?"}
    B -- "Instalada > Pacote" --> C["Executa PostInstall + Grava Marca + Sai com 0"]
    B -- "Caso contrário" --> D["Janela de Boas-Vindas (Fecha Processos + Checa Disco)"]
    D --> E["Executa Ações PreInstall"]
    E --> F{"Remover versões anteriores?"}
    F -- "Sim" --> G["Get-J365InstalledCopies (Nome + ProductCode MSI)"]
    G --> H["Remove-J365InstalledCopy em cada cópia"]
    H --> I["Wait-J365CopiesRemoved (Espera adaptativa até 30s)"]
    I --> J{"Restou cópia?"}
    J -- "MSI Ocupado" --> K["Sai com 1618 (Intune tenta de novo em 5 min)"]
    J -- "Estrito (Padrão)" --> L["Sai com 69001 (Evita duas versões lado a lado)"]
    J -- "Instalar por cima" --> M["Fase Install"]
    J -- "Limpo" --> M
    F -- "Não" --> M
    M --> N["Start-ADTMsiProcess / Start-ADTProcess (-WaitForMsiExec)"]
    N --> O["Executa Ações PostInstall"]
    O --> P["Grava Marca do Pacote J365 (+ ReinstallRound)"]
    P --> Q["Mensagem Final / Reinicialização (Modo Notify)"]
```

---

## Novidades da Versão 3.2.0

### 1. O Resultado do Instalador é o Resultado do Pacote
O PSAppDeployToolkit dá ao pacote o código de saída do último programa que iniciou; por isso, uma ação podia esconder o que o instalador respondeu. Cada ação pronta agora devolve o código que encontrou, a não ser que a própria ação precise de um reinício:

| No dispositivo | Antes | Desde a 3.2.0 |
| --- | --- | --- |
| O instalador pede um reinício (`3010`) e uma ação posterior inicia outro programa | O reinício se perdia | `3010` |
| Uma dependência já está instalada e responde `1638` | O pacote terminava com `1638`, uma falha no Intune | O código do aplicativo |
| Uma dependência instalada **antes** do aplicativo precisa de um reinício | O código do instalador encobria o reinício | `3010`, depois da instalação |
| O Windows Installer fica ocupado por mais de 10 minutos, e o pacote instala um MSI | `60001`, uma falha no Intune | `1618`: o Intune tenta de novo em 5 minutos |
| A desinstalação remove mais de uma cópia, e a primeira pede um reinício | O código da última encobria o reinício | `3010` |
| O desinstalador de um `.exe` pede um reinício | O reinício se perdia | `3010` |
| A remoção da **versão antiga**, durante uma instalação, pede um reinício | O código do instalador o encobria | O mesmo, e o log diz: os arquivos eram da versão antiga, e o instalador da nova sabe se o dispositivo precisa reiniciar |
| O código de uma ação *Script PowerShell* usa `return`, ou `break` fora de um laço | As ações seguintes e a marca do pacote não rodavam, e o Intune mostrava o aplicativo como não detectado | Só aquele script termina |

### 2. Uma Só Ordem de Versões, e Nomes que Mudam com a Versão
*Manter uma versão mais nova*, *Remover versões mais antigas* e a espera depois da remoção comparam versões com as mesmas regras da detecção e da publicação. Um `1.2.3 (64-bit)` ou `5.0 (Build 1234)` instalado não é mais tratado como mais antigo do que o pacote que o instalou: as regras estão no [capítulo 5](Regras-de-Deteccao-e-Marca-do-Pacote.md). O nome do aplicativo aceita `[0-9]` para um dígito, além de `*` e `?`, para fabricantes que colam a versão ao nome ([capítulo 2](Catalogo-e-Analise-de-Instaladores.md)).

### 3. Um Pacote que Apenas Atualiza (`UpdateOnly`)
A regra de requisito do pacote encontra as versões instaladas com o que a remoção usa: os nomes, o código do produto, a família de upgrade do MSI e, quando as *Cópias instaladas só para um usuário* são removidas, as cópias de quem está conectado. Veja o [capítulo 5](Regras-de-Deteccao-e-Marca-do-Pacote.md).

A versão antiga é removida antes de a nova ser instalada; por isso, um instalador que falha no meio deixa o dispositivo sem o aplicativo, e a regra responderia *Não aplicável* para sempre. O pacote grava uma anotação quando começa (um valor em `SOFTWARE\J365\IntunePSApp\PendingUpdates`) e a remove quando a versão nova está instalada, ou quando para com alguma versão ainda instalada: enquanto a anotação existir, o Intune continua tentando.

---

## Novidades da Versão 3.1.0

### 1. Cópias Instaladas só para um Usuário (`PerUserCopies`)
Um pacote que roda como `NT AUTHORITY\SYSTEM` só enxerga o `HKLM` e o próprio `HKCU`: os instaladores "de usuário" do Chrome, Zoom, Teams ou VS Code, instalados por alguém sem direitos de administrador, são invisíveis para ele, e a cópia antiga ficaria ao lado da nova. A etapa 5 ganhou **Cópias instaladas só para um usuário**:

| Opção | O que o pacote faz |
| --- | --- |
| **Remover as cópias do usuário conectado** (`ActiveUser`, padrão) | `Get-J365UserCopies` procura o aplicativo em cada hive de usuário carregado; `Invoke-J365UserCleanup` copia `SupportFiles\J365-UserCleanup.ps1` para `%ProgramFiles%\J365\IntunePSApp\UserCleanup` e o executa **como o usuário conectado** com `Start-ADTProcessAsUser` (oculto, limite de 30 minutos). A cópia do script é apagada em seguida. |
| **Remover as cópias de todos os usuários** (`AllUsers`) | O mesmo e, além disso, `Set-ADTActiveSetup`: o Windows executa o script uma vez para cada outro usuário no próximo logon. O script permanece em `%ProgramFiles%` como `J365.UserCleanup.<id>.ps1` (um nome que nenhum arquivo do pacote tem, porque o toolkit copia por cima um arquivo de `Files\` com o nome do stub). O Active Setup o inicia com `-Detach`: o Windows executa o Active Setup antes de a área de trabalho aparecer, então o script se reinicia em segundo plano e o logon nunca fica preso a um desinstalador. Na desinstalação o Active Setup é registrado de novo com `-Detach -Uninstall`. |
| **Deixar instaladas** (`Ignore`) | O comportamento da 3.0.10. |

O `J365-UserCleanup.ps1` é ASCII puro, não precisa do toolkit nem de elevação, usa a mesma comparação de versões e os mesmos parâmetros silenciosos por tecnologia do pacote, mantém uma cópia mais nova quando *Manter versão mais nova* está ativo (a desinstalação remove também), grava `%LOCALAPPDATA%\J365\IntunePSApp\Logs\<Pacote>_UserCleanup.log` e **sempre termina com `0`**: a cópia de um usuário nunca derruba a implantação do computador. Pacotes com `InstallBehavior = User` já enxergam as cópias do próprio usuário e não são afetados. Com a assinatura de scripts ativa, o script de limpeza é assinado junto com os demais.

### 2. Remoção pela Família de Upgrade do MSI
Quando o MSI declara um **major upgrade** (linha da tabela `Upgrade` que remove o próprio `UpgradeCode`), `Get-J365FamilyProductCodes` lê os produtos que o Windows Installer registrou sob esse código (`HKLM\SOFTWARE\Classes\Installer\UpgradeCodes`, `HKLM\...\CurrentVersion\Installer\UpgradeCodes` e a raiz por usuário) e `Get-J365InstalledCopies` os soma às cópias encontradas pelo nome. Um produto que mudou de nome entre versões também é removido. MSIs que compartilham o código de upgrade para conviver lado a lado (sem major upgrade) nunca são removidos pela família. Com *Manter versão mais nova*, a verificação que preserva a cópia mais nova também consulta a família: um produto mais novo do mesmo código de upgrade é mantido com qualquer nome que tenha registrado, então o pacote nunca faz downgrade.

### 3. Segunda Chance e Entradas Órfãs (`SmartRemoval`)
Quando um desinstalador termina e a cópia continua registrada depois da espera, `Invoke-J365RemovalRecovery` age uma vez por cópia:
1. **Entrada órfã:** o desinstalador da entrada e a pasta de instalação já não existem → a entrada do registro é removida e registrada no log. Antes, uma entrada assim travava toda implantação com `69001`.
2. **Segunda remoção:** os processos que ainda rodam **da pasta daquela cópia** são fechados e o desinstalador roda mais uma vez. A pasta precisa ser uma pasta real de aplicativo: Windows, o próprio `Program Files`, `ProgramData`, qualquer coisa dentro de `Common Files`, `WindowsApps`, a raiz de um perfil, a raiz de um disco, caminhos relativos e de rede nunca valem (`Test-J365AppFolder`).

Duas regras a mais impedem a segunda remoção de tocar no que ninguém pediu para remover:
- **Pasta onde outros aplicativos estão instalados é pasta de suíte.** Quando outro aplicativo instalado (que o pacote não está removendo) registra a mesma pasta, ou uma pasta dentro dela, nada é fechado: um componente como o Visio ou o Project nunca fecha o Word, o Excel e o Outlook, que rodam da pasta que compartilham. O log diz qual aplicativo compartilha a pasta.
- **Cópia cujo desinstalador não chegou a ser iniciado não recebe segunda remoção.** Uma cópia sem comando silencioso e de tecnologia não reconhecida, uma entrada do Windows Installer sem código de produto, ou uma entrada cujo comando aponta para outro produto também não seria removida na segunda vez, então os programas dela continuam rodando.

Na desinstalação a mesma segunda remoção acontece quando o desinstalador falha. `"SmartRemoval": false` no projeto devolve o script da 3.0.10.

### 4. Entradas MSI que o Toolkit Ignora
O PSAppDeployToolkit informa uma chave `Uninstall` personalizada cujo comando chama o `msiexec` como entrada do Windows Installer **sem código de produto**, e o `Uninstall-ADTApplication` pula essas entradas. O `Remove-J365InstalledCopy` agora tira o `{GUID}` do `UninstallString`/`QuietUninstallString` e executa ele mesmo `msiexec.exe /x {GUID} /qn REBOOT=ReallySuppress`.

O `Get-J365CommandProductCode` lê o código que vem logo depois do `msiexec` em cada comando (nunca um código mais adiante no texto, como a pasta de um cache de pacotes). Quando esse código está registrado em `Uninstall\{GUID}` com um nome que o pacote **não** está removendo, a entrada pertence a outro produto (um suplemento cujo comando altera a suíte a que pertence): nada é executado e o log diz o motivo. Um reinício pedido pelo Windows Installer (`3010`) encerra o pacote com `3010`.

### 5. Log do Próprio Instalador e Códigos de Saída (`NativeInstallerLog`)
| Tecnologia | Acrescentado ao comando de instalação | Por quê |
| --- | --- | --- |
| **Inno Setup** | `/LOG="<LogPath>\<InstallName>_Setup.log"` e, com `/NORESTART`, `/RESTARTEXITCODE=3010` | O log do instalador fica ao lado do log do toolkit (coletado pelo diagnóstico do Intune); um reinício que o instalador precisa é informado como **soft reboot**, e não como sucesso. |
| **WiX Burn** | `/log "<...>_Setup.log"` | Log do bundle com cada pacote encadeado. |
| **Advanced Installer** | `/L*V "<...>_Setup.log"` | Log detalhado do Windows Installer do MSI embutido. |
| **BitRock InstallBuilder** | `--debugtrace "<...>_Setup.log"` | Rastro da instalação desassistida. |

Argumentos que já indicam um log ou um código de reinício não são alterados, e nada é acrescentado a uma lista de argumentos vazia. Quando o Inno Setup (`1`–`8`) ou o NSIS (`1`, `2`) falha, o significado do código de saída vai para o log.

### 6. Atualização Menor de MSI
Quando o pacote instala por cima do que existe (ou segue depois de uma remoção que falhou) e **o mesmo código de produto está instalado com versão mais antiga**, a instalação executa `Start-ADTMsiProcess ... -AdditionalArgumentList 'REINSTALL=ALL REINSTALLMODE=vomus ...' -SkipMSIAlreadyInstalledCheck`. Sem isso o toolkit registra *"The MSI is already installed on this system. Skipping action"* e a versão antiga fica, enquanto o Intune mostra sucesso.

---

## Diferenciais do Motor na Versão 3.0.10

### 1. Resolução Automática de Transformações `.mst`
Quando os parâmetros do MSI incluem transformações relativas como `TRANSFORMS="corp.mst;regional.mst" ALLUSERS=1`, o `ScriptGenerator.SplitMsiTransforms` extrai os `.mst` e gera:
- `Start-ADTMsiProcess -Action 'Install' -FilePath ... -Transforms @(...) -AdditionalArgumentList 'ALLUSERS=1'`
- Cada `.mst` é resolvido automaticamente em `$adtSession.DirFiles` ou `$adtSession.DirSupportFiles`, eliminando o **erro `1624` do Windows Installer** quando o `.mst` foi adicionado em *Arquivos extras*. Transformações embutidas (`:1046.mst`) permanecem intocadas.

### 2. Recuperação de Colisão do Windows Installer (`1618`)
- Instaladores `.exe` rodam com `-WaitForMsiExec` para aguardar caso outra instalação esteja usando `Global\_MSIExecute`.
- Se o instalador `.exe` falhar enquanto `Test-J365InstallerBusy` detectar outra transação `msiexec` ativa, o pacote encerra com **`1618`** (em vez de erro fatal), fazendo o Intune tentar novamente em 5 minutos.

### 3. Desinstalação Silenciosa Multi-Tecnologia (`Remove-J365InstalledCopy`)
Cada cópia encontrada por `Get-J365InstalledCopies` (pelo nome com curinga **e** pelo `ProductCode` MSI do pacote) é removida sem risco de abrir janelas ocultas sob `SYSTEM`:

1. **MSI Padrão (`WindowsInstaller == 1`):** removido por `Uninstall-ADTApplication` (`msiexec /x {GUID} /qn REBOOT=ReallySuppress`).
2. **MSI Oculto no Registro (sem `WindowsInstaller = 1`, mas com `msiexec.exe {GUID}` no `UninstallString`):** detectado por expressão regular e removido via `Start-Process -FilePath "$env:SystemRoot\System32\msiexec.exe" -ArgumentList "/x $msiGuid /qn REBOOT=ReallySuppress" -Wait`.
3. **Parâmetros Explícitos do Pacote (`UninstallExeArgs`):** executados com `-WaitForChildProcesses` (essencial para desinstaladores NSIS e 7-Zip que copiam a si mesmos para `%TEMP%`). Se o `UninstallString` tiver `/allusers` ou `/currentuser` (Electron Builder NSIS), esse escopo é preservado automaticamente para que instalações em `HKLM` sejam de fato removidas!
4. **`QuietUninstallString` Registrado pelo Programa:** executado automaticamente com `-WaitForChildProcesses`.
5. **Inspeção Binária no Dispositivo (`Get-J365SilentSwitches`):** lê os primeiros 4 MB + os últimos 512 KB do desinstalador em ASCII e UTF-16LE e aplica os parâmetros exatos de:
   - **Inno Setup** (`*_is1` ou assinatura `Inno Setup` / `JR.Inno.Setup`) -> `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART`
   - **NSIS / Electron NSIS** (`Nullsoft.NSIS` / `NullsoftInst`) -> `[/allusers|/currentuser] /S`
   - **WiX Burn** (`.wixburn` / `WixBurnManifest` / `WixBundleProviderKey`) -> `/uninstall /quiet /norestart`
   - **BitRock InstallBuilder** -> `--mode unattended --unattendedmodeui none`
   - **Install4j** -> `-q`
   - **Qt Installer Framework** -> `--default-answer --confirm-command purge`
   - **Velopack / Squirrel** -> `--uninstall --silent` / `--uninstall -s`
   - **Desinstaladores Chromium** -> acrescenta `--force-uninstall`
6. **`.exe` desconhecido sem desinstalação silenciosa:** nunca é iniciado às cegas como `SYSTEM` (o que travaria por 60 minutos esperando clique). O pacote registra a cópia no log e termina com **`69001`** (antes de instalar) ou **`69002`** (na desinstalação).

### 4. Isolamento de `HKLM` em Pacotes por Usuário
Quando o pacote instala no contexto `Usuário`, `Get-J365InstalledCopies` ignora entradas em `HKEY_LOCAL_MACHINE`, evitando falhas de permissão ao tentar remover cópias instaladas por administradores.

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 3. Fluxo de Empacotamento em 8 Etapas](Fluxo-de-Empacotamento.md) | [Início da Wiki](Inicio-PT.md) | [5. Regras de Detecção e Marca do Pacote →](Regras-de-Deteccao-e-Marca-do-Pacote.md) |
