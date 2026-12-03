<#
.SYNOPSIS
    Stages the 100% OSI-licensed open-source offline suite into publish/ and emits an SPDX 2.3 SBOM.
.DESCRIPTION
    Bundles genuine, digitally verified open-source engines alongside J365.IntunePSApp.exe so the
    application works completely offline out of the box (200-300 MB compressed release suite):
      - PowerShell 7.7.0 win-x64 (MIT, Microsoft-signed)
      - PSScriptAnalyzer 1.25.0 (MIT) + Pester 5.7.1 (Apache-2.0)
      - PSAppDeployToolkit 4.1.8 Stable + 4.2.0-rc2 Preview (LGPL-3.0, Patch My PC signed)
      - WiX Toolset 3.14.1 RTM (MS-RL) for Portable-to-MSI wrapping & Burn inspection
      - 7-Zip 26.06 (LGPL-2.1/BSD) for deep EXE/archive inspection and .7z support
      - lessmsi 2.12.9 (MIT) for MSI CAB/table inspection
      - Offline 16,000+ winget-pkgs catalog + 5 Starter Kits + 20 Proactive Remediations
#>
[CmdletBinding()]
param
(
    [string]$PublishDir = 'publish',
    [string]$Version = '3.0.8',
    [string]$OutSbom = 'dist/sbom.spdx.json'
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$pub = [System.IO.Path]::GetFullPath($PublishDir)
$dl = Join-Path ([System.IO.Path]::GetTempPath()) ('j365-bundle-dl-' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Force -Path $dl

$components = New-Object System.Collections.Generic.List[object]

function Get-FileChecked([string]$Url, [string]$OutFile)
{
    Write-Host "  Downloading $Url"
    for ($try = 1; $try -le 3; $try++)
    {
        try
        {
            Invoke-WebRequest -Uri $Url -OutFile $OutFile -UseBasicParsing -MaximumRedirection 10
            return (Get-FileHash -LiteralPath $OutFile -Algorithm SHA256).Hash.ToLowerInvariant()
        }
        catch
        {
            if ($try -eq 3) { throw }
            Start-Sleep -Seconds (3 * $try)
        }
    }
}

function Add-Component([string]$Id, [string]$Name, [string]$Ver, [string]$License, [string]$Url, [string]$Sha256, [string]$Purl)
{
    $components.Add([ordered]@{
        id      = $Id
        name    = $Name
        version = $Ver
        license = $License
        url     = $Url
        sha256  = $Sha256
        purl    = $Purl
    })
}

function Assert-SignedBy([string]$FilePath, [string]$ExpectedPublisher)
{
    $sig = Get-AuthenticodeSignature -LiteralPath $FilePath
    if ($sig.Status -ne 'Valid') { throw "Signature check failed for ${FilePath}: $($sig.Status)" }
    if ($ExpectedPublisher -and ($sig.SignerCertificate.Subject -notlike "*$ExpectedPublisher*"))
    {
        throw "Unexpected signer for ${FilePath}: $($sig.SignerCertificate.Subject)"
    }
    Write-Host "  Signature verified: $(Split-Path -Leaf $FilePath) -> $($sig.SignerCertificate.Subject)"
}

try
{
    Write-Host "=== Staging J365 IntunePSApp $Version Open-Source Offline Suite ==="

    # 1. 7-Zip 26.06 (LGPL-2.1-or-later / BSD-3-Clause)
    $dir7z = Join-Path $pub 'bundled\tools\7zip'
    $null = New-Item -ItemType Directory -Force -Path $dir7z
    $url7zr = 'https://github.com/ip7z/7zip/releases/download/26.06/7zr.exe'
    $url7zx64 = 'https://github.com/ip7z/7zip/releases/download/26.06/7z2606-x64.exe'
    $url7zExtra = 'https://github.com/ip7z/7zip/releases/download/26.06/7z2606-extra.7z'
    $f7zr = Join-Path $dir7z '7zr.exe'
    $f7zx64 = Join-Path $dl '7z2606-x64.exe'
    $f7zExtra = Join-Path $dl '7z2606-extra.7z'
    $null = Get-FileChecked $url7zr $f7zr
    $sha7z = Get-FileChecked $url7zx64 $f7zx64
    $null = Get-FileChecked $url7zExtra $f7zExtra
    $host7z = (Get-Command '7z.exe' -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Source)
    if (-not $host7z -and (Test-Path 'C:\Program Files\7-Zip\7z.exe')) { $host7z = 'C:\Program Files\7-Zip\7z.exe' }
    if ($host7z) { & $host7z x -y "-o$dir7z" $f7zx64 '7z.exe' '7z.dll' 'License.txt' | Out-Null }
    & $f7zr x -y "-o$dir7z" $f7zExtra 'x64/7za.exe' 'x64/7za.dll' | Out-Null
    if (Test-Path (Join-Path $dir7z 'x64\7za.exe')) { Move-Item (Join-Path $dir7z 'x64\7za.exe') (Join-Path $dir7z '7za.exe') -Force }
    if (Test-Path (Join-Path $dir7z 'x64\7za.dll')) { Move-Item (Join-Path $dir7z 'x64\7za.dll') (Join-Path $dir7z '7za.dll') -Force }
    if (Test-Path (Join-Path $dir7z 'x64')) { Remove-Item (Join-Path $dir7z 'x64') -Recurse -Force }
    $sevenZip = if (Test-Path (Join-Path $dir7z '7z.exe')) { Join-Path $dir7z '7z.exe' } elseif ($host7z) { $host7z } else { Join-Path $dir7z '7za.exe' }
    if (-not (Test-Path -LiteralPath $sevenZip)) { throw '7z extraction engine not found.' }
    Add-Component 'SPDXRef-7Zip' '7-Zip' '26.06' 'LGPL-2.1-or-later' $url7zx64 $sha7z 'pkg:github/ip7z/7zip@26.06'

    # 2. PowerShell 7.7.0 win-x64 (MIT, Microsoft-signed)
    $dirPwsh = Join-Path $pub 'runtime\pwsh'
    $null = New-Item -ItemType Directory -Force -Path $dirPwsh
    $urlPwsh = 'https://github.com/PowerShell/PowerShell/releases/download/v7.7.0/PowerShell-7.7.0-win-x64.zip'
    $fPwsh = Join-Path $dl 'PowerShell-7.7.0-win-x64.zip'
    $shaPwsh = Get-FileChecked $urlPwsh $fPwsh
    & $sevenZip x -y "-o$dirPwsh" $fPwsh | Out-Null
    $pwshExe = Join-Path $dirPwsh 'pwsh.exe'
    Assert-SignedBy $pwshExe 'Microsoft Corporation'
    Add-Component 'SPDXRef-PowerShell' 'PowerShell' '7.7.0' 'MIT' $urlPwsh $shaPwsh 'pkg:github/PowerShell/PowerShell@v7.7.0'

    # 3. PSScriptAnalyzer 1.25.0 (MIT)
    $dirPsa = Join-Path $pub 'runtime\modules\PSScriptAnalyzer'
    $null = New-Item -ItemType Directory -Force -Path $dirPsa
    $urlPsa = 'https://github.com/PowerShell/PSScriptAnalyzer/releases/download/1.25.0/PSScriptAnalyzer.1.25.0.nupkg'
    $fPsa = Join-Path $dl 'PSScriptAnalyzer.1.25.0.nupkg'
    $shaPsa = Get-FileChecked $urlPsa $fPsa
    & $sevenZip x -y "-o$dirPsa" $fPsa | Out-Null
    foreach ($junk in '_rels', 'package', '[Content_Types].xml', 'PSScriptAnalyzer.nuspec')
    {
        $jp = Join-Path $dirPsa $junk
        if (Test-Path -LiteralPath $jp) { Remove-Item -LiteralPath $jp -Recurse -Force }
    }
    $psaVer = & $pwshExe -NoLogo -NoProfile -Command "Import-Module '$dirPsa' -ErrorAction Stop; (Get-Module PSScriptAnalyzer).Version.ToString()"
    Write-Host "  PSScriptAnalyzer verified inside bundled pwsh: $psaVer"
    Add-Component 'SPDXRef-PSScriptAnalyzer' 'PSScriptAnalyzer' '1.25.0' 'MIT' $urlPsa $shaPsa 'pkg:github/PowerShell/PSScriptAnalyzer@1.25.0'

    # 4. Pester 5.7.1 (Apache-2.0)
    $dirPester = Join-Path $pub 'runtime\modules\Pester'
    $null = New-Item -ItemType Directory -Force -Path $dirPester
    $urlPester = 'https://www.powershellgallery.com/api/v2/package/Pester/5.7.1'
    $fPester = Join-Path $dl 'Pester.5.7.1.nupkg'
    $shaPester = Get-FileChecked $urlPester $fPester
    & $sevenZip x -y "-o$dirPester" $fPester | Out-Null
    foreach ($junk in '_rels', 'package', '[Content_Types].xml', 'Pester.nuspec')
    {
        $jp = Join-Path $dirPester $junk
        if (Test-Path -LiteralPath $jp) { Remove-Item -LiteralPath $jp -Recurse -Force }
    }
    Add-Component 'SPDXRef-Pester' 'Pester' '5.7.1' 'Apache-2.0' $urlPester $shaPester 'pkg:github/pester/Pester@5.7.1'

    function Expand-PsadtTemplate([string]$Archive, [string]$DestDir)
    {
        $tmpEx = Join-Path $dl ('psadt-' + [guid]::NewGuid().ToString('N'))
        $null = New-Item -ItemType Directory -Force -Path $tmpEx
        & $sevenZip x -y "-o$tmpEx" $Archive | Out-Null
        $launcher = Get-ChildItem -Path $tmpEx -Recurse -Filter 'Invoke-AppDeployToolkit.ps1' | Select-Object -First 1
        if (-not $launcher) { throw "Invoke-AppDeployToolkit.ps1 not found inside $Archive" }
        Copy-Item -Path (Join-Path $launcher.Directory.FullName '*') -Destination $DestDir -Recurse -Force
    }

    # 5. PSAppDeployToolkit 4.1.8 Stable (LGPL-3.0, Patch My PC signed)
    $dirPsadt418 = Join-Path $pub 'bundled\psadt\4.1.8'
    $null = New-Item -ItemType Directory -Force -Path $dirPsadt418
    $urlPsadt418 = 'https://github.com/PSAppDeployToolkit/PSAppDeployToolkit/releases/download/4.1.8/PSAppDeployToolkit_Template_v4.zip'
    $fPsadt418 = Join-Path $dl 'PSAppDeployToolkit_4.1.8.zip'
    $shaPsadt418 = Get-FileChecked $urlPsadt418 $fPsadt418
    Expand-PsadtTemplate $fPsadt418 $dirPsadt418
    Assert-SignedBy (Join-Path $dirPsadt418 'PSAppDeployToolkit\PSAppDeployToolkit.psm1') 'Patch My PC'
    Add-Component 'SPDXRef-PSADT-418' 'PSAppDeployToolkit' '4.1.8' 'LGPL-3.0-only' $urlPsadt418 $shaPsadt418 'pkg:github/PSAppDeployToolkit/PSAppDeployToolkit@4.1.8'

    # 6. PSAppDeployToolkit 4.2.0-rc2 Preview (LGPL-3.0, native .7z, Patch My PC signed)
    $dirPsadt420 = Join-Path $pub 'bundled\psadt\4.2.0-rc2'
    $null = New-Item -ItemType Directory -Force -Path $dirPsadt420
    $urlPsadt420 = 'https://github.com/PSAppDeployToolkit/PSAppDeployToolkit/releases/download/4.2.0-rc2/PSAppDeployToolkit_Template_v4_4.2.0-RC2.7z'
    $fPsadt420 = Join-Path $dl 'PSAppDeployToolkit_4.2.0-RC2.7z'
    $shaPsadt420 = Get-FileChecked $urlPsadt420 $fPsadt420
    Expand-PsadtTemplate $fPsadt420 $dirPsadt420
    Assert-SignedBy (Join-Path $dirPsadt420 'PSAppDeployToolkit\PSAppDeployToolkit.psm1') 'Patch My PC'
    Add-Component 'SPDXRef-PSADT-420' 'PSAppDeployToolkit' '4.2.0-rc2' 'LGPL-3.0-only' $urlPsadt420 $shaPsadt420 'pkg:github/PSAppDeployToolkit/PSAppDeployToolkit@4.2.0-rc2'

    # 7. lessmsi v2.12.9 (MIT)
    $dirLessMsi = Join-Path $pub 'bundled\tools\lessmsi'
    $null = New-Item -ItemType Directory -Force -Path $dirLessMsi
    $urlLessMsi = 'https://github.com/activescott/lessmsi/releases/download/v2.12.9/lessmsi-v2.12.9.zip'
    $fLessMsi = Join-Path $dl 'lessmsi-v2.12.9.zip'
    $shaLessMsi = Get-FileChecked $urlLessMsi $fLessMsi
    & $sevenZip x -y "-o$dirLessMsi" $fLessMsi | Out-Null
    Add-Component 'SPDXRef-lessmsi' 'lessmsi' '2.12.9' 'MIT' $urlLessMsi $shaLessMsi 'pkg:github/activescott/lessmsi@v2.12.9'

    # 8. WiX Toolset 3.14.1 RTM (MS-RL OSI-approved open source)
    $dirWix = Join-Path $pub 'bundled\tools\wix314'
    $null = New-Item -ItemType Directory -Force -Path $dirWix
    $urlWix = 'https://github.com/wixtoolset/wix3/releases/download/wix3141rtm/wix314-binaries.zip'
    $fWix = Join-Path $dl 'wix314-binaries.zip'
    $shaWix = Get-FileChecked $urlWix $fWix
    & $sevenZip x -y "-o$dirWix" $fWix | Out-Null
    if (-not (Test-Path (Join-Path $dirWix 'candle.exe'))) { throw 'WiX 3.14 candle.exe missing after extraction.' }
    Add-Component 'SPDXRef-WiX3' 'WiX Toolset' '3.14.1' 'MS-RL' $urlWix $shaWix 'pkg:github/wixtoolset/wix3@wix3141rtm'

    # 9. Offline 16k+ App Catalog (MIT / microsoft/winget-pkgs) + Enterprise Kits + 20 Proactive Remediations
    $dirCat = Join-Path $pub 'bundled\catalog'
    $null = New-Item -ItemType Directory -Force -Path $dirCat
    $urlCat = 'https://github.com/sesantanajr/J365-IntunePSApp/releases/download/catalog/catalog.json.gz'
    $urlMeta = 'https://github.com/sesantanajr/J365-IntunePSApp/releases/download/catalog/catalog-meta.json'
    $shaCat = Get-FileChecked $urlCat (Join-Path $dirCat 'catalog.json.gz')
    $null = Get-FileChecked $urlMeta (Join-Path $dirCat 'catalog-meta.json')
    Add-Component 'SPDXRef-Catalog' 'J365 Offline Application Catalog (winget-pkgs)' 'latest' 'MIT' $urlCat $shaCat 'pkg:github/microsoft/winget-pkgs@master'

    $dirKits = Join-Path $pub 'bundled\kits'
    $null = New-Item -ItemType Directory -Force -Path $dirKits
    Copy-Item (Join-Path $repoRoot 'assets\kits\*') $dirKits -Recurse -Force

    $dirRem = Join-Path $pub 'bundled\remediations'
    $null = New-Item -ItemType Directory -Force -Path $dirRem
    Copy-Item (Join-Path $repoRoot 'assets\remediations\*') $dirRem -Recurse -Force

    # 10. Licenses accompanying redistribution
    $dirLic = Join-Path $pub 'LICENSES'
    $null = New-Item -ItemType Directory -Force -Path $dirLic
    Copy-Item (Join-Path $repoRoot 'LICENSE') (Join-Path $dirLic 'LICENSE.txt') -Force
    Copy-Item (Join-Path $repoRoot 'THIRD-PARTY-NOTICES.md') (Join-Path $dirLic 'THIRD-PARTY-NOTICES.md') -Force

    # Write bundle-manifest.json
    $manifest = [ordered]@{
        schema       = 1
        appVersion   = $Version
        generatedUtc = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
        components   = $components
    }
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText((Join-Path $pub 'bundle-manifest.json'), ($manifest | ConvertTo-Json -Depth 6), $utf8NoBom)

    # Emit SPDX 2.3 Software Bill of Materials (SBOM)
    $exePath = Join-Path $pub 'J365.IntunePSApp.exe'
    $exeSha = if (Test-Path -LiteralPath $exePath) { (Get-FileHash -LiteralPath $exePath -Algorithm SHA256).Hash.ToLowerInvariant() } else { '' }
    $spdxPackages = New-Object System.Collections.Generic.List[object]
    $spdxPackages.Add([ordered]@{
        SPDXID           = 'SPDXRef-J365-IntunePSApp'
        name             = 'J365 IntunePSApp'
        versionInfo      = $Version
        downloadLocation = "https://github.com/sesantanajr/J365-IntunePSApp/releases/tag/v$Version"
        licenseConcluded = 'MIT'
        licenseDeclared  = 'MIT'
        copyrightText    = "Copyright (c) 2026 Sergio Sant'Ana Junior - Jornada 365"
        checksums        = @(if ($exeSha) { [ordered]@{ algorithm = 'SHA256'; checksumValue = $exeSha } })
    })
    $spdxPackages.Add([ordered]@{
        SPDXID           = 'SPDXRef-AvalonEdit'
        name             = 'AvalonEdit'
        versionInfo      = '6.3.1.120'
        downloadLocation = 'https://www.nuget.org/packages/AvalonEdit/6.3.1.120'
        licenseConcluded = 'MIT'
        licenseDeclared  = 'MIT'
        externalRefs     = @([ordered]@{ referenceCategory = 'PACKAGE-MANAGER'; referenceType = 'purl'; referenceLocator = 'pkg:nuget/AvalonEdit@6.3.1.120' })
    })
    $spdxPackages.Add([ordered]@{
        SPDXID           = 'SPDXRef-SharpCompress'
        name             = 'SharpCompress'
        versionInfo      = '0.50.12'
        downloadLocation = 'https://www.nuget.org/packages/SharpCompress/0.50.12'
        licenseConcluded = 'MIT'
        licenseDeclared  = 'MIT'
        externalRefs     = @([ordered]@{ referenceCategory = 'PACKAGE-MANAGER'; referenceType = 'purl'; referenceLocator = 'pkg:nuget/SharpCompress@0.50.12' })
    })
    $relationships = New-Object System.Collections.Generic.List[object]
    $relationships.Add([ordered]@{ spdxElementId = 'SPDXRef-DOCUMENT'; relationshipType = 'DESCRIBES'; relatedSpdxElement = 'SPDXRef-J365-IntunePSApp' })
    $relationships.Add([ordered]@{ spdxElementId = 'SPDXRef-J365-IntunePSApp'; relationshipType = 'DEPENDS_ON'; relatedSpdxElement = 'SPDXRef-AvalonEdit' })
    $relationships.Add([ordered]@{ spdxElementId = 'SPDXRef-J365-IntunePSApp'; relationshipType = 'DEPENDS_ON'; relatedSpdxElement = 'SPDXRef-SharpCompress' })
    foreach ($c in $components)
    {
        $spdxPackages.Add([ordered]@{
            SPDXID           = $c.id
            name             = $c.name
            versionInfo      = $c.version
            downloadLocation = $c.url
            licenseConcluded = $c.license
            licenseDeclared  = $c.license
            checksums        = @([ordered]@{ algorithm = 'SHA256'; checksumValue = $c.sha256 })
            externalRefs     = @([ordered]@{ referenceCategory = 'PACKAGE-MANAGER'; referenceType = 'purl'; referenceLocator = $c.purl })
        })
        $relationships.Add([ordered]@{ spdxElementId = 'SPDXRef-J365-IntunePSApp'; relationshipType = 'CONTAINS'; relatedSpdxElement = $c.id })
    }

    $sbom = [ordered]@{
        spdxVersion       = 'SPDX-2.3'
        dataLicense       = 'CC0-1.0'
        SPDXID            = 'SPDXRef-DOCUMENT'
        name              = "J365-IntunePSApp-$Version-win-x64"
        documentNamespace = "https://github.com/sesantanajr/J365-IntunePSApp/releases/tag/v$Version/sbom"
        creationInfo      = [ordered]@{
            created  = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
            creators = @('Tool: J365-Stage-Bundle', 'Organization: Jornada 365')
        }
        packages          = $spdxPackages
        relationships     = $relationships
    }
    $sbomOut = [System.IO.Path]::GetFullPath($OutSbom)
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $sbomOut)
    [System.IO.File]::WriteAllText($sbomOut, ($sbom | ConvertTo-Json -Depth 8), $utf8NoBom)
    Write-Host "=== Bundled suite staged and SPDX SBOM written to $sbomOut ==="
}
finally
{
    if (Test-Path -LiteralPath $dl) { Remove-Item -LiteralPath $dl -Recurse -Force -ErrorAction SilentlyContinue }
}
