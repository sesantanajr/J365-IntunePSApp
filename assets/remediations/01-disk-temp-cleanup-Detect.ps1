$ErrorActionPreference = 'SilentlyContinue'
$drive = Get-PSDrive -Name C
$freeGb = [math]::Round($drive.Free / 1GB, 2)
$tempSizeMb = [math]::Round(((Get-ChildItem -LiteralPath "$env:SystemRoot\Temp" -Recurse -File | Measure-Object Length -Sum).Sum / 1MB), 1)
if ($freeGb -lt 15 -or $tempSizeMb -gt 2048) {
    Write-Output "Low disk or large temp: Free=${freeGb}GB Temp=${tempSizeMb}MB"
    exit 1
}
Write-Output "Healthy disk space: Free=${freeGb}GB Temp=${tempSizeMb}MB"
exit 0
