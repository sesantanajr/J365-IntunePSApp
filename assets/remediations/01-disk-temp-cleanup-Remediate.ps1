$ErrorActionPreference = 'SilentlyContinue'
$cutoff = (Get-Date).AddDays(-7)
Get-ChildItem -LiteralPath "$env:SystemRoot\Temp" -Recurse -Force | Where-Object { -not $_.PSIsContainer -and $_.LastWriteTime -lt $cutoff } | Remove-Item -Force -ErrorAction SilentlyContinue
if (Get-Command Delete-DeliveryOptimizationCache -ErrorAction SilentlyContinue) { Delete-DeliveryOptimizationCache -Force | Out-Null }
Write-Output 'Windows Temp and Delivery Optimization cache cleaned.'
exit 0
