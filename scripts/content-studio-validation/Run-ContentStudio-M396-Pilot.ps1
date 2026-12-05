# M3.9.6 Windows orchestrator: seed helpers + unpaid SEO/BI E2E on the pilot host.
# Does NOT call OpenAI unless -AllowRealOpenAi is set AND keys + budget are present (still owner-gated).
#
# Practical workflow (GUIDs auto-wired from seed-summary.json — no manual copy):
#   1) Fresh host:  ./Start-ContentStudioPilotHost.ps1 -FakeAi
#   2) Reuse DB:    ./Start-ContentStudioPilotHost.ps1 -FakeAi -ReuseDatabase
#   3) Seed + E2E:  ./Run-ContentStudio-M396-Pilot.ps1 -FakeAi -SkipRealOpenAi -SeedKits -SeedRestrictedEditor
#   4) Evidence:    docs/packages/ContentStudio/media/m396 + VALIDATION-EVIDENCE-M3.9.6.md
#   5) Real OpenAI: owner-only — see M3.9.6-REAL-AI-PILOT.md (budget advisory for provider spend;
#                   CONTENT_STUDIO_OPENAI_BUDGET_USD is enforced by validation scripts as a gate,
#                   not as a live OpenAI hard-cap inside the package).
#
# Password: set UMBFY_CI_ADMIN_PASSWORD or Umbraco__CMS__Unattended__UnattendedUserPassword in the
# session (SecureString via Read-Host -AsSecureString then convert). Never commit secrets.
[CmdletBinding()]
param(
    [switch]$FakeAi,
    [switch]$SkipRealOpenAi,
    [switch]$SkipSeoE2E,
    [switch]$SkipBiE2E,
    [switch]$AllowRealOpenAi,
    [switch]$SeedKits,
    [switch]$SeedRestrictedEditor
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Set-Location $repo

function Assert-PilotBackofficeUrl {
    param([string]$Url)
    if ([string]::IsNullOrWhiteSpace($Url)) { $Url = 'https://127.0.0.1:44372' }
    $uri = [Uri]$Url
    $hostName = $uri.Host.ToLowerInvariant()
    $allowed = @('127.0.0.1', 'localhost', '::1') -contains $hostName -or $hostName.EndsWith('.local') -or $hostName.EndsWith('.test')
    if (-not $allowed) {
        throw "Refusing non-pilot QA_BACKOFFICE host '$hostName'. Use loopback / .local / .test only."
    }
    if ($hostName -match 'prod|production|live|customer') {
        throw "Refusing host that looks like production: $Url"
    }
}

function Assert-DisposablePilotEnvironment {
    param([switch]$RequireFakeAi)
    Assert-PilotBackofficeUrl $env:QA_BACKOFFICE
    if ($RequireFakeAi) {
        $fake = $env:CONTENT_STUDIO_PILOT_FAKE_AI
        if ($fake -ne '1' -and $fake -ne 'true' -and -not $FakeAi) {
            throw "Synthetic seeding requires a disposable Fake AI pilot (-FakeAi or CONTENT_STUDIO_PILOT_FAKE_AI=1). Refusing accidental production data modification."
        }
    }
    if ($env:CS_PILOT_ALLOW_PRODUCTION_SEED -eq '1') {
        throw 'CS_PILOT_ALLOW_PRODUCTION_SEED is not permitted. Use a disposable pilot host only.'
    }
}

function Import-SeedSummaryEnv {
    param([string]$SeedDir)
    $summaryPath = Join-Path $SeedDir 'seed-summary.json'
    if (-not (Test-Path -LiteralPath $summaryPath)) {
        throw "Seed summary not found at $summaryPath after SeedKits."
    }
    $summary = Get-Content -LiteralPath $summaryPath -Raw | ConvertFrom-Json
    if (-not $summary.envHints -or [string]::IsNullOrWhiteSpace([string]$summary.envHints.CS_PILOT_SITE_ROOT)) {
        throw "seed-summary.json missing envHints.CS_PILOT_SITE_ROOT"
    }
    $env:CS_PILOT_SITE_ROOT = [string]$summary.envHints.CS_PILOT_SITE_ROOT
    $env:CS_PILOT_SITE_ROOT_B = [string]$summary.envHints.CS_PILOT_SITE_ROOT_B
    if ($summary.envHints.CS_PILOT_CULTURE) {
        $env:CS_PILOT_CULTURE = [string]$summary.envHints.CS_PILOT_CULTURE
    }
    if ($summary.envHints.CS_PILOT_DOC_KEY -and -not [string]::IsNullOrWhiteSpace([string]$summary.envHints.CS_PILOT_DOC_KEY)) {
        $env:CS_PILOT_DOC_KEY = [string]$summary.envHints.CS_PILOT_DOC_KEY
    }
    Write-Host "Auto-wired from seed-summary.json:"
    Write-Host "  CS_PILOT_SITE_ROOT=$($env:CS_PILOT_SITE_ROOT)"
    Write-Host "  CS_PILOT_SITE_ROOT_B=$($env:CS_PILOT_SITE_ROOT_B)"
    if ($env:CS_PILOT_DOC_KEY) {
        Write-Host "  CS_PILOT_DOC_KEY=$($env:CS_PILOT_DOC_KEY)"
    }
}

if (-not $env:QA_BACKOFFICE) { $env:QA_BACKOFFICE = 'https://127.0.0.1:44372' }
Assert-PilotBackofficeUrl $env:QA_BACKOFFICE

if ($FakeAi) { $env:CONTENT_STUDIO_PILOT_FAKE_AI = '1' }

if (-not $env:QA_PASSWORD -and -not $env:UMBFY_CI_ADMIN_PASSWORD -and -not $env:Umbraco__CMS__Unattended__UnattendedUserPassword) {
    Write-Warning 'No admin password env set. Prompting securely (value not echoed).'
    $secure = Read-Host -AsSecureString -Prompt 'Pilot admin password'
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try {
        $env:QA_PASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
    }
    finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
    }
}

