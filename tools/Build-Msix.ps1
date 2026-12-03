<#
.SYNOPSIS
    Packages the published J365 IntunePSApp directory into a Microsoft Store MSIX package (.msix).
#>
[CmdletBinding()]
param
(
    [string]$PublishDir = 'publish',
    [string]$OutMsix = 'dist/J365-IntunePSApp-3.0.8-win-x64.msix',
    [string]$Version = '3.0.8',
    [string]$IdentityName = 'Jornada365.J365IntunePSApp',
    [string]$Publisher = 'CN=Jornada365'
)

$ErrorActionPreference = 'Stop'

function New-StorePng([string]$Src, [string]$Dest, [int]$W, [int]$H)
{
    $img = [System.Drawing.Image]::FromFile($Src)
    try
    {
        $bmp = New-Object System.Drawing.Bitmap($W, $H, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try
        {
            $g = [System.Drawing.Graphics]::FromImage($bmp)
            try
            {
                $g.Clear([System.Drawing.Color]::Transparent)
                $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
                $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
                $pad = [int][Math]::Round([Math]::Min($W, $H) * 0.12)
                $availW = $W - ($pad * 2)
                $availH = $H - ($pad * 2)
                $scale = [Math]::Min($availW / $img.Width, $availH / $img.Height)
                $dw = [int][Math]::Round($img.Width * $scale)
                $dh = [int][Math]::Round($img.Height * $scale)
                $dx = [int][Math]::Floor(($W - $dw) / 2)
                $dy = [int][Math]::Floor(($H - $dh) / 2)
                $g.DrawImage($img, $dx, $dy, $dw, $dh)
            }
            finally { $g.Dispose() }
            $bmp.Save($Dest, [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally { $bmp.Dispose() }
    }
    finally { $img.Dispose() }
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$pubPath = (Resolve-Path $PublishDir).Path
$outPath = [System.IO.Path]::GetFullPath($OutMsix)
$null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $outPath)

$sdkRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
$makeAppx = $null
if (Test-Path -LiteralPath $sdkRoot)
{
    $makeAppx = Get-ChildItem -Path $sdkRoot -Recurse -Filter 'makeappx.exe' -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -like '*\x64\makeappx.exe' } |
        Sort-Object FullName -Descending |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $makeAppx) { throw 'Windows SDK makeappx.exe was not found on this machine.' }

$stage = Join-Path ([System.IO.Path]::GetTempPath()) ('j365-msix-' + [guid]::NewGuid().ToString('N'))
$assetsDir = Join-Path $stage 'Assets'
$null = New-Item -ItemType Directory -Force -Path $assetsDir

try
{
    Write-Host "Staging MSIX payload from $pubPath..."
    Copy-Item -Path (Join-Path $pubPath '*') -Destination $stage -Recurse -Force

    Add-Type -AssemblyName System.Drawing
    $srcLogo = Join-Path $repoRoot 'src\IntunePSApp\Assets\app-256.png'
    if (-not (Test-Path -LiteralPath $srcLogo)) { throw "Source icon missing: $srcLogo" }

    New-StorePng $srcLogo (Join-Path $assetsDir 'StoreLogo.png') 50 50
    New-StorePng $srcLogo (Join-Path $assetsDir 'Square44x44Logo.png') 44 44
    New-StorePng $srcLogo (Join-Path $assetsDir 'Square150x150Logo.png') 150 150
    New-StorePng $srcLogo (Join-Path $assetsDir 'Wide310x150Logo.png') 310 150
    New-StorePng $srcLogo (Join-Path $assetsDir 'Square310x310Logo.png') 310 310

    $verParts = @($Version -split '\.')
    while ($verParts.Count -lt 4) { $verParts += '0' }
    $msixVer = ($verParts[0..3] -join '.')

    $tpl = Get-Content -LiteralPath (Join-Path $repoRoot 'store\Package.appxmanifest') -Raw -Encoding UTF8
    $manifest = $tpl.Replace('__IDENTITY_NAME__', $IdentityName).Replace('__PUBLISHER__', $Publisher).Replace('__VERSION__', $msixVer)
    [System.IO.File]::WriteAllText((Join-Path $stage 'AppxManifest.xml'), $manifest, (New-Object System.Text.UTF8Encoding($false)))

    Write-Host "Packing MSIX with $makeAppx..."
    & $makeAppx pack /d $stage /p $outPath /nv /o
    if ($LASTEXITCODE -ne 0) { throw "makeappx.exe failed with exit code $LASTEXITCODE" }
    $mb = [math]::Round((Get-Item -LiteralPath $outPath).Length / 1MB, 2)
    Write-Host "MSIX created: $outPath ($mb MB)"
}
finally
{
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue }
}
