## J365 IntunePSApp 3.1.0 — O pacote que sabe o que instala e o que remove / The package that knows what it installs and removes

### Português

A **3.1.0** é o maior salto do motor desde a 3.0: o pacote passa a **entender o instalador**, a **alcançar o que o SYSTEM não enxerga** e a **se recuperar sozinho** de uma remoção que falha. Cada comando gerado foi conferido com o código-fonte do PSAppDeployToolkit 4.1.8.

- **Inteligência na análise do instalador:**
  - **Tecnologia lida da estrutura do arquivo:** a tabela de seções do PE e o overlay decidem antes de qualquer texto (seção `.wixburn` = WiX Burn, cabeçalho NSIS no overlay, manifesto `JR.Inno.Setup` + versão do motor do Inno Setup, assinatura 7-Zip/RAR). Um instalador que carrega outro dentro não é mais confundido com ele. A análise mostra a **confiança** e as **evidências**.
  - **Novas tecnologias:** **IExpress** (`/Q:A /R:N`), **WinRAR SFX**, **InstallAnywhere** (`-i silent`) e o **instalador do próprio 7-Zip** (`/S`).
  - **O que o MSI diz de si mesmo:** *major upgrade* (tabela `Upgrade`), **gabinetes fora do `.msi`** (tabela `Media`), condições de instalação (`LaunchCondition`) e `ISSETUPDRIVEN=1` para MSIs do InstallShield que se recusam a rodar fora do `setup.exe`.
- **Remoção de versões instaladas, sem pontas soltas:**
  - **Cópias instaladas por usuário:** um pacote que roda como `SYSTEM` não enxerga o que o usuário instalou só para si (Chrome, Zoom, Teams, VS Code "de usuário"). Agora o pacote encontra essas cópias e as remove **como o usuário conectado**; com a opção *todos os usuários*, o Active Setup atende os demais no próximo logon. Opção nova na etapa 5 e `--peruser Ignore|ActiveUser|AllUsers` na linha de comando.
  - **Família de upgrade do MSI:** todo produto registrado sob o mesmo `UpgradeCode` é removido, mesmo que tenha mudado de nome entre versões. Com *manter versão mais nova*, a versão mais nova da família é preservada: o pacote nunca faz downgrade.
  - **Segunda chance:** se a cópia continua registrada depois do desinstalador, o pacote fecha o que ainda roda **da pasta daquela cópia** e executa o desinstalador mais uma vez. Nada é fechado em pasta compartilhada com outro aplicativo instalado (um componente de uma suíte nunca fecha os programas da suíte), nem para uma cópia cujo desinstalador não chegou a ser iniciado.
  - **Entradas órfãs:** entrada cujo desinstalador e pasta já não existem é retirada da lista de programas, em vez de travar toda implantação com `69001`.
  - **Entradas MSI que o toolkit ignora:** chaves personalizadas com `msiexec {GUID}` agora são removidas de fato (`msiexec /x {GUID} /qn REBOOT=ReallySuppress`); um comando que aponta para **outro produto** (suplemento cujo comando altera a suíte) não é executado.
- **Comando de instalação mais completo:**
  - **Log do próprio instalador** ao lado do log do toolkit (`<Nome>_Setup.log`) para Inno Setup, WiX Burn, Advanced Installer e BitRock: a falha é lida direto no diagnóstico do Intune.
  - **Reinício pendente vira *soft reboot*:** Inno Setup com `/NORESTART` recebe `/RESTARTEXITCODE=3010`; códigos de saída do Inno Setup e do NSIS são explicados no log.
  - **Atualização menor de MSI:** o mesmo código de produto com versão mais antiga é atualizado (`REINSTALL=ALL REINSTALLMODE=vomus`); antes o toolkit pulava o MSI como "já instalado" e a versão antiga ficava.
- **Detecção:** a detecção por código de produto de um MSI com *major upgrade* aceita uma versão mais nova do mesmo produto (mesma família de upgrade), então *manter versão mais nova* e detecção por código de produto funcionam juntas.
- **Validação:** MSI com gabinetes externos não é empacotado sem eles (erros `1311`/`2356` nos dispositivos).
- **Correção importante:** MSI com `TRANSFORMS=` gerava um comando que parava com *"The term 'if' is not recognized"*; corrigido e coberto por teste que executa o comando.

