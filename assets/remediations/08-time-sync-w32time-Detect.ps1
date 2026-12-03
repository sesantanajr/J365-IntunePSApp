$svc = Get-Service -Name 'W32Time' -ErrorAction SilentlyContinue
if (-not $svc -or $svc.Status -ne 'Running') { Write-Output 'W32Time service is not running.'; exit 1 }
Write-Output 'W32Time service is running.'
exit 0
