$st = Get-MpComputerStatus -ErrorAction SilentlyContinue
if (-not $st) { Write-Output 'Defender status unavailable.'; exit 0 }
if ($st.AntivirusSignatureAge -gt 3) {
    Write-Output "Defender signatures stale: $($st.AntivirusSignatureAge) day(s) old."
    exit 1
}
Write-Output "Defender signatures fresh: $($st.AntivirusSignatureAge) day(s) old."
exit 0
