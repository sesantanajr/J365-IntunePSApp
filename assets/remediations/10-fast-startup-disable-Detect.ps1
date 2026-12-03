$v = (Get-ItemProperty -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Power' -Name 'HiberbootEnabled' -ErrorAction SilentlyContinue).HiberbootEnabled
if ($v -eq 1) { Write-Output 'Fast Startup (HiberbootEnabled=1) is enabled.'; exit 1 }
Write-Output 'Fast Startup is disabled.'
exit 0
