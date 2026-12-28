[CmdletBinding()]
param(
    [Parameter()]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$outA = Join-Path $repo 'artifacts/packages/Collaboration-repro/A'
$outB = Join-Path $repo 'artifacts/packages/Collaboration-repro/B'
Remove-Item (Join-Path $repo 'artifacts/packages/Collaboration-repro') -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $outA, $outB | Out-Null

$project = (Get-ExtensionProject 'Collaboration').FullName
if (-not $Version) {
    [xml]$projectXml = Get-Content -LiteralPath $project -Raw
    $versionNode = $projectXml.SelectSingleNode('/Project/PropertyGroup/Version')
    if (-not $versionNode -or [string]::IsNullOrWhiteSpace($versionNode.InnerText)) {
        throw "Collaboration project has no declared package version: $project"
    }
    $Version = $versionNode.InnerText.Trim()
}
Write-Host "Checking Collaboration reproducibility for version $Version"

# Two packs from the same commit; compare entry names + nuspec metadata (ZIP timestamps may differ).
Invoke-Native -FilePath 'dotnet' -ArgumentList @(
    'pack', $project, '-c', 'Release', '-o', $outA,
    "-p:Version=$Version", '-p:SkipClientBuild=false'
) -WorkingDirectory $repo

Invoke-Native -FilePath 'dotnet' -ArgumentList @(
    'pack', $project, '-c', 'Release', '-o', $outB,
    "-p:Version=$Version", '-p:SkipClientBuild=false'
) -WorkingDirectory $repo

function Get-Nupkg {
    param([string]$Dir)
    $packages = @(Get-ChildItem $Dir -Filter 'UMBFY.Umbraco.Collaboration*.nupkg' |
        Where-Object { $_.Name -notlike '*.symbols*' -and $_.Name -notlike '*.snupkg' })
    $expected = "UMBFY.Umbraco.Collaboration.$Version.nupkg"
    if ($packages.Count -ne 1 -or $packages[0].Name -ne $expected) {
        throw "Expected exactly one package named $expected in $Dir"
    }
    return $packages[0]
}

$pkgA = Get-Nupkg $outA
$pkgB = Get-Nupkg $outB

Add-Type -AssemblyName System.IO.Compression.FileSystem

function Get-PackageFingerprint {
    param([string]$Path)
    $extract = Join-Path ([System.IO.Path]::GetTempPath()) ('repro-' + [Guid]::NewGuid().ToString('n'))
    [System.IO.Compression.ZipFile]::ExtractToDirectory($Path, $extract)
    try {
        $names = @(Get-ChildItem $extract -Recurse -File | ForEach-Object {
                $_.FullName.Substring($extract.Length).TrimStart('\', '/').Replace('\', '/')
            } | Sort-Object)

        $nuspec = Get-ChildItem $extract -Filter '*.nuspec' | Select-Object -First 1
        [xml]$spec = Get-Content $nuspec.FullName
        $meta = $spec.package.metadata
        $metaKey = @(
            $meta.id,
            $meta.version,
            $meta.authors,
            $meta.title,
            $meta.projectUrl,
            $meta.license.InnerText,
            $meta.tags
        ) -join '|'

        # Reject machine-specific paths in entry names / nuspec.
        $joined = ($names -join "`n") + "`n" + (Get-Content $nuspec.FullName -Raw)
        if ($joined -match '/Users/|C:\\Users\\|D:\\|/home/[^/]+/workspace') {
            # /home/.../workspace appears only if absolute paths leaked; entry names should be relative.
            if ($joined -match '/Users/|C:\\Users\\' -or ($names | Where-Object { $_ -match '^/' })) {
                throw "Machine-specific path detected in package fingerprint for $Path"
            }
        }

        return [pscustomobject]@{
            Names = ($names -join "`n")
            Meta  = $metaKey
            Count = $names.Count
        }
    }
    finally {
        Remove-Item $extract -Recurse -Force -ErrorAction SilentlyContinue
    }
}

$fpA = Get-PackageFingerprint $pkgA.FullName
$fpB = Get-PackageFingerprint $pkgB.FullName

if ($fpA.Names -ne $fpB.Names) {
    throw "Reproducible pack FAILED: package entry sets differ between pack A and B"
}
if ($fpA.Meta -ne $fpB.Meta) {
    throw "Reproducible pack FAILED: nuspec metadata differs between pack A and B"
}

Write-Host "COL-13 REPRODUCIBLE PACK: PASS ($($fpA.Count) entries, metadata matched)"
