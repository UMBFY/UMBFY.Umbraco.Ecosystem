#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EvidenceDirectory,
    [string]$Repository = 'UMBFY/UMBFY.Umbraco.Ecosystem',
    [string]$RunnerName = '',
    [int]$ExitCode = 0,
    [string]$StartupNote = ''
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')
$evidence = [IO.Path]::GetFullPath($EvidenceDirectory)
$summaryDir = Join-Path $evidence 'summary'
New-Item -ItemType Directory -Path $summaryDir -Force | Out-Null
$repo = Get-CiRepoRoot
Push-Location $repo
try {
    $sha = (& git rev-parse HEAD).Trim()
    $branch = (& git rev-parse --abbrev-ref HEAD).Trim()
}
finally { Pop-Location }
if (-not $RunnerName) { $RunnerName = if ($env:RUNNER_NAME) { $env:RUNNER_NAME } else { $env:COMPUTERNAME } }

function Read-JsonFile([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { return $null }
    return Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json
}

$seed = Read-JsonFile (Join-Path $evidence 'seed.json')
$blockedFile = Join-Path $repo 'tests/ci/ui/blocked.json'
$blocked = @()
if (Test-Path -LiteralPath $blockedFile) { $blocked = @((Read-JsonFile $blockedFile).scenarios) }

$script:CiScenarios = [System.Collections.Generic.List[object]]::new()
function Get-NoteProperty($object, [string]$Name) {
    if ($null -eq $object) { return $null }
    $property = $object.PSObject.Properties[$Name]
    if ($null -eq $property) { return $null }
    return $property.Value
}
function Add-Specs($suite) {
    $specs = @(Get-NoteProperty $suite 'specs')
    if ($specs.Count -gt 0) {
        foreach ($spec in $specs) {
            foreach ($testCase in @($spec.tests)) {
                $result = @($testCase.results) | Select-Object -Last 1
                if (-not $result) { continue }
                $status = [string]$result.status
                $annotation = @(Get-NoteProperty $testCase 'annotations') | Where-Object { $_.type -eq 'blocked' } | Select-Object -First 1
                if ($annotation) { $status = 'blocked' }
                $message = ''
                $errorObject = Get-NoteProperty $result 'error'
                if ($errorObject) {
                    $errorMessage = Get-NoteProperty $errorObject 'message'
                    if ($errorMessage) { $message = Protect-CiText -Text ([string]$errorMessage) -Secrets @() }
                }
                $duration = 0
                $durationValue = Get-NoteProperty $result 'duration'
                if ($durationValue) { $duration = [int]$durationValue }
                $script:CiScenarios.Add([pscustomobject]@{
                    title = [string]$spec.title
                    status = $status
                    durationMs = $duration
                    message = $message
                })
            }
        }
    }
    foreach ($child in @(Get-NoteProperty $suite 'suites')) { if ($child) { Add-Specs $child } }
}
$playwright = Read-JsonFile (Join-Path $evidence 'test-results/playwright.json')
if ($playwright -and $playwright.suites) {
    foreach ($suite in @($playwright.suites)) { Add-Specs $suite }
}

$passed = @($script:CiScenarios | Where-Object { $_.status -eq 'passed' }).Count
$failed = @($script:CiScenarios | Where-Object { $_.status -in @('failed', 'timedOut', 'interrupted') }).Count
$skipped = @($script:CiScenarios | Where-Object { $_.status -eq 'skipped' }).Count
$blockedCount = @($script:CiScenarios | Where-Object { $_.status -eq 'blocked' }).Count + @($blocked).Count

$screenshots = @()
$shotDir = Join-Path $evidence 'screenshots'
if (Test-Path $shotDir) {
    $screenshots = @(Get-ChildItem $shotDir -Filter '*.png' | Sort-Object Name | ForEach-Object { $_.Name })
}

$backend = @()
$trxFiles = @(Get-ChildItem -Path (Join-Path $evidence 'test-results') -Filter '*.trx' -ErrorAction SilentlyContinue)
foreach ($trxFile in $trxFiles) {
    [xml]$trx = Get-Content -LiteralPath $trxFile.FullName
    $counters = $trx.TestRun.ResultSummary.Counters
    $backend += [pscustomobject]@{
        file = $trxFile.Name
        total = [int]$counters.total
        passed = [int]$counters.passed
        failed = [int]$counters.failed
    }
}

$umbraco = if ($seed) { [string]$seed.umbracoVersion } else { 'not started' }
$channel = if ($seed) { [string]$seed.umbracoChannel } else { 'not started' }
$hostKind = if ($seed) { [string]$seed.hostKind } else { 'not started' }
$packages = @()
if ($seed -and $seed.packages) { $packages = @($seed.packages) }

$lines = [System.Collections.Generic.List[string]]::new()
[void]$lines.Add('# UMBFY CI evidence')
[void]$lines.Add('')
[void]$lines.Add("- Repository: $Repository")
[void]$lines.Add("- Branch: $branch")
[void]$lines.Add("- Commit: $sha")
[void]$lines.Add("- Runner: $RunnerName")
[void]$lines.Add("- Host kind: $hostKind")
[void]$lines.Add("- Umbraco: $umbraco (channel $channel)")
[void]$lines.Add('- Browser: chromium')
[void]$lines.Add('- Viewports: desktop 1440x900, tablet 834x1112, mobile 390x844')
[void]$lines.Add("- UI passed: $passed")
[void]$lines.Add("- UI failed: $failed")
[void]$lines.Add("- UI blocked annotations: $blockedCount")
[void]$lines.Add("- UI skipped: $skipped")
[void]$lines.Add("- Process exit: $ExitCode")
if ($StartupNote) { [void]$lines.Add("- Startup: $StartupNote") }
if ($screenshots.Count -eq 0) {
    [void]$lines.Add('- Screenshots: none. Backend-only runs do not fabricate UI images. If the host did not start, the startup logs explain why.')
}
[void]$lines.Add('')
[void]$lines.Add('## Packages')
if ($packages.Count -eq 0) { [void]$lines.Add('- Not recorded.') }
foreach ($package in $packages) { [void]$lines.Add("- $($package.id) $($package.version)") }
[void]$lines.Add('')
[void]$lines.Add('## Scenarios')
if ($script:CiScenarios.Count -eq 0) { [void]$lines.Add('- No Playwright scenarios were executed.') }
foreach ($scenario in $script:CiScenarios) {
    [void]$lines.Add("- $($scenario.status.ToUpperInvariant()) $($scenario.title) ($($scenario.durationMs) ms)")
    if ($scenario.message) { [void]$lines.Add("  - $($scenario.message.Replace("`n", ' '))") }
}
[void]$lines.Add('')
[void]$lines.Add('## Screenshots')
foreach ($shot in $screenshots) { [void]$lines.Add("- [$shot](../screenshots/$shot)") }
[void]$lines.Add('')
[void]$lines.Add('## Blocked or not run')
foreach ($item in $blocked) { [void]$lines.Add("- $($item.status) $($item.id): $($item.reason)") }
[void]$lines.Add('')
[void]$lines.Add('## Backend')
if ($backend.Count -eq 0) { [void]$lines.Add('- No TRX results in this evidence directory.') }
foreach ($row in $backend) { [void]$lines.Add("- $($row.file): total $($row.total), passed $($row.passed), failed $($row.failed)") }

$markdown = $lines -join "`n"
Set-Content -LiteralPath (Join-Path $summaryDir 'report.md') -Value $markdown
if ($env:GITHUB_STEP_SUMMARY) { Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value $markdown }

function Encode([string]$Value) { return [Net.WebUtility]::HtmlEncode($Value) }
$html = [System.Collections.Generic.List[string]]::new()
[void]$html.Add('<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><title>UMBFY CI evidence</title>')
[void]$html.Add('<style>body{font-family:Segoe UI,sans-serif;margin:2rem;color:#1b1b1b} img{max-width:100%;border:1px solid #ccc;margin:1rem 0} code{background:#f3f3f3;padding:0 .2rem}</style></head><body>')
[void]$html.Add('<h1>UMBFY CI evidence</h1>')
[void]$html.Add("<p>Repository <code>$(Encode $Repository)</code><br>Branch <code>$(Encode $branch)</code><br>Commit <code>$(Encode $sha)</code><br>Runner <code>$(Encode $RunnerName)</code></p>")
[void]$html.Add("<p>Host <code>$(Encode $hostKind)</code><br>Umbraco <code>$(Encode $umbraco)</code> channel <code>$(Encode $channel)</code><br>Browser chromium. Viewports desktop 1440x900, tablet 834x1112, mobile 390x844.</p>")
[void]$html.Add("<p>Passed $passed. Failed $failed. Blocked $blockedCount. Skipped $skipped. Exit $ExitCode.</p>")
if ($StartupNote) { [void]$html.Add("<p>$(Encode $StartupNote)</p>") }
[void]$html.Add('<h2>Scenarios</h2><ul>')
foreach ($scenario in $script:CiScenarios) {
    [void]$html.Add("<li>$(Encode $scenario.status.ToUpperInvariant()) $(Encode $scenario.title) ($($scenario.durationMs) ms)</li>")
}
[void]$html.Add('</ul><h2>Screenshots</h2>')
foreach ($shot in $screenshots) {
    [void]$html.Add("<h3>$(Encode $shot)</h3><img src=`"../screenshots/$shot`" alt=`"$(Encode $shot)`">")
}
[void]$html.Add('<h2>Blocked or not run</h2><ul>')
foreach ($item in $blocked) { [void]$html.Add("<li><strong>$(Encode $item.status)</strong> $(Encode $item.id): $(Encode $item.reason)</li>") }
[void]$html.Add('</ul></body></html>')
Set-Content -LiteralPath (Join-Path $summaryDir 'report.html') -Value ($html -join "`n")
Write-Host "Wrote $(Join-Path $summaryDir 'report.md')"
