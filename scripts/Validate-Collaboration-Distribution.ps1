[CmdletBinding()]
param(
    [Parameter()]
    [switch]$SkipPack,

    [Parameter()]
    [switch]$SkipCleanInstall,

    [Parameter()]
    [switch]$SkipReproduciblePack,

    [Parameter()]
    [string]$Version,

    [ValidateSet('SQLite', 'SqlServer', 'Both')][string]$DatabaseProvider = 'SQLite'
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

$artifact = Resolve-UmbfyPackedArtifact -Name Collaboration -FailClosed
if ($Version -and $artifact.Version -ne $Version) {
    throw "Expected Collaboration version $Version, found $($artifact.Version)"
}

Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Validate-Package.ps1'), '-Name', 'Collaboration') -WorkingDirectory $repo
Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-PackageContent.ps1'), '-NupkgPath', $artifact.Path) -WorkingDirectory $repo
Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-SecurityScan.ps1')) -WorkingDirectory $repo

if (-not $SkipCleanInstall) {
    Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-CleanInstall.ps1'), '-NupkgPath', $artifact.Path) -WorkingDirectory $repo
    Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-PackagedHost.ps1'), '-NupkgPath', $artifact.Path, '-DatabaseProvider', $DatabaseProvider) -WorkingDirectory $repo
}

if (-not $SkipReproduciblePack) {
    Invoke-Native -FilePath 'pwsh' -ArgumentList @(
        '-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-ReproduciblePack.ps1'),
        '-Version', $artifact.Version
    ) -WorkingDirectory $repo
}

# Check that upgrade evidence/requirements are documented; this is not a migration test.
$upgradeNote = Join-Path (Get-ExtensionRoot 'Collaboration') 'docs/upgrade.md'
if (-not (Test-Path $upgradeNote)) {
    throw 'docs/upgrade.md missing (required to document the upgrade requirements)'
}
$upgradeText = Get-Content $upgradeNote -Raw
if ($upgradeText -notmatch 'NOT APPLICABLE' -and $upgradeText -notmatch 'Upgrade test') {
    throw 'docs/upgrade.md must document upgrade testing or historical NOT APPLICABLE evidence'
}

Write-Host 'COL-13 DISTRIBUTION VALIDATION: PASS'
