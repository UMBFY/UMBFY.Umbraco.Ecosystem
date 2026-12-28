<#
.SYNOPSIS
    Publishes the three Ecosystem hosts (API, Customer Portal, Admin Portal) for IIS deployment.

.DESCRIPTION
    Produces one framework-dependent publish folder per host, each containing the web.config that
    IIS needs (AspNetCoreModuleV2). Development-only configuration is removed from the output so
    nothing development-only ships, matching the container image policy.

    Upload the contents of each folder to that host's IIS site root. Do NOT upload App_Data: it holds
    the data-protection key ring and support attachments, which must survive a redeploy.

.PARAMETER OutputRoot
    Directory that receives the three publish folders. Defaults to artifacts/publish.

.PARAMETER Configuration
    Build configuration. Defaults to Release.

.EXAMPLE
    ./scripts/Publish-EcosystemHosts.ps1
#>
[CmdletBinding()]
param(
    [string] $OutputRoot = (Join-Path $PSScriptRoot '../artifacts/publish'),
    [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..')
$OutputRoot = [System.IO.Path]::GetFullPath($OutputRoot)

$hosts = @(
    @{ Name = 'api';    Project = 'src/Ecosystem/UMBFY.Ecosystem.Api/UMBFY.Ecosystem.Api.csproj' }
    @{ Name = 'portal'; Project = 'src/Ecosystem/UMBFY.Ecosystem.Portal/UMBFY.Ecosystem.Portal.csproj' }
    @{ Name = 'admin';  Project = 'src/Ecosystem/UMBFY.Ecosystem.Admin/UMBFY.Ecosystem.Admin.csproj' }
)

foreach ($h in $hosts) {
    $target = Join-Path $OutputRoot $h.Name
    if (Test-Path $target) { Remove-Item $target -Recurse -Force }

    Write-Host "Publishing $($h.Name) -> $target" -ForegroundColor Cyan
    & dotnet publish (Join-Path $repoRoot $h.Project) `
        --configuration $Configuration `
        --output $target `
        /p:EnvironmentName=Production
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $($h.Name)." }

    # Development-only configuration must never reach a public host.
    Get-ChildItem -Path $target -Filter 'appsettings.Development.json' -File |
        Remove-Item -Force
    Get-ChildItem -Path $target -Filter 'appsettings.*.local.json' -File |
        Remove-Item -Force

    if (-not (Test-Path (Join-Path $target 'web.config'))) {
        throw "web.config missing from $($h.Name) publish output; IIS cannot host it."
    }
}

Write-Host ''
Write-Host "Published to $OutputRoot" -ForegroundColor Green
Write-Host 'Next: docs/ecosystem/PRODUCTION-DEPLOYMENT-IIS.md' -ForegroundColor Green
