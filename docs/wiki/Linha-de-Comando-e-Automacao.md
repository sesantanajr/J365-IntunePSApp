<p align="center">
  <a href="CLI-and-Automation.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 10: Linha de Comando e Automação CI/CD**

# 10. Linha de Comando e Automação CI/CD

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/packages.png" alt="Biblioteca de pacotes e projetos .j365 reutilizáveis" width="100%"></p>

> [!TIP]
> **Inspecione Instaladores em Scripts PowerShell:** Execute `J365.IntunePSApp.exe --analyze <instalador> | ConvertFrom-Json` para obter em JSON os parâmetros silenciosos, escopo MSI, `ProductCode`, processos a fechar e regra de detecção sem abrir interface gráfica.

---

O `J365.IntunePSApp.exe` oferece uma interface completa de linha de comando para scripts, tarefas agendadas e esteiras de CI/CD (GitHub Actions, Azure DevOps, GitLab CI).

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
- `--out "<Pasta>"`
- `--native` (força o empacotador `.intunewin` interno)

### 3. Gerar e Publicar em Lote (`--batch`)
Empacota vários IDs do winget/Store ou um kit `.j365batch.json`, com publicação opcional no Intune:

```powershell
J365.IntunePSApp.exe --batch "7zip.7zip,Google.Chrome,Mozilla.Firefox.ESR" `
  --mode Notify --company "Contoso" --existing KeepNewer --out "C:\Pacotes" `
  --publish --if-exists Supersede --supersedence Update `
  --assign required --assign-to Group --group "00000000-0000-0000-0000-000000000000"
```

Ou a partir de um kit salvo:
```powershell
J365.IntunePSApp.exe --batch "@Kit-Estacao.j365batch.json" --out "C:\Pacotes"
```

### 4. Auditar Scripts PowerShell (`--audit`)
Executa as regras `J365-SEC001` a `J365-SEC007` em um script `.ps1` ou pasta de pacote (ignorando o módulo assinado do próprio PSAppDeployToolkit):

```powershell
J365.IntunePSApp.exe --audit "C:\Pacotes\Contoso_App_1.0" --out "C:\Temp\auditoria.json"
```
Retorna código `1` se encontrar qualquer regra de severidade `Error`. Use `--user` para pacotes no contexto do usuário.

Para usar como barreira de pull request no CI, termine a linha com `| Out-Host`: o PowerShell não espera um programa que tem janela e, sem o pipe, a etapa passaria antes de a auditoria terminar.

```powershell
J365.IntunePSApp.exe --audit "C:\Pacotes" --out "auditoria.json" | Out-Host
exit $LASTEXITCODE
```

### 5. Pesquisar no Catálogo (`--catalog-search`)
```powershell
J365.IntunePSApp.exe --catalog-search "PostgreSQL" --out "C:\Temp\busca.json"
```

### 6. Testar no Windows Sandbox (`--sandbox`)
```powershell
J365.IntunePSApp.exe --sandbox "C:\Pacotes\7-Zip_26.00"
```

### 7. Manutenção e Instalação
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
