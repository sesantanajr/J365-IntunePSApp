<p align="center">
  <a href="CLI-and-Automation.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 10: Linha de Comando e Automação CI/CD**

# 10. Linha de Comando e Automação CI/CD

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/packages.png" alt="Biblioteca de pacotes e projetos reutilizáveis" width="100%"></p>

> [!TIP]
> **Inspecione Instaladores em Scripts PowerShell:** Execute `J365.IntunePSApp.exe --analyze <instalador> | ConvertFrom-Json` para obter em JSON os parâmetros silenciosos, escopo MSI, `ProductCode`, processos a fechar e regra de detecção sem abrir interface gráfica.

---

O `J365.IntunePSApp.exe` oferece uma interface completa de linha de comando para scripts, tarefas agendadas e esteiras de CI/CD (GitHub Actions, Azure DevOps, GitLab CI).

## Duas Regras Antes de Tudo

1. **Termine a linha com `| Out-Host`.** O PowerShell não espera um programa que tem janela. O pipe o faz esperar, e só então o `$LASTEXITCODE` é o do aplicativo:

   ```powershell
   J365.IntunePSApp.exe --audit "C:\Pacotes" | Out-Host
   if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
   ```
2. **Uma opção que não existe para o comando** *(3.2.0)*. Uma opção desconhecida, uma que o comando não usa ou uma sem o valor dela termina com o código de saída `2`, e a mensagem sugere a correta. Antes ela era ignorada, e um `--assign-to` com erro de digitação podia chegar a todos.

Os nomes de documentos anteriores são aceitos: `--output` (agora `--out`), `--reinstall-mark` (`--reinstall`) e `--remove-previous any|older|none` (`--existing RemoveAll|KeepNewer|InstallOver`).

---

## Referência dos Comandos

### 1. Inspecionar um Instalador (`--analyze`) — *Novo na 3.0.10*
Analisa um instalador `.msi` ou `.exe`, aplica as regras do catálogo/curadoria, valida o pacote e devolve um relatório completo em JSON:

```powershell
J365.IntunePSApp.exe --analyze "C:\Instaladores\postgresql-17.2-windows-x64.exe" --out "C:\Temp\analise.json"
```

Devolve em JSON: `sha256`, `type`, `technology`, `architecture`, `signedBy`, `appName`, `appVersion`, `productCode`, `catalogMatch`, `installBehavior`, `installArgs`, `installCommand`, `uninstallCommand`, `uninstallPattern`, `uninstallExeArgs`, `processesToClose`, `detectionMethod`, `detectionFilePath`, `packageMark`, `notes`, `warnings` e `errors`. Desde a **3.1.0** retorna também `technologyConfidence`, `technologyEvidence`, `engineVersion`, `msiMajorUpgrade`, `companionFiles`, `launchConditions`, `perUserCopies`, `removesUpgradeFamily`, `detectsUpgradeFamily` e `setupLog` (se a instalação pede ao instalador um log próprio). Código de saída: `0` válido, `1` com erros de validação, `2` caminho inválido.

### 2. Gerar um Pacote Único (`--build`)
Gera um pacote a partir de um `project.json` ou diretamente de um `.msi`/`.exe`, sem abrir a interface gráfica:

```powershell
J365.IntunePSApp.exe --build "C:\Instaladores\7z2600-x64.msi" --mode Silent --company "Contoso" --existing KeepNewer --out "C:\Pacotes"
```

Opções:
- `--mode Silent|Notify`
- `--company "<Nome>"`
- `--existing RemoveAll|KeepNewer|InstallOver`
- `--peruser Ignore|ActiveUser|AllUsers` (*3.1.0*: o que um pacote `SYSTEM` faz com as cópias instaladas só para um usuário; padrão `ActiveUser`. Também aceito no `--batch` e como `"PerUserCopies"` em um kit `.j365batch.json`)
- `--reinstall` (inicia nova rodada `ReinstallRound`)
- `--update-only` (*3.2.0*: instala só onde o aplicativo já existe; veja o [capítulo 5](Regras-de-Deteccao-e-Marca-do-Pacote.md))
- `--install-time <minutos>` (*3.2.0*: tempo que o Intune dá à instalação, 60 por padrão e até 1440)
- `--disk-space <MB>` (*3.2.0*: espaço livre em disco que o dispositivo precisa ter para receber o aplicativo)
- `--out "<Pasta>"`
- `--native` (força o empacotador `.intunewin` interno)

### 3. Gerar e Publicar em Lote (`--batch`)
Empacota vários IDs do winget/Store ou um kit `.j365batch.json`, com publicação opcional no Intune:

```powershell
J365.IntunePSApp.exe --batch "7zip.7zip,Google.Chrome,Mozilla.Firefox.ESR" `
  --mode Notify --company "Contoso" --existing KeepNewer --out "C:\Pacotes" `
  --publish --if-exists Supersede --supersedence Update `
  --assign required --group "00000000-0000-0000-0000-000000000000" | Out-Host
