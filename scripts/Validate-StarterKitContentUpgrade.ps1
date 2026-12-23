[CmdletBinding()]
param(
    [ValidateSet('17', '18')]
    [string]$Channel = '18',

    # The earlier Starter Kit a customer is upgrading from. Pack one with
    #   git worktree add <dir> <commit>; pwsh scripts/Pack-Extension.ps1 -Name StarterKit -Version <older>
    [Parameter(Mandatory)]
    [string]$FromNupkg,

    # The build they are upgrading to. Defaults to the artifact that matches this working tree.
    [string]$ToNupkg = '',

    [int]$StartupTimeoutSeconds = 240,

    [int]$InstallTimeoutSeconds = 900,

    [switch]$KeepRuns
)

<#
.SYNOPSIS
    Upgrades a clean Umbraco host that already carries a real website, and proves the customer's content
    survived it (#266).

.DESCRIPTION
    The schema checks in Validate-StarterKitCmsInstall.ps1 install into an empty database. This one answers
    the question an agency actually asks: what happens to a site that is already live?

      1. Install the earlier Starter Kit into a disposable host over HTTPS and build a real website with it
         (scripts/sk-first-website.mjs: create a website, edit a page, publish it, see the front end, then a
         second website beside the first).
      2. Leave the site in the state an upgrade has to survive: a published page edited again so it carries
         unpublished changes, and a version history (scripts/sk-upgrade-content.mjs --seed).
      3. Record the schema the earlier version installed, down to each document type's properties.
      4. Stop the host, install the current build over it against the same database, and start it again.
      5. Prove the schema only grew, every document survived, the published value and the unpublished edit
         are both still there, the front end still serves the published version, and the version history can
         still be rolled back to (scripts/sk-upgrade-content.mjs --verify).

    Credentials come from UMBFY_SK001_ADMIN_EMAIL / UMBFY_SK001_ADMIN_PASSWORD and are never written to the
    report. Nothing outside artifacts/starter-kit and the host's own scratch is touched.
#>

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$runId = 'upgrade-' + [DateTimeOffset]::UtcNow.ToString('yyyyMMdd-HHmmss')
$evidence = Join-Path $repo "artifacts/starter-kit/upgrade/$runId"
New-Item -ItemType Directory -Force -Path $evidence | Out-Null

$adminUser = if ($env:UMBFY_SK001_ADMIN_EMAIL) { $env:UMBFY_SK001_ADMIN_EMAIL } else { 'admin@local.test' }
$adminPassword = if ($env:UMBFY_SK001_ADMIN_PASSWORD) { $env:UMBFY_SK001_ADMIN_PASSWORD } else {
    if ($env:UMBFY_ENV021_ADMIN_PASSWORD) { $env:UMBFY_ENV021_ADMIN_PASSWORD } else { 'Sk00_1_Val!dation_P@ss1' }
}

if (-not (Test-Path -LiteralPath $FromNupkg)) { throw "The earlier package was not found at $FromNupkg" }
$FromNupkg = (Resolve-Path -LiteralPath $FromNupkg).Path
if (-not $ToNupkg) {
    $ToNupkg = (Resolve-UmbfyPackedArtifact -Name 'StarterKit').Path
}
else {
    $ToNupkg = (Resolve-Path -LiteralPath $ToNupkg).Path
}

$steps = [System.Collections.Generic.List[object]]::new()
function Add-Step([string]$Id, [bool]$Passed, [string]$Detail) {
    $steps.Add([ordered]@{ id = $Id; status = $(if ($Passed) { 'PASS' } else { 'FAIL' }); detail = $Detail })
    Write-Host ("{0,-44} {1}" -f $Id, $(if ($Passed) { 'PASS' } else { 'FAIL' })) -ForegroundColor $(if ($Passed) { 'Green' } else { 'Red' })
    if ($Detail) { Write-Host "    $Detail" -ForegroundColor DarkGray }
    if (-not $Passed) { throw "$Id failed: $Detail" }
}

function Start-UpgradeHost([string]$Nupkg, [string]$Urls, [switch]$AllowUnidentified) {
    $scriptArgs = @(
        '-Channel', $Channel,
        '-Scenario', 'installed',
        '-RunId', $runId,
        '-Urls', $Urls,
        '-NupkgPath', $Nupkg,
        '-StartupTimeoutSeconds', $StartupTimeoutSeconds
    )
    if ($AllowUnidentified) { $scriptArgs += '-AllowUnidentifiedPackage' }

    $log = Join-Path $evidence ("host-" + [IO.Path]::GetFileNameWithoutExtension($Nupkg) + ".log")
    $null = Invoke-Native -FilePath 'pwsh' -ArgumentList (@('-NoProfile', '-File', (Join-Path $repo 'scripts/Run-StarterKitCleanHost.ps1')) + $scriptArgs) -WorkingDirectory $repo 2>&1 |
        Tee-Object -FilePath $log
    $metaPath = Join-Path $repo "artifacts/starter-kit/runs/$runId/u$Channel/installed/host-meta.json"
    if (-not (Test-Path -LiteralPath $metaPath)) { throw "The host wrote no metadata at $metaPath" }
    return Get-Content -LiteralPath $metaPath -Raw | ConvertFrom-Json
}

function Wait-Ready([string]$BaseUrl, [string]$Label) {
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($InstallTimeoutSeconds)
    $last = ''
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        try {
            $response = Invoke-WebRequest -Uri "$BaseUrl/__umbfy/validation/runtime" -UseBasicParsing -TimeoutSec 30 -SkipCertificateCheck
            $state = ($response.Content | ConvertFrom-Json).runtimeLevel
            if ($state -eq 'Run') {
                # The schema install answers 503 until it finishes, so the Starter Kit endpoint is the real gate.
                try {
                    $null = Invoke-WebRequest -Uri "$BaseUrl/__umbfy/validation/starter-kit" -UseBasicParsing -TimeoutSec 60 -SkipCertificateCheck
                    Write-Host "$Label ready"
                    return
                }
                catch { $last = $_.Exception.Message }
            }
            else { $last = "runtimeLevel=$state" }
        }
        catch { $last = $_.Exception.Message }

        Start-Sleep -Seconds 5
    }

    throw "$Label was not ready within $InstallTimeoutSeconds seconds: $last"
}

