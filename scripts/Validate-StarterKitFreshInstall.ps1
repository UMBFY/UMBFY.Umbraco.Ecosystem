[CmdletBinding()]
param(
    [ValidateSet('17', '18')]
    [string]$Channel = '18',
    # The Starter Kit build to install. Defaults to the artifact packed from this working tree.
    [string]$NupkgPath = '',
    # Restore Shared and Hub from nuget.org, as a customer's install does once both are published. Without it
    # they are packed from this working tree into the local feed.
    [switch]$DependenciesFromNuGetOrg,
    [int]$StartupTimeoutSeconds = 240,
    [int]$InstallTimeoutSeconds = 900,
    [switch]$KeepRuns
)

<#
.SYNOPSIS
    A first install of the Starter Kit, as a customer does it, through to a published website that survives a
    restart (#266).
.DESCRIPTION
      1. Install the package into a disposable clean Umbraco host over HTTPS, with its own SQLite database.
         With -DependenciesFromNuGetOrg, Shared and Hub come from nuget.org, and the run fails unless NuGet
         recorded nuget.org as their source.
      2. Prove the artifact: the installed nupkg's sha256 and the commit it was packed from.
      3. scripts/sk-first-website.mjs: sign in, create a website from the Starter Sites dashboard, edit a page,
         publish it, see the change on the front end, then create a second website beside the first.
      4. Stop the host and start it again on the same database.
      5. scripts/sk-first-website.mjs --verify-only: both websites, the edit and the front end are still there.
    Credentials come from UMBFY_SK001_ADMIN_EMAIL / UMBFY_SK001_ADMIN_PASSWORD and are never written to the
    report. Evidence goes to artifacts/starter-kit/fresh-install/<run>.
#>

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$runId = 'fresh-' + [DateTimeOffset]::UtcNow.ToString('yyyyMMdd-HHmmss')
$evidence = Join-Path $repo "artifacts/starter-kit/fresh-install/$runId-u$Channel"
New-Item -ItemType Directory -Force -Path $evidence | Out-Null

$adminUser = if ($env:UMBFY_SK001_ADMIN_EMAIL) { $env:UMBFY_SK001_ADMIN_EMAIL } else { 'admin@local.test' }
$adminPassword = if ($env:UMBFY_SK001_ADMIN_PASSWORD) { $env:UMBFY_SK001_ADMIN_PASSWORD } else {
    if ($env:UMBFY_ENV021_ADMIN_PASSWORD) { $env:UMBFY_ENV021_ADMIN_PASSWORD } else { 'Sk00_1_Val!dation_P@ss1' }
}

if (-not $NupkgPath) { $NupkgPath = (Resolve-UmbfyPackedArtifact -Name 'StarterKit').Path }
$NupkgPath = (Resolve-Path -LiteralPath $NupkgPath).Path

$steps = [System.Collections.Generic.List[object]]::new()
function Add-Step([string]$Id, [bool]$Passed, [string]$Detail) {
    $steps.Add([ordered]@{ id = $Id; status = $(if ($Passed) { 'PASS' } else { 'FAIL' }); detail = $Detail })
    Write-Host ("{0,-40} {1}" -f $Id, $(if ($Passed) { 'PASS' } else { 'FAIL' })) -ForegroundColor $(if ($Passed) { 'Green' } else { 'Red' })
    if ($Detail) { Write-Host "    $Detail" -ForegroundColor DarkGray }
    if (-not $Passed) { throw "$Id failed: $Detail" }
}

function Start-FreshHost([string]$Urls, [switch]$Restart) {
    $scriptArgs = @(
        '-Channel', $Channel, '-Scenario', 'installed', '-RunId', $runId, '-Urls', $Urls,
        '-NupkgPath', $NupkgPath, '-StartupTimeoutSeconds', $StartupTimeoutSeconds
    )
    if ($DependenciesFromNuGetOrg) { $scriptArgs += '-DependenciesFromNuGetOrg' }
    if ($Restart) { $scriptArgs += '-SkipRestoreBuild' }
    $log = Join-Path $evidence $(if ($Restart) { 'host-restart.log' } else { 'host-install.log' })
    $null = Invoke-Native -FilePath 'pwsh' -ArgumentList (@('-NoProfile', '-File', (Join-Path $repo 'scripts/Run-StarterKitCleanHost.ps1')) + $scriptArgs) -WorkingDirectory $repo 2>&1 |
        Tee-Object -FilePath $log
    $metaPath = Join-Path $repo "artifacts/starter-kit/runs/$runId/u$Channel/installed/host-meta.json"
    if (-not (Test-Path -LiteralPath $metaPath)) { throw "The host wrote no metadata at $metaPath" }
    return Get-Content -LiteralPath $metaPath -Raw | ConvertFrom-Json
}

function Wait-Ready([string]$BaseUrl, [string]$Label) {
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($InstallTimeoutSeconds)
    $started = [DateTimeOffset]::UtcNow
    $last = ''
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        try {
            $response = Invoke-WebRequest -Uri "$BaseUrl/__umbfy/validation/runtime" -UseBasicParsing -TimeoutSec 30 -SkipCertificateCheck
            $state = ($response.Content | ConvertFrom-Json).runtimeLevel
            if ($state -eq 'Run') {
                # The schema install answers 503 until it finishes, so the Starter Kit endpoint is the real gate.
                try {
                    $null = Invoke-WebRequest -Uri "$BaseUrl/__umbfy/validation/starter-kit" -UseBasicParsing -TimeoutSec 60 -SkipCertificateCheck
                    return [int]([DateTimeOffset]::UtcNow - $started).TotalSeconds
                }
                catch { $last = $_.Exception.Message }
            }
            else { $last = "runtimeLevel=$state" }
        }
        catch { $last = $_.Exception.Message }
        Start-Sleep -Seconds 5
    }
    throw "$Label was not ready within $InstallTimeoutSeconds seconds: $last"
}

