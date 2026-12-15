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
| **`1618`** | `0x80070652` | **Outra instalação já estava em andamento** (mutex `_MSIExecute` ocupado). Marcado como `Retry` — o Intune repete em 5 minutos. |
| **`1624`** | `0x80070658` | **Erro ao aplicar transformação `.mst`.** Confirme se o `.mst` pertence exatamente a esta versão do MSI e está incluído no pacote (a 3.0.10 resolve caminhos relativos `.mst` automaticamente). |
| **`1625`** | `0x80070659` | **Instalação bloqueada por política do sistema.** Verifique AppLocker, Políticas de Restrição de Software ou GPOs do Windows Installer. |
| **`1638`** | `0x80070666` | **Outra versão deste produto já está instalada.** Ative a remoção de versões anteriores na etapa 5 ou adicione `1638` aos códigos extras de sucesso. |
| **`1639`** | `0x80070667` | **Argumento inválido na linha de comando do MSI.** Revise as propriedades extras do MSI na etapa 2 (aspas ou `/i` colado). |
| **`2`** | `0x80070002` | **Código de saída 2 ("Arquivo não encontrado").** Se o log do PSADT existe no dispositivo, veio do instalador (falta arquivo `.cab`/config -> ative *Incluir todos os arquivos da pasta do instalador*). Se não existe, o IME não conseguiu iniciar o pacote. |

### Códigos do Intune Management Extension (IME)
| Código Hex | Significado e Como Resolver |
| --- | --- |
| **`0x87D1041C`** | **Não detectado após instalar.** O instalador retornou `0`, mas o `Detection_<App>.ps1` não encontrou o app. Confira o nome em *Ver correspondências neste PC*, a arquitetura (`%ProgramFiles%` vs `%ProgramFiles(x86)%`) ou a confiança do certificado se `EnforceSignatureCheck` estiver ativo. |
| **`0x87D30065`** | **Tempo esgotado no download do `.intunewin`.** Verifique estabilidade da rede, limites de proxy ou Delivery Optimization no dispositivo. |
| **`0x87D30067`** | **Falha ao descriptografar ou preparar o `.intunewin`.** Republique o pacote ou verifique inspeção SSL / cache de proxy corrompendo blocos do Azure Storage. |

---

| Anterior | Início | Próximo |
| :--- | :---: | ---: |
| [← 11. Arquitetura e Modelo de Segurança](Arquitetura-e-Seguranca.md) | [Início da Wiki](Inicio-PT.md) | [13. Perguntas Frequentes (FAQ) →](Perguntas-Frequentes.md) |
