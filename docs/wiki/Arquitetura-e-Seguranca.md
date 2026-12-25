<p align="center">
  <a href="Architecture-and-Security.md">🇺🇸 English</a> · <strong>🇧🇷 Português (Brasil)</strong>
</p>

> [Início da Wiki](Inicio-PT.md) › **Capítulo 11: Arquitetura e Modelo de Segurança**

# 11. Arquitetura e Modelo de Segurança

<p align="center"><img src="https://raw.githubusercontent.com/sesantanajr/J365-IntunePSApp/main/docs/screenshots/pt-BR/about.png" alt="Detalhes de arquitetura e versão do J365 IntunePSApp" width="100%"></p>

> [!NOTE]
> **Scripts Auxiliares 100% ASCII:** os scripts de detecção e de requisito, o `Publish-ToIntune.ps1` e o `Sandbox-Test.ps1` codificam acentos como `[char]0xXXXX` para que o Windows PowerShell 5.1 nunca interprete incorretamente UTF-8 sem BOM em diferentes localidades do Windows.

---

O **J365 IntunePSApp** separa estritamente a interface gráfica (`Views/`) do motor de empacotamento (`Core/`), validado a cada alteração por **1.274 testes automatizados no Windows** e análise estática **CodeQL**.

---

## Visão Geral da Arquitetura

```mermaid
flowchart TB
    subgraph Entradas["Entradas e Base de Conhecimento"]
        I1["Instalador Local (.msi / .exe)"]
        I2["Banco Diário Winget (~17,5 mil apps)"]
        I3["Curadoria Embutida (338 apps corporativos)"]
        I4["API ao Vivo Microsoft Store (winGetApp)"]
    end

    subgraph Nucleo["src/IntunePSApp/Core (Motor Independente de UI)"]
        C1["MsiReader (msi.dll) e InstallerAnalyzer"]
        C2["CatalogService, Http.DownloadAsync e VersionUtil"]
        C3["PackageBuilder, PackageUpdater e PackageRevision"]
        C4["ScriptGenerator e ActionCatalog (23 ações)"]
        C5["SecurityAuditor (SEC001-007) e PackageSigner"]
        C6["IntuneWinBuilder (IWAU + Nativo AES-256/HMAC)"]
        C7["IntuneConnection (PKCE / Cert TPM) e IntuneAppStatus"]
    end

    subgraph Saidas["Entregas e Publicação"]
        O1["Package\ (PSAppDeployToolkit v4 + Scripts Assinados)"]
        O2["Intune\ (.intunewin + Detecção e Requisito ASCII + Guia)"]
        O3["Validação Descartável no Windows Sandbox"]
        O4["Microsoft Intune (Win32 / Substituição / Store)"]
    end

    Entradas --> C1 & C2
    C1 & C2 --> C3
    C3 --> C4 --> C5 --> C6
    C6 --> O1 & O2
    O2 --> O3 & C7
    C7 --> O4
```

---

## Princípios de Segurança e Engenharia

1. **Pacote PSAppDeployToolkit v4 Padrão — Sem Lock-in:** Tudo o que vai para os dispositivos é um pacote legível e oficial do PSAppDeployToolkit v4; nenhum agente proprietário é instalado nos endpoints.
2. **Prevenção contra Injeção de PowerShell:** Todos os valores configurados passam por `ScriptGenerator.Lit` (escapando aspas simples ASCII e tipográficas) e o script completo é validado pelo parser oficial do **Windows PowerShell 5.1** antes de aprovar a geração.
3. **Scripts Auxiliares e de Detecção 100% ASCII:** `Detection_<App>_<Versão>.ps1`, `Requirement_<App>_<Versão>.ps1`, `Publish-ToIntune.ps1` e `Sandbox-Test.ps1` usam exclusivamente caracteres ASCII de 7 bits (convertendo acentos em `[char]0xXXXX`), eliminando falhas de codificação ANSI no PowerShell 5.1.
4. **Cadeia de Suprimentos e Verificação Criptográfica:**
   - Assinatura Authenticode e editor conferidos via `WinVerifyTrust` para o PSAppDeployToolkit e para o `IntuneWinAppUtil.exe`.
   - Conferência obrigatória de **SHA-256** em todos os downloads do catálogo e nas auto-atualizações. Um download que continua só é aceito quando o servidor confirma que o arquivo ainda é o mesmo (`If-Range`), e o hash é sempre o do arquivo inteiro.
   - Proteção contra **Zip-Slip** na extração de arquivos `.zip` e `.7z` (`ArchiveHelper`).
   - Compilação com `<Deterministic>true</Deterministic>`, `<CETCompat>true</CETCompat>`, executável único não comprimido, `SHA256SUMS.txt` e **atestado criptográfico de procedência (GitHub Attestation)**.
5. **Conexão Entra ID de Privilégio Mínimo e Zero Segredos:**
   - Uma única permissão no Microsoft Graph: `DeviceManagementApps.ReadWrite.All`.
   - Login delegado com **PKCE** e cache protegido por **DPAPI** para o usuário atual do Windows.
   - Modo certificado com chave privada RSA-2048 **não exportável selada no TPM** do computador (assinando declarações JWT PS256 curtas — sem *client secrets*).
6. **Consistência de Revisão (`PackageRevision`):** o `build-revision.json` registra a impressão digital das opções geradas; qualquer edição bloqueia testes e publicação até que o pacote seja regerado.
7. **Uma Regra, Um Lugar (3.2.0):** aquilo em que várias partes precisam concordar é escrito uma vez só. A ordem de versões (`VersionUtil.Key`) gera o PowerShell do pacote, da detecção e da publicação e é compilada no gerador do banco de dados; os alvos que nenhum pacote pode apagar ficam em `ProtectedTargets`; as opções da linha de comando, os valores delas e os erros de digitação que elas pegam ficam em `CommandLine`.
8. **Recusar ou Dizer, Nunca Adivinhar (3.2.0):** uma opção, um destino, um campo ou um valor de kit desconhecido para o comando com as opções que existem, e o mesmo vale para uma opção repetida ou sem efeito. O que o Intune não faz para um app é avisado e fica de fora. Uma etapa que falhou depois de outra ter dado certo (um app criado e não atribuído) tem um resultado próprio.
9. **O Trabalho Não se Perde (3.2.0):** o `RecoveryDraft` guarda o pacote aberto, o `LongWork` segura a saída do Windows e a suspensão do computador enquanto algo roda, e o `SingleInstance` entrega uma segunda abertura à janela já aberta. Arquivos em um servidor são lidos fora da janela, que continua respondendo.
10. **O Que Alguém Escreveu Fica (3.2.0):** a atualização de um app no Intune mantém os textos, os códigos de retorno e os requisitos alterados no centro de administração, e diz quais são. Um app para outros dispositivos ou para outro tipo de usuário nunca é sobrescrito, e um pacote publicado em um tenant nunca vai para outro. A atualização do J365 IntunePSApp mantém um `README` ou uma política que a empresa colocou ao lado do executável, e um rascunho antigo nunca substitui um projeto mais novo.

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 10. Linha de Comando e Automação CI/CD](Linha-de-Comando-e-Automacao.md) | [Início da Wiki](Inicio-PT.md) | [12. Solução de Problemas e Códigos de Erro →](Solucao-de-Problemas-e-Codigos-de-Erro.md) |
