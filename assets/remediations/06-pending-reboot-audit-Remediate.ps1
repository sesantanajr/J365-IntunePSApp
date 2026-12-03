$uptime = (Get-Date) - (Get-CimInstance Win32_OperatingSystem).LastBootUpTime
Write-Output ("Reboot still pending; current uptime: " + [math]::Round($uptime.TotalHours, 1) + " hour(s). Schedule user notification.")
exit 0
