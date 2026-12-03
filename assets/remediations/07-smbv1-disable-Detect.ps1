$cfg = Get-SmbServerConfiguration -ErrorAction SilentlyContinue
if ($cfg -and $cfg.EnableSMB1Protocol) { Write-Output 'SMBv1 server protocol is enabled.'; exit 1 }
Write-Output 'SMBv1 is disabled.'
exit 0
