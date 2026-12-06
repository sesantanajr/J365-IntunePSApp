<p align="center">
  <a href="Script-Signing-and-App-Control.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 9: Assinatura de Scripts e App Control**

# 9. Assinatura de Scripts e App Control

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/components.png" alt="Configurações — Componentes e certificado de assinatura de scripts" width="100%"></p>

> [!WARNING]
> **Antes de Ativar a Verificação de Assinatura no Intune (`EnforceSignatureCheck`):** Os endpoints gerenciados precisam confiar tanto na **Autoridade Certificadora Raiz** quanto no certificado em **Editores Confiáveis** (`Cert:\LocalMachine\TrustedPublisher`). Use **Exportar .cer e guia do Intune** nas Configurações para gerar o perfil OMA-URI exato.

---

Ambientes que exigem política PowerShell `AllSigned`, **AppLocker** ou **App Control for Business (WDAC)** precisam que tanto o `Invoke-AppDeployToolkit.ps1` quanto o script de detecção (`Detection_<App>.ps1`) estejam assinados com **Authenticode SHA-256**.

---

## Como Funciona a Assinatura no J365 IntunePSApp

1. Acesse **Configurações › Componentes › Assinatura de scripts**.
2. Escolha um **certificado de assinatura de código** do repositório do Windows (`Cert:\CurrentUser\My` ou `Cert:\LocalMachine\My`) ou clique em **Criar certificado autoassinado** (RSA-3072) para homologação ou PKI interna.
3. Ative **Assinar os scripts dos novos pacotes** (ou marque na etapa 8 de cada pacote).
4. Durante a geração (`PackageBuilder.BuildAsync`):
   - Tanto `Package\Invoke-AppDeployToolkit.ps1` quanto `Package\Detection_<App>.ps1` recebem assinatura **Authenticode SHA-256** com **carimbo de data/hora RFC 3161** (`http://timestamp.digicert.com`) **antes** da cópia para a pasta `Intune\` e **antes** do fechamento do `.intunewin`.

---

## Distribuindo o Certificado aos Dispositivos pelo Intune

Clique em **Exportar .cer e guia do Intune** em **Configurações › Componentes**. O aplicativo salva o `.cer` público junto com um guia passo a passo contendo os perfis exatos que existem no Intune:

1. **Autoridade Raiz Confiável (para certificados autoassinados ou CA interna):**
   - Perfil do Intune: *Modelos › Certificado confiável* -> **Repositório de certificados do computador - Raiz**.
2. **Editores Confiáveis (`TrustedPublisher`, exigido por `AllSigned` e `EnforceSignatureCheck`):**
   - Como o modelo *Certificado confiável* do Intune não possui a loja *Trusted Publishers*, crie um perfil *Modelos › Personalizado* (OMA-URI) usando o CSP documentado `RootCATrustedCertificates`:
   - **OMA-URI:** `./Device/Vendor/MSFT/RootCATrustedCertificates/TrustedPublisher/<IMPRESSAO_DIGITAL>/EncodedCertificate`
   - **Tipo de dados:** `String` (conteúdo Base64 do `.cer` — já entregue pronto no guia exportado!).

> **Importante:** Na janela *Publicar no Intune*, só marque **Exigir a verificação de assinatura do script de detecção** (`enforceSignatureCheck`) **depois** que os dispositivos já tiverem recebido o certificado em *Editores Confiáveis*. Caso contrário, o Intune recusará o script de detecção e informará o aplicativo como não instalado.

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 8. Publicação no Intune e Substituição](Publicacao-no-Intune-e-Substituicao.md) | [Início da Wiki](Inicio-PT.md) | [10. Linha de Comando e Automação CI/CD →](Linha-de-Comando-e-Automacao.md) |
