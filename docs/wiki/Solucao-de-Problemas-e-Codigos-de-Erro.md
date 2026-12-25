<p align="center">
  <a href="Troubleshooting-and-Error-Codes.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 12: Solução de Problemas e Códigos de Erro**

# 12. Solução de Problemas e Códigos de Erro

<table><tr><td width="50%"><b>Status no Intune e Dicas de Erro</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/status.png" alt="Explicação de erros no Status no Intune" width="100%"></td><td width="50%"><b>Diagnóstico de Conexão</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/connect-failed.png" alt="Diagnóstico de falha de conexão" width="100%"></td></tr></table>

> [!TIP]
> **Clique nos Cartões para Filtrar:** Na janela **Status no Intune**, clique em **Com falha**, **Instalados** ou **Pendentes** (ou filtre por dispositivo, usuário ou código hexadecimal) e exporte um relatório CSV RFC 4180 pronto para chamados.

---

## Onde Ficam os Logs

| Local | Conteúdo |
| --- | --- |
| **Logs do Aplicativo** (`Configurações › Geral › Logs` -> `...\logs\app-AAAAMMDD.log`) | Downloads, análises de instaladores, gerações, publicações no Graph e verificações de versão (mantidos por 14 dias). |
| **Log de Geração do Pacote** (`<PastaDoPacote>\build.log`) | Registro completo passo a passo da montagem daquele pacote. |
| **Logs no Dispositivo (IME e PSADT)** (`C:\ProgramData\Microsoft\IntuneManagementExtension\Logs`) | `<App>_PSAppDeployToolkit_Install.log` (ou `Uninstall.log`), logs detalhados de MSI, `AppWorkload.log` e `IntuneManagementExtension.log`. (Se o redirecionamento para a pasta do Intune estiver desligado: `C:\Windows\Logs\Software`.) |
| **Log do Próprio Instalador** (mesma pasta, `<InstallName>_Setup.log`, *3.1.0*) | Gravado pelo Inno Setup, WiX Burn, Advanced Installer e BitRock quando o pacote pede: o primeiro lugar a olhar quando o próprio instalador falha. |
| **Log da Limpeza por Usuário** (`%LOCALAPPDATA%\J365\IntunePSApp\Logs\<Pacote>_UserCleanup.log`, *3.1.0*) | No perfil de cada usuário: quais cópias por usuário foram encontradas, removidas, mantidas por serem mais novas ou deixadas instaladas. |

---

## Dicionário de Códigos de Retorno (*Status no Intune*)

### Códigos Próprios dos Pacotes J365 (`69000`–`69999`)
| Código | Hex no Intune | Significado e Como Resolver |
| --- | --- | --- |
| **`69001`** | `0x80070D89` | **Uma versão instalada permaneceu no dispositivo após a tentativa de remoção.** O pacote parou de propósito para não deixar duas versões lado a lado. Veja no log `<App>_PSAppDeployToolkit_Install.log` qual cópia ficou, preencha os parâmetros de desinstalação na etapa 5 ou ative *Se a remoção falhar, instalar por cima mesmo assim*. |
| **`69002`** | `0x80070D8A` | **O aplicativo continuou instalado após a desinstalação.** Nenhum desinstalador silencioso foi reconhecido ou o desinstalador terminou sem remover sua chave no registro. Confira os parâmetros da etapa 5. |

### Códigos do PSAppDeployToolkit v4 (`60000`–`68999`)
| Código | Hex no Intune | Significado e Como Resolver |
| --- | --- | --- |
| **`60001`** | `0x8007EA61` | Erro não tratado no script `Invoke-AppDeployToolkit.ps1` (ex.: uma ação `RunPowerShell` que lançou exceção sem *Continuar em caso de erro*). Consulte o log do PSADT no dispositivo. |
| **`60008`** | `0x8007EA68` | Outra implantação do PSAppDeployToolkit estava em andamento (`fast-retry`); o Intune tenta novamente sozinho. |
| **`60012`** | `0x8007EA6C` | O usuário adiou ou não respondeu à janela dentro do tempo limite; o Intune repete no próximo ciclo. |

