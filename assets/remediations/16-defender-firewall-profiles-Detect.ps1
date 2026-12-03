$off = @(Get-NetFirewallProfile -ErrorAction SilentlyContinue | Where-Object { -not $_.Enabled } | ForEach-Object { $_.Name })
if ($off.Count -gt 0) { Write-Output ('Firewall disabled on: ' + ($off -join ', ')); exit 1 }
Write-Output 'Windows Defender Firewall enabled on all profiles.'
exit 0
