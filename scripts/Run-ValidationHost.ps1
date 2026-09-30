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
$packagesProps = Join-Path $repo 'Directory.Packages.props'
$channelVersionsProps = Join-Path $repo 'build/ChannelVersions.props'
$channelProperty = "UmbracoChannel=$Channel"
$hostVersion = if ($Channel -eq '17') { '17.6.2' } else { '18.1.1' }
$hostVersionProperty = "UmbracoHostVersion=$hostVersion"

$env:UMBFY_UMBRACO_CHANNEL = $Channel

Write-Host "Validation host channel $Channel (restore/run with --property:$channelProperty)."
Write-Host "Do not use: dotnet run -p:UmbracoChannel=$Channel  (-p means --project)."

if (-not (Test-Path $packagesProps)) {
    throw "Central Package Management file missing: $packagesProps"
}
if (-not (Test-Path $channelVersionsProps)) {
    throw "Channel version pins missing: $channelVersionsProps"
}

$packagesText = Get-Content -LiteralPath $packagesProps -Raw
foreach ($required in @(
        'Umbraco.Cms.Api.Management',
        'StackExchange.Redis',
        'Microsoft.AspNetCore.SignalR.StackExchangeRedis',
        'Microsoft.ICU.ICU4C.Runtime')) {
    if ($packagesText -notmatch [regex]::Escape($required)) {
        throw "Directory.Packages.props is missing PackageVersion for '$required' (NU1010). Pull latest package/umbfy-content-guard."
    }
}

$launchProfile = if ($Channel -eq '17') { 'UMBFY.Umbraco.Web (17)' } else { 'UMBFY.Umbraco.Web' }
$nuGetConfig = Join-Path $repo 'NuGet.config'

# Stale channel obj / empty lock files after switching 17<->18 confuse CPM restore on some SDKs.
$hostGraphProjects = @(
    'src/Platform/UMBFY.Umbraco.Web',
    'src/Platform/UMBFY.Umbraco.Core',
    'src/Shared/UMBFY.Umbraco.Shared',
    'src/Extensions/MediaOrder/UMBFY.Umbraco.MediaOrder',
    'src/Extensions/Collaboration/UMBFY.Umbraco.Collaboration',
    'src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard',
    'src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager',
    'src/Extensions/Hub/UMBFY.Umbraco.Hub'
)
foreach ($relative in $hostGraphProjects) {
    $objChannel = Join-Path (Join-Path $repo $relative) "obj/$Channel"
    if (Test-Path -LiteralPath $objChannel) {
        Write-Host "Clearing stale $relative/obj/$Channel"
        Remove-Item -LiteralPath $objChannel -Recurse -Force
    }
}

Write-Host "Host package pin: Umbraco $hostVersion (channel $Channel)"

# Channel-isolated obj/bin are under obj/17 and obj/18; force-evaluate so a stale
# packages.$(Channel).lock.json cannot mix Umbraco 17/18 graphs after switching channels.
# Pass UmbracoHostVersion explicitly so CPM PackageVersion never restores with an empty Version.
$restoreArgs = @(
    'restore',
    $project,
    '--configfile', $nuGetConfig,
    "--property:$channelProperty",
    "--property:$hostVersionProperty",
    '--force-evaluate'
)
Invoke-Native -FilePath 'dotnet' -ArgumentList $restoreArgs -WorkingDirectory $repo
Invoke-Native -FilePath 'dotnet' -ArgumentList @(
    'run',
    '--project', $project,
    '--property', $channelProperty,
    '--property', $hostVersionProperty,
    '--launch-profile', $launchProfile,
    '--no-restore'
) -WorkingDirectory $repo
