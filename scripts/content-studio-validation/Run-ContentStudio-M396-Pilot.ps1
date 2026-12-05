# M3.9.6 Windows orchestrator: fake-AI SEO E2E + BI/discovery/context E2E on the pilot host.
# Does NOT call OpenAI unless -AllowRealOpenAi is set AND OPENAI_API_KEY is present (still owner-gated).
# Usage:
#   ./scripts/content-studio-validation/Run-ContentStudio-M396-Pilot.ps1 -FakeAi -SkipRealOpenAi
#   ./scripts/content-studio-validation/Start-ContentStudioPilotHost.ps1 -FakeAi -ReuseDatabase   # first
[CmdletBinding()]
param(
    [switch]$FakeAi,
    [switch]$SkipRealOpenAi,
    [switch]$SkipSeoE2E,
    [switch]$SkipBiE2E,
    [switch]$AllowRealOpenAi
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Set-Location $repo

if ($FakeAi) {
    $env:CONTENT_STUDIO_PILOT_FAKE_AI = '1'
}

$node = Get-Command node -ErrorAction Stop
$seo = Join-Path $PSScriptRoot 'Run-ContentStudio-E2E.mjs'
$bi = Join-Path $PSScriptRoot 'Run-ContentStudio-M396-BI-E2E.mjs'

Write-Host 'M3.9.6 pilot orchestrator'
Write-Host "  FakeAi=$FakeAi SkipRealOpenAi=$SkipRealOpenAi AllowRealOpenAi=$AllowRealOpenAi"

if (-not $SkipSeoE2E) {
    Write-Host '--- Unpaid SEO E2E (fake AI) ---'
    & $node.Source $seo
    if ($LASTEXITCODE -ne 0) { throw "SEO E2E failed with exit $LASTEXITCODE" }
}

if (-not $SkipBiE2E) {
    Write-Host '--- Unpaid BI / discovery / context E2E (fake AI) ---'
    & $node.Source $bi
    if ($LASTEXITCODE -ne 0) { throw "BI E2E failed with exit $LASTEXITCODE" }
}

if ($AllowRealOpenAi -and -not $SkipRealOpenAi -and $env:OPENAI_API_KEY) {
    Write-Host '--- Real OpenAI path ---'
    Write-Host 'Follow docs/packages/ContentStudio/OPENAI-OWNER-SMOKE-M3.7.md and M3.9.6-REAL-AI-PILOT.md.'
    Write-Host 'This script does not auto-spend. Run owner smoke manually after consent + budget.'
}
else {
    Write-Host 'Real OpenAI: NOT RUN (credentials absent, SkipRealOpenAi, or AllowRealOpenAi not set).'
}

Write-Host 'Done. Capture evidence in docs/packages/ContentStudio/VALIDATION-EVIDENCE-M3.9.6.md'
