[CmdletBinding()]
param(
    [ValidateSet('17', '18')]
    [string]$Channel = '18',

    [ValidateSet('baseline', 'installed')]
    [string]$Scenario = 'baseline',

    [Parameter(Mandatory)]
    [string]$RunId,

    [string]$Urls = '',

    [string]$NupkgPath = '',

    [int]$StartupTimeoutSeconds = 240,

    [switch]$SkipRestoreBuild,

    # Allow a package that carries no provenance sidecar (a published nupkg, say). Without it the host
    # refuses to start rather than produce installation evidence for an artifact it cannot identify (#266).
    [switch]$AllowUnidentifiedPackage,

    # Restore Shared and Hub from nuget.org instead of packing them into the local feed: the install a customer
    # gets once both are published. Only the Starter Kit comes from the local feed (#266).
    [switch]$DependenciesFromNuGetOrg
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$templatesRoot = Join-Path $repo 'tests/StarterKit/CleanHost'
$channelKey = "u$Channel"
$hostVersion = if ($Channel -eq '17') { '17.9.0' } else { '18.4.0' }
$runRoot = Join-Path $repo "artifacts/starter-kit/runs/$RunId"
$scenarioRoot = Join-Path $runRoot "$channelKey/$Scenario"
$initPath = Join-Path $scenarioRoot 'db-init.json'
if (-not (Test-Path $initPath)) {
    throw "Missing db-init.json. Run Initialize-StarterKitTestDb.ps1 first for run '$RunId' / $Channel / $Scenario."
}
$init = Get-Content -LiteralPath $initPath -Raw | ConvertFrom-Json
$dbFile = [string]$init.dbFile
$hostScratch = [string]$init.hostScratchRoot
$logFile = Join-Path $scenarioRoot 'host.log'
$errLogFile = Join-Path $scenarioRoot 'host.err.log'

$adminUser = if ($env:UMBFY_SK001_ADMIN_EMAIL) { $env:UMBFY_SK001_ADMIN_EMAIL } else { 'admin@local.test' }
$adminPassword = if ($env:UMBFY_SK001_ADMIN_PASSWORD) { $env:UMBFY_SK001_ADMIN_PASSWORD } else {
    if ($env:UMBFY_ENV021_ADMIN_PASSWORD) { $env:UMBFY_ENV021_ADMIN_PASSWORD } else { 'Sk00_1_Val!dation_P@ss1' }
}
$adminName = if ($env:UMBFY_SK001_ADMIN_NAME) { $env:UMBFY_SK001_ADMIN_NAME } else { 'Administrator' }

if ([string]::IsNullOrWhiteSpace($Urls)) {
    $httpPort = Get-Random -Minimum 45000 -Maximum 52000
    $Urls = "http://127.0.0.1:$httpPort"
}

function Assert-DisposablePath([string]$Path) {
    $full = [System.IO.Path]::GetFullPath($Path)
    $artifactRoot = [System.IO.Path]::GetFullPath((Join-Path $repo 'artifacts/starter-kit'))
    $tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
    $ok = $full.StartsWith($artifactRoot, [StringComparison]::OrdinalIgnoreCase) -or
        ($full.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase) -and $full -match 'umbfy-sk001-')
    if (-not $ok) {
        throw "Refusing to materialize host outside disposable Starter Kit paths: $full"
    }
}

Assert-DisposablePath $hostScratch
Assert-DisposablePath $scenarioRoot

