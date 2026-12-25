## J365 IntunePSApp 3.2.0 — Todos os pacotes atualizados de uma vez, com resultado em que se pode confiar / Every package updated at once, with results you can trust

### Português

A **3.2.0** é a maior atualização do aplicativo até agora. Metade dela é confiança: a ordem das versões, os nomes dos aplicativos, os downloads, a publicação, a linha de comando e a janela foram conferidos um a um, e o que falhava em silêncio agora funciona ou diz o motivo. A outra metade é alcance novo.

- **Atualize todos os pacotes de uma vez:** em *Meus pacotes*, **Atualizar todos** gera a versão nova de cada pacote que tem uma no banco de dados, a partir do projeto do pacote anterior (mensagens, ações, visual, parâmetros, detecção e desinstalação continuam) e, se você quiser, publica: o app anterior é atualizado ou substituído **pelo ID**, seja qual for o nome dele hoje no Intune. Uma versão que não é como a anterior é pulada com o motivo. Na linha de comando, `--update-packages all` faz o mesmo e `--check` só lista o que ficou para trás: pronto para uma tarefa agendada.
- **Pacotes que só atualizam:** *Instalar só onde o app já existe* leva uma regra de requisito no pacote. O Intune responde *Não aplicável* nos dispositivos sem o aplicativo, e a atualização pode ser atribuída a todos eles.
- **Atribuição completa:** início, prazo (na hora de cada dispositivo ou em UTC), filtro de atribuição e atualização automática de quem instalou a versão anterior pelo Portal da Empresa.
- **Tempo da instalação e espaço livre em disco:** até 1440 minutos para aplicativos grandes (o padrão do Intune é 60) e os megabytes que o Intune exige antes de baixar.
- **Status pela linha de comando:** `--status` mostra atribuições, substituição, a contagem de dispositivos e cada falha com o significado do código, em JSON.
- **Downloads que continuam de onde pararam**, conferidos pelo SHA-256 enquanto chegam.
- **O trabalho da janela não se perde:** depois de uma queda de energia, o pacote aberto volta como estava; o Windows avisa antes de encerrar a sessão durante uma publicação, e o computador não dorme sozinho no meio dela.
- **Leitor de tela e teclado:** todos os controles têm nome (86 de 142 não tinham), cada linha de uma lista é lida com o que ela mostra, e os avisos são lidos em voz alta.

**Correções nos dispositivos**

- **Aplicativo instalado e relatado como não detectado (`0x87D1041C`):** um programa que se registra como `1.2.3 (64-bit)` ou `5.0 (Build 1234)` nunca alcançava a versão do próprio pacote. O pacote, a detecção, a publicação e o banco de dados agora usam a mesma ordem de versões.
- **Nome com a versão dentro** (`HeavyLoad V4.0`, `ELAN_7.1`): a versão seguinte, ou um aplicativo que se atualizou sozinho, nunca era encontrada.
- **Ações prontas:** uma ação não troca mais o código de saída do instalador (o reinício pedido se perdia), e um `return` em uma ação PowerShell encerra só aquele script (antes pulava as ações seguintes e a marca do pacote).
- **Windows Installer ocupado:** um MSI que espera mais de 10 minutos termina com `1618`, e o Intune tenta de novo (era `60001`, uma falha). Uma atualização que falha depois de remover a versão antiga também é tentada de novo.
- **Teste no Windows Sandbox:** uma regra de detecção que já responde "instalado" antes da instalação agora reprova o teste.

**Correções na publicação**

- **Um pacote com mais de 2 GB nunca chegava ao Intune** (desde a 2.1.2): o envio parava depois do primeiro bloco. Os pacotes já gerados podem ser publicados com esta versão.
- **Substituir (*supersedence*) sobrescrevia o app** quando havia só uma versão anterior, no Windows PowerShell 5.1.
- **`--assign-to group` em minúsculas, `--group` sozinho ou um destino escrito errado em um kit atribuía o aplicativo a todos os usuários.** Valores e campos desconhecidos agora são recusados.
- **Atualizar um app apagava o que alguém tinha alterado no centro de administração.** Nome, descrição, códigos de retorno, requisitos e outros ajustes feitos lá agora ficam, e a saída diz quais.
- **O pacote x64 podia tomar o lugar do app ARM64 de mesmo nome**, e o do computador inteiro, o de cada usuário. Só um app para os mesmos dispositivos e o mesmo tipo de usuário é uma versão anterior.
- *Atualizar todos* só publica no tenant onde o app foi publicado, e uma versão nova que ficou sem publicar é publicada na próxima execução de `--update-packages --publish`.
- Uma queda da rede depois do envio não joga mais o envio fora; o cancelamento remove o app criado; e o resultado diz quando a atribuição falhou ou quando o app atualizado não tem atribuição nenhuma.
- Uma função ativada no PIM depois do login vale a partir do pedido seguinte.

**Correções no aplicativo**

- A linha de comando recusa a opção que não conhece, repetida ou sem efeito (antes a ignorava, e o pacote ia para a pasta padrão), e um comando escrito errado não abre mais a janela.
- Um arquivo de configurações ocupado por outro programa não é mais trocado pelos valores padrão, e um comando que não consegue lê-lo para com o motivo (antes, *Atualizar todos* pela linha de comando olhava a pasta padrão e respondia que não havia nada a atualizar).
- Um pacote que não cabe no disco é recusado antes de copiar qualquer coisa, com o espaço necessário (antes, o disco enchia duas vezes até o erro).
- Um servidor que não responde não congela mais a janela.
- *Excluir* em uma ação pronta recusa unidades, pastas do Windows, perfis e chaves como `HKLM\SOFTWARE`.

