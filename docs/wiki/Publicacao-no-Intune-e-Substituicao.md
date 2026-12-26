<p align="center">
  <a href="Publishing-to-Intune-and-Supersedence.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 8: Publicação no Intune e Substituição**

# 8. Publicação no Intune e Substituição

<table><tr><td width="50%"><b>4 Modos de Conexão Entra ID</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/connection.png" alt="Opções de conexão Entra ID" width="100%"></td><td width="50%"><b>Publicação e Atribuições</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/publish.png" alt="Janela de publicação" width="100%"></td></tr><tr><td width="50%"><b>Implantação em Ondas (Supersedence)</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/publish-supersede.png" alt="Substituição de versão anterior" width="100%"></td><td width="50%"><b>Status por Dispositivo no Intune</b><br><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/status.png" alt="Status no Intune" width="100%"></td></tr></table>

> [!IMPORTANT]
> **Sem Client Secrets em Disco:** O modo autônomo com certificado gera uma chave RSA-2048 não exportável dentro do **TPM** do Windows (`Microsoft Platform Crypto Provider`) e assina asserções JWT PS256 de curta duração — nenhum segredo fica exposto.

---

O J365 IntunePSApp conecta-se diretamente ao **Microsoft Graph** usando permissão mínima (`DeviceManagementApps.ReadWrite.All`), sem nunca armazenar senhas ou *client secrets*.

---

## Quatro Formas de Conectar (**Configurações › Microsoft Intune**)

1. **Com a sua conta (Delegada + PKCE):** autentica no navegador com MFA e Acesso Condicional; o Intune registra nos logs de auditoria qual analista publicou cada pacote. A sessão fica protegida por DPAPI para o seu usuário do Windows.
2. **Certificado deste computador (Aplicativo, sem login):** gera um certificado RSA-2048 cuja chave privada fica protegida dentro do **TPM** (não exportável) ou no repositório CNG do Windows, enviando apenas a chave pública ao registro `J365 IntunePSApp` no Entra ID. Ideal para automações `--batch --publish`.
3. **Registro existente:** cole o **Código de conexão** copiado por outro analista para compartilhar o mesmo registro no Entra ID.
4. **Azure Cloud Shell:** gera o comando pronto para criar o registro via Azure CLI quando o tenant bloqueia o *Microsoft Graph Command Line Tools*.

---

## Opções de Publicação e Proteções