function Stop-Host($Meta) {
    $process = Get-Process -Id ([int]$Meta.processId) -ErrorAction SilentlyContinue
    if ($process -and -not $process.HasExited) {
        $process.Kill($true)
        $null = $process.WaitForExit(20000)
    }
}

function Invoke-Journey([string]$BaseUrl, [string]$Label, [switch]$VerifyOnly) {
    $env:UMBFY_BO_USER = $adminUser
    $env:UMBFY_BO_PASSWORD = $adminPassword
    try {
        $journeyArgs = @('--max-http-header-size=1048576', (Join-Path $repo 'scripts/sk-first-website.mjs'),
            '--base', $BaseUrl, '--out', (Join-Path $evidence 'web'), '--label', $Label)
        if ($VerifyOnly) { $journeyArgs += '--verify-only' }
        # Shown, not returned: the function's only output is the report.
        Invoke-Native -FilePath 'node' -ArgumentList $journeyArgs -WorkingDirectory $repo | Out-Host
    }
    finally {
        Remove-Item Env:UMBFY_BO_PASSWORD -ErrorAction SilentlyContinue
    }
    $report = Get-Content -LiteralPath (Join-Path $evidence "web/$Label.json") -Raw | ConvertFrom-Json
    return $report
}

$port = Get-Random -Minimum 45000 -Maximum 56000
$urls = "https://127.0.0.1:$port"
$meta = $null
$failure = $null

