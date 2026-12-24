#requires -Version 7.2
[CmdletBinding()]
param(
    [ValidateSet('17', '18')][string]$Channel = '18',
    [string]$EvidenceDirectory = ''
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')
$repo = Get-CiRepoRoot
if ([string]::IsNullOrWhiteSpace($EvidenceDirectory)) {
    $EvidenceDirectory = Join-Path $repo ("artifacts/ci/" + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
}
$evidence = [IO.Path]::GetFullPath($EvidenceDirectory)
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
$workspace = $null
$exitCode = 0
$startupNote = ''
try {
    & (Join-Path $PSScriptRoot 'Test-RunnerPrerequisites.ps1')
    $started = & (Join-Path $PSScriptRoot 'Start-DisposableUmbracoHost.ps1') -Channel $Channel -Role 'A' -EvidenceDirectory $evidence
    $workspace = [string]$started.workspace
    $credential = Join-Path $workspace 'credential.env'
    Get-Content -LiteralPath $credential | ForEach-Object {
        $pair = $_.Split('=', 2)
        Set-Item -Path "Env:$($pair[0])" -Value $pair[1]
    }
    $ui = Join-Path $repo 'tests/ci/ui'
    Push-Location $ui
    try {
        & $script:CiNpm ci
        if ($LASTEXITCODE -ne 0) { throw "npm ci failed with $LASTEXITCODE" }
        & $script:CiNpx playwright install chromium
        if ($LASTEXITCODE -ne 0) { throw "playwright install failed with $LASTEXITCODE" }
        & $script:CiNpx playwright test
        $exitCode = $LASTEXITCODE
    }
    finally { Pop-Location }
    if ($exitCode -ne 0) { $startupNote = "Playwright exited $exitCode. Failure screenshots and traces were kept when the browser reached a page." }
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
    [GC]::Collect()
    [GC]::WaitForPendingFinalizers()
    Get-ChildItem -Path (Join-Path $evidence 'logs') -File -Recurse -ErrorAction SilentlyContinue | ForEach-Object {
        Protect-CiFile -Path $_.FullName -Secrets @($secret)
    }
    try {
        & (Join-Path $PSScriptRoot 'Write-CiReport.ps1') -EvidenceDirectory $evidence -ExitCode $exitCode -StartupNote $startupNote
    }
    catch { Write-Host $_.Exception.Message }
    foreach ($name in @('UMBFY_CI_ADMIN_PASSWORD', 'UMBFY_CI_ADMIN_EMAIL', 'UMBFY_CI_BASE_URL', 'UMBFY_CI_SEED_MANIFEST', 'UMBFY_CI_EVIDENCE', 'UMBFY_CI_UMBRACO_CHANNEL')) {
        Remove-Item "Env:$name" -ErrorAction SilentlyContinue
    }
}
if ($exitCode -ne 0) { exit $exitCode }
Write-Host "UI smoke evidence: $evidence"
