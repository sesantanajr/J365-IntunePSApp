## J365 IntunePSApp 3.0.9 — Ajuste fino / Fine-tuning

### Português

A 3.0.9 mantém o que a 3.0.8 trouxe para os pacotes e para o Intune — as 23 ações prontas, a detecção por nome e arquivo, as novas opções de publicação, a verificação e a assinatura de scripts, os 254 aplicativos curados — e retira o que não cabia numa ferramenta de empacotamento.

- **Download de cerca de 60 MB de novo.** A suíte offline de 250 MB (PowerShell 7, PSScriptAnalyzer, Pester, WiX, 7-Zip, lessmsi, um toolkit de pré-lançamento e uma cópia do banco de dados) saiu; o PSAppDeployToolkit e o banco de dados são baixados no primeiro uso, como na 3.0.7. O que a 3.0.8 deixou ao lado do executável (`bundled`, `runtime`, `LICENSES`, `bundle-manifest.json`) é removido na primeira abertura.
- **Saíram:** *Kits Corporativos Prontos* e *Proactive Remediations (20)* da tela inicial, o conversor de portátil para MSI, o canal de pré-lançamento do PSAppDeployToolkit, o pacote MSIX e o workflow da Microsoft Store, os testes Pester gravados em todo pacote, a nota e o nome "Defender Shield" da verificação de scripts, e as opções `--doctor` e `--sign`. Os seus kits de lote (`.j365batch.json`) continuam.
- **O PSAppDeployToolkit 4.1.8 aparece como 4.1.8** (a 3.0.8 mostrava "4.1.8-alpha1" por ler uma linha comentada do manifesto). Só versões estáveis são baixadas.
- **Assinatura de scripts corrigida:** o script do pacote e o script de detecção são assinados antes de o `.intunewin` ser fechado (o Intune recebia o de detecção sem assinatura), com carimbo de data/hora; a verificação de assinatura do Intune só é ligada quando você a escolhe na janela *Publicar*; o guia exportado com o `.cer` usa perfis que existem no Intune.
- **Publicação pelo Windows PowerShell 5.1**, como na 3.0.7, e confirmação antes de uma atribuição de desinstalação para todos os usuários ou dispositivos, como já havia para a obrigatória.
- **Correções:** regras de firewall (portas TCP/UDP, regras de saída, remoção pelo nome exato), instalação de uma fonte em uso, detecção por arquivo, parâmetros silenciosos que eram palpites, verificação de scripts sem alarmes falsos e o certificado escolhido mantido nas Configurações.

---

### English

3.0.9 keeps what 3.0.8 added to packages and to Intune — the 23 ready-made actions, name-and-file detection, the new publishing options, script checking and signing, the 254 curated applications — and takes back what did not belong in a packaging tool.

- **About 60 MB again.** The 250 MB offline suite (PowerShell 7, PSScriptAnalyzer, Pester, WiX, 7-Zip, lessmsi, a preview toolkit and a copy of the database) is gone; PSAppDeployToolkit and the database download on first use, as in 3.0.7. What 3.0.8 left next to the executable (`bundled`, `runtime`, `LICENSES`, `bundle-manifest.json`) is removed on the first start.
- **Removed:** *Enterprise Starter Kits* and *Proactive Remediations (20)* of the home screen, the portable-to-MSI wrapper, the preview channel of PSAppDeployToolkit, the MSIX package and the Microsoft Store workflow, the Pester tests written into every package, the score and the "Defender Shield" name of the script check, and `--doctor` and `--sign`. Your own batch kits (`.j365batch.json`) stay.
- **PSAppDeployToolkit 4.1.8 shows as 4.1.8** (3.0.8 showed "4.1.8-alpha1" from a commented line of the manifest). Only stable releases are downloaded.
- **Script signing fixed:** the package script and the detection script are signed before the `.intunewin` is sealed (Intune received the detection script unsigned), with a timestamp; the Intune signature check is turned on only when you choose it in *Publish*; the guide exported with the `.cer` uses profiles that exist in Intune.
- **Publication with Windows PowerShell 5.1**, as in 3.0.7, and a confirmation before an uninstall assignment to all users or devices, as for a required one.
- **Fixes:** firewall rules (TCP/UDP ports, outbound rules, removal by exact name), installing a font in use, file detection, silent switches that were guesses, a script check without false alarms, and the chosen certificate kept in Settings.

### Download

- `J365-IntunePSApp-3.0.9-win-x64.zip`: extraia e execute `J365.IntunePSApp.exe` / extract and run the portable application.
- `J365-IntunePSApp-3.0.9-source.zip`: código-fonte / source code.
- `SHA256SUMS.txt`: verificações SHA-256 / SHA-256 checksums.

Já tem o J365 IntunePSApp? Em **Configurações > Geral > Verificar agora** ele baixa e instala esta versão. / Already using it? **Settings > General > Check now** downloads and installs this version.

Baseado no PSAppDeployToolkit. Criado por Sérgio Sant'Ana Junior — Jornada 365.
