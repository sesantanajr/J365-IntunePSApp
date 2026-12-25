<p align="center">
  <a href="Batch-Packaging-and-Kits.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 7: Empacotamento em Lote e Kits Reutilizáveis**

# 7. Empacotamento em Lote e Kits Reutilizáveis

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/batch.png" alt="Empacotamento e deploy em lote de múltiplos aplicativos" width="100%"></p>

> [!TIP]
> **Versione o Catálogo Padrão da Empresa:** Salve sua seleção e políticas compartilhadas em um arquivo `.j365batch.json` para que sua equipe ou pipeline CI regere versões novas a qualquer momento com `J365.IntunePSApp.exe --batch @kit.j365batch.json`.

---

Ao padronizar um novo tenant ou atualizar os aplicativos base das estações de trabalho, o **Gerar em Lote** constrói — e opcionalmente publica no Intune — dezenas de aplicativos de uma só vez.

## Como Funciona o Lote

1. Em **Catálogo de apps**, marque vários aplicativos (você pode misturar pacotes Win32 do winget e aplicativos da Microsoft Store) e clique em **Gerar em lote**.
2. Defina as configurações compartilhadas:
   - **Tipo de instalação:** *Com notificação* (`Notify`) ou *Silenciosa* (`Silent`)
   - **Versões já instaladas:** *Remover qualquer versão* (`RemoveAll`), *Manter versão mais nova* (`KeepNewer`) ou *Instalar por cima* (`InstallOver`) — componentes compartilhados marcados com `neverRemove` (`Edge`, `WebView2`, `VC++`, `.NET`) nunca são removidos!
   - **Reinstalar também onde o app já está instalado:** grava uma nova rodada `ReinstallRound` em cada pacote.
   - **Instalar só onde o app já existe (apenas atualizar)** *(3.2.0)*: cada pacote leva a regra de requisito do [capítulo 5](Regras-de-Deteccao-e-Marca-do-Pacote.md). Um nome que também corresponde a outros aplicativos, e qualquer app da Microsoft Store, fica de fora com o motivo.
   - **Publicar cada pacote no Intune assim que for gerado:** suporta *Atualizar*, *Substituir (Supersede)* (`Update` ou `Replace`), *Criar outro* ou *Pular*, além de atribuições (`available`, `required`, `uninstall`), grupo de exclusão e, desde a 3.2.0, início, prazo, filtro de atribuição e a atualização automática do [capítulo 8](Publicacao-no-Intune-e-Substituicao.md).
3. **Pré-download N+1 em segundo plano:** enquanto o pacote atual está gerando o `.intunewin`, o instalador do próximo aplicativo já é baixado e conferido pelo SHA-256 paralelamente.
4. **Política Zero Palpites:** se um `.exe` não tiver parâmetros silenciosos conhecidos no banco ou se o nome com curinga esbarrar em outro produto, o lote o marca como **Pulado** explicando o motivo e oferece o botão **Abrir no editor**. O mesmo acontece com um app da Store quando uma escolha do lote não existe para ele no Intune (horário de início, *apenas atualizar*): ele nunca é enviado a todos no lugar disso.

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/batch-assignment.png" alt="Opções do lote: publicação, atribuição, início, prazo e filtro" width="100%"></p>

## Atualizar Todos os Pacotes de Uma Vez (Novidade na 3.2.0)

**Meus pacotes › Atualizar todos** gera a versão nova de cada pacote da lista que tem uma no banco de dados. Não é um lote com escolhas padrão: cada pacote novo parte do projeto do anterior.

| O quê | No pacote novo |
| --- | --- |
| Mensagens, ações, arquivos extras, visual, parâmetros silenciosos, método de detecção, desinstalação, requisitos | Como você deixou |
| Instalador, versão, código do produto | Os da versão nova, do link oficial e conferidos pelo SHA-256 |
| Arquitetura, formato (MSI ou EXE) e usuário (computador ou um usuário) | Os mesmos de antes: o instalador é escolhido para combinar |
| Um padrão de nome que carregava a versão antiga (`Java 8 Update 513*`) | Corrigido, para que a versão nova seja encontrada |

O pacote anterior continua na pasta. Uma versão nova **diferente da anterior** é pulada com o motivo e abre no editor, onde você decide: ela vem em outro formato, só para outro tipo de usuário, ou com um nome no Windows que a detecção do pacote nunca encontraria. Quando o banco de dados sugere parâmetros silenciosos que o pacote não tem, o pacote mantém os dele e avisa.

