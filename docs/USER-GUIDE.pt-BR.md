<p align="center"><a href="USER-GUIDE.md">English</a> · <strong>Português (Brasil)</strong></p>

# J365 IntunePSApp — Manual de uso

De um instalador (`.msi` ou `.exe`) ou de um aplicativo do catálogo até um app Win32 no Microsoft Intune: este manual percorre todas as telas do **J365 IntunePSApp 3.2.0** com capturas reais. Os exemplos usam uma empresa fictícia, a *Contoso*, e o MSI oficial do Google Chrome. Consulte também a **[Wiki no GitHub](https://github.com/sesantanajr/J365-IntunePSApp/wiki)**.

| Você quer… | Vá para |
| --- | --- |
| Instalar e preparar o aplicativo | [1. Instalação e primeira execução](#1-instalação-e-primeira-execução) |
| Encontrar um aplicativo e seus parâmetros silenciosos | [3. Encontre um aplicativo no catálogo](#3-encontre-um-aplicativo-no-catálogo) |
| Montar um pacote passo a passo | [4. Crie um pacote](#4-crie-um-pacote-passo-a-passo) |
| Conferir um pacote antes de ele chegar aos dispositivos | [5. Teste antes de publicar](#5-teste-antes-de-publicar) |
| Enviar para o Intune | [6. Conecte ao Intune](#6-conecte-ao-intune) · [7. Publique](#7-publique-no-intune) |
| Publicar uma versão nova aos poucos e acompanhar a instalação | [Substituição](#uma-versão-nova-grupo-a-grupo-substituição) · [Status no Intune](#acompanhe-a-instalação) |
| Empacotar (e publicar) vários aplicativos de uma vez | [8. Deploy em lote](#8-deploy-em-lote) |
| Reabrir, atualizar ou encontrar um pacote | [9. Meus pacotes](#9-meus-pacotes) |
| Atualizar todos os pacotes que têm versão mais nova | [Atualizar todos](#atualize-todos-os-pacotes-de-uma-vez) |
| Atualizar um aplicativo só onde ele está instalado | [Etapa 5](#etapa-5--desinstalação) |
| Instalar à noite, ou só em alguns dispositivos | [Início, prazo e filtro](#quando-e-para-quais-dispositivos) |
| Ajustar padrões, identidade visual e conexão | [10. Configurações](#10-configurações) |
| Automatizar | [12. Linha de comando](#12-linha-de-comando) |
| Resolver um problema | [13. Solução de problemas](#13-logs-e-solução-de-problemas) |

---

## 1. Instalação e primeira execução

1. Baixe o `J365-IntunePSApp-<versão>-win-x64.zip` da [versão mais recente](https://github.com/sesantanajr/J365-IntunePSApp/releases/latest), extraia e execute o **`J365.IntunePSApp.exe`**. O runtime do .NET já vem junto; não é preciso instalar mais nada. Se quiser, confira o arquivo pelo `SHA256SUMS.txt` da versão.
2. O executável ainda não tem assinatura de código: o SmartScreen pode dizer *O Windows protegeu o computador* — **Mais informações > Executar assim mesmo**. O Controle Inteligente de Aplicativos ou uma política de App Control podem bloqueá-lo; veja o [SIGNING.md](SIGNING.md).
3. Na primeira execução o aplicativo baixa e confere o que precisa: o **banco de dados de aplicativos** (gerado todos os dias a partir do winget), o template oficial do **PSAppDeployToolkit** (a assinatura Authenticode é verificada) e o **IntuneWinAppUtil** da Microsoft (também com a assinatura verificada; opcional — o aplicativo tem um empacotador compatível próprio).

![Primeira execução: cada dependência baixada e verificada](screenshots/pt-BR/setup.png)

**Portátil ou instalado.** Extraído numa pasta com permissão de escrita, o aplicativo é *portátil*: os dados ficam em `IntunePSApp-Data`, ao lado do executável. **Configurações > Geral > Instalar para o meu usuário** copia o aplicativo para `%LOCALAPPDATA%\Programs\J365 IntunePSApp` (Menu Iniciar e *Aplicativos instalados*, sem precisar de administrador), com os dados em `%LOCALAPPDATA%\J365\IntunePSApp`.

**Idioma e tema** mudam na hora, no rodapé da barra lateral (**EN / PT**, sol/lua).

![O editor no tema escuro](screenshots/pt-BR/application-dark.png)

## 2. Início

![Início: banco de dados, pacotes, toolkit e conexão com o Intune num relance](screenshots/pt-BR/home.png)

- **Buscar no catálogo** ou **Empacotar um instalador** (você também pode arrastar um `.msi`/`.exe` para a janela).
- Quatro indicadores: aplicativos no banco de dados, pacotes criados, versão do PSAppDeployToolkit e a conexão com o Intune.
- Avisos aparecem aqui quando algo pede atenção: uma versão nova do aplicativo, um toolkit mais novo, pacotes cujo aplicativo tem versão mais nova no banco de dados (o [**Atualizar todos**](#atualize-todos-os-pacotes-de-uma-vez) fica a um clique).
- **Pacotes recentes** reabre o seu último trabalho.

**Nada do que você estava fazendo se perde** (3.2.0). Enquanto um pacote tem alterações não salvas, uma cópia é guardada a cada 20 segundos; depois de sair do Windows, de uma queda de energia ou de uma falha, a próxima abertura pergunta se você quer continuar de onde parou (e avisa quando o projeto foi salvo de novo depois disso). Enquanto um pacote é gerado, baixado ou publicado, o computador não entra em suspensão sozinho, e o Windows mostra o que está em andamento quando você pede para sair. Abrir um projeto, um kit ou um instalador com o aplicativo já aberto usa essa mesma janela.

Atalhos: **Ctrl+1..5** alterna páginas · **Ctrl+K** busca no catálogo (**Esc** volta) · **Ctrl+N** novo pacote · **Ctrl+O** abre um projeto · **Ctrl+S** salva · **Ctrl+Shift+S** salva como · **F5** gera o pacote aberto, ou lê a lista de novo em *Meus pacotes*. Todo controle funciona pelo teclado, e cada controle, linha e cartão tem um nome para leitores de tela (3.2.0).

- **F6** vai da barra lateral, da barra de título ou das etapas para a parte principal da página, e dali volta para a barra lateral. **Shift+F6** faz o caminho inverso e para nas etapas, seções ou filtros da página.
- **Alt+1**, **Alt+2** e assim por diante escolhem as etapas do editor (1 a 8), as seções das Configurações (1 a 7), os filtros do catálogo (1 a 4), o método de conexão e o aplicativo correspondente ao publicar.
- **Ctrl+Shift+1**, **Ctrl+Shift+2** e assim por diante escolhem as opções dentro de uma página: modo de implantação (1 e 2) e momento da prévia (3 e 4) na etapa Experiência, método de detecção (1 a 4) e tema (1 a 3).
- **Ctrl+Shift+E** e **Ctrl+Shift+P** mudam a interface para inglês ou português.

Um atalho leva o foco até o botão e o escolhe, para que o leitor de tela anuncie o resultado.

## 3. Encontre um aplicativo no catálogo

![Catálogo: resultados, instaladores e a curadoria do aplicativo](screenshots/pt-BR/catalog.png)

1. Digite um nome, fabricante ou ID do winget e filtre por **Todos**, **Curadoria Jornada 365**, **MSI** ou **EXE**. **Somente compatíveis** esconde formatos que não podem ser empacotados (MSIX, ZIP, portátil) e os aplicativos cujo link do fabricante está fora do ar (o banco de dados confere os links todos os dias e, quando a versão mais nova do winget tem o link quebrado, usa a anterior que funciona); a linha acima dos resultados diz quantos foram escondidos.
2. Escolha um resultado: os detalhes listam cada **instalador** (arquitetura, tipo, escopo, idioma e os **parâmetros silenciosos** que serão usados), a licença, a curadoria do Jornada 365 (338 aplicativos corporativos com processos a fechar, nome em *Aplicativos instalados*, parâmetros silenciosos de instalação/desinstalação e observações) e as dependências. Clique no selo do ID do winget para copiá-lo.
3. **Baixar e empacotar** baixa o instalador do endereço oficial do fabricante, confere o SHA256 com o manifesto do winget e abre tudo no editor já preenchido. Um download interrompido continua de onde parou (3.2.0). **Adicionar ao lote** coloca o aplicativo na fila do [deploy em lote](#8-deploy-em-lote), e **Carregar kit** reabre uma seleção salva em `.j365batch.json`.

**Apps da Microsoft Store.** A busca também consulta a Microsoft Store ao vivo, pelo nome ou pelo ID do produto (por exemplo `9PM860492SZD`). Esses apps não são empacotados: são publicados no Intune como **Aplicativo da Microsoft Store (novo)** — o Intune os instala pela Store e os mantém atualizados —, sozinhos ou em lote.

## 4. Crie um pacote passo a passo

O editor tem oito etapas. O cabeçalho mostra o aplicativo, o arquivo do projeto e se ele foi salvo; **Voltar / Avançar** e a barra de etapas navegam entre elas. Tudo é conferido de novo na última etapa, antes de qualquer coisa ser gerada.

### Etapa 1 — Instalador

![Etapa 1: o instalador analisado e reconhecido no banco de dados](screenshots/pt-BR/installer.png)

Arraste um `.msi`/`.exe`, use **Procurar arquivo...** ou **Escolher no catálogo**. A análise lê as propriedades do MSI ou a tecnologia do instalador (Inno Setup, NSIS, WiX Burn, InstallShield, Install4j, Squirrel, Velopack, 7-Zip SFX, Qt Installer…), confere a assinatura digital e procura o arquivo no banco de dados pelo SHA256 (arquivo idêntico), pelo código do produto ou pelo nome. Um instalador reconhecido preenche automaticamente parâmetros, processos, detecção e desinstalação.

Ligue **Incluir todos os arquivos da pasta do instalador** para instaladores que precisam dos seus `.cab`, `.mst` ou arquivos de configuração.

### Etapa 2 — Aplicativo

![Etapa 2: nome, versão, arquitetura e contexto de instalação](screenshots/pt-BR/application.png)

Nome, versão, fabricante, arquitetura, **contexto de instalação** (*Sistema*, para todos os usuários, ou *Usuário*), versão mínima do Windows, parâmetros de instalação e o ícone exibido no Portal da Empresa (tirado do instalador ou do programa instalado; um ícone genérico de instalador nunca é usado). **Tempo para a instalação (minutos)** e **Espaço livre exigido em disco (MB)** (3.2.0) servem para aplicativos grandes: o Intune desiste depois de 60 minutos, a não ser que você defina outro tempo, de até 1440, e não baixa em um dispositivo sem o espaço.

Mais abaixo, as informações que o Intune mostra: descrição, desenvolvedor, proprietário, URLs de informações e de privacidade, observações. O nome no Intune não leva a versão — a versão vai no campo próprio.

![Etapa 2, final: as informações do app no Intune](screenshots/pt-BR/metadata.png)

### Etapa 3 — Experiência

![Etapa 3: instalação silenciosa ou com notificação e fechamento de aplicativos, com prévia ao vivo](screenshots/pt-BR/experience.png)

| Tipo de instalação | O que o usuário vê |
| --- | --- |
| **Com notificação** | As janelas do pacote (aviso de que um aplicativo será fechado, progresso e conclusão) sempre que houver um usuário conectado, e as notificações do Intune. Silenciosa no Autopilot ou sem ninguém conectado. |
| **Silenciosa** | Nada: nenhuma janela e nenhum aviso do Intune, que também não reinicia o computador nem pede reinicialização. Aplicativos abertos da lista são fechados. |

A instalação não pode ser adiada (a opção de adiar saiu na 3.0), e as notificações do Intune seguem o tipo de instalação. Também aqui: os **aplicativos a fechar** (com contagem regressiva), o bloqueio do aplicativo durante a instalação, a verificação de espaço em disco, as mensagens de boas-vindas, de progresso e de conclusão e o pedido de reinício. A prévia à direita desenha a janela real do PSAppDeployToolkit 4, com o seu logo e as suas cores, no idioma do usuário.

A prévia alterna entre os momentos da instalação — **Programa aberto** e **Programa fechado** — e mostra a mensagem **Ao concluir**:

![Etapa 3, final: mensagens personalizadas, reinicialização e as janelas que o usuário verá](screenshots/pt-BR/experience-end.png)

### Etapa 4 — Ações

![Etapa 4: ações prontas antes e depois de instalar ou desinstalar](screenshots/pt-BR/actions.png)

Ações prontas (23 desde a 3.0.8), cada uma na sua fase (*antes/depois da instalação*, *antes/depois da desinstalação*): instalar uma dependência, desinstalar outro aplicativo, remover ou criar atalhos, copiar arquivos (inclusive para todos os perfis de usuário), extrair um arquivo `.zip`, apagar arquivos e pastas, criar ou remover valores no registro (inclusive no `HKCU` de todos os perfis de usuário e do perfil padrão via `Invoke-ADTAllUsersRegistryAction`), importar um `.reg`, parar processos, parar ou iniciar serviços (e definir o modo de inicialização), desativar uma tarefa agendada, definir variáveis de ambiente, **adicionar ou remover regras do Firewall do Windows**, **instalar certificado** (`.cer`/`.crt`), **instalar fonte** (`.ttf`/`.otf`), **remover pacote AppX/MSIX**, executar um programa ou PowerShell (com realce de PowerShell e **Verificar script**, que aponta o que os antivírus marcam e o que falha como SYSTEM, com a linha), mostrar uma mensagem, aguardar. Dê duplo clique numa ação para editá-la ou filtre a janela de ações por palavra-chave. Arquivos extras vão junto com o pacote (`SupportFiles`).

Desde a 3.2.0, uma ação nunca toma o lugar do resultado do instalador (o reinício que ele pediu chega ao Intune), o `return` em uma ação de PowerShell encerra só aquele script, e uma ação que apagaria uma unidade, o Windows, os Arquivos de Programas, um perfil ou uma chave como `HKLM\SOFTWARE` é recusada.

### Etapa 5 — Desinstalação

![Etapa 5: versões anteriores, versões mantidas e o nome usado na desinstalação](screenshots/pt-BR/uninstall.png)

- **Versões já instaladas no dispositivo** — uma escolha:
  - **Remover qualquer versão instalada (mais antiga, a mesma ou mais nova) e instalar esta**: reinstalação limpa, no modo silencioso ou com notificação. MSI sai pelo código do produto; .exe pelos parâmetros informados, pelo comando silencioso que o programa registrou ou, na falta dele, pelos parâmetros do Inno Setup e do NSIS. Componentes compartilhados (runtimes do Visual C++ e do .NET, WebView2, Edge) nunca são removidos; um aplicativo que o banco de dados recomenda não remover (navegadores que se atualizam sozinhos, Adobe Acrobat 64 bits, cujo nome é também o do Acrobat Pro) é removido também, com aviso.
  - **Remover versões mais antigas e a mesma; manter uma versão mais nova** (padrão): nunca rebaixa um aplicativo que se atualizou sozinho.
  - **Não remover: instalar por cima do que existir.**
- **Se a remoção falhar, instalar por cima mesmo assim** (desligado por padrão): desligado, se uma cópia continuar instalada a instalação para com erro, o log diz qual cópia ficou e o Intune informa a falha, de modo que a versão nova nunca fica ao lado da antiga. Ligado, a versão nova é instalada por cima.
- **Cópias instaladas só para um usuário (instalação por usuário)** (3.1.0) — um pacote que roda como SYSTEM não enxerga o que um usuário instalou só para si (os instaladores "de usuário" do Chrome, Zoom, Teams ou VS Code), então a cópia antiga ficaria ao lado da nova:
  - **Remover as cópias do usuário conectado** (padrão): o pacote encontra essas cópias e as remove com um pequeno script que roda como aquele usuário, em silêncio; nada fica no dispositivo.
  - **Remover as cópias de todos os usuários (os demais no próximo logon)**: o mesmo, e o Windows executa o script uma vez para cada outro usuário quando ele entrar (Active Setup). Para computadores compartilhados.
  - **Deixar instaladas.**
  A cópia de um usuário nunca derruba a implantação: o que não pôde ser removido fica registrado em `%LOCALAPPDATA%\J365\IntunePSApp\Logs`. Pacotes instalados para o usuário já enxergam as cópias do próprio usuário, por isso a escolha fica desativada para eles; um pacote que instala por cima do que existir só remove essas cópias quando é desinstalado.
- **Uma cópia que continua depois do desinstalador** (3.1.0) ganha sozinha uma segunda chance: o pacote fecha o que ainda roda da pasta daquela cópia e executa o desinstalador mais uma vez; uma entrada cujo desinstalador e pasta já não existem (entrada órfã) é retirada da lista de programas instalados. Um MSI que remove as próprias versões anteriores também remove todo produto do seu código de atualização (UpgradeCode), seja qual for o nome registrado.
- **Reinstalar também onde o app já está instalado** (desligado por padrão): todo pacote de um app grava a mesma marca, então onde um pacote anterior já instalou o app na versão exigida o Intune o considera instalado e não executa o pacote novo — a escolha acima nem chega a ser aplicada. Ligado, o Intune executa o pacote uma vez em cada dispositivo da atribuição, que remove as versões instaladas conforme a escolha acima e instala de novo. A rodada começa quando você liga a opção: gerar o pacote de novo não reinstala outra vez; para uma nova rodada, desligue e ligue. Precisa da marca do pacote (etapa 6).
- **Instalar só onde o app já existe (apenas atualizar)** (3.2.0, desligado por padrão): o pacote leva uma regra de requisito e, em um dispositivo sem nenhuma versão do aplicativo, o Intune mostra *Não aplicável* e não instala nada. Assim, uma atualização pode ser atribuída a todos os dispositivos.
- **Nome do programa em "Aplicativos instalados"** (aceita curingas) é usado para encontrar, remover e detectar o aplicativo; **Ver correspondências neste PC** mostra o que ele encontraria. Pacotes MSI desinstalam pelo código do produto; um `.exe` precisa dos seus parâmetros silenciosos de desinstalação.

### Etapa 6 — Detecção

![Etapa 6: detecção por nome e versão, código do produto ou arquivo, e a marca do pacote](screenshots/pt-BR/detection.png)

O Intune executa a regra de detecção antes e depois de instalar. Detecte pelo **nome e versão mínima** em *Aplicativos instalados* (recomendado), pelo **código do produto MSI**, por um **arquivo** (com versão mínima opcional) ou por **nome e arquivo** (`RegistryAndFile`: o programa em *Aplicativos instalados*, com a versão mínima, e um arquivo que precisa existir).

A versão mínima segue uma só ordem desde a 3.2.0 (aplicativo, pacote, detecção e publicação): os números decidem, o nome de uma arquitetura ou de uma edição não diz nada (`1.2.3 (64-bit)` é a 1.2.3), e uma prévia vem antes da versão final. Antes, um aplicativo que registrava a versão com um texto assim aparecia como não instalado a cada verificação.

**Exigir a marca deste pacote (recomendado)**: o pacote grava `HKLM\SOFTWARE\J365\IntunePSApp\Apps\<app>` ao terminar, e a detecção exige essa marca. Assim, uma cópia instalada manualmente ou por outra ferramenta conta como *não instalada* e o Intune executa o seu pacote ali, que trata as versões instaladas conforme a etapa 5. Uma cópia instalada por um pacote anterior deste app já tem a marca e conta como instalada — para reinstalar também nesses dispositivos, ligue **Reinstalar também onde o app já está instalado** (etapa 5). **Testar neste computador** executa a regra aqui; **Ver o script** mostra exatamente o que o Intune vai executar.

### Etapa 7 — Visual

![Etapa 7: empresa, logo, cor de destaque e estilo das janelas](screenshots/pt-BR/branding.png)

Nome da empresa, logo, cor de destaque, estilo das janelas (*Fluent* ou *Clássico*), idioma das janelas (o automático acompanha o usuário) e se os logs vão para a pasta do Intune Management Extension (coletada pelo *Coletar diagnóstico*). **Salvar como padrão da empresa** torna essas escolhas o ponto de partida de cada pacote novo.

### Etapa 8 — Gerar

![Etapa 8: revisão antes de gerar](screenshots/pt-BR/review.png)

A revisão lista cada escolha e qualquer aviso (por exemplo, um `.exe` sem parâmetros silenciosos). Quando os arquivos do pacote estão em um servidor que não responde, a janela diz o que está esperando e permite cancelar (3.2.0). **Gerar pacote** (ou **F5**) monta a pasta:

![Gerando: a porcentagem real e o tempo restante](screenshots/pt-BR/progress.png)

Enquanto gera, o editor mostra a porcentagem real e o tempo restante — inclusive na criação do `.intunewin`, a etapa mais longa, medida pelo trabalho real da ferramenta da Microsoft ou do empacotador interno.

```
<Pacotes>\Google_Chrome_159.0.8154.113\
  Package\        PSAppDeployToolkit + Invoke-AppDeployToolkit.ps1 + Files\ (instalador)
  Intune\         Google_Chrome_159.0.8154.113.intunewin, Detection_*.ps1, instruções (HTML/TXT), intune-app.json, Publish-ToIntune.ps1
                  (e o Requirement_*.ps1 em um pacote que apenas atualiza)
  Sandbox\        teste no Windows Sandbox
  project.json    todas as opções, para reabrir ou gerar de novo
  build.log
```

![O pacote pronto para o Intune, com os comandos e os próximos passos](screenshots/pt-BR/generated.png)

O cartão de resultado traz os comandos de instalação e desinstalação, o SHA256 do `.intunewin`, **Publicar agora** (quando conectado), **Abrir pasta**, **Instruções do Intune** (cada campo para preencher manualmente, se preferir) e os testes abaixo. Se você mudar algo depois, o editor marca o pacote como desatualizado e desliga a publicação e os testes até você gerar de novo.

## 5. Teste antes de publicar

| Teste | O que faz |
| --- | --- |
| **Testar neste computador** (etapa 6) | Executa a regra de detecção aqui. |
| **Testar no Sandbox** | Abre o Windows Sandbox (um Windows descartável), instala o pacote como SYSTEM, executa a detecção e mostra o resultado aqui, com os logs. Nada muda no seu computador. Exige Windows Pro/Enterprise/Education; o aplicativo oferece ativar o recurso. |
| **Testar instalação / Testar desinstalação** | Executa o pacote *neste* computador como administrador, com as janelas reais. |

Valide sempre com um grupo piloto no Intune antes de uma atribuição ampla.

## 6. Conecte ao Intune

**Configurações > Microsoft Intune > Conectar ao Intune** abre a janela de conexão:

![As formas de conectar](screenshots/pt-BR/connection.png)

- **Automático com a minha conta**: você entra como administrador no navegador (PKCE, nenhuma senha passa pelo aplicativo); o aplicativo cria o registro de tenant único *J365 IntunePSApp* com a única permissão necessária, `DeviceManagementApps.ReadWrite.All`, concede o consentimento do administrador e conecta você. As publicações rodam como você, com a sua função no Intune.
- **Automático com certificado do aplicativo**: o mesmo registro recebe também a permissão de aplicativo e um certificado guardado neste computador (a chave no TPM, quando houver, nunca exportável; validade de 6, 12 ou 24 meses). A publicação passa a dispensar uma sessão de usuário — sem ativação de PIM, sem função de uma pessoa — e funciona para lotes agendados.
- **Usar um registro que já existe**: cole o código de conexão que outro administrador compartilhou, ou informe o ID do tenant e o ID do aplicativo; cada técnico entra com a própria conta.
- **Criar pelo Azure Cloud Shell**: quando o tenant bloqueia a configuração automática, o mesmo registro é criado pelo Azure CLI da sua própria sessão no portal.

![Cada passo da configuração, enquanto acontece](screenshots/pt-BR/connect-progress.png)

![Conectado](screenshots/pt-BR/connect-done.png)

Quando algo falha, a janela diz o motivo e o que fazer (função não ativa no PIM, consentimento cancelado, sem licença do Intune, registro apagado…):

![Uma falha explicada, com as causas prováveis e as ações](screenshots/pt-BR/connect-failed.png)

## 7. Publique no Intune

![Janela de publicação: conexão, app com o mesmo nome e atribuição](screenshots/pt-BR/publish.png)

- **Se já existir um app com este nome**: *Perguntar* lista os apps do tenant com esse nome. Escolha **atualizar** um deles (ele mantém as atribuições e recebe o conteúdo novo de uma vez), publicar um **app novo que substitui** a versão anterior (novidade da 2.8) ou criar outro app. Só um app com exatamente este nome vem pré-selecionado.
- **Um app do mesmo produto com outro nome** também aparece na lista: a partir da 3.0.6 a marca do pacote vai nas observações do app no Intune. Criar outro app pede confirmação, porque dois apps do mesmo produto atribuídos aos mesmos dispositivos disputam o Windows Installer e um satisfaz a detecção do outro.
- **O mesmo aplicativo para outros dispositivos ou usuários** (a edição ARM64 ao lado da x64, a de cada usuário ao lado da do computador inteiro) vem por último na lista, dizendo para quem é, e nunca vem selecionado: atualizá-lo com este pacote o tiraria dos dispositivos dele (3.2.0).
- **O que foi alterado no centro de administração fica** quando um app é atualizado: textos, códigos de retorno, requisitos e outros, cada um informado na saída (3.2.0; [a lista](INTUNE-PUBLISH.md#o-que-uma-atualização-mantém-320)).
- **Atribuição**: nenhuma (atribua depois no Intune — recomendado), *disponível*, *obrigatória* ou *desinstalar*, para um grupo, todos os usuários ou todos os dispositivos, com opção de **grupo de exclusão do Entra ID**, **início, prazo e filtro** ([abaixo](#quando-e-para-quais-dispositivos)) e **prioridade de Otimização de Entrega** (`notConfigured` ou `foreground`). Uma atribuição *obrigatória* ou de *desinstalação* para todos os usuários ou todos os dispositivos pede confirmação.
- **Um pacote mais antigo por cima de um app mais novo** pergunta antes (3.2.0): publicá-lo levaria todos os dispositivos da atribuição de volta para a versão mais antiga.
- **Opções avançadas**: **Executar numa janela do PowerShell**, ou **Copiar comando** para executar o `Publish-ToIntune.ps1` você mesmo (ele funciona também sem o aplicativo).
- **Validar pacote** confere tudo sem conectar.

O envio mostra a porcentagem e o tempo restante. O Intune recebe o app, o ícone, os comandos de instalação e desinstalação, o script de detecção, os requisitos (arquitetura, Windows mínimo), os códigos de retorno, as notificações e o comportamento de reinício. Um app incompleto é removido se algo falhar ou se você cancelar. O cartão de resultado diz quando o app existe, mas a atribuição ou a substituição dele foi recusada, e mostra **Abrir no Intune** e **Status no Intune**. Detalhes e linha de comando no [INTUNE-PUBLISH.md](INTUNE-PUBLISH.md).

### Uma versão nova, grupo a grupo (substituição)

![Os apps com o mesmo nome: atualizar um, substituir a versão anterior mais nova ou criar outro](screenshots/pt-BR/publish-supersede.png)

**App novo que substitui** cria a versão nova como um app separado, ligado ao anterior. Ele só age onde você o atribuir: atribua primeiro a um grupo piloto e depois aos grupos do app anterior. Nesses dispositivos a versão anterior é substituída; nos demais nada muda, e o app anterior continua lá para um rollback.

- **Atualizar** (padrão): o Intune instala esta versão por cima da anterior, e o próprio pacote remove as versões anteriores (etapa 5).
- **Desinstalar antes**: o Intune executa antes o comando de desinstalação do app anterior, mesmo onde ele não está atribuído.

Quando nenhum dispositivo usar mais a versão anterior, remova as atribuições dela e exclua-a: o Intune aceita no máximo 10 apps numa cadeia de substituição.

### Quando, e para quais dispositivos

![Atribuição: grupo excluído, início, prazo e filtro](screenshots/pt-BR/publish-assignment.png)

Novidade da 3.2.0, na publicação, no lote e na linha de comando; tudo opcional:

- **Início**: um app disponível aparece no Portal da Empresa a partir dele; um obrigatório é baixado a partir dele.
- **Prazo** (*obrigatório* e *desinstalar*): o Intune baixa o app antes e instala nessa hora, não antes.
- Os dois são lidos no relógio de cada dispositivo, ou como UTC.
- **Filtro de atribuição**: restringe a atribuição por propriedades do dispositivo. Crie-o no centro de administração do Intune (*Administração de locatários > Filtros de atribuição*), abra-o e cole o endereço aqui.
- **Atualizar sozinho quem instalou a versão anterior pelo Portal da Empresa**: para um app *disponível* que substitui outro.

### Acompanhe a instalação

![Status no Intune: dispositivos instalados, com falha e pendentes, atribuições, substituição e cada dispositivo](screenshots/pt-BR/status.png)

**Status no Intune** (no cartão de resultado, ou **Status** em [Meus pacotes](#9-meus-pacotes)) lê do Intune, sem alterar nada:

- quantos dispositivos têm o app instalado, com falha, pendente, não instalado ou não aplicável;
- as atribuições e a substituição;
- cada dispositivo, os com problema primeiro, com o código do erro e o que ele costuma significar — `0x87D1041C`, por exemplo, é um app não detectado depois de instalar: confira a regra de detecção.

**Atualizar** lê de novo; clique em qualquer cartão de resumo (*Instalado*, *Com falha*, *Pendente*, etc.) ou digite na caixa de busca para filtrar os dispositivos; **Copiar relatório** gera uma tabela para um chamado e **Exportar CSV** salva um arquivo CSV que o Excel abre em colunas, em qualquer país. Um dispositivo aparece depois da próxima sincronização com o Intune.

## 8. Deploy em lote

![Janela de lote: configurações em comum e cada aplicativo com o seu estado](screenshots/pt-BR/batch.png)

1. No catálogo, marque vários aplicativos (ou **Adicionar ao lote** nos detalhes, ou **Carregar kit** para abrir um arquivo `.j365batch.json`) e clique em **Gerar em lote**.
2. Defina o que eles têm em comum: empresa, proprietário, o tipo de instalação (silenciosa ou com notificação) e o que cada pacote faz com as **versões já instaladas** — *Remover qualquer versão instalada e instalar esta* reinstala todos os aplicativos do zero; com **Reinstalar também onde o app já está instalado**, isso vale também onde um pacote anterior já o instalou. **Instalar só onde o app já existe** faz de cada pacote uma atualização.
3. Se quiser, ligue **Publicar cada pacote no Intune assim que for gerado (deploy)**, com o que fazer com um app do mesmo nome (atualizá-lo, **criar um app novo que substitui o existente**, criar outro ou não publicar) e a atribuição (reaproveitando grupos salvos do Entra ID), com o grupo excluído, o início, o prazo e o filtro:

   ![Janela de lote: publicação, atribuição, início, prazo e filtro](screenshots/pt-BR/batch-assignment.png)

   O tenant e a atribuição são confirmados antes de qualquer coisa começar.
4. **Gerar N pacotes**. Enquanto um pacote gera, o próximo instalador já é baixado em segundo plano; cada instalador é conferido pelo SHA256 e empacotado como no editor; cada aplicativo mostra a etapa em que está, com a porcentagem real (download, geração e envio ao Intune) e o tempo restante. Um `.exe` sem parâmetros silenciosos conhecidos, ou um nome que também corresponde a outros aplicativos, é **pulado com o motivo** — abra-o no editor para terminar manualmente. **Salvar kit** grava a seleção e as opções em `.j365batch.json`; uma publicação que falhou pode ser repetida sozinha; **Copiar relatório** e **Exportar CSV** exportam os resultados.

## 9. Meus pacotes

![A biblioteca de pacotes: busca, ordenação e ações](screenshots/pt-BR/packages.png)

Todos os pacotes da pasta de saída, do mais recente ao mais antigo (ou *Nome A–Z*, *Atualizações primeiro*, e a chave **Somente com versão nova**). **Publicar** envia qualquer pacote pronto direto ao Intune sem precisar reabri-lo no editor, **Status** (pacotes publicados a partir deste computador) mostra [como está a instalação](#acompanhe-a-instalação), **Reabrir** carrega o projeto no editor (uma versão nova do aplicativo mantém todas as suas personalizações: só o instalador e a versão mudam), e os botões de ícone abrem as instruções do Intune, abrem a pasta no Explorer ou excluem o pacote.

Um projeto que não pode ser lido aparece na lista com o motivo, e a atualização é oferecida só no pacote mais novo de cada aplicativo (3.2.0). Excluir manda o pacote para a Lixeira; onde o Windows não tem uma (uma pasta de rede, uma unidade removível), o aplicativo avisa e pergunta antes.

### Atualize todos os pacotes de uma vez

![Atualizar todos: cada pacote com versão mais nova, com as próprias personalizações](screenshots/pt-BR/update.png)

**Atualizar todos** (3.2.0) gera a versão nova de cada pacote que tem uma no banco de dados e, se você quiser, a publica:

1. Em *Meus pacotes* (ou no aviso do *Início*), escolha **Atualizar todos**. A lista mostra cada pacote com a versão dele e a nova.
2. **Cada pacote fica como você deixou**: mensagens, ações, visual, parâmetros, detecção e desinstalação vêm do pacote anterior, que continua na pasta. Só mudam o instalador e a versão.
3. Com *Publicar cada pacote no Intune*, o app publicado antes é atualizado, ou substituído, **pelo ID dele**, mesmo que o nome tenha mudado no Intune. Um pacote publicado em outro tenant é gerado e não é publicado.
4. Uma versão nova diferente da anterior (outro formato, outro nome em *Aplicativos instalados*, só para outro tipo de usuário) é **pulada com o motivo**: abra no editor e decida.

O mesmo sem janela, para uma tarefa agendada: `--update-packages` ([12. Linha de comando](#12-linha-de-comando)). Com `--publish`, ele também publica as versões novas que uma execução anterior gerou e não conseguiu publicar.

## 10. Configurações

| Guia | O que contém |
| --- | --- |
| **Geral** | Idioma da interface, **verificar novas versões** (e **Verificar agora**), instalação para o usuário, atalho na área de trabalho, a pasta dos pacotes e a pasta de dados (com **Logs**). |
| **Aparência** | Claro, escuro ou igual ao Windows. |
| **Empresa** | Nome da empresa, logo, cor de destaque e estilo das janelas dos pacotes novos. |
| **Padrões** | Tipo de instalação (silenciosa ou com notificação), contagem regressiva, bloqueio, verificação de disco, o que fazer com as versões já instaladas (remover qualquer versão, manter uma mais nova ou instalar por cima) e se a remoção falhar, mensagens, arquitetura e idioma preferidos dos instaladores. |
| **Microsoft Intune** | A conexão: conta ou certificado, tenant, **Verificar a assinatura**, **Renovar o certificado**, **Desconectar**. |
| **Componentes** | O banco de dados de aplicativos (**Endereço de atualização**, frequência da verificação, **Baixar novamente**, **Importar arquivo (offline)...**), o PSAppDeployToolkit (só versões estáveis), o IntuneWinAppUtil e a **Assinatura de scripts**: o certificado de assinatura de código dos pacotes (escolha um deste computador ou crie um autoassinado), *Exportar .cer e guia do Intune* e *Assinar os scripts dos novos pacotes* ([como funciona](SIGNING.md#assinar-os-scripts-dos-seus-pacotes)). |
| **Sobre** | Versão, assinatura do executável, autor e licenças. |

![Configurações > Geral](screenshots/pt-BR/settings.png)

![Configurações > Microsoft Intune](screenshots/pt-BR/intune.png)

<table><tr><td width="50%"><b>Empresa</b><br><a href="screenshots/pt-BR/company.png"><img src="screenshots/pt-BR/company.png" alt="Configurações > Empresa" width="100%"></a></td><td width="50%"><b>Padrões</b><br><a href="screenshots/pt-BR/defaults.png"><img src="screenshots/pt-BR/defaults.png" alt="Configurações > Padrões" width="100%"></a></td></tr><tr><td width="50%"><b>Componentes</b><br><a href="screenshots/pt-BR/components.png"><img src="screenshots/pt-BR/components.png" alt="Configurações > Componentes" width="100%"></a></td><td width="50%"><b>Sobre</b><br><a href="screenshots/pt-BR/about.png"><img src="screenshots/pt-BR/about.png" alt="Configurações > Sobre" width="100%"></a></td></tr></table>

> Sempre que puder, mantenha a pasta de pacotes fora do OneDrive: cada pacote (o instalador e o seu `.intunewin`) seria enviado para a nuvem. O aplicativo avisa isso abaixo do campo.

## 11. Mantenha o aplicativo atualizado

O aplicativo procura uma versão nova ao iniciar (no máximo uma vez por dia, e a cada poucas horas enquanto fica aberto) e mostra um aviso no Início. **Configurações > Geral > Verificar agora** verifica na hora e, se houver versão nova, baixa, confere pelo `SHA256SUMS.txt` da versão e reinicia na versão nova — pacotes, configurações, banco de dados e ferramentas são mantidos.

A verificação lê os arquivos da última versão no github.com, então funciona em redes corporativas onde o limite da API do GitHub (60 consultas por hora, divididas por todos que saem pelo mesmo endereço) se esgota. Cópias até a 2.6.0 só consultavam essa API: se uma continuar dizendo *você tem a versão mais recente*, baixe a versão mais recente uma vez e use **Configurações > Geral > Atualizar a cópia instalada**.

Uma versão publicada há menos de um ou dois minutos pode ainda não aparecer: se uma versão acabou de sair e o aplicativo diz *você tem a versão mais recente*, verifique de novo em instantes.

## 12. Linha de comando

```powershell
J365.IntunePSApp.exe --analyze <instalador.msi|instalador.exe> [--out <arquivo>]
J365.IntunePSApp.exe --build <project.json|instalador> [opções do pacote] [--out <pasta>] [--native]
J365.IntunePSApp.exe --batch <id1,id2,...|@kit.j365batch.json> [opções do pacote] [--out <pasta>] [--publish [opções da publicação]]
J365.IntunePSApp.exe --update-packages <all|id1,id2,...> [--check] [--out <pasta>] [--native] [--publish [opções da publicação]]
J365.IntunePSApp.exe --status <pasta do pacote|project.json|ID do app> [--out <arquivo>]
J365.IntunePSApp.exe --sandbox <pasta do pacote>
J365.IntunePSApp.exe --audit <script.ps1|pasta do pacote> [--user] [--out <arquivo>] | --catalog-search <texto> [--out <arquivo>]
J365.IntunePSApp.exe --setup | --update-catalog [--force] | --update [--check]
J365.IntunePSApp.exe --install [--desktop-shortcut] [--quiet] | --uninstall [--purge] [--quiet]
J365.IntunePSApp.exe --version | --help
```

| Opções do pacote | |
| --- | --- |
| `--mode Silent\|Notify`, `--company <nome>` | Tipo de instalação e empresa do pacote. |
| `--existing RemoveAll\|KeepNewer\|InstallOver` | O que fazer com as versões já instaladas (`RemoveAll` remove qualquer versão). |
| `--peruser Ignore\|ActiveUser\|AllUsers` | O que fazer com as cópias instaladas para um usuário. |
| `--reinstall` | Reinstala também onde o app já está instalado. |
| `--update-only` | Instala só onde o app já existe (3.2.0). |
| `--install-time <minutos>`, `--disk-space <MB>` | Tempo para a instalação e espaço livre exigido em disco (3.2.0). |

| Opções da publicação (com `--publish`) | |
| --- | --- |
| `--if-exists Update\|Supersede\|CreateNew\|Fail`, `--supersedence Update\|Replace` | O que fazer quando o Intune já tem o aplicativo. |
| `--assign none\|available\|required\|uninstall`, `--assign-to AllUsers\|AllDevices\|Group` | A atribuição dos apps criados. |
| `--group <id>`, `--exclude-group <id>` | O grupo que recebe o app (basta ele) e o que fica de fora. |
| `--available-time`, `--deadline`, `--utc` | Início e prazo, como `"yyyy-MM-dd HH:mm"` (3.2.0). |
| `--filter <id>`, `--filter-mode include\|exclude`, `--auto-update` | Filtro de atribuição, e a atualização automática de quem instalou o app substituído (3.2.0). |

O `--batch` aceita IDs do winget e IDs de produto da Microsoft Store. O `--publish` usa a conexão deste computador (o certificado é a escolha natural para execuções agendadas).

No PowerShell, termine a linha com `| Out-Host`: o PowerShell não espera um programa que tem janela, e só então o `$LASTEXITCODE` é o do aplicativo. Um comando ou uma opção que não existe, foi repetida, está sem valor ou não teria efeito termina com o código de saída `2` antes de começar (3.2.0); `1` quer dizer que algo do que foi pedido não foi feito, e a linha dele diz o motivo. Todos os comandos, os códigos de saída e exemplos: [wiki, capítulo 10](wiki/Linha-de-Comando-e-Automacao.md).

## 13. Logs e solução de problemas

| Onde | O quê |
| --- | --- |
| Configurações > Geral > **Logs** (`…\IntunePSApp\logs\app-AAAAMMDD.log`) | Tudo o que o aplicativo fez: downloads, gerações, publicações, verificações de versão, o ambiente na inicialização. São mantidos 14 dias. |
| `<pacote>\build.log` | A geração daquele pacote. |
| No dispositivo: `C:\ProgramData\Microsoft\IntuneManagementExtension\Logs` (ou `C:\Windows\Logs\Software`) | O log do PSAppDeployToolkit da instalação (`<App>_PSAppDeployToolkit_Install.log`), os logs do MSI e o `AppWorkload.log` do Intune. |

| Sintoma | O que fazer |
| --- | --- |
| O Windows bloqueia o executável | SmartScreen: *Mais informações > Executar assim mesmo*. Controle Inteligente de Aplicativos / App Control: veja o [SIGNING.md](SIGNING.md). |
| Falha **0x8007EA61** (60001) | Erro no script do pacote: o log do pacote no dispositivo diz a causa. Pacotes gerados a partir da 3.0.6 informam a remoção que falhou com **69001** e a desinstalação que deixou o app com **69002**; desde a 3.2.0, um MSI que esperou demais pelo Windows Installer termina com **1618**, e o Intune tenta de novo. O *Status no Intune* explica cada código. |
| Falha **0x80070002** | O instalador terminou com o código 2 (o Intune mostra "arquivo não encontrado"). Se o log do pacote existe no dispositivo, o código veio do instalador; se não, o Intune não conseguiu iniciar o pacote (antivírus, conteúdo incompleto). A partir da 3.0.6, um instalador que falha com o Windows Installer ocupado termina com **1618** e o Intune tenta de novo em 5 minutos. |
| Dois apps do mesmo produto no Intune | Eles instalam ao mesmo tempo, disputam o Windows Installer e um satisfaz a detecção do outro (e, com *Reinstalar também onde o app já está instalado*, reinstalam um depois do outro). Atualize ou substitua um deles, ou atribua só um. |
| "Não foi possível baixar o instalador" (HTTP 404) ou *Link indisponível* | O fabricante tirou o arquivo do link registrado no winget. O aplicativo oferece abrir o site do fabricante: baixe o instalador e arraste-o em **Novo pacote** (a análise confere a assinatura e o banco de dados completa os parâmetros). A próxima atualização do banco de dados usa uma versão cujo link funciona, quando existe. |
| O SHA256 do arquivo não confere | O fabricante publicou outro arquivo no mesmo link: por segurança ele não é usado. Baixe-o no site do fabricante e arraste-o em **Novo pacote**. |
| "Não foi possível verificar novas versões" | Rede ou proxy; a mensagem diz o motivo (e quando um limite da API do GitHub libera). |
| O IntuneWinAppUtil falhou | O empacotador interno gera o mesmo `.intunewin` automaticamente; caminhos muito longos vão direto para ele. Uma pasta de pacotes mais curta permite usar a ferramenta da Microsoft. |
| "Não há espaço suficiente em C:\ para gerar este pacote" | Enquanto é gerado, um pacote ocupa cerca de três vezes o tamanho do instalador. Libere espaço ou escolha em **Configurações** uma pasta de pacotes em outro disco. |
| O Intune diz *não detectado* depois de instalar | Um pacote feito até a 3.1 de um aplicativo cuja versão tem um texto (`1.2.3 (64-bit)`) ou cujo nome tem a versão: abra-o, gere de novo e atualize o app. Nos outros casos, confira o nome do programa das etapas 5 e 6 com **Ver correspondências neste PC** e **Testar neste computador**; a saída da detecção explica uma marca do pacote ausente. |
| O Intune recusa (401/403) | A janela explica: função não ativa (PIM), sem licença ou assinatura do Intune, consentimento ausente. A conexão por certificado dispensa funções de usuário. |
| O Intune diz *Não aplicável* | O dispositivo não atende a um requisito: em um pacote que apenas atualiza, ele não tem nenhuma versão do app; nos outros casos, confira a arquitetura, a versão mínima do Windows e o espaço livre em disco da etapa 2. |
| Nada acontece depois da atribuição | Ela tem um início ou um prazo que ainda não chegou, ou um filtro que deixa o dispositivo de fora. O *Status no Intune* lista as atribuições. |
| O Intune diz *instalado*, mas o app não foi reinstalado | Um pacote anterior do mesmo app deixou a marca, e o Intune não executa o pacote onde o app já está na versão exigida. Ligue **Reinstalar também onde o app já está instalado** (etapa 5), gere e publique de novo. |
| *Você tem a versão mais recente* logo depois de uma versão nova sair | Espere um ou dois minutos e clique em **Verificar agora** de novo. |
| Testes ou publicação falham com "Constrained Language" | Uma política de App Control restringe o PowerShell; versões assinadas do aplicativo mantêm o PowerShell completo. |

Dúvidas e problemas: [abra uma issue](https://github.com/sesantanajr/J365-IntunePSApp/issues) com o log do aplicativo (remova dados sensíveis antes).

---

<p align="center">J365 IntunePSApp · criado por <a href="https://www.linkedin.com/in/sergiosantanacloud/">Sérgio Sant'Ana Junior</a> · <a href="https://jornada365.cloud">Jornada 365</a> · baseado no <a href="https://psappdeploytoolkit.com">PSAppDeployToolkit</a></p>
