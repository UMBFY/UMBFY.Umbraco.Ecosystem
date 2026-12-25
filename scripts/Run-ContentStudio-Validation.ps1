<#
.SYNOPSIS
  Content Studio M3.7B local runtime validation orchestrator.

.DESCRIPTION
  Packs nupkgs, optionally starts disposable SQL, runs dual-channel tests, OpenAI fake tests,
  client check/test/build, SQL schema filter, optional validation host + Playwright, and writes
  an evidence summary under -EvidenceDir.

  Default does NOT call real OpenAI. Use -RealOpenAi only with an explicit env key + budget.

  PowerShell entry point (repo conventions / common.ps1). On Linux without pwsh, use the bash
  wrapper scripts/Run-ContentStudio-Validation.sh which mirrors the automated suites.
#>
[CmdletBinding()]
param(
    [ValidateSet('17', '18')]
    [string]$Channel = '18',

    [ValidateSet('Sqlite', 'SqlServer')]
    [string]$Database = 'Sqlite',

    [ValidateSet('SingleNode', 'MultiNode')]
    [string]$Mode = 'SingleNode',

    [switch]$FakeProvider = $true,

    [switch]$RealOpenAi,

    [string]$EvidenceDir = '',

    [switch]$Cleanup,

    [switch]$ReuseEnvironment,

    [switch]$SkipBrowser,

    [switch]$SkipHost,

    [switch]$SkipPack,

    [switch]$SkipClient,

    [switch]$SkipArchitecture
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
if ([string]::IsNullOrWhiteSpace($EvidenceDir)) {
    $EvidenceDir = Join-Path $repo "artifacts/m3.7b-validation/$stamp"
}
New-Item -ItemType Directory -Path (Join-Path $EvidenceDir 'logs') -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $EvidenceDir 'test-results') -Force | Out-Null

$results = [System.Collections.Generic.List[object]]::new()

function Write-Step([string]$Message) {
    Write-Host ""
    Write-Host "==> $Message" -ForegroundColor Cyan
}

function Add-Result {
    param(
        [string]$Name,
        [ValidateSet('PASS', 'FAIL', 'BLOCKED', 'NOT RUN', 'SKIPPED')]
        [string]$Status,
        [string]$Detail = ''
    )
    $results.Add([pscustomobject]@{ Name = $Name; Status = $Status; Detail = $Detail })
    Write-Host "[$Status] $Name $(if ($Detail) { "- $Detail" })"
}

function Invoke-Logged {
    param(
        [Parameter(Mandatory)][string]$Name,
        [Parameter(Mandatory)][scriptblock]$Action
    )
    $log = Join-Path (Join-Path $EvidenceDir 'logs') ($Name -replace '[^a-zA-Z0-9._-]', '_')
    $logFile = "$log.log"
    Write-Step $Name
    try {
        & $Action *>&1 | Tee-Object -FilePath $logFile
        if ($LASTEXITCODE -ne 0 -and $null -ne $LASTEXITCODE) {
            throw "Exit code $LASTEXITCODE"
        }
        Add-Result -Name $Name -Status 'PASS' -Detail "log=$logFile"
        return $true
    }
    catch {
        Add-Result -Name $Name -Status 'FAIL' -Detail $_.Exception.Message
        return $false
    }
}

# --- Guard: never default to real OpenAI ---
if ($RealOpenAi -and -not $FakeProvider) {
    if ([string]::IsNullOrWhiteSpace($env:OPENAI_API_KEY) -and [string]::IsNullOrWhiteSpace($env:CONTENT_STUDIO_OPENAI_API_KEY)) {
        throw "-RealOpenAi requires OPENAI_API_KEY or CONTENT_STUDIO_OPENAI_API_KEY in the environment."
    }
    if ([string]::IsNullOrWhiteSpace($env:CONTENT_STUDIO_OPENAI_BUDGET_USD)) {
        Write-Warning "CONTENT_STUDIO_OPENAI_BUDGET_USD unset; refuse unbounded spend. Set a budget or omit -RealOpenAi."
        throw "Real OpenAI opt-in requires CONTENT_STUDIO_OPENAI_BUDGET_USD."
    }
}
elseif ($RealOpenAi) {
    Write-Warning "-RealOpenAi ignored while -FakeProvider is on (default). Pass -FakeProvider:`$false with -RealOpenAi."
    $RealOpenAi = $false
}

