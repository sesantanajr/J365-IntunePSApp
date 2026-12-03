$f = Get-WindowsOptionalFeature -Online -FeatureName 'MicrosoftWindowsPowerShellV2Root' -ErrorAction SilentlyContinue
if ($f -and $f.State -eq 'Enabled') { Write-Output 'PowerShell v2.0 engine is enabled.'; exit 1 }
Write-Output 'PowerShell v2.0 engine is disabled.'
exit 0