```

Ou a partir de um kit salvo:
```powershell
J365.IntunePSApp.exe --batch "@Kit-Estacao.j365batch.json" --out "C:\Pacotes" | Out-Host
```

Aceita as opções de um pacote (acima) e, com `--publish`, as da publicação:

| Opção | Valores |
| --- | --- |
| `--if-exists` | `Update` (padrão), `Supersede`, `CreateNew` ou `Fail` |
| `--supersedence` | `Update` (padrão) ou `Replace` |
| `--assign` | `none` (padrão), `available`, `required` ou `uninstall` |
| `--assign-to` | `AllUsers`, `AllDevices` ou `Group` |
| `--group` | ID do objeto do grupo; já significa `--assign-to Group` |
| `--exclude-group` *(3.2.0)* | ID do objeto do grupo que fica de fora |
| `--available-time`, `--deadline` *(3.2.0)* | `"yyyy-MM-dd HH:mm"`, no relógio de cada dispositivo |
| `--utc` *(3.2.0)* | Os dois horários são UTC |
| `--filter`, `--filter-mode` *(3.2.0)* | ID de um filtro de atribuição; `include` (padrão) ou `exclude` |
| `--auto-update` *(3.2.0)* | Com `available` e `Supersede`: atualiza sozinho quem instalou a versão anterior pelo Portal da Empresa |

Códigos de saída: `0` todos os pacotes foram gerados (e publicados), `1` algum não foi (a linha dele diz o motivo), `2` chamada incorreta.

### 4. Atualizar os Pacotes já Feitos (`--update-packages`) — *Novo na 3.2.0*
Gera a versão nova dos pacotes da pasta de saída que têm uma no banco de dados, cada um com as próprias personalizações ([capítulo 7](Empacotamento-em-Lote-e-Kits.md)). Aceita `all` ou os IDs do winget, `--out`, `--native` e as opções de publicação acima:

```powershell
J365.IntunePSApp.exe --update-packages "7zip.7zip,Google.Chrome" --out "C:\Pacotes" --publish --if-exists Update | Out-Host
```

Códigos de saída: `0` não sobrou nada para atualizar, `1` um pacote foi pulado ou falhou, `2` chamada incorreta. Com `--check` ele só lista o que está para trás, em JSON (`Id`, `Name`, `Version`, `LatestVersion`, `Architecture`, `Folder`, `Published`), e termina com `10` quando há algum. Um script para uma tarefa agendada semanal, com o usuário cuja conta do Windows tem a conexão com o Intune:

```powershell
$app = 'C:\J365\J365.IntunePSApp.exe'
& $app --update-catalog | Out-Host
& $app --update-packages all --publish --if-exists Update | Out-Host
exit $LASTEXITCODE
```

### 5. Acompanhar um App Publicado (`--status`) — *Novo na 3.2.0*
O que o Intune diz sobre um app, em JSON: atribuições, substituição, contagem de dispositivos e cada falha com o que o código dela significa. Aceita a pasta de um pacote, um `project.json` ou o ID do app no Intune:

```powershell
J365.IntunePSApp.exe --status "C:\Pacotes\7-Zip_26.00" --out "C:\Temp\status.json" | Out-Host
```

Códigos de saída: `0` lido, `1` não pôde ser lido, `2` uso incorreto, um pacote nunca publicado ou um computador sem conexão com o Intune.

### 6. Auditar Scripts PowerShell (`--audit`)
Executa as regras `J365-SEC001` a `J365-SEC007` em um script `.ps1` ou pasta de pacote (ignorando o módulo assinado do próprio PSAppDeployToolkit):

```powershell
J365.IntunePSApp.exe --audit "C:\Pacotes\Contoso_App_1.0" --out "C:\Temp\auditoria.json"
```
Retorna código `1` se encontrar qualquer regra de severidade `Error`. Use `--user` para pacotes no contexto do usuário.

Como barreira de pull request no CI, é o `| Out-Host` que faz a etapa esperar: sem ele, a etapa passaria antes de a auditoria terminar.

```powershell
J365.IntunePSApp.exe --audit "C:\Pacotes" --out "auditoria.json" | Out-Host
exit $LASTEXITCODE
```

### 7. Pesquisar no Catálogo (`--catalog-search`)
```powershell
J365.IntunePSApp.exe --catalog-search "PostgreSQL" --out "C:\Temp\busca.json"
```

### 8. Testar no Windows Sandbox (`--sandbox`)
```powershell
J365.IntunePSApp.exe --sandbox "C:\Pacotes\7-Zip_26.00"
```
Códigos de saída: `0` iniciado, `2` pasta inválida, `3` Sandbox indisponível ou desativado, `4` já existe um Sandbox aberto.

### 9. Manutenção e Instalação
```powershell
J365.IntunePSApp.exe --setup                         # Baixa e verifica banco, PSADT v4 e IntuneWinAppUtil
J365.IntunePSApp.exe --update-catalog --force        # Atualiza o catalog.json.gz imediatamente
J365.IntunePSApp.exe --update --check                # Código 0 se atual, 10 se houver nova versão
J365.IntunePSApp.exe --update                        # Atualiza o executável no lugar
J365.IntunePSApp.exe --install --quiet               # Instala silenciosamente para o usuário atual
J365.IntunePSApp.exe --uninstall --purge --quiet     # Remove instalação e dados silenciosamente
```

Opções globais: `--lang en|pt-BR`, `--version`, `--help`.

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 9. Assinatura de Scripts e App Control](Assinatura-de-Scripts-e-App-Control.md) | [Início da Wiki](Inicio-PT.md) | [11. Arquitetura e Modelo de Segurança →](Arquitetura-e-Seguranca.md) |
