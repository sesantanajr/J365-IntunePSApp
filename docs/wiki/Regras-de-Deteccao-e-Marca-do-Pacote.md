<p align="center">
  <a href="Detection-Rules-and-Package-Mark.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 5: Regras de Detecção e Marca do Pacote**

# 5. Regras de Detecção e Marca do Pacote

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/detection.png" alt="Etapa 6 — Regras de detecção, botão Procurar e teste local" width="100%"></p>

> [!TIP]
> **Teste Antes de Gerar:** Use o botão **Testar neste computador** na etapa 6 (e o botão **Procurar...**, que generaliza automaticamente `C:\Program Files\...` para `%ProgramFiles%\...`) para validar sua regra na hora.

---

No Microsoft Intune, toda a decisão de instalar, validar o sucesso pós-instalação ou desinstalar um aplicativo Win32 depende da regra de detecção. O J365 IntunePSApp gera **scripts PowerShell 5.1 100% ASCII puros** (`Detection_<App>_<Versão>.ps1`), garantindo que caracteres acentuados (`ã`, `ç`, `é`) funcionem em qualquer página de código ANSI do Windows.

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

## Instalar Só Onde o App Já Existe (Novidade na 3.2.0)

Muitas vezes uma atualização é para todo dispositivo que *já tem* o aplicativo, e ninguém mantém um grupo com eles. Com **Instalar só onde o app já existe (apenas atualizar)** na etapa 5 (ou `--update-only`), o pacote leva uma **regra de requisito**: o `Requirement_<App>_<Versão>.ps1` escreve `Installed` onde qualquer versão do aplicativo é encontrada, e o Intune instala só ali. Os outros dispositivos mostram *Não aplicável*; assim, a atualização pode ser atribuída a todos eles.

O aplicativo é encontrado pelo que o pacote já sabe, seja qual for a versão instalada:

- os nomes da remoção e da detecção, nas visões de 64 e 32 bits do computador; um pacote `Usuário` olha só o que está instalado para o usuário dele, porque não mexe em uma cópia do computador;
- o código do produto MSI, e a família de upgrade quando o MSI declara um major upgrade;
- o arquivo de uma detecção por arquivo;
- as cópias instaladas para os usuários conectados, quando o pacote as remove;
- a anotação de uma atualização que começou e não terminou. A versão antiga é removida antes de a nova ser instalada: quando essa instalação falha, o dispositivo fica sem o aplicativo e, sem a anotação (`SOFTWARE\J365\IntunePSApp\PendingUpdates`, um valor por aplicativo), mostraria *Não aplicável* dali em diante. Com ela, o Intune tenta de novo.

A publicação envia a regra. Para incluí-la à mão no centro de administração: **Requisitos › Configurar regras de requisito adicionais › Script**:

| Campo | Valor |
| --- | --- |
| Arquivo de script | `Requirement_<App>_<Versão>.ps1` |
| Executar como processo de 32 bits | Não |
| Usar as credenciais do usuário conectado | Sim em um pacote `Usuário`, Não em um pacote `Sistema` |
| Tipo de dados de saída · Operador · Valor | Cadeia de caracteres · É igual a · `Installed` |

- Uma atualização do app substitui só a regra que veio de um pacote anterior; as regras criadas no centro de administração ficam. Um pacote sem a opção retira a própria regra e avisa.
- A opção é recusada quando nada distingue as versões instaladas e, em um lote, quando o nome também corresponde a outros aplicativos. Aplicativos da Microsoft Store não têm essa regra no Intune: ficam de fora, com o motivo.

---

## Uma Só Ordem de Versões (Reescrita na 3.2.0)

Até a 3.1, qualquer texto depois dos números tornava a versão *mais antiga*; por isso, um aplicativo que registra `1.2.3 (64-bit)` nunca alcançava a versão do próprio pacote: o Intune mostrava `0x87D1041C` a cada verificação, com o aplicativo instalado. O aplicativo, o pacote, a detecção, o `Publish-ToIntune.ps1` e o gerador do banco de dados agora seguem uma regra só (`VersionUtil.Key`): **os números decidem primeiro, e só depois o que vem em seguida.**

| O que vem depois dos números | Significado | Exemplos |
| --- | --- | --- |
| Uma arquitetura ou edição | Nada: a mesma versão | `1.2.3 (64-bit)` = `1.2.3 x64` = `1.2.3`; `9.8.3 (Standard Edition)` = `9.8.3` |
| Uma prévia | Antes da versão final | `1.0-alpha` < `1.0-beta` < `1.0-rc2` < `1.0-rc10` < `1.0` |
| Um service pack, uma letra de correção ou um build | Depois da versão final | `1.1.1` < `1.1.1a` < `1.1.1w` |

- **Como os números se juntam:** `2, 5, 1, 0` é `2.5.1.0`, que é `2.5.1`; `21.0.5_11` é `21.0.5.11`; `2026-12-23` é `2026.12.23`. Os metadados de build do SemVer (`1.2.3+20261206`) não dizem nada.
- **O que está instalado no dispositivo** tem uma tolerância a mais: os mesmos números com uma correção ou um build citado **só de um lado** são a mesma versão, porque muitos aplicativos registram `5.0 (Build 1234)` para a versão `5.0`, e outros só `2.0.1` para a versão `2.0.1-1`.
- Uma versão sem número (`latest`) não diz nada sobre o que está instalado.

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
