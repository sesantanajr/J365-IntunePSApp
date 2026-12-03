$cutoff = (Get-Date).AddDays(-90)
$stale = @(Get-CimInstance Win32_UserProfile -ErrorAction SilentlyContinue | Where-Object { -not $_.Special -and -not $_.Loaded -and $_.LastUseTime -and $_.LastUseTime -lt $cutoff })
if ($stale.Count -gt 0) { Write-Output ("Stale profiles >90d: " + $stale.Count); exit 1 }
Write-Output 'No stale profiles older than 90 days.'
exit 0
