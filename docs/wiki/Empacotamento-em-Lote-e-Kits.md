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
   - **Publicar cada pacote no Intune assim que for gerado:** suporta *Atualizar*, *Substituir (Supersede)* (`Update` ou `Replace`), *Criar outro* ou *Pular*, além de atribuições (`available`, `required`, `uninstall`) e grupo de exclusão.
3. **Pré-download N+1 em segundo plano:** enquanto o pacote atual está gerando o `.intunewin`, o instalador do próximo aplicativo já é baixado e conferido pelo SHA-256 paralelamente.
4. ** Política Zero Palpites:** se um `.exe` não tiver parâmetros silenciosos conhecidos no banco ou se o nome com curinga esbarrar em outro produto, o lote o marca como **Pulado** explicando o motivo e oferece o botão **Abrir no editor**.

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

Execução automatizada:
```powershell
J365.IntunePSApp.exe --batch "@Estacao-Padrao.j365batch.json" --out "C:\J365\Pacotes"
```

Ao terminar, copie o relatório para chamados/planilhas (**Copiar relatório**) ou salve em **CSV** (**Exportar CSV**).

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 6. 23 Ações Prontas e Auditoria de Scripts](Acoes-Prontas.md) | [Início da Wiki](Inicio-PT.md) | [8. Publicação no Intune e Substituição →](Publicacao-no-Intune-e-Substituicao.md) |
