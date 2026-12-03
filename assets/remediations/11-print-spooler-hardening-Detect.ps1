$p = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\Printers\PointAndPrint'
$v = (Get-ItemProperty -LiteralPath $p -Name 'RestrictDriverInstallationToAdministrators' -ErrorAction SilentlyContinue).RestrictDriverInstallationToAdministrators
if ($v -ne 1) { Write-Output 'RestrictDriverInstallationToAdministrators is not enforced.'; exit 1 }
Write-Output 'Print Spooler Point-and-Print hardened.'
exit 0
