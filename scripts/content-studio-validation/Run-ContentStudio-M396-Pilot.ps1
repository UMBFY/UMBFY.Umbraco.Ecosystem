# M3.9.6 Windows orchestrator: seed helpers + unpaid SEO/BI E2E on the pilot host.
# Does NOT call OpenAI unless -AllowRealOpenAi is set AND keys + budget are present (still owner-gated).
#
# Practical workflow:
#   1) Fresh host:  ./Start-ContentStudioPilotHost.ps1 -FakeAi
#   2) Reuse DB:    ./Start-ContentStudioPilotHost.ps1 -FakeAi -ReuseDatabase
#   3) Seed kits:   node ./Seed-ContentStudio-M396-Pilot.mjs
#   4) Seed editor: $env:CS_PILOT_SITE_ROOT_B='…'; node ./Seed-ContentStudio-M396-RestrictedEditor.mjs
#   5) Unpaid E2E:  ./Run-ContentStudio-M396-Pilot.ps1 -FakeAi -SkipRealOpenAi
#   6) Evidence:    docs/packages/ContentStudio/media/m396 + VALIDATION-EVIDENCE-M3.9.6.md
#   7) Real OpenAI: owner-only — see M3.9.6-REAL-AI-PILOT.md (budget advisory for provider spend;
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

Write-Host 'M3.9.6 pilot orchestrator'
Write-Host "  FakeAi=$FakeAi SkipRealOpenAi=$SkipRealOpenAi AllowRealOpenAi=$AllowRealOpenAi"
Write-Host "  Backoffice=$($env:QA_BACKOFFICE)"
Write-Host '  Budget note: CONTENT_STUDIO_OPENAI_BUDGET_USD is an owner/script gate (required when -AllowRealOpenAi); it is not a live OpenAI hard spend cap inside the NuGet package.'

if ($SeedKits) {
    Write-Host '--- Seed Scenario A/B kits ---'
    & $node.Source $seedKits
    if ($LASTEXITCODE -ne 0) { throw "Kit seed failed with exit $LASTEXITCODE" }
}

if ($SeedRestrictedEditor) {
    if ([string]::IsNullOrWhiteSpace($env:CS_PILOT_SITE_ROOT_B)) {
        throw 'SeedRestrictedEditor requires CS_PILOT_SITE_ROOT_B (Scenario B home key from kit seed).'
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
