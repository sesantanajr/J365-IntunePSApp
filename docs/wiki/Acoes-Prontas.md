<p align="center">
  <a href="Ready-Made-Actions.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 6: 23 Ações Prontas e Auditoria de Scripts**

# 6. 23 Ações Prontas e Auditoria de Scripts

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/actions.png" alt="Etapa 4 — 23 ações prontas do PSAppDeployToolkit 4 e arquivos extras" width="100%"></p>

> [!NOTE]
> **Registro de Usuário em Pacotes SYSTEM:** Use a ação **Definir registro para todos os usuários (HKCU)** (`SetUserRegistry`) em vez de gravar direto em `HKCU:` — ela utiliza o `Invoke-ADTAllUsersRegistryAction` do PSADT 4 para aplicar em sessões ativas, perfis descarregados (`NTUSER.DAT`) e no perfil padrão.

---

A etapa 4 do editor oferece **23 ações prontas** (`ActionCatalog.cs`) que geram código nativo do **PSAppDeployToolkit v4** e PowerShell 5.1 sem precisar programar, distribuídas em quatro fases:

- **`PreInstall`** — antes da remoção de versões antigas e antes do instalador principal
- **`PostInstall`** — depois do instalador principal (e antes de gravar a marca do pacote; também executa quando uma versão mais nova é mantida)
- **`PreUninstall`** — antes de desinstalar
- **`PostUninstall`** — depois de desinstalar e remover a marca

Toda ação possui a opção **Continuar em caso de erro**, que envolve os comandos em `try / catch`, registra aviso no log (`Severity 2`) e restaura `$adtSession.GetExitCode()` para não reprovar a implantação no Intune.

## O que as Ações Garantem Desde a 3.2.0

- **A resposta do instalador fica.** Uma ação que inicia um programa (importar um `.reg`, uma dependência, uma desinstalação) não troca mais o código de saída do instalador; só uma ação que precisa ela mesma de um reinício diz isso ([capítulo 4](Motor-de-Instalacao-e-Desinstalacao.md)).
- **`return` termina só aquele script.** Em uma ação *Script PowerShell*, ele pulava as ações seguintes e a marca do pacote. `exit` continua encerrando o pacote inteiro, e a revisão avisa.
- **Nada que é de todos pode ser apagado.** Uma ação *Apagar arquivo*, *Apagar pasta* ou *Remover chave ou valor do registro* que aponte para uma unidade, o Windows, o Program Files, um perfil de usuário ou uma chave como `HKLM:\SOFTWARE` é recusada antes de gerar, porque rodaria em todos os dispositivos.
- **Os números são conferidos antes de chegar a um dispositivo:** inteiros ou hexadecimais (`0x10`), até `4294967295` em `DWord` e `18446744073709551615` em `QWord`.
- **`[ ]` no nome é texto:** `App [x64]` é copiado, extraído e apagado como está escrito.
- **Variáveis dentro de um valor de ambiente** (`%ProgramFiles%\App`) são gravadas com o tipo que o Windows expande.
- **Um arquivo `.reg` com `HKEY_CURRENT_USER`** em um pacote que instala como `SYSTEM` é apontado na revisão: ele gravaria no registro da conta `SYSTEM`.

---

## Catálogo Completo das 23 Ações

