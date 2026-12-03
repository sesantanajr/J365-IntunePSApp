$p = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\DNSClient'
$v = (Get-ItemProperty -LiteralPath $p -Name 'EnableMulticast' -ErrorAction SilentlyContinue).EnableMulticast
if ($v -ne 0) { Write-Output 'LLMNR is not disabled via policy.'; exit 1 }
Write-Output 'LLMNR is disabled.'
exit 0