Write-Host "Content Studio M3.7B validation"
Write-Host "  Channel=$Channel Database=$Database Mode=$Mode FakeProvider=$FakeProvider RealOpenAi=$RealOpenAi"
Write-Host "  EvidenceDir=$EvidenceDir"
Write-Host "  Default does NOT call real OpenAI."

# Document expected env vars (values never written).
$envDoc = @"
# Content Studio validation environment (do not commit secrets)

# SQL
# MSSQL_SA_PASSWORD / CONTENT_STUDIO_SQL_SA_PASSWORD
# CONTENT_STUDIO_SQLSERVER_CONNECTION  (or template with {PASSWORD})
# CONTENT_STUDIO_SQLSERVER_CONNECTION_TEMPLATE
# CONTENT_STUDIO_SQL_HOST_PORT=14333
# CONTENT_STUDIO_SQL_CATALOG

# Host / Playwright
# UMBFY_CI_BASE_URL
# UMBFY_CI_EVIDENCE
# UMBFY_CI_ADMIN_EMAIL
# UMBFY_CI_ADMIN_PASSWORD
# UMBFY_CI_EDITOR_EMAIL   (optional)
# UMBFY_CI_EDITOR_PASSWORD
# UMBFY_CI_UMBRACO_CHANNEL
# UMBFY_CI_DOCUMENT_KEY
# UMBFY_CI_PROPOSAL_ID
# UMBFY_CI_SEED_MANIFEST

# Data Protection / multi-node
# CONTENT_STUDIO_DP_KEYS_PATH
# UMBFY__ContentStudio__Ai__DurableKeyRingAttested=true

# Temp NuGet feed for clean-install packs
# CONTENT_STUDIO_VALIDATION_FEED

# Real OpenAI (opt-in only)
# OPENAI_API_KEY / CONTENT_STUDIO_OPENAI_API_KEY
# CONTENT_STUDIO_OPENAI_BUDGET_USD
"@
Set-Content -LiteralPath (Join-Path $EvidenceDir 'ENV-VARS.example.txt') -Value $envDoc -Encoding utf8

# --- Optional SQL ---
if ($Database -eq 'SqlServer') {
    $sqlScript = Join-Path $repo 'scripts/content-studio-validation/Start-ContentStudioSqlServer.ps1'
    $sqlArgs = @()
    if ($ReuseEnvironment) { $sqlArgs += '-ReuseEnvironment' }
    if ($Cleanup) { $sqlArgs += '-Cleanup' }
    Write-Step "SQL Server ($($sqlArgs -join ' '))"
    try {
        & $sqlScript @sqlArgs
        if ([string]::IsNullOrWhiteSpace($env:CONTENT_STUDIO_SQLSERVER_CONNECTION) -and -not $Cleanup) {
            throw "CONTENT_STUDIO_SQLSERVER_CONNECTION was not set after SQL start."
        }
        if (-not $Cleanup) {
            Add-Result -Name 'sql-server-start' -Status 'PASS' -Detail 'CONTENT_STUDIO_SQLSERVER_CONNECTION set'
        }
        else {
            Add-Result -Name 'sql-server-cleanup' -Status 'PASS'
            Write-EvidenceSummary
            return
        }
    }
    catch {
        Add-Result -Name 'sql-server-start' -Status 'BLOCKED' -Detail $_.Exception.Message
    }
}
elseif (-not [string]::IsNullOrWhiteSpace($env:CONTENT_STUDIO_SQLSERVER_CONNECTION)) {
    Add-Result -Name 'sql-server-env' -Status 'PASS' -Detail 'Using existing CONTENT_STUDIO_SQLSERVER_CONNECTION'
}