### Aplicativos
| Ação | Código | O que faz |
| --- | --- | --- |
| **Instalar uma dependência** | `InstallDependency` | Executa um `.msi` (`Start-ADTMsiProcess`) ou `.exe` (`Start-ADTProcess -WaitForMsiExec`) de `SupportFiles\` com códigos de sucesso configuráveis (`0, 1638, 3010, 1641`). |
| **Desinstalar outro aplicativo** | `UninstallApp` | Remove um produto antigo/concorrente pelo nome com curinga (MSI + EXE com `-WaitForChildProcesses`). |
| **Remover aplicativo AppX / Store** | `RemoveAppxPackage` | Remove pacotes AppX/MSIX para `-AllUsers` e da imagem provisionada (`AppxProvisionedPackage -Online`). |

### Arquivos e Pastas
| Ação | Código | O que faz |
| --- | --- | --- |
| **Copiar arquivo ou pasta** | `CopyFile` | Copia de `SupportFiles\` criando automaticamente a pasta pai mesmo quando o destino é o caminho de um arquivo específico. |
| **Extrair arquivo `.zip`** | `ExtractArchive` | Extrai um `.zip` de `SupportFiles\` para a pasta de destino (`Expand-Archive -Force`). |
| **Copiar para cada perfil de usuário** | `CopyToUserProfiles` | Usa `Copy-ADTFileToUserProfiles` para copiar arquivos em `AppData\Roaming`, `AppData\Local`, `Desktop`, `Documents`, `StartMenu` ou raiz de todos os perfis. |
| **Apagar arquivo** | `DeleteFile` | Remove arquivo via `Remove-ADTFile` (usando `-LiteralPath` quando não há curingas, suportando colchetes `[x64]`). |
| **Apagar pasta** | `DeleteFolder` | Apaga pasta recursivamente via `Remove-ADTFolder -LiteralPath`. |

### Registro
| Ação | Código | O que faz |
| --- | --- | --- |
| **Definir valor no registro** | `SetRegistry` | Grava `DWord`, `QWord`, `String`, `ExpandString` ou `MultiString` via `Set-ADTRegistryKey`. |
| **Definir registro para todos os usuários (`HKCU`)** | `SetUserRegistry` | Usa `Invoke-ADTAllUsersRegistryAction` para gravar em sessões abertas, perfis descarregados (`NTUSER.DAT`) e no perfil `Default User` (novos logins)! |
| **Remover chave ou valor** | `RemoveRegistry` | Exclui um valor ou a chave inteira recursivamente. |
| **Importar arquivo `.reg`** | `ImportRegFile` | Importa um `.reg` de `SupportFiles\` via `System32\reg.exe import`. |

### Atalhos
| Ação | Código | O que faz |
| --- | --- | --- |
| **Remover atalho da área de trabalho** | `RemoveDesktopShortcut` | Apaga `.lnk` da Área de Trabalho Pública (`Sistema`) ou do usuário (`Usuário`). |
| **Remover atalho do Menu Iniciar** | `RemoveStartMenuShortcut` | Pesquisa subpastas do Menu Iniciar e remove o `.lnk` correspondente. |
| **Criar atalho** | `CreateShortcut` | Cria atalho via `New-ADTShortcut` na Área de Trabalho ou Menu Iniciar com argumentos e ícone. |

### Sistema e Segurança
| Ação | Código | O que faz |
| --- | --- | --- |
| **Encerrar processo** | `StopProcess` | Encerra processos em segundo plano (`Stop-Process -Force`). |
| **Parar serviço do Windows** | `StopService` | Para um serviço e opcionalmente muda a inicialização para `Disabled` ou `Manual`. |
| **Iniciar serviço do Windows** | `StartService` | Define inicialização (`Automatic` ou `Manual`) e inicia o serviço. |
| **Desativar tarefa agendada** | `DisableScheduledTask` | Desativa tarefas agendadas (aceita curingas como `AdobeAcrobatUpdate*`). |
| **Definir variável de ambiente** | `SetEnvironment` | Cria variáveis de ambiente; para listas como `PATH`, acrescenta entradas `REG_EXPAND_SZ` sem destruir `%SystemRoot%` e atualiza o Explorer (`Update-ADTDesktop`). |
| **Adicionar regra de firewall** | `AddFirewallRule` | Cria/substitui regra no Windows Defender Firewall (`Inbound` `-LocalPort` ou `Outbound` `-RemotePort`, validando portas `1..65535` com `TCP`/`UDP`). |
| **Remover regra de firewall** | `RemoveFirewallRule` | Remove regras pelo `DisplayName` exato (sem efeitos colaterais de curingas). |
| **Instalar certificado (`.cer`)** | `InstallCertificate` | Importa certificado público de `SupportFiles\` em `TrustedPublisher`, `Root` ou `My` (`LocalMachine`). |
| **Instalar fonte do sistema (`.ttf`/`.otf`)** | `InstallFont` | Instala fonte para todos os usuários (usando sufixo SHA-256 se o arquivo anterior estiver em uso, sem falhar). |

### Execução e Usuário
| Ação | Código | O que faz |
| --- | --- | --- |
| **Executar programa** | `RunProgram` | Executa binário do computador ou de `SupportFiles\` via `Start-ADTProcess`. |
| **Script PowerShell** | `RunPowerShell` | Insere código PowerShell preservando colunas (inclusive here-strings `@' ... '@`), com acesso total ao `$adtSession`. |
| **Mostrar mensagem** | `ShowMessage` | Exibe `Show-ADTInstallationPrompt` (`-NoWait` ou `-NoExitOnTimeout`). |
| **Aguardar** | `Wait` | Pausa de `1` a `3600` segundos via `Start-Sleep`. |

---

## Verificação de Scripts (`SecurityAuditor`: `J365-SEC001` a `SEC007`)

O botão **Verificar script** (ou `J365.IntunePSApp.exe --audit`) analisa seus scripts contra padrões bloqueados por antivírus (AMSI) ou que falham sob `SYSTEM`:
- **`J365-SEC001`:** uso de `Invoke-Expression` (`iex`)
- **`J365-SEC002`:** uso de `-EncodedCommand` em Base64
- **`J365-SEC003`:** alteração no Microsoft Defender ou App Control
- **`J365-SEC004`:** download e execução de código remoto durante a instalação
- **`J365-SEC005`:** senha em texto claro (`ConvertTo-SecureString -AsPlainText`)
- **`J365-SEC006`:** escrita em `HKCU` sob `SYSTEM` fora de `Invoke-ADTAllUsersRegistryAction` / `-SID`
- **`J365-SEC007`:** pausa improvisada com `cmd /c ping -n`

Desde a 3.2.0 a verificação lê o código e não os comentários, como o PowerShell faz: uma ajuda que diz *"substitui o Invoke-Expression"* não é um achado. Um `#` dentro de um texto ou no meio de uma palavra não inicia um comentário, um comentário que ninguém fechou não esconde nada, e os números de linha continuam sendo os do arquivo.

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 5. Regras de Detecção e Marca do Pacote](Regras-de-Deteccao-e-Marca-do-Pacote.md) | [Início da Wiki](Inicio-PT.md) | [7. Empacotamento em Lote e Kits Reutilizáveis →](Empacotamento-em-Lote-e-Kits.md) |