Projetos da 3.0 abrem normalmente (esquema 4) e recebem os novos padrões; um `.exe` de tecnologia não reconhecida gera o mesmo comando da 3.0.10.

---

### English

**3.1.0** is the biggest step of the engine since 3.0: the package now **understands the installer**, **reaches what SYSTEM cannot see** and **recovers by itself** from a removal that fails. Every generated command was checked against the source of PSAppDeployToolkit 4.1.8.

- **Smarter installer analysis:**
  - **Technology read from the structure of the file:** the PE section table and the overlay decide before any text does (`.wixburn` section = WiX Burn, NSIS header in the overlay, `JR.Inno.Setup` manifest + Inno Setup engine version, 7-Zip/RAR signature). A setup that carries another setup is no longer mistaken for it. The analysis shows **confidence** and **evidence**.
  - **New technologies:** **IExpress** (`/Q:A /R:N`), **WinRAR SFX**, **InstallAnywhere** (`-i silent`) and the **installer of 7-Zip itself** (`/S`).
  - **What an MSI says about itself:** major upgrade (`Upgrade` table), **cabinets outside the `.msi`** (`Media` table), launch conditions, and `ISSETUPDRIVEN=1` for InstallShield MSIs that refuse to run outside their `setup.exe`.
- **Removal of installed versions, no loose ends:**
  - **Copies installed for one user:** a package that runs as `SYSTEM` does not see what a user installed only for themselves (the "user" setups of Chrome, Zoom, Teams, VS Code). The package now finds those copies and removes them **as the signed-in user**; with *every user*, Active Setup serves the others at their next sign-in. New option on step 5 and `--peruser Ignore|ActiveUser|AllUsers` on the command line.
  - **MSI upgrade family:** every product registered under the same `UpgradeCode` is removed, even when it was renamed between versions. With *keep a newer version*, the newer version of the family is kept: the package never downgrades.
  - **A second chance:** when a copy is still registered after its uninstaller, the package closes what still runs **from the folder of that copy** and runs the uninstaller once more. Nothing is closed in a folder shared with another installed application (a component of a suite never closes the programs of the suite), nor for a copy whose uninstaller was never started.
  - **Orphan entries:** an entry whose uninstaller and folder are gone is taken out of the list of programs instead of stopping every deployment with `69001`.
  - **MSI entries the toolkit skips:** custom keys with `msiexec {GUID}` are now really removed (`msiexec /x {GUID} /qn REBOOT=ReallySuppress`); a command that names **another product** (an add-in whose command changes its suite) is not run.
- **A more complete installation command:**
  - **The setup's own log** next to the toolkit log (`<Name>_Setup.log`) for Inno Setup, WiX Burn, Advanced Installer and BitRock: a failure is read straight from the Intune diagnostics.
  - **A pending restart is a soft reboot:** Inno Setup with `/NORESTART` gets `/RESTARTEXITCODE=3010`; Inno Setup and NSIS exit codes are explained in the log.
  - **MSI minor update:** the same product code with an older version is updated (`REINSTALL=ALL REINSTALLMODE=vomus`); before, the toolkit skipped the MSI as "already installed" and the old version stayed.
- **Detection:** detection by product code of an MSI with a major upgrade accepts a newer version of the same product (same upgrade family), so *keep a newer version* and product-code detection work together.
- **Validation:** an MSI with external cabinets is not packaged without them (errors `1311`/`2356` on the devices).
- **Important fix:** an MSI with `TRANSFORMS=` generated a command that stopped with *"The term 'if' is not recognized"*; fixed and covered by a test that runs the command.

Projects of 3.0 open as usual (schema 4) with the new defaults; an `.exe` of an unrecognised technology generates the same command as 3.0.10.

### Download

- `J365-IntunePSApp-3.1.0-win-x64.zip`: extraia e execute `J365.IntunePSApp.exe` / extract and run the portable application.
- `J365-IntunePSApp-3.1.0-source.zip`: código-fonte / source code.
- `SHA256SUMS.txt`: verificações SHA-256 / SHA-256 checksums.

Já tem o J365 IntunePSApp? Em **Configurações > Geral > Verificar agora** ele baixa e instala esta versão. / Already using it? **Settings > General > Check now** downloads and installs this version.

Baseado no PSAppDeployToolkit. Criado por Sérgio Sant'Ana Junior — Jornada 365.
