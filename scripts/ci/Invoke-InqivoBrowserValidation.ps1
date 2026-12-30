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
$adminSecret = $null
$editorSecret = New-CiPassword
try {
    $env:UMBFY_CI_INQIVO_EDITOR_PASSWORD = $editorSecret
    # Explicit read grant for the synthetic CI group only; never a package default.
    $env:UMBFY__Inqivo__Submissions__ReadGroupKeys__0 = 'c1d1a002-0000-4000-8000-000000000001'
    $env:UMBFY__Inqivo__Submissions__ReadGroupKeys__1 = 'c1d1a002-0000-4000-8000-000000000004'
    $env:UMBFY__Inqivo__Submissions__ExportGroupKeys__0 = 'c1d1a002-0000-4000-8000-000000000001'
    $env:UMBFY__Inqivo__Submissions__ExportGroupKeys__1 = 'c1d1a002-0000-4000-8000-000000000003'
    $env:UMBFY__Inqivo__Submissions__ReadGroupKeys__2 = 'c1d1a002-0000-4000-8000-000000000005'
    $env:UMBFY__Inqivo__Submissions__ExportGroupKeys__2 = 'c1d1a002-0000-4000-8000-000000000005'
    $env:UMBFY__Inqivo__Submissions__DeleteGroupKeys__0 = 'c1d1a002-0000-4000-8000-000000000001'
    $env:UMBFY__Inqivo__Submissions__DeleteGroupKeys__1 = 'c1d1a002-0000-4000-8000-000000000003'
    $env:UMBFY__Inqivo__Workflows__ViewGroupKeys__0 = 'c1d1a002-0000-4000-8000-000000000001'
    $env:UMBFY__Inqivo__Workflows__ViewGroupKeys__1 = 'c1d1a002-0000-4000-8000-000000000004'
    $env:UMBFY__Inqivo__Workflows__ManageGroupKeys__0 = 'c1d1a002-0000-4000-8000-000000000001'
    $env:UMBFY__Inqivo__Workflows__ManageGroupKeys__1 = 'c1d1a002-0000-4000-8000-000000000005'
    $env:UMBFY__Inqivo__Workflows__DiagnosticsViewGroupKeys__0 = 'c1d1a002-0000-4000-8000-000000000001'
    $env:UMBFY__Inqivo__Workflows__DiagnosticsViewGroupKeys__1 = 'c1d1a002-0000-4000-8000-000000000005'
    $env:UMBFY__Inqivo__Leads__ViewGroupKeys__0 = 'c1d1a002-0000-4000-8000-000000000001'
    $env:UMBFY__Inqivo__Leads__ViewGroupKeys__1 = 'c1d1a002-0000-4000-8000-000000000004'
    $env:UMBFY__Inqivo__Leads__ViewGroupKeys__2 = 'c1d1a002-0000-4000-8000-000000000003'
    $env:UMBFY__Inqivo__Leads__ManageGroupKeys__0 = 'c1d1a002-0000-4000-8000-000000000001'
    $env:UMBFY__Inqivo__Leads__ManageGroupKeys__1 = 'c1d1a002-0000-4000-8000-000000000005'
    $env:UMBFY__Inqivo__Leads__DeleteGroupKeys__0 = 'c1d1a002-0000-4000-8000-000000000001'
    $env:UMBFY__Inqivo__Leads__DeleteGroupKeys__1 = 'c1d1a002-0000-4000-8000-000000000003'
    if ($env:GITHUB_ACTIONS -eq 'true') { Write-Host "::add-mask::$editorSecret" }

    $started = & (Join-Path $PSScriptRoot 'Start-DisposableUmbracoHost.ps1') -Channel $Channel -EvidenceDirectory $evidence -IncludeInqivoPreview
    $workspace = [string]$started.workspace
    Get-Content -LiteralPath (Join-Path $workspace 'credential.env') | ForEach-Object {
        $pair = $_.Split('=', 2)
        Set-Item -Path "Env:$($pair[0])" -Value $pair[1]
    }
    $adminSecret = $env:UMBFY_CI_ADMIN_PASSWORD
    if ($env:GITHUB_ACTIONS -eq 'true') { Write-Host "::add-mask::$adminSecret" }
    $plugin = Join-Path ([string]$started.publishDir) 'wwwroot/App_Plugins/UMBFY.Inqivo/umbraco-package.json'
    if (-not (Test-Path -LiteralPath $plugin)) {
        throw 'Published host is missing the Inqivo frontend manifest.'
    }

    Push-Location (Join-Path $repo 'tests/ci/ui')
    try {
        & $script:CiNpm ci
        if ($LASTEXITCODE -ne 0) { throw "UI npm ci failed ($LASTEXITCODE)." }
        & $script:CiNpx playwright install --with-deps chromium
        if ($LASTEXITCODE -ne 0) { throw "Chromium install failed ($LASTEXITCODE)." }
        & $script:CiNpx playwright test --config inqivo.playwright.config.ts
        if ($LASTEXITCODE -ne 0) { throw "Inqivo browser validation failed ($LASTEXITCODE)." }
    }
    finally { Pop-Location }
}
finally {
    try {
        if ($workspace) {
            & (Join-Path $PSScriptRoot 'Stop-DisposableUmbracoHost.ps1') -Workspace $workspace
        }
    }
    finally {
        Get-ChildItem -LiteralPath $evidence -Recurse -File -Include *.log, *.json, *.txt, *.md -ErrorAction SilentlyContinue |
            Where-Object { $_.Directory.Name -ne 'locks' } |
            ForEach-Object { Protect-CiFile -Path $_.FullName -Secrets @($adminSecret, $editorSecret) }
        foreach ($name in @('UMBFY__Inqivo__Leads__ViewGroupKeys__0', 'UMBFY__Inqivo__Leads__ViewGroupKeys__1', 'UMBFY__Inqivo__Leads__ViewGroupKeys__2', 'UMBFY__Inqivo__Leads__ManageGroupKeys__0', 'UMBFY__Inqivo__Leads__ManageGroupKeys__1', 'UMBFY__Inqivo__Leads__DeleteGroupKeys__0', 'UMBFY__Inqivo__Leads__DeleteGroupKeys__1', 'UMBFY__Inqivo__Submissions__ReadGroupKeys__0', 'UMBFY__Inqivo__Submissions__ReadGroupKeys__1', 'UMBFY__Inqivo__Submissions__ExportGroupKeys__0', 'UMBFY__Inqivo__Submissions__ExportGroupKeys__1', 'UMBFY__Inqivo__Submissions__ReadGroupKeys__2', 'UMBFY__Inqivo__Submissions__ExportGroupKeys__2', 'UMBFY__Inqivo__Submissions__DeleteGroupKeys__0', 'UMBFY__Inqivo__Submissions__DeleteGroupKeys__1', 'UMBFY__Inqivo__Workflows__ViewGroupKeys__0', 'UMBFY__Inqivo__Workflows__ViewGroupKeys__1', 'UMBFY__Inqivo__Workflows__ManageGroupKeys__0', 'UMBFY__Inqivo__Workflows__ManageGroupKeys__1', 'UMBFY__Inqivo__Workflows__DiagnosticsViewGroupKeys__0', 'UMBFY__Inqivo__Workflows__DiagnosticsViewGroupKeys__1', 'UMBFY_CI_INQIVO_EDITOR_PASSWORD', 'UMBFY_CI_ADMIN_PASSWORD', 'UMBFY_CI_ADMIN_EMAIL', 'UMBFY_CI_BASE_URL', 'UMBFY_CI_SEED_MANIFEST', 'UMBFY_CI_EVIDENCE', 'UMBFY_CI_UMBRACO_CHANNEL')) {
            Remove-Item "Env:$name" -ErrorAction SilentlyContinue
        }
    }
}