**Antes de atualizar:** os projetos da 3.0 e da 3.1 abrem como sempre (esquema 4), e os pacotes já gerados não ficam desatualizados. Um script seu que passava uma opção inexistente agora para com o código `2` e o nome da opção, e um kit com um campo inexistente também; em um pipeline do PowerShell, use `| Out-Host` para esperar o programa. A lista completa está no [CHANGELOG](https://github.com/sesantanajr/J365-IntunePSApp/blob/main/CHANGELOG.md).

---

### English

**3.2.0** is the largest update of the application so far. Half of it is about trust: the order of versions, the names of the applications, the downloads, the publication, the command line and the window were checked one by one, and what used to fail in silence now works or says why. The other half is new reach.

- **Update every package at once:** in *My packages*, **Update all** generates the new version of each package that has one in the database, from the project of the earlier package (messages, actions, branding, switches, detection and uninstall stay) and, if you want, publishes it: the earlier app is updated or superseded **by its ID**, whatever it is called in Intune now. A version that is not like the earlier one is skipped with the reason. On the command line, `--update-packages all` does the same and `--check` only lists what is behind: ready for a scheduled task.
- **Packages that only update:** *Install only where the app already exists* takes a requirement rule with the package. Intune answers *Not applicable* on devices without the application, so the update can be assigned to all of them.
- **A complete assignment:** start, deadline (on the clock of each device or in UTC), assignment filter, and the automatic update of who installed the earlier version from the Company Portal.
- **Time for the installation and free disk space:** up to 1440 minutes for large applications (Intune gives 60) and the megabytes Intune requires before it downloads.
- **Status on the command line:** `--status` shows assignments, supersedence, the count of devices and each failure with what its code means, as JSON.
- **Downloads that go on from where they stopped**, checked by SHA-256 while they arrive.
- **The work of the window is not lost:** after a power cut the open package comes back as it was; Windows warns before a sign-out during a publication, and the computer does not go to sleep by itself in the middle of one.
- **Screen readers and keyboard:** every control has a name (86 of 142 had none), every row of a list is read with what it shows, and notices are read aloud.

**Fixed on the devices**

- **Installed applications reported as not detected (`0x87D1041C`):** a program that registers `1.2.3 (64-bit)` or `5.0 (Build 1234)` never reached the version of its own package. The package, the detection, the publication and the database now share one order of versions.
- **Names that carry the version** (`HeavyLoad V4.0`, `ELAN_7.1`): the next version, or an application that updated itself, was never found.
- **Ready-made actions:** an action no longer replaces the exit code of the installer (the restart it asked for was lost), and `return` in a PowerShell action ends that script only (it used to skip the next actions and the package mark).
- **A busy Windows Installer:** an MSI that waits more than 10 minutes ends with `1618`, and Intune tries again (it was `60001`, a failure). An update that fails after the old version was removed is tried again too.
- **Windows Sandbox test:** a detection rule that already answers "installed" before the installation now fails the test.

**Fixed in the publication**

- **A package of more than 2 GB never reached Intune** (since 2.1.2): the upload stopped after the first block. Packages already generated can be published with this version.
- **Supersede overwrote the app** when there was only one earlier version, in Windows PowerShell 5.1.
- **`--assign-to group` in lower case, `--group` alone or a misspelled target in a kit assigned the application to all users.** Unknown values and fields are now refused.
- **Updating an app wiped what someone had changed in the admin center.** The name, the description, the return codes, the requirements and other settings changed there now stay, and the output says which.
- **The x64 package could take the place of the ARM64 app of the same name**, and the one of the whole computer that of each user. Only an app for the same devices and the same kind of user is an earlier version.
- *Update all* publishes only in the tenant where the app was published, and a new version that was left unpublished is published by the next `--update-packages --publish`.
- A line that falls after the upload no longer throws the upload away; cancelling removes the app that was created; and the result says when the assignment failed or when the updated app has no assignment at all.
- A role activated in PIM after the sign-in counts from the next request.

**Fixed in the application**

- The command line refuses an option it does not know, that is given twice or that has no effect (it used to ignore it, and the package went to the default folder), and a misspelled command no longer opens the window.
- A settings file held by another program is no longer replaced with the default values, and a command that cannot read it stops with the reason (the update of every package, on the command line, looked in the default folder and answered that there was nothing to update).
- A package that does not fit on the disk is refused before anything is copied, with the space it needs (the disk used to fill up twice before the error).
- A server that does not answer no longer freezes the window.
- *Delete* in a ready-made action refuses drives, Windows folders, profiles and keys such as `HKLM\SOFTWARE`.

**Before you update:** projects of 3.0 and 3.1 open as usual (schema 4), and packages already generated are not taken for outdated. A script of yours that passed an option that does not exist now stops with code `2` and the name of the option, and so does a kit with a field that does not exist; in a PowerShell pipeline, use `| Out-Host` to wait for the program. The full list is in the [CHANGELOG](https://github.com/sesantanajr/J365-IntunePSApp/blob/main/CHANGELOG.md).

### Download

- `J365-IntunePSApp-3.2.0-win-x64.zip`: extraia e execute `J365.IntunePSApp.exe` / extract and run the portable application.
- `J365-IntunePSApp-3.2.0-source.zip`: código-fonte / source code.
- `SHA256SUMS.txt`: verificações SHA-256 / SHA-256 checksums.

Já tem o J365 IntunePSApp? Em **Configurações > Geral > Verificar agora** ele baixa e instala esta versão. / Already using it? **Settings > General > Check now** downloads and installs this version.

Baseado no PSAppDeployToolkit. Criado por Sérgio Sant'Ana Junior — Jornada 365.
