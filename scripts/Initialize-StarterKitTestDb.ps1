[CmdletBinding()]
param(
    [ValidateSet('17', '18')]
    [string]$Channel = '18',

    [ValidateSet('baseline', 'installed')]
    [string]$Scenario = 'baseline',

    [string]$RunId = '',

    [switch]$KeepExisting
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$disposableMarker = '.umbfy-starter-kit-disposable'

if ([string]::IsNullOrWhiteSpace($RunId)) {
    $RunId = [DateTimeOffset]::UtcNow.ToString('yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
}

$channelKey = "u$Channel"
$runRoot = Join-Path $repo "artifacts/starter-kit/runs/$RunId"
$scenarioRoot = Join-Path $runRoot "$channelKey/$Scenario"
$dbDir = Join-Path $scenarioRoot 'db'
$hostScratch = Join-Path ([System.IO.Path]::GetTempPath()) ("umbfy-sk001-" + $RunId + "-" + $channelKey + "-" + $Scenario)
$dbFile = Join-Path $dbDir ("umbraco-" + $channelKey + "-" + $Scenario + ".sqlite.db")

function Test-IsDisposableStarterKitPath([string]$Path) {
    if ([string]::IsNullOrWhiteSpace($Path)) { return $false }
    $full = [System.IO.Path]::GetFullPath($Path)
    $allowedRoots = @(
        [System.IO.Path]::GetFullPath((Join-Path $repo 'artifacts/starter-kit')),
        [System.IO.Path]::GetFullPath((Join-Path ([System.IO.Path]::GetTempPath()) 'umbfy-sk001-'))
    )
    foreach ($root in $allowedRoots) {
        if ($full.StartsWith($root, [System.StringComparison]::OrdinalIgnoreCase)) {
            return $true
        }
    }
    # Temp hosts are prefixed umbfy-sk001-
    $tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
    if ($full.StartsWith($tempRoot, [System.StringComparison]::OrdinalIgnoreCase) -and
        (Split-Path $full -Leaf).StartsWith('umbfy-sk001-', [System.StringComparison]::OrdinalIgnoreCase)) {
        return $true
    }
    if ($full.StartsWith($tempRoot, [System.StringComparison]::OrdinalIgnoreCase) -and
        $full -match '[\\/]umbfy-sk001-') {
        return $true
    }
    return $false
}

if (-not (Test-IsDisposableStarterKitPath $runRoot)) {
    throw "Refusing to initialize outside disposable Starter Kit artifact root: $runRoot"
}

if ((Test-Path $scenarioRoot) -and -not $KeepExisting) {
    if (-not (Test-Path (Join-Path $scenarioRoot $disposableMarker))) {
        throw "Refusing to reset '$scenarioRoot' — missing disposable marker '$disposableMarker'."
    }
    Remove-Item -LiteralPath $scenarioRoot -Recurse -Force
}

New-Item -ItemType Directory -Force -Path $dbDir | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $runRoot 'reports') | Out-Null
Set-Content -Path (Join-Path $scenarioRoot $disposableMarker) -Value "created=$(Get-Date -Format o)`nrunId=$RunId`nchannel=$Channel`nscenario=$Scenario" -Encoding UTF8
Set-Content -Path (Join-Path $runRoot $disposableMarker) -Value "created=$(Get-Date -Format o)`nrunId=$RunId" -Encoding UTF8

# Fresh DB: ensure no leftover sqlite files for this scenario.
Get-ChildItem -LiteralPath $dbDir -Filter '*.sqlite*' -ErrorAction SilentlyContinue | Remove-Item -Force

$connectionString = "Data Source=$dbFile;Cache=Shared;Foreign Keys=True;Pooling=True"

$result = [ordered]@{
    runId            = $RunId
    channel          = $Channel
    scenario         = $Scenario
    runRoot          = $runRoot
    scenarioRoot     = $scenarioRoot
    dbFile           = $dbFile
    connectionString = $connectionString
    hostScratchRoot  = $hostScratch
    disposableMarker = $disposableMarker
    createdUtc       = [DateTimeOffset]::UtcNow.ToString('o')
}

$outPath = Join-Path $scenarioRoot 'db-init.json'
($result | ConvertTo-Json -Depth 6) | Set-Content -Path $outPath -Encoding UTF8
Write-Host "Initialized isolated Starter Kit DB: $dbFile"
Write-Output ($result | ConvertTo-Json -Depth 6 -Compress)
