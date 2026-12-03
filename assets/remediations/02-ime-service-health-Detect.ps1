$svc = Get-Service -Name 'IntuneManagementExtension' -ErrorAction SilentlyContinue
if (-not $svc) { Write-Output 'IME service not installed.'; exit 0 }
if ($svc.Status -ne 'Running' -or $svc.StartType -ne 'Automatic') {
    Write-Output "IME service unhealthy: Status=$($svc.Status) StartType=$($svc.StartType)"
    exit 1
}
Write-Output 'IME service is Running and Automatic.'
exit 0
