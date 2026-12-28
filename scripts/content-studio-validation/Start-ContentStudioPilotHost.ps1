# Start the disposable Content Studio OpenAI pilot host (Umbraco 18 + SQLite + durable DP keys).
# Does NOT call OpenAI. Does NOT print admin passwords.
# Usage: ./scripts/content-studio-validation/Start-ContentStudioPilotHost.ps1 [-FakeAi] [-ReuseDatabase]
[CmdletBinding()]
param(
    [string]$SqlitePath = $(if ($env:CONTENT_STUDIO_PILOT_SQLITE) { $env:CONTENT_STUDIO_PILOT_SQLITE } else { '/tmp/umbfy-cs-pilot-18.sqlite.db' }),
    [string]$KeysPath = $(if ($env:CONTENT_STUDIO_PILOT_KEYS) { $env:CONTENT_STUDIO_PILOT_KEYS } else { '/tmp/umbfy-cs-pilot-keys' }),
    [string]$ApplicationName = $(if ($env:CONTENT_STUDIO_PILOT_APP_NAME) { $env:CONTENT_STUDIO_PILOT_APP_NAME } else { 'umbfy-content-studio-pilot' }),
    [ValidateSet('17', '18')]
    [string]$Channel = $(if ($env:CONTENT_STUDIO_PILOT_CHANNEL) { $env:CONTENT_STUDIO_PILOT_CHANNEL } else { '18' }),
    [switch]$ReuseDatabase,
    [switch]$FakeAi
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$project = Join-Path $repo 'src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj'
. (Join-Path $repo 'scripts/common.ps1')
$hostVersion = Get-UmbracoHostVersion -Channel $Channel

New-Item -ItemType Directory -Path $KeysPath -Force | Out-Null
if (-not $ReuseDatabase) {
    Remove-Item -LiteralPath $SqlitePath -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath ($SqlitePath + '-shm') -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath ($SqlitePath + '-wal') -Force -ErrorAction SilentlyContinue
}

$adminPassword = if ($env:UMBFY_ENV021_ADMIN_PASSWORD) {
    $env:UMBFY_ENV021_ADMIN_PASSWORD
} elseif ($env:Umbraco__CMS__Unattended__UnattendedUserPassword) {
    $env:Umbraco__CMS__Unattended__UnattendedUserPassword
} else {
    'Env02_Val!dation_P@ss1'
}

$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'https://127.0.0.1:44372;http://127.0.0.1:39829'
$env:UMBFY_UMBRACO_CHANNEL = $Channel
$env:ConnectionStrings__umbracoDbDSN = "Data Source=$SqlitePath;Cache=Shared;Foreign Keys=True;Pooling=True"
$env:ConnectionStrings__umbracoDbDSN_ProviderName = 'Microsoft.Data.Sqlite'
$env:Umbraco__CMS__Unattended__InstallUnattended = 'true'
$env:Umbraco__CMS__Unattended__UpgradeUnattended = 'true'
$env:Umbraco__CMS__Global__InstallMissingDatabase = 'true'
$env:Umbraco__CMS__Unattended__UnattendedUserName = 'Administrator'
$env:Umbraco__CMS__Unattended__UnattendedUserEmail = 'admin@local.test'
$env:Umbraco__CMS__Unattended__UnattendedUserPassword = $adminPassword
$env:Umbraco__CMS__Unattended__UnattendedTelemetryLevel = 'Minimal'

$env:UMBFY__DataProtection__KeysPath = $KeysPath
$env:UMBFY__DataProtection__ApplicationName = $ApplicationName
$env:UMBFY__ContentStudio__Ai__DurableKeyRingAttested = 'true'
$env:UMBFY__ContentStudio__Ai__ApplicationName = $ApplicationName
$env:UMBFY__ContentStudio__Ai__AllowedOutboundHosts__0 = 'api.openai.com'
$env:UMBFY__ContentStudio__Ai__Jobs__Enabled = 'true'
$env:UMBFY__ContentStudio__Ai__Jobs__WorkerEnabled = 'true'
$env:UMBFY__ContentStudio__Ai__Jobs__MaxConcurrentJobs = '1'
$env:UMBFY__ContentStudio__Ai__Jobs__MaxQueuedJobs = '10'
$env:UMBFY__ContentStudio__Ai__Jobs__MaxRunningJobs = '2'
# Raised for repeated unpaid BI/generation E2E re-runs on a reused pilot DB (product default is 50/200).
$env:UMBFY__ContentStudio__Ai__Jobs__MaxJobsPerUserPerDay = '100'
$env:UMBFY__ContentStudio__Ai__Jobs__MaxJobsPerSitePerDay = '200'
$env:UMBFY__ContentStudio__Ai__Jobs__PollIntervalSeconds = '5'
$env:UMBFY__ContentStudio__Ai__Jobs__LeaseDurationSeconds = '120'
$env:UMBFY__ContentStudio__Ai__Jobs__RequestTimeoutSeconds = '60'

$enableFakeAi = $FakeAi.IsPresent -or ($env:CONTENT_STUDIO_PILOT_FAKE_AI -eq '1') -or ($env:CONTENT_STUDIO_PILOT_FAKE_AI -eq 'true')
if ($enableFakeAi) {
    $env:CONTENT_STUDIO_PILOT_FAKE_AI = '1'
    $env:UMBFY__ContentStudio__Ai__AllowLocalOllamaEndpoints = 'true'
    $env:UMBFY__ContentStudio__Ai__AllowedOutboundHosts__1 = '127.0.0.1:9'
}

Write-Host "Content Studio pilot host"
Write-Host "  Channel=$Channel SQLite=$SqlitePath Keys=$KeysPath AppName=$ApplicationName"
Write-Host "  URLs=$($env:ASPNETCORE_URLS)"
Write-Host "  OpenAI package: IncludeContentStudioOpenAi=true (Web host only)"
Write-Host "  Fake AI: $enableFakeAi (CONTENT_STUDIO_PILOT_FAKE_AI)"
Write-Host "  Admin password: from UnattendedUserPassword env / Run-ValidationHost default disposable (not printed)"

& dotnet restore $project --configfile (Join-Path $repo 'NuGet.config') `
    --property:"UmbracoChannel=$Channel" --property:"UmbracoHostVersion=$hostVersion" --force-evaluate
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed" }

& dotnet run --project $project `
    --property "UmbracoChannel=$Channel" `
    --property "UmbracoHostVersion=$hostVersion" `
    --property IncludeContentStudioOpenAi=true `
    --no-launch-profile `
    --no-restore `
    --urls $env:ASPNETCORE_URLS
