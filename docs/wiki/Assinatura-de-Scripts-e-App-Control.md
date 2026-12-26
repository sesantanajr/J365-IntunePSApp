<p align="center">
  <a href="Script-Signing-and-App-Control.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 9: Assinatura de Scripts e App Control**

# 9. Assinatura de Scripts e App Control

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/components.png" alt="Configurações — Componentes e certificado de assinatura de scripts" width="100%"></p>

> [!WARNING]
> **Antes de Ativar a Verificação de Assinatura no Intune (`EnforceSignatureCheck`):** Os endpoints gerenciados precisam confiar tanto na **Autoridade Certificadora Raiz** quanto no certificado em **Editores Confiáveis** (`Cert:\LocalMachine\TrustedPublisher`). Use **Exportar .cer e guia do Intune** nas Configurações para gerar o perfil OMA-URI exato.

---

Ambientes que exigem política PowerShell `AllSigned`, **AppLocker** ou **App Control for Business (WDAC)** precisam que todo script que roda nos dispositivos esteja assinado com **Authenticode SHA-256**: o de implantação e os que o Intune executa.

---

## Como Funciona a Assinatura no J365 IntunePSApp

1. Acesse **Configurações › Componentes › Assinatura de scripts**.
2. Escolha um **certificado de assinatura de código** do repositório do Windows (`Cert:\CurrentUser\My` ou `Cert:\LocalMachine\My`) ou clique em **Criar certificado autoassinado** (RSA-3072) para homologação ou PKI interna.
3. Ative **Assinar os scripts dos novos pacotes** (ou marque na etapa 8 de cada pacote).
4. Durante a geração (`PackageBuilder.BuildAsync`):
   - Todo script que roda nos dispositivos recebe assinatura **Authenticode SHA-256** com **carimbo de data/hora RFC 3161** (`http://timestamp.digicert.com`, a não ser que você escolha outro servidor) **antes** do fechamento do `.intunewin`:

     | Script | Quando existe |
     | --- | --- |
     | `Package\Invoke-AppDeployToolkit.ps1` | Sempre |
     | `Intune\Detection_<App>_<Versão>.ps1` | Sempre |
     | `Intune\Requirement_<App>_<Versão>.ps1` | Em um pacote que apenas atualiza *(3.2.0)* |
     | `Package\SupportFiles\J365-UserCleanup.ps1` | Quando o pacote remove cópias instaladas para um usuário |

   - `Valid` e `UnknownError` (assinatura válida de um certificado autoassinado que ainda não está na Raiz deste computador) são aceitos. Um script que não pôde ser assinado (nenhum certificado escolhido, um certificado que sumiu ou não confiável) é um **aviso da geração**, e o pacote é criado sem essa assinatura.
   - O **carimbo de data/hora** é o que mantém uma assinatura válida depois que o certificado vence. Quando o servidor não pode ser alcançado, os scripts são assinados sem ele e, desde a 3.2.0, o pacote avisa, com o dia em que os dispositivos deixam de aceitá-los: gere de novo quando o servidor responder.

---

## Distribuindo o Certificado aos Dispositivos pelo Intune

Clique em **Exportar .cer e guia do Intune** em **Configurações › Componentes**. O aplicativo salva o `.cer` público junto com um guia passo a passo (`<nome do .cer>.Intune-Guide.txt`) contendo os perfis exatos que existem no Intune:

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
