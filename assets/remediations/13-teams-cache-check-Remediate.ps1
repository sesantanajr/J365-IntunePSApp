Get-ChildItem 'C:\Users' -Directory -ErrorAction SilentlyContinue | ForEach-Object {
    $c = Join-Path $_.FullName 'AppData\Local\Packages\MSTeams_8wekyb3d8bbwe\LocalCache\Microsoft\MSTeams\EBWebView\Default\Cache'
    if (Test-Path -LiteralPath $c) {
        Get-ChildItem -LiteralPath $c -Force -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    }
}
Write-Output 'Stale Teams 2.0 cache files cleaned.'
exit 0
