Disable-WindowsOptionalFeature -Online -FeatureName 'MicrosoftWindowsPowerShellV2Root' -NoRestart -ErrorAction SilentlyContinue | Out-Null
Write-Output 'PowerShell v2.0 engine disabled.'
exit 0
