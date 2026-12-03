Set-Service -Name 'IntuneManagementExtension' -StartupType Automatic
Start-Service -Name 'IntuneManagementExtension'
Write-Output 'IME service repaired and started.'
exit 0
