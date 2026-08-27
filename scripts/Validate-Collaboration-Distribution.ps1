[CmdletBinding()]
param(
    [Parameter()]
    [switch]$SkipPack,

    [Parameter()]
    [switch]$SkipCleanInstall,

    [Parameter()]
    [switch]$SkipReproduciblePack,

    [Parameter()]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot

if (-not $SkipPack) {
    if ($Version) {
        Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Pack-Extension.ps1'), '-Name', 'Collaboration', '-Version', $Version) -WorkingDirectory $repo
    }
    else {
        Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Pack-Extension.ps1'), '-Name', 'Collaboration') -WorkingDirectory $repo
    }
}

Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Validate-Package.ps1'), '-Name', 'Collaboration') -WorkingDirectory $repo
Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-PackageContent.ps1')) -WorkingDirectory $repo
Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-SecurityScan.ps1')) -WorkingDirectory $repo

if (-not $SkipCleanInstall) {
    Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-CleanInstall.ps1')) -WorkingDirectory $repo
}

if (-not $SkipReproduciblePack) {
    $reproVersion = $Version
    if (-not $reproVersion) { $reproVersion = '1.0.0-rc.1' }
    Invoke-Native -FilePath 'pwsh' -ArgumentList @(
        '-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-ReproduciblePack.ps1'),
        '-Version', $reproVersion
    ) -WorkingDirectory $repo
}

# Upgrade gate evidence: no prior public distributable on nuget.org for this product line.
$upgradeNote = Join-Path (Get-ExtensionRoot 'Collaboration') 'docs/upgrade.md'
if (-not (Test-Path $upgradeNote)) {
    throw 'docs/upgrade.md missing (required for COL-13.8 PASS or N/A evidence)'
}
$upgradeText = Get-Content $upgradeNote -Raw
if ($upgradeText -notmatch 'NOT APPLICABLE' -and $upgradeText -notmatch 'Upgrade test') {
    throw 'docs/upgrade.md must record upgrade test PASS or NOT APPLICABLE'
}

Write-Host 'COL-13 DISTRIBUTION VALIDATION: PASS'
