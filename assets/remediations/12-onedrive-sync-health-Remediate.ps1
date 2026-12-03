$setup = "$env:SystemRoot\SysWOW64\OneDriveSetup.exe"
if (-not (Test-Path -LiteralPath $setup)) { $setup = "$env:SystemRoot\System32\OneDriveSetup.exe" }
if (Test-Path -LiteralPath $setup) { Start-Process -FilePath $setup -ArgumentList '/allusers /silent' -Wait }
Write-Output 'OneDrive machine-wide setup triggered.'
exit 0
