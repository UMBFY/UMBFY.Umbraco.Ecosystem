[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Name,

    [Parameter()]
    [string]$Version,

    [Parameter()]
    [string]$ApiKey = $env:NUGET_API_KEY,

    [Parameter()]
    [string]$Source = 'https://api.nuget.org/v3/index.json',

    [switch]$SkipValidate
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

if ([string]::IsNullOrWhiteSpace($ApiKey)) {
    throw "NuGet API key is required. Pass -ApiKey or set NUGET_API_KEY."
}

$repo = Get-RepoRoot
$packArgs = @{ Name = $Name }
if ($Version) {
    $packArgs.Version = $Version
}

& (Join-Path $PSScriptRoot 'Pack-Extension.ps1') @packArgs

if (-not $SkipValidate) {
    & (Join-Path $PSScriptRoot 'Validate-Package.ps1') -Name $Name
}

$output = Join-Path $repo "artifacts/packages/$Name"
$nupkg = Get-ChildItem $output -Filter "UMBFY.Umbraco.$Name*.nupkg" |
    Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1

if (-not $nupkg) {
    throw "No package found to publish for $Name."
}

Write-Host "PUBLISH: $($nupkg.FullName) -> $Source"
Invoke-Native -FilePath 'dotnet' -ArgumentList @(
    'nuget', 'push', $nupkg.FullName,
    '--api-key', $ApiKey,
    '--source', $Source,
    '--skip-duplicate'
) -WorkingDirectory $repo

Write-Host "PUBLISHED: $($nupkg.Name)"
