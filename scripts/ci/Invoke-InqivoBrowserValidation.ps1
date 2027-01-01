#requires -Version 7.2
[CmdletBinding()]
param(
    [ValidateSet('17', '18')][string]$Channel = '18',
    [Parameter(Mandatory)][string]$EvidenceDirectory,
    [switch]$DeploymentSmokeOnly
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')
$repo = Get-CiRepoRoot
$evidence = [IO.Path]::GetFullPath($EvidenceDirectory)
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
$workspace = Join-Path $repo "artifacts/ci-workspaces/inqivo-deployment-$([guid]::NewGuid().ToString('N'))"
if (Test-Path -LiteralPath $workspace) { throw 'The disposable Inqivo workspace must not exist.' }
$adminSecret = $null
$editorSecret = New-CiPassword
$deploymentOverrides = @('UMBFY_CI_INQIVO_WORKSPACE', 'UMBFY__DataProtection__KeysPath', 'UMBFY__DataProtection__ApplicationName', 'UMBFY__Inqivo__WorkflowProcessor__Enabled')
$previousOverrides = @{}
foreach ($name in $deploymentOverrides) { $previousOverrides[$name] = [Environment]::GetEnvironmentVariable($name) }
try {
    $env:UMBFY_CI_INQIVO_EDITOR_PASSWORD = $editorSecret
    # A private, disposable key ring is retained only across this test's host restart.
    # Never upload its keys or enable actual scheduled delivery/recovery from browser fixtures.
    $env:UMBFY_CI_INQIVO_WORKSPACE = $workspace
    $env:UMBFY__DataProtection__KeysPath = Join-Path $workspace 'keys'
    $env:UMBFY__DataProtection__ApplicationName = Split-Path -Leaf $workspace
    $env:UMBFY__Inqivo__WorkflowProcessor__Enabled = 'false'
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

    $started = & (Join-Path $PSScriptRoot 'Start-DisposableUmbracoHost.ps1') -Channel $Channel -EvidenceDirectory $evidence -WorkspaceRoot $workspace -IncludeInqivoPreview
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
        if ($IsWindows) { & $script:CiNpx playwright install chromium }
        else { & $script:CiNpx playwright install --with-deps chromium }
        if ($LASTEXITCODE -ne 0) { throw "Chromium install failed ($LASTEXITCODE)." }
        $browserExit = 0
        if (-not $DeploymentSmokeOnly) {
            & $script:CiNpx playwright test --config inqivo.playwright.config.ts
            $browserExit = $LASTEXITCODE
        }
        # The restart smoke owns its synthetic form. Collect its independent evidence even if
        # an earlier feature scenario failed; retain both non-zero exit codes as hard failures.
        & $script:CiNpx playwright test --config inqivo-deployment.playwright.config.ts
        $deploymentExit = $LASTEXITCODE
        if ($browserExit -ne 0 -or $deploymentExit -ne 0) {
            throw "Inqivo validation failed (browser=$browserExit, deployment=$deploymentExit)."
        }
    }
    finally { Pop-Location }
}
finally {
    try {
        if (Test-Path -LiteralPath (Join-Path $workspace 'run.json')) {
            & (Join-Path $PSScriptRoot 'Stop-DisposableUmbracoHost.ps1') -Workspace $workspace
        }
        elseif (Test-Path -LiteralPath $workspace) {
            # Startup failed before recording a process; this workspace was generated above.
            Remove-Item -LiteralPath $workspace -Recurse -Force
        }
    }
    finally {
        Get-ChildItem -LiteralPath $evidence -Recurse -File -Include *.log, *.json, *.txt, *.md -ErrorAction SilentlyContinue |
            Where-Object { $_.Directory.Name -ne 'locks' } |
            ForEach-Object { Protect-CiFile -Path $_.FullName -Secrets @($adminSecret, $editorSecret) }
        foreach ($name in @('UMBFY__Inqivo__Leads__ViewGroupKeys__0', 'UMBFY__Inqivo__Leads__ViewGroupKeys__1', 'UMBFY__Inqivo__Leads__ViewGroupKeys__2', 'UMBFY__Inqivo__Leads__ManageGroupKeys__0', 'UMBFY__Inqivo__Leads__ManageGroupKeys__1', 'UMBFY__Inqivo__Leads__DeleteGroupKeys__0', 'UMBFY__Inqivo__Leads__DeleteGroupKeys__1', 'UMBFY__Inqivo__Submissions__ReadGroupKeys__0', 'UMBFY__Inqivo__Submissions__ReadGroupKeys__1', 'UMBFY__Inqivo__Submissions__ExportGroupKeys__0', 'UMBFY__Inqivo__Submissions__ExportGroupKeys__1', 'UMBFY__Inqivo__Submissions__ReadGroupKeys__2', 'UMBFY__Inqivo__Submissions__ExportGroupKeys__2', 'UMBFY__Inqivo__Submissions__DeleteGroupKeys__0', 'UMBFY__Inqivo__Submissions__DeleteGroupKeys__1', 'UMBFY__Inqivo__Workflows__ViewGroupKeys__0', 'UMBFY__Inqivo__Workflows__ViewGroupKeys__1', 'UMBFY__Inqivo__Workflows__ManageGroupKeys__0', 'UMBFY__Inqivo__Workflows__ManageGroupKeys__1', 'UMBFY__Inqivo__Workflows__DiagnosticsViewGroupKeys__0', 'UMBFY__Inqivo__Workflows__DiagnosticsViewGroupKeys__1', 'UMBFY_CI_INQIVO_EDITOR_PASSWORD', 'UMBFY_CI_ADMIN_PASSWORD', 'UMBFY_CI_ADMIN_EMAIL', 'UMBFY_CI_BASE_URL', 'UMBFY_CI_SEED_MANIFEST', 'UMBFY_CI_EVIDENCE', 'UMBFY_CI_UMBRACO_CHANNEL')) {
            Remove-Item "Env:$name" -ErrorAction SilentlyContinue
        }
        foreach ($name in $deploymentOverrides) {
            [Environment]::SetEnvironmentVariable($name, $previousOverrides[$name])
        }
    }
}
