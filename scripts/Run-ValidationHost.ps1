[CmdletBinding()]
param(
    [ValidateSet('17', '18')]
    [string]$Channel = '18',

    # Disposable unattended install for ENV-02.1 live validation (RuntimeLevel.Run).
    [switch]$Unattended,

    [string]$LocalIdentity = 'validation-source',

    [string]$RemoteApiKey = 'env02-live-validation-key',

    [string]$SqlitePath = ''
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$project = Join-Path $repo 'src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj'
$packagesProps = Join-Path $repo 'Directory.Packages.props'
$channelVersionsProps = Join-Path $repo 'build/ChannelVersions.props'
$channelProperty = "UmbracoChannel=$Channel"

$env:UMBFY_UMBRACO_CHANNEL = $Channel

Write-Host "Validation host channel $Channel (restore/run with --property:$channelProperty)."
Write-Host "Do not use: dotnet run -p:UmbracoChannel=$Channel  (-p means --project)."

if (-not (Test-Path $packagesProps)) {
    throw "Central Package Management file missing: $packagesProps"
}
if (-not (Test-Path $channelVersionsProps)) {
    throw "Channel version pins missing: $channelVersionsProps"
}

# The host version comes from the repository's channel pins (build/ChannelVersions.props), never from a copy here.
$hostVersion = Get-UmbracoHostVersion -Channel $Channel
$hostVersionProperty = "UmbracoHostVersion=$hostVersion"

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
    'src/Extensions/SiteTransfer/UMBFY.Umbraco.SiteTransfer',
    'src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio',
    'src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit',
    'src/Extensions/Hub/UMBFY.Umbraco.Hub'
)
foreach ($relative in $hostGraphProjects) {
    $objChannel = Join-Path (Join-Path $repo $relative) "obj/$Channel"
    if (Test-Path -LiteralPath $objChannel) {
        Write-Host "Clearing stale $relative/obj/$Channel"
        Remove-Item -LiteralPath $objChannel -Recurse -Force
    }
}

# Orphan Clean*.dll from before the host dropped the third-party Clean starter kit still sit in
# bin/ and Umbraco's assembly scanner loads them → FileNotFoundException for Clean.Core.
$hostBin = Join-Path $repo 'src/Platform/UMBFY.Umbraco.Web/bin'
if (Test-Path -LiteralPath $hostBin) {
    $orphans = @(Get-ChildItem -LiteralPath $hostBin -Recurse -File -Filter 'Clean*.dll' -ErrorAction SilentlyContinue)
    if ($orphans.Count -gt 0) {
        Write-Host "Removing $($orphans.Count) orphan Clean starter-kit assembly(ies) from Web/bin"
        $orphans | Remove-Item -Force
    }
}

Write-Host "Host package pin: Umbraco $hostVersion (channel $Channel)"

if ($Unattended) {
    if ([string]::IsNullOrWhiteSpace($SqlitePath)) {
        $SqlitePath = Join-Path ([System.IO.Path]::GetTempPath()) ("umbfy-validation-" + $Channel + ".sqlite.db")
    }

    $sqliteDir = Split-Path -Parent $SqlitePath
    if (-not [string]::IsNullOrWhiteSpace($sqliteDir)) {
        New-Item -ItemType Directory -Path $sqliteDir -Force | Out-Null
    }

    $adminPassword = if ($env:UMBFY_ENV021_ADMIN_PASSWORD) { $env:UMBFY_ENV021_ADMIN_PASSWORD } else { 'Env02_Val!dation_P@ss1' }

    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:ConnectionStrings__umbracoDbDSN = "Data Source=$SqlitePath;Cache=Shared;Foreign Keys=True;Pooling=True"
    $env:ConnectionStrings__umbracoDbDSN_ProviderName = 'Microsoft.Data.Sqlite'
    $env:Umbraco__CMS__Unattended__InstallUnattended = 'true'
    $env:Umbraco__CMS__Unattended__UpgradeUnattended = 'true'
    $env:Umbraco__CMS__Global__InstallMissingDatabase = 'true'
    $env:Umbraco__CMS__Unattended__UnattendedUserName = 'Administrator'
    $env:Umbraco__CMS__Unattended__UnattendedUserEmail = 'admin@local.test'
    $env:Umbraco__CMS__Unattended__UnattendedUserPassword = $adminPassword
    $env:Umbraco__CMS__Unattended__UnattendedTelemetryLevel = 'Minimal'
    $env:UMBFY__SiteTransfer__Enabled = 'true'
    $env:UMBFY__SiteTransfer__LocalIdentity = $LocalIdentity
    $env:UMBFY__SiteTransfer__LocalEnvironmentType = 'Local'
    $env:UMBFY__SiteTransfer__RemoteApiKey = $RemoteApiKey
    $env:UMBFY__SiteTransfer__AllowInboundDeployments = 'true'
    $env:UMBFY__SiteTransfer__AllowHttpForLocalhost = 'true'
    $env:UMBFY__SiteTransfer__LiveValidation__Enabled = 'true'

    Write-Host "Unattended validation mode enabled."
    Write-Host "  LocalIdentity=$LocalIdentity"
    Write-Host "  SQLite=$SqlitePath"
    Write-Host "  LiveValidation=Enabled"
    Write-Host "  Admin password is sourced from env/default disposable secret (not logged)."
}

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
