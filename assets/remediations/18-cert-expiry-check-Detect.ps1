$soon = (Get-Date).AddDays(30)
$exp = @(Get-ChildItem Cert:\LocalMachine\My -ErrorAction SilentlyContinue | Where-Object { $_.NotAfter -gt (Get-Date) -and $_.NotAfter -le $soon })
if ($exp.Count -gt 0) {
    Write-Output ('Expiring certs: ' + (($exp | ForEach-Object { "$($_.Subject) [$($_.NotAfter.ToString('yyyy-MM-dd'))]" }) -join '; '))
    exit 1
}
Write-Output 'No machine certificates expiring within 30 days.'
exit 0
