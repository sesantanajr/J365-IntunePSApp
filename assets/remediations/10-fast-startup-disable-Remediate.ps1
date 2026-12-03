Set-ItemProperty -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Power' -Name 'HiberbootEnabled' -Value 0 -Type DWord
Write-Output 'Fast Startup disabled (HiberbootEnabled=0).'
exit 0
