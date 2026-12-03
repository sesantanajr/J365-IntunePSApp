$p = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\DNSClient'
if (-not (Test-Path -LiteralPath $p)) { $null = New-Item -Path $p -Force }
Set-ItemProperty -LiteralPath $p -Name 'EnableMulticast' -Value 0 -Type DWord
Write-Output 'LLMNR disabled (EnableMulticast=0).'
exit 0