- **Reconhecimento do mesmo produto pela Marca do Pacote:** Todo app publicado grava `J365 package mark: ...` nas observações do Intune. Na publicação, o aplicativo encontra apps existentes do **mesmo produto mesmo que tenham outro nome**, evitando dois apps disputando o Windows Installer nos mesmos dispositivos.
- **Quando o app já existe (`IfExists`):**
  - **Atualizar o app existente:** envia a nova versão do `.intunewin`, atualiza detecção, códigos de retorno e metadados, mantendo as atribuições atuais e o que foi alterado no centro de administração ([abaixo](#o-que-uma-atualização-mantém-320)).
  - **Substituir (`Supersede`):** cria um **app novo** vinculado ao anterior via `mobileAppSupersedence` (`Update` atualizando por cima ou `Replace` desinstalando antes). Permite **implantação gradual grupo a grupo** mantendo a versão anterior pronta para rollback (limite de até 10 apps por cadeia no Intune: desde a 3.2.0, uma cadeia cheia é avisada antes de criar qualquer coisa). Em um pacote que apenas atualiza, mantenha `Update`: com `Replace`, a versão anterior sai antes de o pacote começar, e um dispositivo interrompido nesse ponto deixa de receber a oferta da nova.
  - **Criar outro app** ou **Parar sem publicar**.
  - *(3.2.0)* As versões são comparadas antes de mudar qualquer coisa: a mesma versão publicada de novo atualiza o app dela em vez de incluir outro, e um pacote **mais antigo** que o app do Intune nunca é colocado por cima sem uma pergunta. Um app atualizado mantém as atribuições dele, e quando não tem nenhuma o resultado diz que ninguém o recebe.
- **Atribuições, Exclusão e Delivery Optimization:**
  - Intenções: `Nenhuma` (padrão recomendado), `Disponível`, `Obrigatório` ou `Desinstalar` (atribuições amplas para todos os usuários/dispositivos pedem confirmação explícita).
  - **Grupo de exclusão:** exclui um grupo do Entra ID da atribuição. Ele precisa ter o mesmo tipo de membro da atribuição (usuários ou dispositivos): o Intune ignora a exclusão de um grupo de dispositivos em uma atribuição para usuários, e o contrário.
  - **Grupos salvos:** guarda apelidos amigáveis para IDs de grupos usados com frequência.
  - **Delivery Optimization:** prioridade `Foreground` (primeiro plano) para implantações urgentes.

---

## Quando, e para Quais Dispositivos (Novidade na 3.2.0)

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/publish-assignment.png" alt="Atribuição com início, prazo, filtro e atualização automática" width="100%"></p>

| Campo | Linha de comando | O que o Intune faz |
| --- | --- | --- |
| **Início** | `--available-time "2027-03-15 08:00"` | Um app disponível aparece no Portal da Empresa a partir daí; um obrigatório é baixado a partir daí. Vazio: na hora. |
| **Prazo** | `--deadline "2027-03-20 22:00"` | Um app obrigatório é baixado antes e instalado nessa hora, não antes (removido, em uma atribuição de *desinstalação*). Um app disponível não tem prazo. |
| **Horários em UTC** | `--utc` | Desligado, cada dispositivo lê o horário no próprio relógio: 22:00 é 22:00 em cada filial. |
| **Filtro de atribuição** | `--filter <id>`, `--filter-mode include\|exclude` | Só os dispositivos que atendem ao filtro recebem o app, ou todos menos eles. |
| **Atualizar sozinho quem instalou a versão anterior pelo Portal da Empresa** | `--auto-update` | O usuário não precisa pedir de novo: com o usuário conectado, o Intune instala a versão nova em até duas sincronizações (8 a 16 horas). Só para um app *disponível* que substitui outro. |

- **Como achar o filtro:** no centro de administração do Intune, abra **Administração de locatários › Filtros de atribuição** e o filtro, e cole o endereço da página ou o ID. O mesmo vale para o endereço de um grupo. O aplicativo não lista os filtros, porque lê-los exigiria mais uma permissão no seu tenant.
- **O que é recusado antes do login:** um prazo que já passou ou que vem antes do início, um prazo para um app disponível, e a atualização automática sem substituição.
- **Apps da Microsoft Store** aceitam o prazo e o filtro. O Intune não tem horário de início para eles; por isso, um app com horário de início fica de fora, com aviso, em vez de chegar a todos na hora.

---

## O Que uma Atualização Mantém (3.2.0)

Uma atualização escrevia por cima do que alguém tinha alterado no centro de administração do Intune. Agora a publicação compara o app com o que a última feita neste computador pediu e mantém o que uma pessoa mudou desde então:

| Mantido | Quando |
| --- | --- |
| Nome, descrição, editor, desenvolvedor, proprietário, endereços | Estão diferentes do que foi publicado. Um nome que termina com o número da versão anterior dá lugar ao do pacote. |
| Linhas acrescentadas às observações | Sempre, abaixo das do aplicativo. |
| Windows mínimo, reinicialização, tempo de instalação, espaço livre em disco, *Permitir desinstalação disponível* | O pacote não pede um valor novo para eles. |
| Códigos de retorno, regras de requisito, dispositivos ARM64 acrescentados a um app x64 | Foram acrescentados ou alterados lá. |
| Verificação da assinatura do script de detecção | O script da versão nova também está assinado. |

A saída diz o nome de cada um: `Kept as it is in the Intune admin center: description, return code 1234 (success).` O que o próprio pacote mudou vai para o app. Sem o pacote anterior neste computador, não dá para saber quem escreveu um texto: entram os do pacote, e a saída lista o que eles trocaram.

---

## Um Aplicativo, Vários Apps: x64 e ARM64, Computador e Usuário (3.2.0)

A edição x64 e a ARM64 de um aplicativo, ou a do computador inteiro e a de cada usuário, não são versões uma da outra. Atualizar uma com o pacote da outra tiraria o aplicativo dos dispositivos da primeira.

- Só um app para os **mesmos dispositivos e o mesmo tipo de usuário** é uma versão anterior. Os outros são informados e ficam como estão, e o app novo é criado ao lado deles.
- A janela de publicação os lista por último, dizendo para quem são: *Trocar "7-Zip" (versão 26.02), que é para outros dispositivos ou usuários: ARM64 · todo o computador*. Nenhum vem selecionado.
- Para trocar um deles de propósito, escolha-o na janela ou execute o script do pacote com `-AppId <id>`.

---

## Uma Publicação que Resiste à Rede (3.2.0)

- Uma queda depois do envio não joga o envio fora: a renovação do login, a alteração do app, a substituição e a atribuição são pedidas de novo, e o que pode já ter sido feito é conferido antes no Intune.
- **Cancelar** remove o app que foi criado, mesmo quando o Intune pede para esperar, e diz o nome do que não pôde ser removido. Nas últimas etapas, com a versão nova já no Intune, a substituição e a atribuição são concluídas em vez de ficarem pela metade.
- O resultado é gravado assim que o conteúdo fica ativo: fechar a janela nesse momento não deixa mais no Intune um app que o pacote desconhece.
- Quando o Intune não diz se o app foi criado ou alterado, o resultado diz exatamente isso, e o que conferir.
- O resultado separa *publicado*, *publicado sem a atribuição* e *publicado sem a substituição*, com o motivo e o que fazer.
- Uma função ativada no **Privileged Identity Management** depois do login vale a partir do próximo pedido: não é preciso entrar de novo.
- Pacotes grandes seguem em quatro blocos por vez, também no Windows PowerShell 5.1, e os que passam de 2 GB chegam inteiros (as versões anteriores paravam depois do primeiro bloco).

---

## Acompanhamento pelo *Status no Intune*

Clique em **Status** no cartão de qualquer pacote publicado (ou na etapa 8) para consultar os relatórios reais do tenant:
- Cartões interativos de **Instalado**, **Com falha**, **Pendente**, **Não instalado** e **Não aplicável** — clique em qualquer cartão ou pesquise para filtrar dispositivos na hora.
- Exibe **Atribuições** (incluindo grupos excluídos e, desde a 3.2.0, o filtro, o início, o prazo com o relógio dele e a atualização automática) e cadeias de **Substituição**.
- Traduz códigos hexadecimais e erros do MSI/PSADT (`0x87D1041C`, `0x87D30065`, `0x87D30067`, `1601`, `1603`, `1618`, `1624`, `1625`, `1638`, `1639`, `60001`, `69001`, `69002`, etc.) em causas claras, com botão **Exportar CSV**.
- *(3.2.0)* O mesmo na linha de comando, em JSON: `J365.IntunePSApp.exe --status <pasta do pacote|project.json|ID do app> | Out-Host` mostra as atribuições, a substituição, a contagem de dispositivos e cada falha com o que o código dela significa.

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 7. Empacotamento em Lote e Kits Reutilizáveis](Empacotamento-em-Lote-e-Kits.md) | [Início da Wiki](Inicio-PT.md) | [9. Assinatura de Scripts e App Control →](Assinatura-de-Scripts-e-App-Control.md) |
