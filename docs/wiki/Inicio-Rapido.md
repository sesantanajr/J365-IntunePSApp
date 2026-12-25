<p align="center">
  <a href="Getting-Started.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 1: Início Rápido e Primeira Execução**

# 1. Início Rápido e Primeira Execução

<table><tr><td width="50%"><b>Preparação Inicial das Ferramentas</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/setup.png" alt="Preparação inicial de ferramentas" width="100%"></td><td width="50%"><b>Ambiente Principal (Tema Escuro)</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/home-dark.png" alt="Tela inicial no tema escuro" width="100%"></td></tr></table>

> [!TIP]
> **Nenhum SDK Necessário:** O `J365.IntunePSApp.exe` já traz todo o runtime `.NET 10` embutido em um único executável portátil (~70 MB para baixar, cerca de 160 MB extraído). Extraia o ZIP em qualquer pasta e abra diretamente — não é necessário privilégio de administrador para gerar pacotes `.intunewin`.

---

O **J365 IntunePSApp** é um aplicativo autossuficiente para Windows x64 construído em **.NET 10 / WPF** que transforma instaladores `.msi` e `.exe` em pacotes Win32 padronizados com **PSAppDeployToolkit v4** para o **Microsoft Intune**.

## Requisitos do Sistema

| Requisito | Detalhes |
| --- | --- |
| **Sistema Operacional** | Windows 10 (1809+) ou Windows 11 (x64) |
| **Runtime .NET** | Incluído dentro do `J365.IntunePSApp.exe` (executável único autossuficiente, sem compressão para abertura rápida e menor atrito com antivírus heurísticos) |
| **Direitos de Administrador** | **Não necessários** para abrir o editor, gerar pacotes `.intunewin`, assinar scripts ou publicar no Intune. Exigidos apenas para *Testar instalação / desinstalação* local ou ativar o Windows Sandbox. |
| **PowerShell** | Usa o **Windows PowerShell 5.1** nativo do Windows (o mesmo motor executado pelo Intune Management Extension nos dispositivos). |

## Modo Portátil vs Instalação por Usuário

1. Baixe `J365-IntunePSApp-3.2.0-win-x64.zip` em [Releases](https://github.com/sesantanajr/J365-IntunePSApp/releases/latest) e confira o hash SHA-256 com o `SHA256SUMS.txt`.
2. Extraia em uma pasta local com permissão de escrita (evite pastas sincronizadas pelo OneDrive para a saída de pacotes, pois a sincronização pode prender arquivos durante a geração do `.intunewin`).
3. Execute `J365.IntunePSApp.exe`:
   - **Modo portátil (padrão):** guarda configurações, logs, ferramentas e o banco de dados em `IntunePSApp-Data\` ao lado do executável (ou em `%LocalAppData%\J365\IntunePSApp` se a pasta for somente leitura). Pode ser personalizado via variável `J365_INTUNEPSAPP_DATA`.
   - **Instalado para o seu usuário:** vá em **Configurações › Geral › Instalar para o meu usuário** (ou execute `J365.IntunePSApp.exe --install`). Copia para `%LocalAppData%\Programs\J365 IntunePSApp`, adiciona atalho no Menu Iniciar e em *Aplicativos instalados* sem precisar de administrador, migrando suas configurações automaticamente.

## Preparação na Primeira Execução

Na primeira abertura (ou com `J365.IntunePSApp.exe --setup`), três componentes são preparados e verificados criptograficamente:

1. **Banco de Dados de Aplicativos (`catalog.json.gz`):** ~17.500 pacotes do winget recriados diariamente pelo GitHub Actions com verificação ao vivo dos links e **338 aplicativos corporativos curados**.
2. **PSAppDeployToolkit v4 (Estável):** baixado da release oficial no GitHub (`PSAppDeployToolkit/PSAppDeployToolkit`). A assinatura Authenticode e o editor de cada módulo/binário são conferidos antes do uso. Versões de pré-lançamento (`-alpha`, `-rc`) nunca são escolhidas.
3. **IntuneWinAppUtil.exe (Opcional):** ferramenta oficial da Microsoft, validada pela assinatura `Microsoft Corporation`. Caso não esteja disponível ou o caminho ultrapasse `MAX_PATH`, o aplicativo usa automaticamente seu **empacotador `.intunewin` interno** (AES-256-CBC + HMAC-SHA256 + `Detection.xml`, 100% compatível com o Intune).

Um download interrompido continua de onde parou, o SHA-256 é calculado enquanto o arquivo chega, e o espaço livre em disco é conferido antes de começar.

## Nada do que Você Fazia se Perde (Novidade na 3.2.0)

- **Rascunho de recuperação:** enquanto o pacote aberto tem alterações que não existem em nenhum outro lugar, uma cópia é guardada a cada 20 segundos. Depois de uma queda de energia ou de um travamento, a próxima abertura oferece *Continuar*, *Descartar as alterações* ou *Perguntar depois*; abrir o próprio projeto oferece o rascunho dele. Quando o projeto foi salvo de novo depois dessas alterações, a pergunta diz isso, e elas abrem como um pacote à parte: o projeto mais novo nunca é substituído.
- **Sair do Windows e suspensão:** durante uma geração, um lote, uma publicação ou a exclusão de um pacote, o Windows mostra o que o aplicativo está esperando antes de encerrar a sessão, e o computador não é suspenso sozinho enquanto o trabalho roda.
- **Uma janela só:** um projeto, um kit ou um instalador aberto com o aplicativo já em execução abre nessa mesma janela. Enquanto essa janela trabalha em algo ou tem uma pergunta aberta, ela só avisa qual é o arquivo, para que nada mude no meio do trabalho.
- **Configurações:** um `config.json` ocupado por outro programa por um instante (antivírus, sincronização de arquivos) é lido quando fica livre. Se não puder ser lido de jeito nenhum, o aplicativo avisa, trabalha com os valores padrão e mantém o conteúdo do arquivo.

## Atualização Automática

- **No aplicativo:** **Configurações › Geral › Verificar agora** lê o `SHA256SUMS.txt` diretamente do `github.com` (sem esbarrar no limite de 60 requisições/hora da API do GitHub em redes corporativas), confere o SHA-256 do novo ZIP, substitui o executável (e só os arquivos que vieram com ele: um `README` ou `LICENSE` seu na mesma pasta fica como está) e reinicia mantendo pacotes e configurações.
- **Na linha de comando:** `J365.IntunePSApp.exe --update --check` (retorna código `10` se houver nova versão) ou `J365.IntunePSApp.exe --update`.

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| — | [Início da Wiki](Inicio-PT.md) | [2. Catálogo e Análise de Instaladores →](Catalogo-e-Analise-de-Instaladores.md) |
