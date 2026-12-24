#requires -Version 7.2
<#
.SYNOPSIS
    Runs the Starter Kit browser QA pipeline (tests/qa) against a disposable Umbraco host.

.DESCRIPTION
    One job gets its own published host, its own SQLite database, its own free TCP port and its own
    workspace, so several jobs can run on the same self-hosted runner at once. The host's admin password is
    generated per run, passed to Playwright through the environment, and scrubbed from every log and report
    this script leaves behind; it is never written to an artifact.
#>
[CmdletBinding()]
param(
    [ValidateSet('17', '18')][string]$Channel = '18',
    [string]$EvidenceDirectory = '',
    [ValidateSet('A', 'B')][string]$Role = 'A',
    [string]$Grep = '',
    # For a machine whose Playwright browsers are already installed (a developer box); CI always installs.
    [switch]$SkipBrowserInstall
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')

$repo = Get-CiRepoRoot
if ([string]::IsNullOrWhiteSpace($EvidenceDirectory)) {
    $EvidenceDirectory = Join-Path $repo ("artifacts/ci/" + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss') + '-sk-qa')
}
$evidence = [IO.Path]::GetFullPath($EvidenceDirectory)
New-Item -ItemType Directory -Path $evidence -Force | Out-Null

$workspace = $null
$exitCode = 0
$startupNote = ''
try {
    & (Join-Path $PSScriptRoot 'Test-RunnerPrerequisites.ps1')
    $started = & (Join-Path $PSScriptRoot 'Start-DisposableUmbracoHost.ps1') -Channel $Channel -Role $Role -EvidenceDirectory $evidence
    $workspace = [string]$started.workspace
    $baseUrl = [string]$started.baseUrl

    Get-Content -LiteralPath (Join-Path $workspace 'credential.env') | ForEach-Object {
        $pair = $_.Split('=', 2)
        Set-Item -Path "Env:$($pair[0])" -Value $pair[1]
    }

    # The site and the backoffice are the same origin on a CI host: it listens on one loopback port.
    $env:UMBFY_QA_SITE = $baseUrl
    $env:UMBFY_QA_BACKOFFICE = $baseUrl
    $env:UMBFY_BO_USER = $env:UMBFY_CI_ADMIN_EMAIL
    $env:UMBFY_BO_PASSWORD = $env:UMBFY_CI_ADMIN_PASSWORD

    Push-Location $repo
    try {
        & $script:CiNpm ci
        if ($LASTEXITCODE -ne 0) { throw "npm ci failed with $LASTEXITCODE" }
        # Every engine the configuration declares projects for. Installing Chromium alone left the Firefox and
        # WebKit projects to fail on a missing browser, which is a broken run, not a cross-browser check.
        if (-not $SkipBrowserInstall) {
            & $script:CiNpx playwright install --with-deps chromium firefox webkit
            if ($LASTEXITCODE -ne 0) { throw "playwright install failed with $LASTEXITCODE" }
        }

        $arguments = @('playwright', 'test', '--config', 'tests/qa/playwright.config.mjs')
        if (-not [string]::IsNullOrWhiteSpace($Grep)) { $arguments += @('--grep', $Grep) }
        & $script:CiNpx @arguments
        $exitCode = $LASTEXITCODE
    }
    finally { Pop-Location }

    if ($exitCode -ne 0) {
        $startupNote = "The QA pipeline exited $exitCode. The acceptance report and the failure screenshots are in this artifact."
    }
}
catch {
    $exitCode = 1
    $startupNote = Protect-CiText -Text $_.Exception.Message -Secrets @($env:UMBFY_CI_ADMIN_PASSWORD)
    Write-Host $startupNote
}
finally {
    $secret = $env:UMBFY_CI_ADMIN_PASSWORD
    if ($workspace) {
        try { & (Join-Path $PSScriptRoot 'Stop-DisposableUmbracoHost.ps1') -Workspace $workspace }
        catch { Write-Host $_.Exception.Message }
    }

    # Everything the pipeline wrote travels with the evidence, scrubbed of the run's password.
    $qa = Join-Path $repo 'artifacts/starter-kit/qa'
    if (Test-Path -LiteralPath $qa) {
        $target = Join-Path $evidence 'starter-kit-qa'
        New-Item -ItemType Directory -Path $target -Force | Out-Null
        Copy-Item -LiteralPath $qa -Destination $target -Recurse -Force
    }
    Get-ChildItem -Path $evidence -File -Recurse -Include *.log, *.json, *.md, *.txt, *.html -ErrorAction SilentlyContinue |
        ForEach-Object { Protect-CiFile -Path $_.FullName -Secrets @($secret) }

    foreach ($name in @('UMBFY_BO_PASSWORD', 'UMBFY_CI_ADMIN_PASSWORD', 'UMBFY_BO_USER', 'UMBFY_CI_ADMIN_EMAIL')) {
        Remove-Item -Path "Env:$name" -ErrorAction SilentlyContinue
    }
}

exit $exitCode