### Códigos do Windows Installer (MSI) e Instaladores
| Código | Hex no Intune | Significado e Como Resolver |
| --- | --- | --- |
| **`0` / `1707`** | `0x0` | **Sucesso.** Instalado e detectado corretamente. |
| **`3010`** | `0x80070BC2` | **Reinicialização suave pendente.** A instalação terminou com sucesso e concluirá após reiniciar. |
| **`1641`** | `0x80070669` | **Reinicialização iniciada.** O instalador iniciou o reinício do dispositivo. |
| **`1601`** | `0x80070641` | **Serviço Windows Installer indisponível.** Verifique o serviço `msiserver` no dispositivo e reinicie. |
| **`1602`** | `0x80070642` | **Cancelado pelo usuário.** O Intune tenta novamente no próximo ciclo. |
| **`1603`** | `0x80070643` | **Erro fatal durante a instalação.** Causas comuns: aplicativo ainda aberto, pré-requisito ausente (VC++/.NET), falta de espaço ou falha em custom action do fabricante. Veja o log MSI na pasta do IME. |
| **`1618`** | `0x80070652` | **Outra instalação já estava em andamento** (mutex `_MSIExecute` ocupado). Marcado como `Retry` — o Intune repete em 5 minutos. Um pacote feito até a 3.1 que instala um MSI terminava com `60001` quando a espera passava de 10 minutos; desde a 3.2.0 ele também termina com `1618`. |
| **`1624`** | `0x80070658` | **Erro ao aplicar transformação `.mst`.** Confirme se o `.mst` pertence exatamente a esta versão do MSI e está incluído no pacote (a 3.0.10 resolve caminhos relativos `.mst` automaticamente). |
| **`1625`** | `0x80070659` | **Instalação bloqueada por política do sistema.** Verifique AppLocker, Políticas de Restrição de Software ou GPOs do Windows Installer. |
| **`1638`** | `0x80070666` | **Outra versão deste produto já está instalada.** Ative a remoção de versões anteriores na etapa 5 ou adicione `1638` aos códigos extras de sucesso. |
| **`1639`** | `0x80070667` | **Argumento inválido na linha de comando do MSI.** Revise as propriedades extras do MSI na etapa 2 (aspas ou `/i` colado). |
| **`2`** | `0x80070002` | **Código de saída 2 ("Arquivo não encontrado").** Se o log do PSADT existe no dispositivo, veio do instalador (falta arquivo `.cab`/config -> ative *Incluir todos os arquivos da pasta do instalador*). Se não existe, o IME não conseguiu iniciar o pacote. |

### Códigos do Intune Management Extension (IME)
| Código Hex | Significado e Como Resolver |
| --- | --- |
| **`0x87D1041C`** | **Não detectado após instalar.** O instalador retornou `0`, mas o script de detecção não encontrou o app. **Pacotes feitos até a 3.1:** um aplicativo que registra a versão com texto (`1.2.3 (64-bit)`, `5.0 (Build 1234)`) ou o nome com a versão (`HeavyLoad V4.0`) aparece assim mesmo instalado: abra o pacote na 3.2.0, gere de novo e atualize o app. Nos outros casos, confira o nome em *Ver correspondências neste PC*, a arquitetura (`%ProgramFiles%` vs `%ProgramFiles(x86)%`) ou a confiança do certificado se `EnforceSignatureCheck` estiver ativo. |
| **`0x87D30065`** | **Tempo esgotado no download do `.intunewin`.** Verifique estabilidade da rede, limites de proxy ou Delivery Optimization no dispositivo. |
| **`0x87D30067`** | **Falha ao descriptografar ou preparar o `.intunewin`.** Republique o pacote ou verifique inspeção SSL / cache de proxy corrompendo blocos do Azure Storage. |

### Nenhum Erro, e Nada Instalado
| O que o *Status no Intune* mostra | Significado e Como Resolver |
| --- | --- |
| **Não aplicável** | O dispositivo não atende a um requisito. Em um pacote que **apenas atualiza**, ele não tem nenhuma versão do aplicativo, e é para isso que a opção existe. (Um dispositivo que perdeu o aplicativo em uma atualização que falhou guarda uma anotação disso, e o Intune tenta de novo.) Nos outros casos, confira a arquitetura, a versão mínima do Windows e o espaço livre em disco da etapa 2. |
| **Absolutamente nada** | O app não tem atribuição, ou a atribuição tem um **início** no futuro ou um **filtro** que deixa os dispositivos de fora. O *Status no Intune* lista as atribuições. |
| **Instala dias depois** | A atribuição tem um **prazo**: o Intune instala um app obrigatório nessa hora, não antes. |

