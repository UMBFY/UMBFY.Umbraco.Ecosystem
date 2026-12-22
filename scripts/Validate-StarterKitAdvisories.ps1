<#
.SYNOPSIS
    Proves which dependency advisories a customer sees because of the Starter Kit, and which come from Umbraco.

.DESCRIPTION
    A consumer installing UMBFY.Umbraco.StarterKit sees NuGet audit warnings next to our package, so "it is
    Umbraco's graph, not ours" has to be measured rather than asserted. For each channel this restores two
    throwaway consumer projects against the pinned host version — one vanilla Umbraco, one with the packed Starter
    Kit from the local feed — lists the vulnerable packages of both, and fails when the installed project carries an
    advisory the vanilla one does not.

    It also checks the pin this repository documents for consumers: with Microsoft.Bcl.Cryptography pinned at the
    first patched version, a vanilla restore has to come out clean. If that stops being true the documentation is
    wrong and the gate says so.

    Nothing here changes what the package declares. The pin is host- and consumer-side by deliberate decision
    (see src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj): it is never shipped inside a packed extension.

.EXAMPLE
    ./scripts/Validate-StarterKitAdvisories.ps1
    ./scripts/Validate-StarterKitAdvisories.ps1 -Channel 18 -SkipPinCheck
#>
[CmdletBinding()]
param(
    [ValidateSet('17', '18', 'Both')]
    [string]$Channel = 'Both',

    # The first patched Microsoft.Bcl.Cryptography, as documented to consumers.
    [string]$CryptographyPin = '',

    [switch]$SkipPinCheck,

    [string]$ReportPath = ''
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$runId = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')
if (-not $ReportPath) {
    $ReportPath = Join-Path $repo "artifacts/starter-kit/advisories/$runId.json"
}

$buildProps = [xml](Get-Content -LiteralPath (Join-Path $repo 'Directory.Build.props') -Raw)
$packagesProps = [xml](Get-Content -LiteralPath (Join-Path $repo 'Directory.Packages.props') -Raw)

function Get-PropsValue {
    param([Parameter(Mandatory)][xml]$Document, [Parameter(Mandatory)][string]$Name)
    foreach ($group in $Document.Project.PropertyGroup) {
        $node = $group.ChildNodes | Where-Object { $_.Name -eq $Name } | Select-Object -First 1
        if ($node) { return $node.InnerText.Trim() }
    }
    return $null
}

if (-not $CryptographyPin) {
    foreach ($group in $packagesProps.Project.ItemGroup) {
        $node = @($group.PackageVersion) | Where-Object { $_.Include -eq 'Microsoft.Bcl.Cryptography' } | Select-Object -First 1
        if ($node) { $CryptographyPin = $node.Version }
    }
}
if (-not $CryptographyPin) {
    throw "No Microsoft.Bcl.Cryptography version found in Directory.Packages.props and none was given."
}

$channels = if ($Channel -eq 'Both') { @('17', '18') } else { @($Channel) }
$checks = [System.Collections.Generic.List[object]]::new()

function Add-Check {
    param([Parameter(Mandatory)][string]$Id, [Parameter(Mandatory)][bool]$Ok, [string]$Detail = '')
    $status = if ($Ok) { 'PASS' } else { 'FAIL' }
    $checks.Add([ordered]@{ id = $Id; status = $status; detail = $Detail })
    $colour = if ($Ok) { 'Green' } else { 'Red' }
    Write-Host ("{0,-54} {1}" -f $Id, $status) -ForegroundColor $colour
    if ($Detail) { Write-Host "    $Detail" -ForegroundColor DarkGray }
}

function Get-VulnerablePackages {
    # Returns id -> advisory url[] for everything NuGet audit reports, direct and transitive.
    param([Parameter(Mandatory)][string]$ProjectDir)

    Push-Location $ProjectDir
    try {
        $json = & dotnet list package --vulnerable --include-transitive --format json 2>$null | Out-String
        if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($json)) {
            throw "dotnet list package --vulnerable failed in $ProjectDir"
        }

        $report = $json | ConvertFrom-Json
        $found = [ordered]@{}
        foreach ($project in @($report.projects)) {
            if (-not $project.PSObject.Properties.Name.Contains('frameworks')) { continue }
            foreach ($framework in @($project.frameworks)) {
                if (-not $framework) { continue }
                foreach ($set in @('topLevelPackages', 'transitivePackages')) {
                    # Strict mode: a framework with no vulnerable package of that kind has no such property at all.
                    if (-not $framework.PSObject.Properties.Name.Contains($set)) { continue }
                    foreach ($package in @($framework.$set)) {
                        if (-not $package) { continue }
                        # Keep the array wrapper outside the sort: one advisory would otherwise come back as a
                        # bare string, and strict mode has no .Count for that.
                        $urls = @($package.vulnerabilities | ForEach-Object { $_.advisoryurl } | Sort-Object -Unique)
                        if ($urls.Count -eq 0) { continue }
                        $found[$package.id] = $urls
                    }
                }
            }
        }

        return $found
    }
    finally { Pop-Location }
}

