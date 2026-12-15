<p align="center">
  <a href="Detection-Rules-and-Package-Mark.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 5: Regras de Detecção e Marca do Pacote**

# 5. Regras de Detecção e Marca do Pacote

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/detection.png" alt="Etapa 6 — Regras de detecção, botão Procurar e teste local" width="100%"></p>

> [!TIP]
> **Teste Antes de Gerar:** Use o botão **Testar neste computador** na etapa 6 (e o botão **Procurar...**, que generaliza automaticamente `C:\Program Files\...` para `%ProgramFiles%\...`) para validar sua regra na hora.

---

No Microsoft Intune, toda a decisão de instalar, validar o sucesso pós-instalação ou desinstalar um aplicativo Win32 depende da regra de detecção. O J365 IntunePSApp gera **scripts PowerShell 5.1 100% ASCII puros** (`Detection_<App>.ps1`), garantindo que caracteres acentuados (`ã`, `ç`, `é`) funcionem em qualquer página de código ANSI do Windows.

---

## Quatro Métodos de Detecção

| Método | Código | O que verifica | Quando usar |
| --- | --- | --- | --- |
| **Programa instalado, pelo nome** | `Registry` | Pesquisa as chaves `Uninstall` em `HKLM` 64 bits, `WOW6432Node` 32 bits e `HKCU` usando curinga no `DisplayName` (ignorando `SystemComponent = 1`). | A maioria dos aplicativos MSI e EXE cujo `ProductCode` muda a cada versão. |
| **Composta: Nome E Arquivo** | `RegistryAndFile` | Exige **simultaneamente** a entrada no registro (e sua versão) **e** o executável real no disco (`Test-Path -PathType Leaf`). | Padrão ouro corporativo — evita falsos positivos causados por chaves órfãs deixadas no registro. |
| **Código do produto / chave** | `ProductCode` | Busca direta $O(1)$ na subchave `Uninstall\<ChaveOuGuid>` nas visões 64 bits, 32 bits e `HKCU`. | MSIs ocultos (`ARPSYSTEMCOMPONENT=1`) ou builds MSI fixos. |
| **Arquivo no disco** | `File` | Verifica a existência do arquivo e compara `FileVersionInfo` (`FileMajorPart..FilePrivatePart`, `FileVersion` e `ProductVersion`). | Navegadores auto-atualizáveis (`Google Chrome`) ou utilitários sem registro ARP. |

> **Caminhos com acentos em ASCII puro:** Caracteres não-ASCII são convertidos automaticamente em expressões `[char]0xXXXX` (ex.: `('%ProgramFiles%\Sped Cont' + [char]0x00E1 + 'bil\sped.exe')`), mantendo correspondência exata sem depender de BOM UTF-8.

---

## Resgate Automático de `DisplayVersion` Vazio (Novidade na 3.0.10)

Alguns instaladores criam a chave em `Uninstall` com `DisplayName` e `DisplayIcon`, mas deixam **`DisplayVersion` em branco**. Antes, exigir versão mínima fazia a detecção reprovar com `0x87D1041C`.

Na **3.0.10**, os métodos `Registry`, `ProductCode` e `RegistryAndFile` resgatam automaticamente a versão quando `DisplayVersion` está vazio:
1. Na detecção composta (`RegistryAndFile`), lê a versão PE do próprio `$FilePath`.
2. Em seguida, `Get-J365IconVersion` extrai o executável apontado em `DisplayIcon` (ignorando desinstaladores) e lê sua versão real no disco!

---

## Detecção por Código de Produto que Aceita Versão Mais Nova (Novidade na 3.1.0)

Um major upgrade de MSI troca o `ProductCode`. Com *Manter versão mais nova* ativo, um dispositivo que já tem a versão 5 fica com ela, e uma detecção que procura o código de produto da versão 4 responderia "não instalado" para sempre: o Intune tentaria instalar de novo a cada ciclo.

Quando o MSI declara um **major upgrade** (as versões se substituem) e o projeto conhece o `UpgradeCode`, o script de detecção por `ProductCode` ganha o `Find-FamilyApplication` (MSIs que compartilham o código de upgrade para conviver lado a lado não são versões um do outro, então ficam com a detecção simples): se o código de produto exato não está instalado, ele lê os produtos que o Windows Installer registrou sob o código de upgrade e aceita um **cuja versão seja pelo menos a versão do pacote**. Um membro mais antigo da família nunca é aceito (o pacote ainda precisa instalar), e a marca do pacote continua sendo conferida quando exigida. O aviso de validação sobre *Manter versão mais nova* com detecção por código de produto deixa de aparecer para esses pacotes; o `--analyze` informa como `detectsUpgradeFamily`.

---

## Comparação Unificada de Versões (`VersionUtil` e `Test-VersionOk`)

O C# (`VersionUtil.Compare`, `CatalogBuilder`) e o PowerShell (`Test-VersionOk`, `Test-J365NewerVersion`, `Get-VersionKey` no `Publish-ToIntune.ps1`) aplicam exatamente as mesmas regras:

- **Versões Win32 com vírgula:** `"2, 5, 1, 0"` vira `"2.5.1.0"` (`== 2.5.1`).
- **Metadados SemVer (`+build`):** `"1.2.3+20261206"` descarta `+20261206` -> `"1.2.3"` (igual a `"1.2.3"`, nunca tratado por engano como pré-lançamento anterior a `"1.2.3"`).
- **Atualizações com sublinhado:** `"21.0.5_11"` vira `"21.0.5.11"` (`> "21.0.5_9"`).
- **Pré-lançamentos naturais:** sufixos pré-lançamento vêm antes da versão final (`"1.0-rc2" < "1.0"`), com ordenação numérica natural (`"1.0-rc10" > "1.0-rc2"`).

---

## Marca do Pacote J365 e `ReinstallRound`

Com **Exigir a marca deste pacote** (recomendado, ligado por padrão):

1. Ao concluir `Install-ADTDeployment` (depois do instalador **e** de todas as ações `PostInstall`), o script grava:
   - `HKLM:\SOFTWARE\J365\IntunePSApp\Apps\<AppId>` (pacotes `Sistema`, 64 bits)
   - `HKCU:\Software\J365\IntunePSApp\Apps\<AppId>` (pacotes `Usuário`)
2. **Por que usar:** Onde o aplicativo foi instalado manualmente ou por outra ferramenta (sem suas ações/políticas), não há marca: o Intune considera *não instalado*, executa o pacote, limpa a cópia antiga conforme a etapa 5 e grava a marca.
3. **Reinstalação forçada (`ReinstallRound`):** Ligar *Reinstalar também onde o app já está instalado* (etapa 5) grava o identificador da rodada (`ReinstallRound`) na marca e no script de detecção, fazendo o Intune reinstalar o pacote uma única vez em todos os dispositivos atribuídos.

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 4. Motor de Instalação e Desinstalação](Motor-de-Instalacao-e-Desinstalacao.md) | [Início da Wiki](Inicio-PT.md) | [6. 23 Ações Prontas e Auditoria de Scripts →](Acoes-Prontas.md) |
