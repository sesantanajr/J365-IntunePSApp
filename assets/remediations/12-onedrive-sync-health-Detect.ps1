$paths = @("$env:ProgramFiles\Microsoft OneDrive\OneDrive.exe", "${env:ProgramFiles(x86)}\Microsoft OneDrive\OneDrive.exe")
$found = $paths | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $found) { Write-Output 'Machine-wide OneDrive binary not found.'; exit 1 }
Write-Output "OneDrive found: $found"
exit 0
