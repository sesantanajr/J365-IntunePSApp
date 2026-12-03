Set-NetFirewallProfile -Profile Domain,Private,Public -Enabled True
Write-Output 'Windows Defender Firewall enabled on Domain, Private and Public.'
exit 0