function Get-Inventory([string]$BaseUrl) {
    (Invoke-WebRequest -Uri "$BaseUrl/__umbfy/validation/inventory" -UseBasicParsing -TimeoutSec 60 -SkipCertificateCheck).Content | ConvertFrom-Json
}

function Stop-Host($Meta) {
    $process = Get-Process -Id ([int]$Meta.processId) -ErrorAction SilentlyContinue
    if ($process -and -not $process.HasExited) {
        $process.Kill($true)
        $null = $process.WaitForExit(20000)
    }
}

function Invoke-ContentScript([string]$BaseUrl, [string[]]$ScriptArgs) {
    $env:UMBFY_BO_USER = $adminUser
    $env:UMBFY_BO_PASSWORD = $adminPassword
    try {
        # Creating a starter site publishes every page, and Umbraco reports each one in a response header; with
        # two websites that header outgrows Node's 16 KB default and the request fails before it is read.
        Invoke-Native -FilePath 'node' -ArgumentList (@('--max-http-header-size=1048576', (Join-Path $repo 'scripts/sk-upgrade-content.mjs'), '--base', $BaseUrl) + $ScriptArgs) -WorkingDirectory $repo
    }
    finally {
        Remove-Item Env:UMBFY_BO_PASSWORD -ErrorAction SilentlyContinue
    }
}

$port = Get-Random -Minimum 45000 -Maximum 56000
$urls = "https://127.0.0.1:$port"
$snapshot = Join-Path $evidence 'content-snapshot.json'
$fromMeta = $null
$toMeta = $null

