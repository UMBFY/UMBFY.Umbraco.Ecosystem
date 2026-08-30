[CmdletBinding()]
param(
    [ValidateSet('17', '18')]
    [string]$Channel = '18'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$project = Join-Path $repo 'src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj'
$channelProperty = "UmbracoChannel=$Channel"

$env:UMBFY_UMBRACO_CHANNEL = $Channel

Write-Host "Validation host channel $Channel (restore/run with --property:$channelProperty)."
Write-Host "Do not use: dotnet run -p:UmbracoChannel=$Channel  (-p means --project)."

$launchProfile = if ($Channel -eq '17') { 'UMBFY.Umbraco.Web (17)' } else { 'UMBFY.Umbraco.Web' }

Invoke-Native -FilePath 'dotnet' -ArgumentList @('restore', $project, "-p:$channelProperty") -WorkingDirectory $repo
Invoke-Native -FilePath 'dotnet' -ArgumentList @(
    'run',
    '--project', $project,
    '--property', $channelProperty,
    '--launch-profile', $launchProfile,
    '--no-restore'
) -WorkingDirectory $repo
