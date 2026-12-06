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
  - **Atualizar o app existente:** envia a nova versão do `.intunewin`, atualiza detecção, códigos de retorno e metadados, mantendo as atribuições atuais.
  - **Substituir (`Supersede`):** cria um **app novo** vinculado ao anterior via `mobileAppSupersedence` (`Update` atualizando por cima ou `Replace` desinstalando antes). Permite **implantação gradual grupo a grupo** mantendo a versão anterior pronta para rollback (limite de até 10 apps por cadeia no Intune).
  - **Criar outro app** ou **Parar sem publicar**.
- **Atribuições, Exclusão e Delivery Optimization:**
  - Intenções: `Nenhuma` (padrão recomendado), `Disponível`, `Obrigatório` ou `Desinstalar` (atribuições amplas para todos os usuários/dispositivos pedem confirmação explícita).
  - **Grupo de exclusão:** exclui um grupo do Entra ID da atribuição.
  - **Grupos salvos:** guarda apelidos amigáveis para IDs de grupos usados com frequência.
  - **Delivery Optimization:** prioridade `Foreground` (primeiro plano) para implantações urgentes.

---

## Acompanhamento pelo *Status no Intune*

Clique em **Status** no cartão de qualquer pacote publicado (ou na etapa 8) para consultar os relatórios reais do tenant:
- Cartões interativos de **Instalado**, **Com falha**, **Pendente**, **Não instalado** e **Não aplicável** — clique em qualquer cartão ou pesquise para filtrar dispositivos na hora.
- Exibe **Atribuições** (incluindo grupos excluídos) e cadeias de **Substituição**.
- Traduz códigos hexadecimais e erros do MSI/PSADT (`0x87D1041C`, `0x87D30065`, `0x87D30067`, `1601`, `1603`, `1618`, `1624`, `1625`, `1638`, `1639`, `60001`, `69001`, `69002`, etc.) em causas claras, com botão **Exportar CSV**.

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 7. Empacotamento em Lote e Kits Reutilizáveis](Empacotamento-em-Lote-e-Kits.md) | [Início da Wiki](Inicio-PT.md) | [9. Assinatura de Scripts e App Control →](Assinatura-de-Scripts-e-App-Control.md) |