try {
    # --- 1. the earlier version, with a real website on it -------------------------------------------------
    # One disposable database for the whole run: the upgrade has to meet the database the earlier version
    # left behind, so this is allocated once and never re-initialised between the two hosts.
    $null = Invoke-Native -FilePath 'pwsh' -ArgumentList @(
        '-NoProfile', '-File', (Join-Path $repo 'scripts/Initialize-StarterKitTestDb.ps1'),
        '-Channel', $Channel, '-Scenario', 'installed', '-RunId', $runId
    ) -WorkingDirectory $repo

    Write-Host "`n==> Installing $(Split-Path $FromNupkg -Leaf) on Umbraco $Channel" -ForegroundColor Cyan
    $fromMeta = Start-UpgradeHost -Nupkg $FromNupkg -Urls $urls -AllowUnidentified
    Wait-Ready -BaseUrl $urls -Label 'the earlier version'
    $before = Get-Inventory -BaseUrl $urls
    Add-Step 'earlier-version-installs' $true "$(Split-Path $FromNupkg -Leaf), $($before.documentTypeAliases.Count) document types"

    # The website is built through the same API the Starter Sites dashboard calls, and the run screenshots
    # the result. The dashboard journey itself is scripts/sk-first-website.mjs, which is a check of its own.
    Invoke-ContentScript -BaseUrl $urls -ScriptArgs @('--snapshot', $snapshot, '--seed', '--create-site', '--out', (Join-Path $evidence 'content'))
    $seeded = Get-Inventory -BaseUrl $urls
    Add-Step 'website-built-and-content-seeded' $true "$($seeded.rootContentCount) content roots on the earlier version"

    $beforeProperties = @{}
    foreach ($entry in $seeded.documentTypeProperties.PSObject.Properties) {
        $beforeProperties[$entry.Name] = @($entry.Value)
    }
    ($seeded | ConvertTo-Json -Depth 8) | Set-Content -LiteralPath (Join-Path $evidence 'inventory-before.json') -Encoding UTF8

    # A customer's own Razor override cannot be checked here: Run-StarterKitCleanHost.ps1 deletes and rebuilds
    # the host project on every start, so a file added to it would be removed by this harness rather than by the
    # upgrade. What a package could do to a consumer's project is a property of the package, so it is checked
    # where it can be proven: Validate-StarterKitArtifactIntegrity.ps1 asserts the nupkg ships no content files
    # and no build target that writes into the project it is installed in.

    Stop-Host $fromMeta
    $fromMeta = $null
    Start-Sleep -Seconds 5

    # --- 2. the upgrade, over the same database ------------------------------------------------------------
    Write-Host "`n==> Upgrading to $(Split-Path $ToNupkg -Leaf) against the same database" -ForegroundColor Cyan
    $toMeta = Start-UpgradeHost -Nupkg $ToNupkg -Urls $urls
    Wait-Ready -BaseUrl $urls -Label 'the upgraded host'
    $after = Get-Inventory -BaseUrl $urls
    ($after | ConvertTo-Json -Depth 8) | Set-Content -LiteralPath (Join-Path $evidence 'inventory-after.json') -Encoding UTF8
    Add-Step 'upgrade-starts-on-the-same-database' $true "$(Split-Path $ToNupkg -Leaf), $($after.documentTypeAliases.Count) document types"

    $lostTypes = @($beforeProperties.Keys | Where-Object { $after.documentTypeAliases -notcontains $_ })
    Add-Step 'no-document-type-was-removed' ($lostTypes.Count -eq 0) $(if ($lostTypes.Count -eq 0) { "all $($beforeProperties.Count) kept" } else { "lost: $($lostTypes -join ', ')" })

    $lostProperties = [System.Collections.Generic.List[string]]::new()
    $addedProperties = 0
    foreach ($entry in $after.documentTypeProperties.PSObject.Properties) {
        if (-not $beforeProperties.ContainsKey($entry.Name)) { continue }
        $was = $beforeProperties[$entry.Name]
        $now = @($entry.Value)
        foreach ($alias in $was) {
            if ($now -notcontains $alias) { $lostProperties.Add("$($entry.Name).$alias") }
        }
        $addedProperties += @($now | Where-Object { $was -notcontains $_ }).Count
    }
    Add-Step 'the-upgrade-only-added-properties' ($lostProperties.Count -eq 0) $(if ($lostProperties.Count -eq 0) { "$addedProperties properties added, none removed" } else { "removed: $($lostProperties -join ', ')" })

    $stampBefore = [string]$seeded.starterKitSchemaStamp
    $stampAfter = [string]$after.starterKitSchemaStamp
    Add-Step 'the-schema-stamp-moved-on' ($stampAfter -and $stampAfter -ne $stampBefore) "$stampBefore -> $stampAfter"
    Add-Step 'the-upgrade-recorded-what-it-did' ([string]$after.starterKitLastUpgrade -match '"Success":true') ([string]$after.starterKitLastUpgrade)

    Add-Step 'the-websites-are-still-there' ([int]$after.rootContentCount -ge [int]$seeded.rootContentCount) "$($after.rootContentCount) websites, $($seeded.rootContentCount) before"


    # --- 3. the content itself, and rollback ---------------------------------------------------------------
    Invoke-ContentScript -BaseUrl $urls -ScriptArgs @('--snapshot', $snapshot, '--verify', '--out', (Join-Path $evidence 'content'))
    Add-Step 'content-draft-published-and-rollback' $true 'see content/content-verify.json'
}
finally {
    foreach ($meta in @($fromMeta, $toMeta)) {
        if ($meta) { Stop-Host $meta }
    }

    $report = [ordered]@{
        runId     = $runId
        utc       = [DateTimeOffset]::UtcNow.ToString('o')
        channel   = $Channel
        from      = Split-Path $FromNupkg -Leaf
        to        = Split-Path $ToNupkg -Leaf
        urls      = $urls
        totals    = [ordered]@{
            pass = @($steps | Where-Object { $_.status -eq 'PASS' }).Count
            fail = @($steps | Where-Object { $_.status -eq 'FAIL' }).Count
        }
        steps     = $steps
    }
    ($report | ConvertTo-Json -Depth 8) | Set-Content -LiteralPath (Join-Path $evidence 'report.json') -Encoding UTF8
    Write-Host "`nEvidence: $evidence"

    if (-not $KeepRuns) {
        $scratch = Join-Path ([IO.Path]::GetTempPath()) "umbfy-sk001-$runId-u$Channel-installed"
        if ((Test-Path $scratch) -and $scratch -match 'umbfy-sk001-') {
            Remove-Item -LiteralPath $scratch -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}
