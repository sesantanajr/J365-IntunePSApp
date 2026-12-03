$p = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\Printers\PointAndPrint'
if (-not (Test-Path -LiteralPath $p)) { $null = New-Item -Path $p -Force }
Set-ItemProperty -LiteralPath $p -Name 'RestrictDriverInstallationToAdministrators' -Value 1 -Type DWord
Write-Output 'Print Spooler Point-and-Print hardened.'
exit 0
