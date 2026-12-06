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
