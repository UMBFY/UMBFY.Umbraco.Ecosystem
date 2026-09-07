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
$nuGetConfig = Join-Path $repo 'NuGet.config'

# Channel-isolated obj/bin are under obj/17 and obj/18; still force-evaluate so a stale
# packages.$(Channel).lock.json cannot mix Umbraco 17/18 graphs after switching channels.
$restoreArgs = @(
    'restore',
    $project,
    '--configfile', $nuGetConfig,
    "--property:$channelProperty",
    '--force-evaluate'
)
Invoke-Native -FilePath 'dotnet' -ArgumentList $restoreArgs -WorkingDirectory $repo
Invoke-Native -FilePath 'dotnet' -ArgumentList @(
    'run',
    '--project', $project,
    '--property', $channelProperty,
    '--launch-profile', $launchProfile,
    '--no-restore'
) -WorkingDirectory $repo