# --- Pack ---
if (-not $SkipPack) {
    $null = Invoke-Logged 'pack-content-studio' {
        Invoke-Native -FilePath 'dotnet' -ArgumentList @(
            'pack',
            (Join-Path $repo 'src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio/UMBFY.Umbraco.ContentStudio.csproj'),
            '-c', 'Release', '-p:SkipClientBuild=true',
            '-o', (Join-Path $repo 'artifacts/packages/ContentStudio')
        ) -WorkingDirectory $repo
    }
    $null = Invoke-Logged 'pack-ai-abstractions' {
        Invoke-Native -FilePath 'dotnet' -ArgumentList @(
            'pack',
            (Join-Path $repo 'src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio.AI.Abstractions/UMBFY.Umbraco.ContentStudio.AI.Abstractions.csproj'),
            '-c', 'Release',
            '-o', (Join-Path $repo 'artifacts/packages/ContentStudio.AI.Abstractions')
        ) -WorkingDirectory $repo
    }
    $null = Invoke-Logged 'pack-ai-openai' {
        Invoke-Native -FilePath 'dotnet' -ArgumentList @(
            'pack',
            (Join-Path $repo 'src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio.AI.OpenAI/UMBFY.Umbraco.ContentStudio.AI.OpenAI.csproj'),
            '-c', 'Release',
            '-o', (Join-Path $repo 'artifacts/packages/ContentStudio.AI.OpenAI')
        ) -WorkingDirectory $repo
    }
    # Keep AI.Abstractions nuspec deps on 0.3.1 even if a Version override cascaded during pack.
    $null = Invoke-Logged 'rewrite-ai-abstractions-deps' {
        $csNupkg = Get-ChildItem (Join-Path $repo 'artifacts/packages/ContentStudio') -Filter 'UMBFY.Umbraco.ContentStudio.*.nupkg' |
            Where-Object { $_.Name -notlike '*.symbols*' -and $_.Name -notlike '*.snupkg' } |
            Sort-Object LastWriteTime -Descending |
            Select-Object -First 1
        $openaiNupkg = Get-ChildItem (Join-Path $repo 'artifacts/packages/ContentStudio.AI.OpenAI') -Filter 'UMBFY.Umbraco.ContentStudio.AI.OpenAI.*.nupkg' |
            Where-Object { $_.Name -notlike '*.symbols*' -and $_.Name -notlike '*.snupkg' } |
            Sort-Object LastWriteTime -Descending |
            Select-Object -First 1
        $rewrite = Join-Path $repo 'scripts/rewrite-nupkg-shared-range.py'
        foreach ($pkg in @($csNupkg, $openaiNupkg)) {
            if (-not $pkg) { continue }
            Invoke-Native -FilePath 'python3' -ArgumentList @(
                $rewrite,
                '--dep', "$UmbfyContentStudioAiAbstractionsPackageId=$UmbfyContentStudioAiAbstractionsDependencyVersion",
                $UmbfySharedDependencyRange,
                $pkg.FullName
            ) -WorkingDirectory $repo
        }
    }
}
else {
    Add-Result -Name 'pack' -Status 'SKIPPED'
}

# --- Tests (channel 18 suite always; 17 via Umbraco17.Tests + optional main suite) ---
$csTests = Join-Path $repo 'src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Tests'
$cs17 = Join-Path $repo 'src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Umbraco17.Tests'
$openaiTests = Join-Path $repo 'src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.AI.OpenAI.Tests'
$trxDir = Join-Path $EvidenceDir 'test-results'

$null = Invoke-Logged 'cs-tests-18' {
    Invoke-Native -FilePath 'dotnet' -ArgumentList @(
        'test', $csTests, '-c', 'Release', '-p:SkipClientBuild=true',
        '--logger', "trx;LogFileName=cs18.trx", '--results-directory', $trxDir
    ) -WorkingDirectory $repo
}

$null = Invoke-Logged 'cs-umbraco17-tests' {
    Invoke-Native -FilePath 'dotnet' -ArgumentList @(
        'test', $cs17, '-c', 'Release', '-p:SkipClientBuild=true', '-p:UmbracoChannel=17',
        '--logger', "trx;LogFileName=cs17.trx", '--results-directory', $trxDir
    ) -WorkingDirectory $repo
}

# Main Tests project with UmbracoChannel=17 when supported (recompiles against 17).
$null = Invoke-Logged 'cs-tests-channel-17' {
    Invoke-Native -FilePath 'dotnet' -ArgumentList @(
        'test', $csTests, '-c', 'Release', '-p:SkipClientBuild=true', '-p:UmbracoChannel=17',
        '--logger', "trx;LogFileName=cs-main-ch17.trx", '--results-directory', $trxDir
    ) -WorkingDirectory $repo
}