$node = Get-Command node -ErrorAction Stop
$seedKits = Join-Path $PSScriptRoot 'Seed-ContentStudio-M396-Pilot.mjs'
$seedEditor = Join-Path $PSScriptRoot 'Seed-ContentStudio-M396-RestrictedEditor.mjs'
$seo = Join-Path $PSScriptRoot 'Run-ContentStudio-E2E.mjs'
$bi = Join-Path $PSScriptRoot 'Run-ContentStudio-M396-BI-E2E.mjs'
$seedDir = if ($env:CS_M396_SEED_DIR) { $env:CS_M396_SEED_DIR } else { '/tmp/cs-m396-seed' }

Write-Host 'M3.9.6 pilot orchestrator'
Write-Host "  FakeAi=$FakeAi SkipRealOpenAi=$SkipRealOpenAi AllowRealOpenAi=$AllowRealOpenAi"
Write-Host "  Backoffice=$($env:QA_BACKOFFICE)"
Write-Host '  Budget note: CONTENT_STUDIO_OPENAI_BUDGET_USD is an owner/script gate (required when -AllowRealOpenAi); it is not a live OpenAI hard spend cap inside the NuGet package.'

if ($SeedKits -or $SeedRestrictedEditor) {
    Assert-DisposablePilotEnvironment -RequireFakeAi
}

if ($SeedKits) {
    Write-Host '--- Seed Scenario A/B kits ---'
    & $node.Source $seedKits
    if ($LASTEXITCODE -ne 0) { throw "Kit seed failed with exit $LASTEXITCODE" }
    Import-SeedSummaryEnv -SeedDir $seedDir
}

if ($SeedRestrictedEditor) {
    if ([string]::IsNullOrWhiteSpace($env:CS_PILOT_SITE_ROOT_B)) {
        # Prefer auto-wired summary when SeedKits ran in the same invocation; otherwise try disk.
        $summaryPath = Join-Path $seedDir 'seed-summary.json'
        if (Test-Path -LiteralPath $summaryPath) {
            Import-SeedSummaryEnv -SeedDir $seedDir
        }
    }
    if ([string]::IsNullOrWhiteSpace($env:CS_PILOT_SITE_ROOT_B)) {
        throw 'SeedRestrictedEditor requires CS_PILOT_SITE_ROOT_B (auto-wired from SeedKits seed-summary.json).'
    }
    Write-Host '--- Seed restricted editor ---'
    & $node.Source $seedEditor
    if ($LASTEXITCODE -ne 0) { throw "Restricted editor seed failed with exit $LASTEXITCODE" }
}

if (-not $SkipSeoE2E) {
    Write-Host '--- Unpaid SEO E2E (fake AI) ---'
    & $node.Source $seo
    if ($LASTEXITCODE -ne 0) { throw "SEO E2E failed with exit $LASTEXITCODE" }
}

if (-not $SkipBiE2E) {
    Write-Host '--- Unpaid BI full workflow E2E (fake AI) ---'
    & $node.Source $bi
    if ($LASTEXITCODE -ne 0) { throw "BI E2E failed with exit $LASTEXITCODE" }
}

if ($AllowRealOpenAi -and -not $SkipRealOpenAi) {
    if ([string]::IsNullOrWhiteSpace($env:OPENAI_API_KEY) -and [string]::IsNullOrWhiteSpace($env:CONTENT_STUDIO_OPENAI_API_KEY)) {
        throw 'AllowRealOpenAi requires OPENAI_API_KEY or CONTENT_STUDIO_OPENAI_API_KEY in the environment.'
    }
    if ([string]::IsNullOrWhiteSpace($env:CONTENT_STUDIO_OPENAI_BUDGET_USD)) {
        throw 'AllowRealOpenAi requires CONTENT_STUDIO_OPENAI_BUDGET_USD (owner spend gate; not auto-enforced by the OpenAI provider package).'
    }
    Write-Host '--- Real OpenAI path ---'
    Write-Host 'Follow docs/packages/ContentStudio/OPENAI-OWNER-SMOKE-M3.7.md and M3.9.6-REAL-AI-PILOT.md.'
    Write-Host 'This script does not auto-spend. Run owner smoke manually after consent + budget.'
}
else {
    Write-Host 'Real OpenAI: NOT RUN (credentials absent, SkipRealOpenAi, or AllowRealOpenAi not set).'
}

Write-Host 'Done. Evidence: docs/packages/ContentStudio/VALIDATION-EVIDENCE-M3.9.6.md and media/m396/'
