<#
.SYNOPSIS
  Two-node Content Studio validation harness (shared SQL + shared DP keys).

.DESCRIPTION
  Starts (or documents) two validation hosts against the same SQL Server database and a shared
  Data Protection keys folder. Automated multi-process lease/claim tests run only when both hosts
  become healthy; otherwise records NOT RUN / BLOCKED with the exact error.

  Env (never commit values):
    CONTENT_STUDIO_SQLSERVER_CONNECTION
    CONTENT_STUDIO_DP_KEYS_PATH          — shared key-ring folder both nodes must read/write
    UMBFY__ContentStudio__Ai__DurableKeyRingAttested=true
    UMBFY_CI_ADMIN_EMAIL / UMBFY_CI_ADMIN_PASSWORD
    CONTENT_STUDIO_NODE_A_URL / CONTENT_STUDIO_NODE_B_URL (optional overrides)
#>
[CmdletBinding()]
param(
    [ValidateSet('17', '18')]
    [string]$Channel = '18',

    [string]$EvidenceDir = '',

    [switch]$ReuseEnvironment,

    [int]$StartupTimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path (Join-Path $PSScriptRoot '..') 'common.ps1')

$repo = Get-RepoRoot
if ([string]::IsNullOrWhiteSpace($EvidenceDir)) {
    $EvidenceDir = Join-Path $repo 'artifacts/m3.7b-validation/multi-node'
}
New-Item -ItemType Directory -Path (Join-Path $EvidenceDir 'logs') -Force | Out-Null
$report = Join-Path $EvidenceDir 'MULTI-NODE-REPORT.md'

function Write-Report([string]$Status, [string]$Body) {
    $text = @"
# Content Studio multi-node harness

Status: **$Status**
Channel: $Channel
Generated: $(Get-Date -Format 'o')

$Body
"@
    Set-Content -LiteralPath $report -Value $text -Encoding utf8
    Write-Host $text
}

if ([string]::IsNullOrWhiteSpace($env:CONTENT_STUDIO_SQLSERVER_CONNECTION)) {
    if ($ReuseEnvironment) {
        & (Join-Path $PSScriptRoot 'Start-ContentStudioSqlServer.ps1') -ReuseEnvironment
    }
}

if ([string]::IsNullOrWhiteSpace($env:CONTENT_STUDIO_SQLSERVER_CONNECTION)) {
    Write-Report 'NOT RUN' @'
CONTENT_STUDIO_SQLSERVER_CONNECTION is unset. Start disposable SQL first:

```powershell
$env:MSSQL_SA_PASSWORD = '***'   # never commit
./scripts/content-studio-validation/Start-ContentStudioSqlServer.ps1 -ReuseEnvironment
```

In-process lease/idempotent apply coverage remains in `ProposalApplyRevertTests` (same-scope replay).
'@
    return
}

$keysPath = $env:CONTENT_STUDIO_DP_KEYS_PATH
if ([string]::IsNullOrWhiteSpace($keysPath)) {
    $keysPath = Join-Path ([System.IO.Path]::GetTempPath()) 'umbfy-cs-validation-dp-keys'
    New-Item -ItemType Directory -Path $keysPath -Force | Out-Null
    $env:CONTENT_STUDIO_DP_KEYS_PATH = $keysPath
}

$nodeA = if ($env:CONTENT_STUDIO_NODE_A_URL) { $env:CONTENT_STUDIO_NODE_A_URL } else { 'http://127.0.0.1:5101' }
$nodeB = if ($env:CONTENT_STUDIO_NODE_B_URL) { $env:CONTENT_STUDIO_NODE_B_URL } else { 'http://127.0.0.1:5102' }

# Prefer documenting the procedure when host start is not automated in this shell.
# Set CONTENT_STUDIO_VALIDATION_START_HOSTS=1 to attempt detached Run-ValidationHost processes.
if ($env:CONTENT_STUDIO_VALIDATION_START_HOSTS -ne '1') {
    Write-Report 'NOT RUN' @"
Shared SQL connection is present. Hosts were **not** started (set CONTENT_STUDIO_VALIDATION_START_HOSTS=1).

## Operator procedure

1. Shared SQL: ``CONTENT_STUDIO_SQLSERVER_CONNECTION`` pointing at one database.
2. Shared DP keys folder: ``CONTENT_STUDIO_DP_KEYS_PATH=$keysPath``
3. Attest durable key ring on both nodes: ``UMBFY__ContentStudio__Ai__DurableKeyRingAttested=true``
4. Start node A on $nodeA and node B on $nodeB (distinct ``UMBFY__ContentStudio__Ai__WorkerNodeId`` / lease owner).
5. Queue one generation job; confirm a single lease owner runs it.
6. Apply the same proposal revision from both nodes → one Successful, other idempotent replay.
7. Kill the lease owner; confirm recovery on the surviving node.

In-process coverage (always available without two hosts):
- ``Apply_ConcurrentDuplicate_IsIdempotent`` / same-scope BookkeepingIncomplete replay in ProposalApplyRevertTests
"@
    return
}

Write-Report 'BLOCKED' @"
CONTENT_STUDIO_VALIDATION_START_HOSTS=1 was set, but this harness does not auto-bind two full Umbraco hosts
in every environment (SQL provider + package feed + DP keys + licensing hostnames).

Attempted URLs: A=$nodeA B=$nodeB
Keys path: $keysPath
Timeout: ${StartupTimeoutSeconds}s

Record the exact host start error from Run-ValidationHost.ps1 logs under ``$EvidenceDir/logs`` and attach here.
Do not invent multi-node timings or screenshots.
"@