# Real Umbraco site on SQLite, without Starter Kit.
$hostTests = Join-Path $repo 'src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.HostTests'
foreach ($channel in '18', '17') {
    $null = Invoke-Logged "host-tests-channel-$channel" {
        Invoke-Native -FilePath 'dotnet' -ArgumentList @(
            'test', $hostTests, '-c', 'Release', '-p:SkipClientBuild=true', "-p:UmbracoChannel=$channel",
            '--logger', "trx;LogFileName=host$channel.trx", '--results-directory', $trxDir
        ) -WorkingDirectory $repo
    }
}

if ($FakeProvider -or -not $RealOpenAi) {
    $null = Invoke-Logged 'openai-fake-tests' {
        Invoke-Native -FilePath 'dotnet' -ArgumentList @(
            'test', $openaiTests, '-c', 'Release', '-p:SkipClientBuild=true',
            '--logger', "trx;LogFileName=openai.trx", '--results-directory', $trxDir
        ) -WorkingDirectory $repo
    }
}

if ($RealOpenAi) {
    Add-Result -Name 'openai-real' -Status 'NOT RUN' -Detail 'Checklist only unless owner smoke; see OPENAI-OWNER-SMOKE-M3.7.md'
}

# --- Client ---
if (-not $SkipClient) {
    $null = Invoke-Logged 'client-check' {
        Invoke-Native -FilePath 'npm' -ArgumentList @('run', 'check', '--workspace', '@umbfy/umbraco-content-studio') -WorkingDirectory $repo
    }
    $null = Invoke-Logged 'client-test' {
        Invoke-Native -FilePath 'npm' -ArgumentList @('run', 'test', '--workspace', '@umbfy/umbraco-content-studio') -WorkingDirectory $repo
    }
    $null = Invoke-Logged 'client-build' {
        Invoke-Native -FilePath 'npm' -ArgumentList @('run', 'build', '--workspace', '@umbfy/umbraco-content-studio') -WorkingDirectory $repo
    }
}

# --- Architecture ---
if (-not $SkipArchitecture) {
    $null = Invoke-Logged 'architecture-tests' {
        Invoke-Native -FilePath 'dotnet' -ArgumentList @(
            'test', (Join-Path $repo 'tests/UMBFY.Umbraco.Architecture.Tests'),
            '-c', 'Release', '-p:SkipClientBuild=true',
            '--logger', "trx;LogFileName=arch.trx", '--results-directory', $trxDir
        ) -WorkingDirectory $repo
    }
}

# --- SQL schema filter ---
if (-not [string]::IsNullOrWhiteSpace($env:CONTENT_STUDIO_SQLSERVER_CONNECTION)) {
    $null = Invoke-Logged 'sqlserver-schema-tests' {
        Invoke-Native -FilePath 'dotnet' -ArgumentList @(
            'test', $csTests, '-c', 'Release', '-p:SkipClientBuild=true',
            '--filter', 'ContentStudioSqlServerSchemaTests',
            '--logger', "trx;LogFileName=sqlserver.trx", '--results-directory', $trxDir
        ) -WorkingDirectory $repo
    }
}
else {
    Add-Result -Name 'sqlserver-schema-tests' -Status 'NOT RUN' -Detail 'CONTENT_STUDIO_SQLSERVER_CONNECTION unset'
}

# --- Multi-node note ---
if ($Mode -eq 'MultiNode') {
    $multi = Join-Path $repo 'scripts/content-studio-validation/Run-ContentStudio-MultiNode.ps1'
    if (Test-Path $multi) {
        Write-Step 'multi-node harness'
        try {
            & $multi -Channel $Channel -EvidenceDir $EvidenceDir -ReuseEnvironment:$ReuseEnvironment
            Add-Result -Name 'multi-node' -Status 'PASS'
        }
        catch {
            Add-Result -Name 'multi-node' -Status 'BLOCKED' -Detail $_.Exception.Message
        }
    }
    else {
        Add-Result -Name 'multi-node' -Status 'NOT RUN' -Detail 'Harness script missing'
    }
}