$builtProject = Join-Path $hostScratch 'CleanHost.csproj'
# Provenance of the package this host installs, reported so a run's evidence names the exact artifact (#266).
$packageSha256 = $null
$packageSourceId = $null
$packageBuiltUtc = $null
$needsMaterialize = -not (Test-Path $builtProject)
if ($needsMaterialize -or -not $SkipRestoreBuild) {
    if (Test-Path $hostScratch) {
        Remove-Item -LiteralPath $hostScratch -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $hostScratch | Out-Null

    $feedDir = Join-Path $hostScratch 'local-feed'
    New-Item -ItemType Directory -Force -Path $feedDir | Out-Null

    $packageVersion = '0.0.0'
    if ($Scenario -eq 'installed') {
        if (-not $NupkgPath) {
            # #266: the newest nupkg of the right version is not evidence; it has to be the one packed from
            # this working tree. The resolver packs when it is not, and records what it packed from.
            $artifact = Resolve-UmbfyPackedArtifact -Name 'StarterKit'
            $NupkgPath = $artifact.Path
            $packageSha256 = $artifact.Sha256
            $packageSourceId = $artifact.SourceId
            $packageBuiltUtc = $artifact.BuiltUtc
        }
        Copy-Item $NupkgPath $feedDir
        $snupkg = [System.IO.Path]::ChangeExtension($NupkgPath, '.snupkg')
        if (Test-Path $snupkg) { Copy-Item $snupkg $feedDir }

        # The provenance travels into the feed with the package, so a later restart out of this same host
        # can name the artifact it is running rather than report a bare hash (#266).
        $identity = Assert-UmbfyArtifactIdentity -Nupkg $NupkgPath -AllowUnidentified:$AllowUnidentifiedPackage
        $packageSha256 = $identity.Sha256
        if (-not $packageSourceId) { $packageSourceId = $identity.SourceId }
        if (-not $packageBuiltUtc) { $packageBuiltUtc = $identity.BuiltUtc }
        if ($identity.Sidecar) { Copy-Item $identity.Sidecar $feedDir }

        $packageVersion = [regex]::Match((Split-Path $NupkgPath -Leaf), 'UMBFY\.Umbraco\.StarterKit\.(.+)\.nupkg').Groups[1].Value

        if ($DependenciesFromNuGetOrg) {
            # A copy of Shared or Hub packed locally under the published version would otherwise be reused from
            # the global packages folder, and the run would not test what nuget.org serves.
            Clear-UmbfyGlobalPackageCache -FeedDir $feedDir -AlsoIds @('UMBFY.Umbraco.Shared', 'UMBFY.Umbraco.Hub')
        }
        else {
            # Shared and Hub are required published dependencies of every extension. Pack them into the local feed.
            Add-UmbfyDependenciesToFeed -FeedDir $feedDir

            # ... and make sure the feed is what restore actually reads.
            Clear-UmbfyGlobalPackageCache -FeedDir $feedDir
        }
    }

    $nugetConfig = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
$(if ($Scenario -eq 'installed') { "    <add key=`"local-starter-kit`" value=`"$feedDir`" />" })
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
$(if ($Scenario -eq 'installed' -and $DependenciesFromNuGetOrg) { @"
  <packageSourceMapping>
    <packageSource key="local-starter-kit"><package pattern="UMBFY.Umbraco.StarterKit" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
"@ })
</configuration>
"@
    Set-Content -Path (Join-Path $hostScratch 'nuget.config') -Value $nugetConfig -Encoding UTF8

    $csprojTemplateName = if ($Scenario -eq 'installed') { 'CleanHost.Installed.csproj.template' } else { 'CleanHost.Vanilla.csproj.template' }
    $programTemplateName = if ($Scenario -eq 'installed') { 'Program.Installed.cs.template' } else { 'Program.Vanilla.cs.template' }

    $csproj = (Get-Content -LiteralPath (Join-Path $templatesRoot "Host/$csprojTemplateName") -Raw) `
        -replace '\{\{UMBRACO_VERSION\}\}', $hostVersion `
        -replace '\{\{STARTERKIT_VERSION\}\}', $packageVersion
    $program = Get-Content -LiteralPath (Join-Path $templatesRoot "Host/$programTemplateName") -Raw
    $appsettings = Get-Content -LiteralPath (Join-Path $templatesRoot 'Configuration/appsettings.Validation.json') -Raw

    Set-Content -Path (Join-Path $hostScratch 'CleanHost.csproj') -Value $csproj -Encoding UTF8
    Set-Content -Path (Join-Path $hostScratch 'Program.cs') -Value $program -Encoding UTF8
    Set-Content -Path (Join-Path $hostScratch 'appsettings.json') -Value $appsettings -Encoding UTF8
    Set-Content -Path (Join-Path $hostScratch 'appsettings.Development.json') -Value "{}" -Encoding UTF8

    Invoke-Native -FilePath 'dotnet' -ArgumentList @('restore', 'CleanHost.csproj') -WorkingDirectory $hostScratch
    Invoke-Native -FilePath 'dotnet' -ArgumentList @('build', 'CleanHost.csproj', '-c', 'Release', '--no-restore') -WorkingDirectory $hostScratch
}
else {
    # A restart reuses the host that is already on disk, so the artifact it runs is the one in its own feed:
    # read that rather than report 0.0.0 and leave the restart's identity unproven (#266).
    $packageVersion = '0.0.0'
    if ($Scenario -eq 'installed') {
        $feedNupkg = Get-ChildItem (Join-Path $hostScratch 'local-feed') -Filter 'UMBFY.Umbraco.StarterKit*.nupkg' -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
            Select-Object -First 1
        if (-not $feedNupkg -and $NupkgPath) { $feedNupkg = Get-Item -LiteralPath $NupkgPath }
        if ($feedNupkg) {
            $packageVersion = [regex]::Match($feedNupkg.Name, 'UMBFY\.Umbraco\.StarterKit\.(.+)\.nupkg').Groups[1].Value
            $identity = Assert-UmbfyArtifactIdentity -Nupkg $feedNupkg.FullName -AllowUnidentified:$AllowUnidentifiedPackage
            $packageSha256 = $identity.Sha256
            $packageSourceId = $identity.SourceId
            $packageBuiltUtc = $identity.BuiltUtc
        }
    }
}

# Where each UMBFY package was actually restored from, as NuGet recorded it, so the evidence shows a published
# dependency really came from nuget.org and not from a cache or a local feed (#266).
$umbfyRestored = @()
$assetsPath = Join-Path $hostScratch 'obj/project.assets.json'
if (Test-Path -LiteralPath $assetsPath) {
    $assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json
    $packagesRoot = [string]$assets.project.restore.packagesPath
    foreach ($library in $assets.libraries.PSObject.Properties) {
        if ($library.Name -notmatch '^(?<id>UMBFY\.[^/]+)/(?<version>.+)$') { continue }
        $id = $Matches['id']; $version = $Matches['version']
        $metadataPath = Join-Path $packagesRoot (Join-Path $id.ToLowerInvariant() (Join-Path $version '.nupkg.metadata'))
        $source = $null; $contentHash = $null
        if (Test-Path -LiteralPath $metadataPath) {
            $metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
            $source = [string]$metadata.source
            $contentHash = [string]$metadata.contentHash
        }
        $umbfyRestored += [ordered]@{ id = $id; version = $version; source = $source; contentHash = $contentHash }
    }
}
if ($DependenciesFromNuGetOrg) {
    foreach ($dependency in @('UMBFY.Umbraco.Shared', 'UMBFY.Umbraco.Hub')) {
        $restored = @($umbfyRestored | Where-Object { $_.id -eq $dependency })
        if ($restored.Count -ne 1 -or [string]$restored[0].source -notmatch '^https://api\.nuget\.org/') {
            throw "$dependency was not restored from nuget.org: $(@($restored | ForEach-Object { "$($_.version) from $($_.source)" }) -join ', ')"
        }
    }
}
# Isolate env mutations to this process launch via a wrapper script so the parent shell is untouched.
# The runner is Windows for the self-hosted CMS validation job and Linux/macOS locally, so the launcher is
# written in the shell of whichever host we are on; the environment and the command are the same either way.
$hostEnv = [ordered]@{
    ASPNETCORE_ENVIRONMENT                           = 'Development'
    ASPNETCORE_URLS                                  = $Urls
    DOTNET_LAUNCH_PROFILE                            = ''
    ConnectionStrings__umbracoDbDSN                  = "Data Source=$dbFile;Cache=Shared;Foreign Keys=True;Pooling=True"
    ConnectionStrings__umbracoDbDSN_ProviderName     = 'Microsoft.Data.Sqlite'
    Umbraco__CMS__Unattended__InstallUnattended      = 'true'
    Umbraco__CMS__Unattended__UpgradeUnattended      = 'true'
    Umbraco__CMS__Global__InstallMissingDatabase     = 'true'
    Umbraco__CMS__Unattended__UnattendedUserName     = $adminName
    Umbraco__CMS__Unattended__UnattendedUserEmail    = $adminUser
    Umbraco__CMS__Unattended__UnattendedUserPassword = $adminPassword
    Umbraco__CMS__Unattended__UnattendedTelemetryLevel = 'Minimal'
    Umbraco__CMS__WebRouting__UmbracoApplicationUrl  = "$($Urls.TrimEnd('/'))/"
    UMBFY__StarterKit__ActiveThemeId                 = 'umbfy.theme.neutral'
}

$dotnetArgs = 'run --project CleanHost.csproj -c Release --no-build --no-launch-profile'

if ($IsWindows) {
    $launcher = Join-Path $hostScratch 'run-host.cmd'
    $lines = @('@echo off', 'setlocal')
    foreach ($pair in $hostEnv.GetEnumerator()) {
        # Inside a quoted set, a batch file reads %% as one literal % and leaves ! alone (no delayed expansion).
        $lines += 'set "{0}={1}"' -f $pair.Key, ($pair.Value -replace '%', '%%')
    }

    $lines += 'cd /d "{0}"' -f $hostScratch
    $lines += "dotnet $dotnetArgs"
    Set-Content -Path $launcher -Value $lines -Encoding ASCII

    $shell = $env:ComSpec
    if ([string]::IsNullOrWhiteSpace($shell)) { $shell = 'cmd.exe' }

    $shellArgs = @('/c', $launcher)
}
else {
    $launcher = Join-Path $hostScratch 'run-host.sh'
    $lines = @('#!/usr/bin/env bash', 'set -euo pipefail')
    foreach ($pair in $hostEnv.GetEnumerator()) {
        $lines += "export {0}='{1}'" -f $pair.Key, ($pair.Value -replace "'", "'\''")
    }

    $lines += "cd '{0}'" -f $hostScratch
    $lines += "exec dotnet $dotnetArgs"
    Set-Content -Path $launcher -Value $lines -Encoding UTF8
    & chmod +x $launcher

    $shell = '/bin/bash'
    $shellArgs = @($launcher)
}

if (Test-Path $logFile) { Remove-Item -LiteralPath $logFile -Force }
if (Test-Path $errLogFile) { Remove-Item -LiteralPath $errLogFile -Force }

$proc = Start-Process -FilePath $shell -ArgumentList $shellArgs `
    -WorkingDirectory $hostScratch `
    -PassThru `
    -RedirectStandardOutput $logFile `
    -RedirectStandardError $errLogFile

$meta = [ordered]@{
    runId               = $RunId
    channel             = $Channel
    scenario            = $Scenario
    urls                = $Urls
    dbFile              = $dbFile
    hostScratch         = $hostScratch
    logFile             = $logFile
    errLogFile          = $errLogFile
    processId           = $proc.Id
    packageVersion      = $packageVersion
    packageSha256       = $packageSha256
    packageSourceId     = $packageSourceId
    packageBuiltUtc     = $packageBuiltUtc
    umbfyPackages       = $umbfyRestored
    adminEmail          = $adminUser
    startupTimeoutSec   = $StartupTimeoutSeconds
}
($meta | ConvertTo-Json -Depth 6) | Set-Content -Path (Join-Path $scenarioRoot 'host-meta.json') -Encoding UTF8

Write-Host "Started CleanHost PID=$($proc.Id) urls=$Urls scenario=$Scenario channel=$Channel"
Write-Output ($meta | ConvertTo-Json -Depth 6 -Compress)
