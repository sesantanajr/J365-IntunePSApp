& certutil.exe -pulse 2>$null | Out-Null
Write-Output 'Triggered machine certificate auto-enrollment pulse.'
exit 0
