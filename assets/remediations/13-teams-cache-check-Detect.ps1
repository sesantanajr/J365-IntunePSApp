$limitMb = 1536
$oversized = @()
Get-ChildItem 'C:\Users' -Directory -ErrorAction SilentlyContinue | ForEach-Object {
    $c = Join-Path $_.FullName 'AppData\Local\Packages\MSTeams_8wekyb3d8bbwe\LocalCache\Microsoft\MSTeams\EBWebView\Default\Cache'
    if (Test-Path -LiteralPath $c) {
        $mb = [math]::Round(((Get-ChildItem -LiteralPath $c -Recurse -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum / 1MB), 1)
        if ($mb -gt $limitMb) { $oversized += "$($_.Name):${mb}MB" }
    }
}
if ($oversized.Count -gt 0) { Write-Output ('Oversized Teams cache: ' + ($oversized -join ', ')); exit 1 }
Write-Output 'Teams cache sizes within threshold.'
exit 0