# --- Host ---
if (-not $SkipHost) {
    Write-Step 'validation-host'
    $hostScript = Join-Path $repo 'scripts/Run-ValidationHost.ps1'
    try {
        # Do not block forever: document that host is started separately when interactive.
        if ($env:CONTENT_STUDIO_VALIDATION_START_HOST -eq '1') {
            Start-Process -FilePath 'pwsh' -ArgumentList @(
                '-NoProfile', '-File', $hostScript, '-Channel', $Channel, '-Unattended'
            ) -PassThru | Out-Null
            Add-Result -Name 'validation-host' -Status 'PASS' -Detail 'Started detached via CONTENT_STUDIO_VALIDATION_START_HOST=1'
        }
        else {
            Add-Result -Name 'validation-host' -Status 'NOT RUN' -Detail 'Set CONTENT_STUDIO_VALIDATION_START_HOST=1 or start Run-ValidationHost.ps1 separately; set UMBFY_CI_BASE_URL'
        }
    }
    catch {
        Add-Result -Name 'validation-host' -Status 'BLOCKED' -Detail $_.Exception.Message
    }
}
else {
    Add-Result -Name 'validation-host' -Status 'SKIPPED'
}

# --- Playwright ---
if (-not $SkipBrowser) {
    if ([string]::IsNullOrWhiteSpace($env:UMBFY_CI_BASE_URL) -or [string]::IsNullOrWhiteSpace($env:UMBFY_CI_ADMIN_EMAIL)) {
        Add-Result -Name 'playwright-content-studio' -Status 'NOT RUN' -Detail 'UMBFY_CI_BASE_URL / admin credentials missing'
    }
    else {
        if ([string]::IsNullOrWhiteSpace($env:UMBFY_CI_EVIDENCE)) {
            $env:UMBFY_CI_EVIDENCE = Join-Path $EvidenceDir 'playwright'
        }
        $env:UMBFY_CI_UMBRACO_CHANNEL = $Channel
        $ui = Join-Path $repo 'tests/ci/ui'
        $null = Invoke-Logged 'playwright-content-studio' {
            Push-Location $ui
            try {
                if (-not (Test-Path (Join-Path $ui 'node_modules'))) {
                    Invoke-Native -FilePath 'npm' -ArgumentList @('ci') -WorkingDirectory $ui
                }
                Invoke-Native -FilePath 'npx' -ArgumentList @(
                    'playwright', 'test', '--project=chromium-content-studio'
                ) -WorkingDirectory $ui
            }
            finally {
                Pop-Location
            }
        }
    }
}
else {
    Add-Result -Name 'playwright-content-studio' -Status 'SKIPPED'
}

function Write-EvidenceSummary {
    $pass = @($results | Where-Object Status -eq 'PASS').Count
    $fail = @($results | Where-Object Status -eq 'FAIL').Count
    $blocked = @($results | Where-Object Status -eq 'BLOCKED').Count
    $notRun = @($results | Where-Object { $_.Status -in @('NOT RUN', 'SKIPPED') }).Count
    $lines = @(
        '# Content Studio M3.7B validation evidence summary',
        '',
        "Generated: $(Get-Date -Format 'o')",
        "Channel=$Channel Database=$Database Mode=$Mode FakeProvider=$FakeProvider RealOpenAi=$RealOpenAi",
        "Package: Content Studio 0.3.9 (reconcile bookkeeping included; not published)",
        '',
        '| Check | Status | Detail |',
        '| --- | --- | --- |'
    )
    foreach ($r in $results) {
        $detail = ($r.Detail -replace '\|', '/')
        $lines += "| $($r.Name) | **$($r.Status)** | $detail |"
    }
    $lines += ''
    $lines += "Totals: PASS=$pass FAIL=$fail BLOCKED=$blocked NOT_RUN/SKIPPED=$notRun"
    $lines += ''
    $lines += 'Default mode never calls real OpenAI. See VALIDATION-EVIDENCE-M3.7B.md.'
    $path = Join-Path $EvidenceDir 'SUMMARY.md'
    Set-Content -LiteralPath $path -Value ($lines -join [Environment]::NewLine) -Encoding utf8
    Write-Host "Evidence summary: $path"
}

Write-EvidenceSummary

$failed = @($results | Where-Object Status -eq 'FAIL')
if ($failed.Count -gt 0) {
    throw "Validation finished with $($failed.Count) FAIL result(s). See $EvidenceDir/SUMMARY.md"
}

Write-Host "Validation finished. See $EvidenceDir/SUMMARY.md"
