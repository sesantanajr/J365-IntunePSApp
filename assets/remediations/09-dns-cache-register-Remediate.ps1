Clear-DnsClientCache -ErrorAction SilentlyContinue
Register-DnsClient -ErrorAction SilentlyContinue
Write-Output 'DNS cache cleared and client registered.'
exit 0
