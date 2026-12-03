foreach ($n in 'wuauserv','BITS') {
    Set-Service -Name $n -StartupType Manual -ErrorAction SilentlyContinue
    Start-Service -Name $n -ErrorAction SilentlyContinue
}
Write-Output 'Windows Update services restored to Manual and started.'
exit 0
