$log = Get-WinEvent -ListLog 'Security' -ErrorAction SilentlyContinue
if ($log -and $log.MaximumSizeInBytes -lt 134217728) {
    Write-Output ("Security log too small: " + [math]::Round($log.MaximumSizeInBytes / 1MB, 1) + " MB")
    exit 1
}
Write-Output 'Security event log capacity is compliant.'
exit 0