**Com a publicação ligada**, o app que o pacote anterior virou é atualizado ou substituído **pelo ID**, seja qual for o nome dele no Intune agora; um app excluído do Intune é procurado pelo nome. Um app atualizado mantém as atribuições dele e [o que foi alterado no centro de administração](Publicacao-no-Intune-e-Substituicao.md#o-que-uma-atualização-mantém-320): a atribuição da janela vale para os apps criados.

- **Um pacote nunca muda de tenant sozinho.** Um que foi publicado em outro tenant, ou em um que não pode ser confirmado, é gerado e não é publicado. Conecte-se ao tenant dele ou publique por *Meus pacotes*.
- **Uma atualização gerada e não publicada** (a rede, uma recusa do Intune, um cancelamento) lembra a que app pertence. Publique-a em *Meus pacotes* ou deixe que o próximo `--update-packages ... --publish` faça isso: ela não é gerada de novo.

Na linha de comando, e em uma tarefa agendada:

```powershell
# O que está para trás (JSON; código de saída 10 quando há algum)
J365.IntunePSApp.exe --update-packages all --check | Out-Host

# Gera cada versão nova e cria apps que substituem os anteriores para um grupo piloto
J365.IntunePSApp.exe --update-packages all --publish --if-exists Supersede --assign required --group 00000000-0000-0000-0000-000000000000 | Out-Host
```

O código de saída é `0` quando tudo foi atualizado, `1` quando um pacote foi pulado, falhou ou não está no Intune como pedido (a linha dele diz o motivo) e `2` para uma chamada incorreta.

## Kits de Lote (`.j365batch.json`)

Salve qualquer seleção de aplicativos e opções compartilhadas com **Salvar kit**, reabra pelo botão **Carregar kit** no catálogo ou automatize pela linha de comando:

```json
{
  "Schema": 1,
  "Name": "Estacao Padrao Corporativa",
  "Apps": [
    "7zip.7zip",
    "Google.Chrome",
    "Adobe.Acrobat.Reader.64-bit",
    "Mozilla.Firefox.ESR",
    "VideoLAN.VLC"
  ],
  "CompanyName": "Contoso",
  "DeployMode": "Notify",
  "ExistingVersions": "KeepNewer",
  "SignScripts": true,
  "Publish": true,
  "IfExists": "Supersede",
  "SupersedenceType": "Update",
  "AssignIntent": "required",
  "AssignTo": "Group",
  "GroupId": "00000000-0000-0000-0000-000000000000"
}
```

Os outros campos que um kit entende:

| Campo | Valores |
| --- | --- |
| `Owner`, `Description` | Texto livre |
| `PerUserCopies` | `ActiveUser`, `AllUsers` ou `Ignore` |
| `ForceReinstall` | `true` reinstala também onde o aplicativo já está |
| `ExcludeGroupId` | ID do objeto do grupo que fica de fora |
| `UpdateOnly` *(3.2.0)* | `true` instala só onde o aplicativo já existe |
| `MaxInstallMinutes`, `MinimumFreeDiskMB` *(3.2.0)* | Tempo para a instalação (1 a 1440) e espaço livre em disco |
| `FilterId`, `FilterMode` *(3.2.0)* | ID do filtro de atribuição; `include` ou `exclude` |
| `AutoUpdate` *(3.2.0)* | `true` atualiza sozinho quem instalou a versão anterior pelo Portal da Empresa |

Um início e um prazo são de uma publicação só, então o kit não os guarda: digite na janela ou use `--available-time` e `--deadline`. Desde a 3.2.0 um valor que não existe (`"AssignTo": "Grupo"`) interrompe o kit e mostra as opções, e o mesmo vale para um campo que não existe (`"ExcludeGroup"`: *Você quis dizer "ExcludeGroupId"?*). Antes, o primeiro atribuía os aplicativos a **todos os usuários** e o segundo era ignorado, e o grupo excluído também os recebia. Para uma nota sua, comece o nome com `_`, `$` ou `/`: `"_nota": "Aprovado pelo service desk"`.

Execução automatizada:
```powershell
J365.IntunePSApp.exe --batch "@Estacao-Padrao.j365batch.json" --out "C:\J365\Pacotes" | Out-Host
```

Ao terminar, copie o relatório para chamados/planilhas (**Copiar relatório**) ou salve em **CSV** (**Exportar CSV**, com o separador de listas do país, para o Excel abrir em colunas).

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 6. 23 Ações Prontas e Auditoria de Scripts](Acoes-Prontas.md) | [Início da Wiki](Inicio-PT.md) | [8. Publicação no Intune e Substituição →](Publicacao-no-Intune-e-Substituicao.md) |
