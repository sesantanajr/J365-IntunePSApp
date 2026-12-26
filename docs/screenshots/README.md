# Screenshots — J365 IntunePSApp 3.2.0

Unmodified PNG captures rendered by the application itself (its `--snapshot` mode), in English (`en/`) and Portuguese (`pt-BR/`), used by the [README](../../README.md) and the user guide ([English](../USER-GUIDE.md), [Português](../USER-GUIDE.pt-BR.md)).

They show a fictitious company, *Contoso*, with an isolated data folder (`C:\Users\Public\J365-Docs`): the official MSI of Google Chrome analysed and really packaged, two packages made before from earlier versions of the Azure CLI and of Node.js (so *Home* and *My packages* have updates to offer), and a **sample** Microsoft Intune connection. Nothing was published: sign-in and Microsoft Graph pointed to a closed local port, and the tenant and application IDs shown do not exist. The apps of the same name in the publishing dialog and the status window (devices, users, groups) are samples of the capture mode.

## Regenerate

```powershell
# in PowerShell 7 (pwsh)
dotnet build src/IntunePSApp -c Release
.\tools\Render-Screenshots.ps1 -Installer <googlechromestandaloneenterprise64.msi> -Search "Google Chrome" -Extra <azure-cli-…-x64.msi>, <node-v…-x64.msi> -ExtraIds Microsoft.AzureCLI, OpenJS.NodeJS.24 -CopyFrom "$env:LOCALAPPDATA\J365\IntunePSApp"
```

[`tools/Render-Screenshots.ps1`](../../tools/Render-Screenshots.ps1) (PowerShell 7) builds the demonstration data (database and PSAppDeployToolkit copied from `-CopyFrom`, or downloaded with `--setup`), renders every page in both languages and both themes at 1440×900 (`-Search` is what is typed in the catalog, `-Extra` the installers packaged before the captures; with `-ExtraIds`, their database IDs, the ones older than the database are offered an update), renders the editor checks (an outdated package, an empty search) apart, copies the captures below into this folder and removes the demonstration folder. The build workflow renders the same pages for its interface checks (`interface-captures` artifact) with a generic project.

Without a Windows computer at hand, **Actions > Documentation screenshots > Run workflow** runs the same script on a Windows runner of GitHub (there the 7-Zip MSI of its latest release, the Visual C++ Redistributable and an earlier Node.js are downloaded) and gives the captures in the `documentation-screenshots` artifact, to look at and copy into this folder. It also runs when the workflow or the script changes on `main`.

## Files

| File | Capture | Theme |
| --- | --- | --- |
| setup.png | 00-setup-done | Light |
| home.png / home-dark.png | 01-home | Light / Dark |
| catalog.png | 02-catalog (search "Google Chrome") | Light |
| batch.png | 02-batch (sample states) | Light |
| batch-assignment.png | 02-batch-assignment (sample choices of a publication) | Light |
| update.png | 02-update (*Update all*, sample states) | Light |
| installer.png | 03-editor-1 | Light |
| application.png / application-dark.png | 03-editor-2 | Light / Dark |
| metadata.png | 03-editor-2-end | Light |
| experience.png / experience-end.png | 03-editor-3 / 03-editor-3-end | Light |
| actions.png | 03-editor-4 | Light |
| uninstall.png | 03-editor-5 | Light |
| detection.png | 03-editor-6 | Light |
| branding.png | 03-editor-7 | Light |
| review.png | 03-editor-8 | Light |
| progress.png | 04-progress | Light |
| generated.png | 04-generated | Light |
| needs-rebuild.png | 04-editor-needs-rebuild (checks pass) | Light |
| publish.png | 09-publish | Light |
| publish-supersede.png | 09-publish-supersede (sample apps of the same name, supersedence chosen) | Light |
| publish-assignment.png | 09-publish-assignment (excluded group, start, deadline and filter, sample values) | Light |
| status.png | 10-status (sample status of a published app) | Light |
| packages.png | 05-packages | Light |
| no-results.png | 05-packages-no-results (checks pass) | Light |
| settings.png, appearance.png, company.png, defaults.png, intune.png, components.png, about.png | 06-settings, 06-settings-* | Light |
| connection.png, connect-shell.png, connect-progress.png, connect-done.png, connect-failed.png | 08-connect-* | Light |

Earlier screenshots remain in the Git history.
