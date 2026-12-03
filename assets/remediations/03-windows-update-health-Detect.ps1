$bad = @()
foreach ($n in 'wuauserv','BITS') {
    $s = Get-Service -Name $n -ErrorAction SilentlyContinue
    if ($s -and $s.StartType -eq 'Disabled') { $bad += $n }
}
if ($bad.Count -gt 0) { Write-Output ('Disabled update services: ' + ($bad -join ', ')); exit 1 }
Write-Output 'Windows Update services configured normally.'
exit 0
