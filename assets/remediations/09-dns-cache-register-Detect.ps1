$svc = Get-Service -Name 'Dnscache' -ErrorAction SilentlyContinue
if (-not $svc -or $svc.Status -ne 'Running') { Write-Output 'DNS Client service not running.'; exit 1 }
Write-Output 'DNS Client service healthy.'
exit 0
