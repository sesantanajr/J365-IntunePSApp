<p align="center">
  <a href="Home.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/assets/wiki-hero-pt-BR.svg" alt="Wiki Oficial e Manual Técnico — J365 IntunePSApp" width="100%">
</p>

<p align="center">
  <a href="https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.2.0/J365-IntunePSApp-3.2.0-win-x64.zip"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/assets/download-pt-BR.svg" alt="Baixar J365 IntunePSApp 3.2.0 — Windows x64" width="360"></a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/assets/metrics-pt-BR.svg" alt="Principais Métricas do J365 IntunePSApp" width="100%">
</p>

> [!TIP]
> **Novo no J365 IntunePSApp?** Comece pelo **[Capítulo 1 — Início Rápido e Primeira Execução](Inicio-Rapido.md)** para preparar o ambiente portátil (~70 MB) em menos de um minuto, ou vá direto ao **[Capítulo 4 — Motor de Instalação e Desinstalação](Motor-de-Instalacao-e-Desinstalacao.md)** para ver como as instalações silenciosas e as atualizações limpas são garantidas sob `NT AUTHORITY\SYSTEM`.

## Novidades da 3.2.0

| | |
| --- | --- |
| **Todos os pacotes atualizados de uma vez** | Um botão (ou `--update-packages`) gera e publica a versão nova de cada pacote que tem uma, com as próprias mensagens, ações e detecção: [capítulo 7](Empacotamento-em-Lote-e-Kits.md). |
| **Só onde o app já existe** | Uma atualização pode ser atribuída a todos os dispositivos: o Intune responde *Não aplicável* onde não há o que atualizar: [capítulo 5](Regras-de-Deteccao-e-Marca-do-Pacote.md). |
| **Quando, e para quais dispositivos** | Início, prazo, filtro de atribuição e a atualização automática de quem instalou pelo Portal da Empresa: [capítulo 8](Publicacao-no-Intune-e-Substituicao.md). |
| **O que você mudou no Intune fica** | Uma atualização mantém os textos, os códigos de retorno e os requisitos alterados no centro de administração, e nunca põe um pacote x64 por cima do app ARM64: [capítulo 8](Publicacao-no-Intune-e-Substituicao.md#o-que-uma-atualização-mantém-320). |
| **Uma só ordem de versões** | `1.2.3 (64-bit)` ou `5.0 (Build 1234)` não fazem mais um aplicativo instalado parecer ausente (`0x87D1041C`): [capítulo 5](Regras-de-Deteccao-e-Marca-do-Pacote.md). |
| **Nada se perde** | Os downloads continuam de onde pararam, o pacote aberto fica guardado e a publicação sobrevive a uma queda da rede: [capítulo 3](Fluxo-de-Empacotamento.md). |
| **Uma linha de comando confiável** | Uma opção que não existe, está repetida ou não tem efeito interrompe o comando, e a correta é sugerida; o `--status` lê um app publicado: [capítulo 10](Linha-de-Comando-e-Automacao.md). |

Todas as mudanças, uma a uma: [Changelog](https://github.com/sesantanajr/J365-IntunePSApp/blob/main/CHANGELOG.md).

---

## Manual Técnico e de Administração Completo (13 Capítulos)

<table>
  <tr>
    <td width="50%" valign="top">
      <h3>1. <a href="Inicio-Rapido.md">Início Rápido e Primeira Execução</a></h3>
      Requisitos de sistema, modo portátil vs instalado por usuário, verificação automática do PSAppDeployToolkit 4 e <code>IntuneWinAppUtil</code>, pastas e seu primeiro pacote.
    </td>
    <td width="50%" valign="top">
      <h3>2. <a href="Catalogo-e-Analise-de-Instaladores.md">Catálogo e Análise de Instaladores</a></h3>
      Mais de 17.500 apps winget com links validados diariamente, downloads que continuam de onde pararam, <b>338 perfis corporativos curados</b>, Microsoft Store ao vivo, <code>MsiReader.Inspect</code> e 15+ famílias de EXE.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>3. <a href="Fluxo-de-Empacotamento.md">Fluxo de Empacotamento em 8 Etapas</a></h3>
      Guia completo das etapas 1 a 8: instalador, metadados do Portal da Empresa, modo silencioso vs com notificação, ações, remoção, detecção, visual, validação pré-build, Sandbox e a biblioteca de pacotes.
    </td>
    <td width="50%" valign="top">
      <h3>4. <a href="Motor-de-Instalacao-e-Desinstalacao.md">Motor de Instalação e Desinstalação</a></h3>
      Escopos Electron NSIS <code>/S /allusers</code> vs <code>/currentuser</code>, transformações <code>.mst</code>, remoção de MSI oculto no registro, espera <code>1618</code> e códigos <code>69001</code>/<code>69002</code>.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>5. <a href="Regras-de-Deteccao-e-Marca-do-Pacote.md">Regras de Detecção e Marca do Pacote</a></h3>
      Detecção por <code>Registro</code>, <code>Código MSI</code>, <code>Arquivo</code> e <code>RegistryAndFile</code>, uma só ordem de versões, pacotes que só atualizam, resgate de <code>DisplayVersion</code> vazio e <code>ReinstallRound</code>.
    </td>
    <td width="50%" valign="top">
      <h3>6. <a href="Acoes-Prontas.md">23 Ações Prontas do PSADT 4</a></h3>
      Registro de máquina e <code>HKCU</code> de todos os usuários, serviços, Firewall TCP/UDP, certificados, atualização de fontes em uso, remoção de AppX, dependências e auditoria estática.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>7. <a href="Empacotamento-em-Lote-e-Kits.md">Empacotamento em Lote e Kits</a></h3>
      Geração autônoma de dezenas de apps winget e Microsoft Store, kits reutilizáveis <code>.j365batch.json</code>, a atualização de todos os pacotes de uma vez, pré-download N+1 em segundo plano e relatórios CSV.
    </td>
    <td width="50%" valign="top">
      <h3>8. <a href="Publicacao-no-Intune-e-Substituicao.md">Publicação no Intune e Substituição</a></h3>
      4 modos de login Entra ID (incluindo certificado no TPM), upload criptografado em blocos no Azure, início e prazo, filtros de atribuição, grupos excluídos, <i>supersedence</i> em ondas e status por dispositivo.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>9. <a href="Assinatura-de-Scripts-e-App-Control.md">Assinatura de Scripts e App Control</a></h3>
      Assinatura Authenticode SHA-256 com carimbo RFC 3161 antes de lacrar o <code>.intunewin</code> para <code>AllSigned</code>, AppLocker e WDAC, e guia OMA-URI de Editores Confiáveis.
    </td>
    <td width="50%" valign="top">
      <h3>10. <a href="Linha-de-Comando-e-Automacao.md">Linha de Comando e Automação CI/CD</a></h3>
      Automação sem interface com <code>--analyze</code>, <code>--build</code>, <code>--batch</code>, <code>--update-packages</code>, <code>--status</code>, <code>--audit</code>, <code>--catalog-search</code>, códigos de saída e exemplos para pipelines CI/CD.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>11. <a href="Arquitetura-e-Seguranca.md">Arquitetura e Modelo de Segurança</a></h3>
      Motor <code>Core/</code> desacoplado da UI, validação AST PowerShell 5.1, scripts auxiliares 100% ASCII, proteção contra Zip-Slip, pilha de sombra CET e zero telemetria.
    </td>
    <td width="50%" valign="top">
      <h3>12. <a href="Solucao-de-Problemas-e-Codigos-de-Erro.md">Solução de Problemas e Códigos de Erro</a></h3>
      Dicionário completo de códigos J365 (<code>69001</code>–<code>69002</code>), PSADT 4 (<code>60001</code>–<code>60012</code>), Windows Installer (<code>1601</code>–<code>1639</code>, <code>3010</code>) e IME (<code>0x87D1041C</code>, <code>0x87D30065</code>, <code>0x87D30067</code>), e o que cada mensagem do aplicativo pede.
    </td>
  </tr>
  <tr>
    <td colspan="2" valign="top">
      <h3>13. <a href="Perguntas-Frequentes.md">Perguntas Frequentes (FAQ)</a></h3>
      Respostas sobre pacotes PSADT puros sem lock-in, arquitetura portátil de ~70 MB, compatibilidade PowerShell 5.1, apps Electron por usuário vs máquina, substituição e Smart App Control.
    </td>
  </tr>
</table>

---

## Fluxo de Empacotamento e Publicação de Ponta a Ponta

```mermaid
flowchart LR
  A["1. Entrada
MSI / EXE · Winget · Store"] --> B["2. Motor de Análise
MsiReader · PE/SFX · 338 Curados"]
  B --> C["3. Editor (8 Etapas) ou CLI
23 Ações · Visual · Auditoria"]
  C --> D["4. Assinar e Lacrar
PSADT 4 · Authenticode · .intunewin"]
  D --> E["5. Validar e Publicar
Sandbox · Graph API · Status"]
```

---

## Links Rápidos e Outros Idiomas

- **🇺🇸 English:** **[Wiki Home (English)](Home.md)** — complete 13-chapter technical manual in English.
- **Última Versão (`v3.2.0`):** [Baixar ZIP Portátil (~70 MB)](https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.2.0/J365-IntunePSApp-3.2.0-win-x64.zip) · [Notas da Versão](https://github.com/sesantanajr/J365-IntunePSApp/releases/tag/v3.2.0) · [SHA256SUMS.txt](https://github.com/sesantanajr/J365-IntunePSApp/releases/download/v3.2.0/SHA256SUMS.txt)
- **Documentação do Repositório:** [README (PT-BR)](https://github.com/sesantanajr/J365-IntunePSApp/blob/main/README.pt-BR.md) · [README (EN)](https://github.com/sesantanajr/J365-IntunePSApp) · [Changelog](https://github.com/sesantanajr/J365-IntunePSApp/blob/main/CHANGELOG.md) · [Relatar um Problema](https://github.com/sesantanajr/J365-IntunePSApp/issues)
