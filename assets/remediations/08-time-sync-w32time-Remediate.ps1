Set-Service -Name 'W32Time' -StartupType Automatic
Start-Service -Name 'W32Time'
& w32tm.exe /resync /nowait 2>$null | Out-Null
Write-Output 'W32Time started and resync requested.'
exit 0