try {
    $null = Invoke-Native -FilePath 'pwsh' -ArgumentList @(
        '-NoProfile', '-File', (Join-Path $repo 'scripts/Initialize-StarterKitTestDb.ps1'),
        '-Channel', $Channel, '-Scenario', 'installed', '-RunId', $runId
    ) -WorkingDirectory $repo

    Write-Host "`n==> Installing $(Split-Path $NupkgPath -Leaf) on Umbraco $Channel" -ForegroundColor Cyan
    $meta = Start-FreshHost -Urls $urls
    $seconds = Wait-Ready -BaseUrl $urls -Label 'the fresh install'
    Add-Step 'fresh-install-ready' $true "Umbraco $Channel, ready in ${seconds}s"

    $identity = "sha256 $($meta.packageSha256), packed from $($meta.packageSourceId)"
    Add-Step 'artifact-identity' ([bool]$meta.packageSha256 -and [bool]$meta.packageSourceId) $identity

    $packages = @($meta.umbfyPackages | ForEach-Object { "$($_.id) $($_.version) from $($_.source)" })
    $depsOk = $true
    if ($DependenciesFromNuGetOrg) {
        foreach ($dependency in @('UMBFY.Umbraco.Shared', 'UMBFY.Umbraco.Hub')) {
            $restored = @($meta.umbfyPackages | Where-Object { $_.id -eq $dependency -and [string]$_.source -match '^https://api\.nuget\.org/' })
            if ($restored.Count -ne 1) { $depsOk = $false }
        }
    }
    Add-Step 'dependencies-restored' $depsOk ($packages -join '; ')

    $first = Invoke-Journey -BaseUrl $urls -Label 'install'
    Add-Step 'first-and-second-website' ([bool]$first.passed) "$(@($first.steps | Where-Object { $_.ok }).Count)/$(@($first.steps).Count) browser steps"

    Write-Host "`n==> Restarting on the same database" -ForegroundColor Cyan
    Stop-Host $meta
    $meta = Start-FreshHost -Urls $urls -Restart
    $seconds = Wait-Ready -BaseUrl $urls -Label 'the restarted host'
    Add-Step 'restart-ready' $true "ready in ${seconds}s, same artifact: $($meta.packageSha256)"

    $after = Invoke-Journey -BaseUrl $urls -Label 'after-restart' -VerifyOnly
    Add-Step 'websites-survive-restart' ([bool]$after.passed) "$(@($after.steps | Where-Object { $_.ok }).Count)/$(@($after.steps).Count) browser steps"
}
catch {
    $failure = $_.Exception.Message
    Write-Host "FAILED: $failure" -ForegroundColor Red
}
finally {
    if ($meta) { Stop-Host $meta }
    $summary = [ordered]@{
        runId                    = $runId
        channel                  = $Channel
        nupkg                    = Split-Path $NupkgPath -Leaf
        packageSha256            = $(if ($meta) { $meta.packageSha256 } else { $null })
        packageSourceId          = $(if ($meta) { $meta.packageSourceId } else { $null })
        dependenciesFromNuGetOrg = [bool]$DependenciesFromNuGetOrg
        umbfyPackages            = $(if ($meta) { $meta.umbfyPackages } else { @() })
        steps                    = $steps
        passed                   = (-not $failure) -and @($steps | Where-Object { $_.status -ne 'PASS' }).Count -eq 0
        failure                  = $failure
        finishedUtc              = [DateTimeOffset]::UtcNow.ToString('o')
    }
    ($summary | ConvertTo-Json -Depth 8) | Set-Content -LiteralPath (Join-Path $evidence 'summary.json') -Encoding UTF8
    if ($meta -and -not $KeepRuns) {
        $runs = Join-Path $repo "artifacts/starter-kit/runs/$runId"
        if (Test-Path -LiteralPath $runs) {
            # Keep the host logs as evidence; the host build and database are disposable.
            foreach ($log in @('host.log', 'host.err.log')) {
                $path = Join-Path $runs "u$Channel/installed/$log"
                if (Test-Path -LiteralPath $path) { Copy-Item -LiteralPath $path -Destination (Join-Path $evidence "clean-host-$log") }
            }
            Remove-Item -LiteralPath $runs -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
    Write-Host "`nEvidence: $evidence"
}

if ($failure) { exit 1 }
Write-Host "VALID: fresh install of $(Split-Path $NupkgPath -Leaf) on Umbraco $Channel" -ForegroundColor Green
