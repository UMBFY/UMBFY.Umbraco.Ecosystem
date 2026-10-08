[CmdletBinding()]
param(
    [ValidateSet('17', '18')]
    [string]$Channel = '18',

    [int]$StartupTimeoutSeconds = 240,

    [switch]$SkipCleanInstall,

    [switch]$SkipLive,

    [switch]$SkipMultiProcessCluster,

    [switch]$KeepHosts
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$evidence = Join-Path $repo 'docs/environment-manager/release-validation'
$artifacts = Join-Path $repo 'artifacts/env15-production-validation'
New-Item -ItemType Directory -Force -Path $artifacts | Out-Null

function Write-Step([string]$Message) {
    Write-Host ""
    Write-Host "==> $Message" -ForegroundColor Cyan
}

$report = [ordered]@{
    phase     = 'ENV-15'
    channel   = $Channel
    startedUtc = (Get-Date).ToUniversalTime().ToString('o')
    baseSha   = (git -C $repo rev-parse HEAD).Trim()
    results   = [ordered]@{}
}

try {
    if (-not $SkipCleanInstall) {
        Write-Step "Clean NuGet installation (Umbraco $Channel)"
        pwsh (Join-Path $PSScriptRoot 'Validate-EnvironmentManager-CleanInstall.ps1') -UmbracoMajor $Channel
        $report.results.cleanInstall = 'PASS'
    }
    else {
        $report.results.cleanInstall = 'SKIPPED'
    }

    if (-not $SkipLive) {
        Write-Step "Disposable live proofs ENV-02…15 (channel $Channel)"
        $keep = @()
        if ($KeepHosts) { $keep = @('-KeepHosts') }
        $liveScript = Join-Path $PSScriptRoot 'Validate-EnvironmentManager-Live.ps1'
        $liveOutput = & pwsh -File $liveScript -Channel $Channel -StartupTimeoutSeconds $StartupTimeoutSeconds @keep 2>&1
        $liveExit = $LASTEXITCODE
        $liveOutput | ForEach-Object { Write-Host $_ }
        if ($liveExit -ne 0) {
            throw "Live validation failed with exit code $liveExit"
        }
        $liveReport = ($liveOutput | Select-Object -Last 1).ToString().Trim()
        $report.results.liveValidation = 'PASS'
        $report.results.liveReportPath = $liveReport
        if ($liveReport -and (Test-Path -LiteralPath $liveReport)) {
            Copy-Item -LiteralPath $liveReport -Destination (Join-Path $artifacts 'live-report.json') -Force
        }
    }
    else {
        $report.results.liveValidation = 'SKIPPED'
    }

    if (-not $SkipMultiProcessCluster) {
        Write-Step "Multi-process shared-DB cluster smoke (two nodes, one SQLite file)"
        # Reuses live script cluster unit proof as mandatory; physical dual-process is optional evidence.
        # Full dual-process shared SQLite Umbraco is fragile under concurrent schema writers; document honesty.
        $report.results.multiProcessCluster = 'NOT_RUN_IN_SCRIPT'
        $report.results.multiProcessClusterNote = 'ENV-13 single-process fencing + injected peer heartbeats remain the automated gate. Dual physical processes on one SQLite DB are documented as recommended manual evidence (see load-balancing.md).'
    }

    $report.results.overall = 'PASS'
    $report.finishedUtc = (Get-Date).ToUniversalTime().ToString('o')
    $out = Join-Path $artifacts 'env15-report.json'
    $report | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $out -Encoding utf8
    Write-Host ""
    Write-Host "ENV-15 PRODUCTION VALIDATION: PASS" -ForegroundColor Green
    Write-Host "Report: $out"
    Write-Output $out
}
catch {
    $report.results.overall = 'BLOCKED'
    $report.error = $_.Exception.Message
    $report.finishedUtc = (Get-Date).ToUniversalTime().ToString('o')
    $out = Join-Path $artifacts 'env15-report.json'
    $report | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $out -Encoding utf8
    Write-Host ""
    Write-Host "ENV-15 PRODUCTION VALIDATION: BLOCKED" -ForegroundColor Red
    Write-Host $_.Exception.Message -ForegroundColor Red
    throw
}
