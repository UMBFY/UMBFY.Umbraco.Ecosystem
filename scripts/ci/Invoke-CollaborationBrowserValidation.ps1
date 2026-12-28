#requires -Version 7.2
[CmdletBinding()]
param(
    [ValidateSet('17', '18')][string]$Channel = '18',
    [Parameter(Mandatory)][string]$EvidenceDirectory
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')
$repo = Get-CiRepoRoot
$evidence = [IO.Path]::GetFullPath($EvidenceDirectory)
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
$workspace = $null
$secret = $null
$editorSecret = New-CiPassword
try {
    # Only this disposable validation process seeds Collaboration's scenario editors.
    $env:UMBFY_CI_COLLABORATION_EDITOR_PASSWORD = $editorSecret
    if ($env:GITHUB_ACTIONS -eq 'true') { Write-Host "::add-mask::$editorSecret" }
    $started = & (Join-Path $PSScriptRoot 'Start-DisposableUmbracoHost.ps1') -Channel $Channel -EvidenceDirectory $evidence
    $workspace = [string]$started.workspace
    $plugin = Join-Path ([string]$started.publishDir) "wwwroot/App_Plugins/UMBFY.Collaboration/umbraco-package.json"
    if (-not (Test-Path -LiteralPath $plugin)) { throw "Published host is missing the Collaboration frontend manifest." }
    Get-Content -LiteralPath (Join-Path $workspace 'credential.env') | ForEach-Object {
        $pair = $_.Split('=', 2)
        Set-Item -Path "Env:$($pair[0])" -Value $pair[1]
    }
    $secret = $env:UMBFY_CI_ADMIN_PASSWORD
    Push-Location (Join-Path $repo 'tests/ci/ui')
    try {
        & $script:CiNpm ci
        if ($LASTEXITCODE -ne 0) { throw "UI npm ci failed ($LASTEXITCODE)." }
        & $script:CiNpx playwright install --with-deps chromium
        if ($LASTEXITCODE -ne 0) { throw "Chromium install failed ($LASTEXITCODE)." }
        & $script:CiNpx playwright test --config collaboration.playwright.config.ts
        if ($LASTEXITCODE -ne 0) { throw "Collaboration browser validation failed ($LASTEXITCODE)." }
    }
    finally { Pop-Location }
}
finally {
    if ($workspace) {
        & (Join-Path $PSScriptRoot 'Stop-DisposableUmbracoHost.ps1') -Workspace $workspace
    }
    Get-ChildItem -LiteralPath $evidence -Recurse -File -Include *.log, *.json, *.txt, *.md -ErrorAction SilentlyContinue |
        ForEach-Object { Protect-CiFile -Path $_.FullName -Secrets @($secret, $editorSecret) }
    foreach ($name in @('UMBFY_CI_COLLABORATION_EDITOR_PASSWORD', 'UMBFY_CI_ADMIN_PASSWORD', 'UMBFY_CI_ADMIN_EMAIL', 'UMBFY_CI_BASE_URL', 'UMBFY_CI_SEED_MANIFEST', 'UMBFY_CI_EVIDENCE', 'UMBFY_CI_UMBRACO_CHANNEL')) {
        Remove-Item "Env:$name" -ErrorAction SilentlyContinue
    }
}