function New-ConsumerProject {
    param(
        [Parameter(Mandatory)][string]$Directory,
        [Parameter(Mandatory)][string]$UmbracoVersion,
        [string]$StarterKitVersion = '',
        [string]$FeedDir = '',
        [string]$BclPin = ''
    )

    New-Item -ItemType Directory -Force -Path $Directory | Out-Null

    $references = @(
        "    <PackageReference Include=`"Umbraco.Cms`" Version=`"$UmbracoVersion`" />"
        "    <PackageReference Include=`"Umbraco.Cms.DevelopmentMode.Backoffice`" Version=`"$UmbracoVersion`" />"
    )
    if ($StarterKitVersion) {
        $references += "    <PackageReference Include=`"UMBFY.Umbraco.StarterKit`" Version=`"$StarterKitVersion`" />"
    }
    if ($BclPin) {
        $references += "    <PackageReference Include=`"Microsoft.Bcl.Cryptography`" Version=`"$BclPin`" />"
    }

    @"
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>
    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
$($references -join "`n")
  </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath (Join-Path $Directory 'consumer.csproj') -Encoding UTF8

    $sources = @('    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />')
    if ($FeedDir) {
        $sources += "    <add key=`"umbfy-local`" value=`"$FeedDir`" />"
    }

    @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
$($sources -join "`n")
  </packageSources>
</configuration>
"@ | Set-Content -LiteralPath (Join-Path $Directory 'NuGet.config') -Encoding UTF8

    Push-Location $Directory
    try {
        & dotnet restore --nologo | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "restore failed for the consumer project in $Directory" }
    }
    finally { Pop-Location }
}

$artifact = Resolve-UmbfyPackedArtifact -Name 'StarterKit'
$identity = Assert-UmbfyArtifactIdentity -Nupkg $artifact.Path
if ((Split-Path $artifact.Path -Leaf) -notmatch '^UMBFY\.Umbraco\.StarterKit\.(?<version>.+)\.nupkg$') {
    throw "Cannot read the package version from $(Split-Path $artifact.Path -Leaf)"
}
$starterKitVersion = $Matches['version']
Write-Host "Starter Kit $starterKitVersion from $(Split-Path $artifact.Path -Leaf) ($($identity.SourceId))"
Write-Host "Documented Microsoft.Bcl.Cryptography pin: $CryptographyPin"
Write-Host ""

$root = Join-Path ([System.IO.Path]::GetTempPath()) ("umbfy-advisories-" + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$feed = Join-Path $root 'feed'
New-Item -ItemType Directory -Force -Path $feed | Out-Null
$channelResults = [ordered]@{}

try {
    Copy-Item -LiteralPath $artifact.Path -Destination $feed
    Add-UmbfyDependenciesToFeed -FeedDir $feed
    Clear-UmbfyGlobalPackageCache -FeedDir $feed

    foreach ($ch in $channels) {
        $umbracoVersion = Get-PropsValue -Document $buildProps -Name "Umbraco${ch}HostVersion"
        if (-not $umbracoVersion) { throw "Directory.Build.props has no Umbraco${ch}HostVersion" }
        Write-Host "--- Umbraco $umbracoVersion (channel $ch)" -ForegroundColor Cyan

        $vanillaDir = Join-Path $root "vanilla-$ch"
        New-ConsumerProject -Directory $vanillaDir -UmbracoVersion $umbracoVersion
        $vanilla = Get-VulnerablePackages -ProjectDir $vanillaDir

        $installedDir = Join-Path $root "installed-$ch"
        New-ConsumerProject -Directory $installedDir -UmbracoVersion $umbracoVersion `
            -StarterKitVersion $starterKitVersion -FeedDir $feed
        $installed = Get-VulnerablePackages -ProjectDir $installedDir

        $added = @($installed.Keys | Where-Object { -not $vanilla.Contains($_) } | Sort-Object)
        $addedDetail = if ($added.Count -eq 0) {
            "vanilla: $($vanilla.Count) advisory package(s) [$(($vanilla.Keys | Sort-Object) -join ', ')]; installing the Starter Kit adds none"
        }
        else {
            "the Starter Kit adds: $($added -join ', ')"
        }
        Add-Check "umbraco-$ch-starter-kit-adds-no-advisory" ($added.Count -eq 0) $addedDetail

        $pinned = $null
        if (-not $SkipPinCheck) {
            $pinnedDir = Join-Path $root "pinned-$ch"
            New-ConsumerProject -Directory $pinnedDir -UmbracoVersion $umbracoVersion `
                -StarterKitVersion $starterKitVersion -FeedDir $feed -BclPin $CryptographyPin
            $pinned = Get-VulnerablePackages -ProjectDir $pinnedDir
            $pinDetail = "with Microsoft.Bcl.Cryptography $CryptographyPin`: $($pinned.Count) advisory package(s) remain [$(($pinned.Keys | Sort-Object) -join ', ')]"
            Add-Check "umbraco-$ch-documented-pin-clears-the-cryptography-advisory" `
                (-not $pinned.Contains('Microsoft.Bcl.Cryptography')) $pinDetail
        }

        $channelResults["umbraco-$ch"] = [ordered]@{
            umbracoVersion = $umbracoVersion
            vanilla        = $vanilla
            installed      = $installed
            addedByPackage = $added
            withPin        = $pinned
        }
    }
}
finally {
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}

$failed = @($checks | Where-Object { $_.status -eq 'FAIL' })
$report = [ordered]@{
    runId              = $runId
    utc                = [DateTimeOffset]::UtcNow.ToString('o')
    package            = 'UMBFY.Umbraco.StarterKit'
    packageVersion     = $starterKitVersion
    nupkg              = Split-Path $artifact.Path -Leaf
    sourceId           = $identity.SourceId
    cryptographyPin    = $CryptographyPin
    channels           = $channelResults
    totals             = [ordered]@{
        pass = @($checks | Where-Object { $_.status -eq 'PASS' }).Count
        fail = $failed.Count
    }
    checks             = $checks
}

New-Item -ItemType Directory -Force -Path (Split-Path $ReportPath -Parent) | Out-Null
$report | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $ReportPath -Encoding UTF8
Write-Host ""
Write-Host "Report: $ReportPath"

if ($failed.Count -gt 0) {
    throw "$($failed.Count) advisory check(s) failed: $(($failed | ForEach-Object { $_.id }) -join ', ')"
}
