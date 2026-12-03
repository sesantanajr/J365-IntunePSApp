$cutoff = (Get-Date).AddDays(-90)
$stale = @(Get-CimInstance Win32_UserProfile -ErrorAction SilentlyContinue | Where-Object { -not $_.Special -and -not $_.Loaded -and $_.LastUseTime -and $_.LastUseTime -lt $cutoff })
Write-Output ('Reported stale profile paths for review: ' + (($stale | ForEach-Object { $_.LocalPath }) -join '; '))
exit 0