---

## Mensagens do Aplicativo

| Mensagem | O que fazer |
| --- | --- |
| *A atribuição falhou (...)* / *A substituição de ... não pôde ser criada* | O app está no Intune e completo. Corrija o motivo mostrado (um grupo que não existe, um ID que não é de um filtro) e inclua-a no centro de administração. |
| *Nada foi publicado: a cadeia de substituição de ... já tem 10 apps* | O Intune mantém no máximo 10 apps em uma cadeia. Exclua no centro de administração as versões que nenhum dispositivo usa mais, ou atualize o app em vez de substituí-lo. |
| *Não é possível converter o argumento "val2" ... para "Max" para o tipo "System.Int32"* | O pacote tem mais de 2 GB, e as versões anteriores à 3.2.0 paravam o envio depois do primeiro bloco. Atualize o J365 IntunePSApp e publique de novo: o pacote que já foi gerado serve. |
| *Sua conta precisa de uma função do Intune ativa agora* | Com o Privileged Identity Management, ative a função e tente de novo depois de um minuto: não é preciso conectar outra vez. |
| *O Intune tem a versão X, mais nova que este pacote* | Publicar colocaria a versão mais antiga no lugar dela em todos os dispositivos da atribuição. Volte só de propósito. |
| *Gerado, não publicado: o pacote anterior foi publicado em outro tenant* | **Atualizar todos** nunca leva um pacote para um tenant que não seja o dele. Conecte-se a esse tenant e publique por *Meus pacotes*. |
| *O Intune não disse se "X" foi criado* (ou alterado) | A rede caiu antes da resposta. Procure o app no centro de administração: com a versão nova, não há nada a fazer; sem conteúdo, exclua-o e publique de novo. |
| *The settings of the app could not be read, so nothing was changed* | Uma atualização lê o app antes, para manter o que foi alterado no centro de administração. Publique de novo. |
| *... que é para outros dispositivos ou usuários* (janela de publicação) | O app é a edição ARM64 ou por usuário do mesmo produto, ou o contrário. Ele não é uma versão anterior: escolha *Criar um app novo*, a não ser que queira trocá-lo de propósito. |
| *O kit tem "X", que não é um campo de kit* | O nome está escrito errado, e nada seria feito com ele. Corrija como a mensagem sugere; para uma nota sua, comece o nome com `_`. |
| *O projeto ... foi salvo de novo: ele está mais novo que essas alterações* (rascunho de recuperação) | As alterações guardadas são mais antigas que o projeto em disco. Abertas, elas viram um pacote à parte, e o projeto fica como está. |
| *Assinado sem carimbo de data/hora* | O servidor de carimbo não respondeu: os dispositivos deixam de aceitar os scripts no dia mostrado. Gere o pacote de novo quando ele responder. |
| *Não há espaço suficiente em C:\ para gerar este pacote* | Enquanto é gerado, um pacote ocupa cerca de três vezes o tamanho do instalador: uma cópia dele e duas compactadas. Libere espaço ou escolha em **Configurações** uma pasta de pacotes em outro disco. Nada foi copiado. |
| *Projeto não pode ser lido* (Meus pacotes) | O `project.json` desse pacote está danificado ou em uso; o motivo está no cartão. Os arquivos do pacote não são tocados. |
| *Não foi possível ler as configurações, e esta sessão começou com os valores padrão* | Outro programa segura o `config.json`, ou o arquivo está danificado. O conteúdo dele é mantido: feche esse programa e abra o aplicativo de novo, ou corrija o arquivo (a cópia é `config.json.bad-…`). |
| Código de saída `2` na linha de comando | Nada foi iniciado: um comando ou uma opção que não existe, está sem valor, foi repetida ou não teria efeito; ou configurações (`config.json`) que não podem ser lidas. A mensagem diz qual e sugere a escrita correta. |

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 11. Arquitetura e Modelo de Segurança](Arquitetura-e-Seguranca.md) | [Início da Wiki](Inicio-PT.md) | [13. Perguntas Frequentes (FAQ) →](Perguntas-Frequentes.md) |
