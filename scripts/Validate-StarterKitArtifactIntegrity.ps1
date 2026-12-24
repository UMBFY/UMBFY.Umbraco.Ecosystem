[CmdletBinding()]
param(
    # Skip the check that packs again. Everything else runs in seconds; the repack takes a few minutes.
    [switch]$SkipRepack,

    [string]$ReportPath = ''
)

<#
.SYNOPSIS
    Proves the artifact-integrity rules the Starter Kit's installation evidence rests on (#266).

.DESCRIPTION
    Clean-host evidence is only worth anything if the package the host installed is the package built from
    the code under test. These checks exercise that chain directly:

      * the source identity follows the package's own sources, committed and uncommitted;
      * a packed artifact carries provenance that matches the working tree and its own bytes;
      * a gate asked to verify an artifact fails closed when identity cannot be established, rather than
        packing over the thing it was asked to check;
      * packing again restores identity;
      * the local feed wins over the NuGet global package cache, and only the feed's own packages are dropped.

    NupkgPath handling and restart identity are proven by Validate-StarterKitCmsInstall.ps1, which boots a
    host from the artifact this script verifies.
#>

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$name = 'StarterKit'
$packageRoot = Get-ExtensionRoot $name
$output = Join-Path $repo "artifacts/packages/$name"
$runId = [DateTimeOffset]::UtcNow.ToString('yyyyMMdd-HHmmss')
if (-not $ReportPath) {
    $ReportPath = Join-Path $repo "artifacts/starter-kit/integrity/$runId.json"
}

$checks = [System.Collections.Generic.List[object]]::new()

function Add-Check([string]$Id, [bool]$Passed, [string]$Detail) {
    $checks.Add([ordered]@{ id = $Id; status = $(if ($Passed) { 'PASS' } else { 'FAIL' }); detail = $Detail })
    $colour = if ($Passed) { 'Green' } else { 'Red' }
    Write-Host ("{0,-46} {1}" -f $Id, $(if ($Passed) { 'PASS' } else { 'FAIL' })) -ForegroundColor $colour
    if ($Detail) { Write-Host "    $Detail" -ForegroundColor DarkGray }
}

function Get-FailureMessage([scriptblock]$Action) {
    # The message of the exception $Action throws, or $null when it does not throw.
    try { & $Action | Out-Null; return $null } catch { return $_.Exception.Message }
}

function Get-Sidecar([string]$Nupkg) { "$Nupkg.build.json" }

function Get-PrimaryNupkg {
    Get-ChildItem $output -Filter "UMBFY.Umbraco.$name*.nupkg" -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
}

# ---------------------------------------------------------------------------------------------------------
# 1. The source identity follows the package's own sources.
# ---------------------------------------------------------------------------------------------------------
$sourceId = Get-UmbfyPackageSourceId -Name $name
$rel = [System.IO.Path]::GetRelativePath($repo, $packageRoot).Replace('\', '/')
$tree = (& git -C $repo rev-parse "HEAD:$rel").Trim()
Add-Check 'source-identity-names-the-committed-tree' ($sourceId.StartsWith("${tree}:")) "working tree $sourceId, HEAD:$rel $tree"

# A name git does not ignore: an ignored file is not packed either, so the identity is right to overlook it.
$probe = Join-Path $packageRoot "umbfy-integrity-probe.txt"
try {
    Set-Content -LiteralPath $probe -Value 'integrity probe' -Encoding UTF8
    $dirtyId = Get-UmbfyPackageSourceId -Name $name
    Add-Check 'source-identity-sees-an-untracked-file' ($dirtyId -ne $sourceId) "clean $sourceId, with one untracked file $dirtyId"
}
finally {
    Remove-Item -LiteralPath $probe -Force -ErrorAction SilentlyContinue
}

$tracked = Join-Path $packageRoot 'README.md'
try {
    Add-Content -LiteralPath $tracked -Value '' -Encoding UTF8
    Add-Content -LiteralPath $tracked -Value '<!-- integrity probe -->' -Encoding UTF8
    $editedId = Get-UmbfyPackageSourceId -Name $name
    Add-Check 'source-identity-sees-an-edited-file' ($editedId -ne $sourceId) "clean $sourceId, with one edited file $editedId"
}
finally {
    & git -C $repo checkout -- $tracked
}
Add-Check 'source-identity-is-stable' ((Get-UmbfyPackageSourceId -Name $name) -eq $sourceId) "back to $sourceId once both are undone"

# ---------------------------------------------------------------------------------------------------------
# 2. The packed artifact carries provenance that matches the working tree and its own bytes.
# ---------------------------------------------------------------------------------------------------------
# The commit is recorded even when packing fails, so the report can still name what was inspected.
$head = (& git -C $repo rev-parse HEAD).Trim()
$nupkg = $null

# Packing runs the client build, which can fail on a CI host whose workspace dependencies are not installed.
# That is a real integrity failure (the artifact cannot be produced, so it cannot be identified), but the
# report still has to be written, or the evidence upload has nothing to carry.
try {
    $artifact = Resolve-UmbfyPackedArtifact -Name $name
    $nupkg = $artifact.Path
    $sidecar = Get-Sidecar $nupkg
    $record = Get-Content -LiteralPath $sidecar -Raw | ConvertFrom-Json
    $fileHash = (Get-FileHash -LiteralPath $nupkg -Algorithm SHA256).Hash

    Add-Check 'artifact-is-packed-from-the-working-tree' ($record.sourceId -eq $sourceId) "$($record.sourceId)"
    Add-Check 'artifact-sha256-matches-its-bytes' ($record.sha256 -eq $fileHash) "$fileHash"
    # The artifact has to name a commit this checkout can reach, not HEAD exactly: the source id already pins the
    # packaged tree, so a later commit that touches nothing in the package leaves the artifact valid. An artifact
    # from an unknown or divergent commit still fails, which is the point of the check.
    if ($record.commit -eq $head) {
        $commitKnown = $true
        $commitDetail = "packed at HEAD $head"
    }
    else {
        & git -C $repo merge-base --is-ancestor $record.commit $head 2>$null
        $commitKnown = ($LASTEXITCODE -eq 0)
        $commitDetail = if ($commitKnown) {
            "packed at $($record.commit), an ancestor of HEAD $head"
        }
        else {
            "packed at $($record.commit), which HEAD $head cannot reach"
        }
    }
    Add-Check 'artifact-names-a-commit-in-this-history' $commitKnown $commitDetail

    # ---------------------------------------------------------------------------------------------------------
    # 3. A gate fails closed when identity cannot be established.
    # ---------------------------------------------------------------------------------------------------------
    $backup = Get-Content -LiteralPath $sidecar -Raw
    try {
        $record.sourceId = 'deadbeefdeadbeefdeadbeefdeadbeefdeadbeef:clean'
        $record | ConvertTo-Json | Set-Content -LiteralPath $sidecar -Encoding UTF8
        $message = Get-FailureMessage { Resolve-UmbfyPackedArtifact -Name $name -FailClosed }
        Add-Check 'fail-closed-when-the-source-moved-on' ($message -and $message -match 'was packed from') "$message"

        $record.sourceId = $sourceId
        $record.sha256 = '0000000000000000000000000000000000000000000000000000000000000000'
        $record | ConvertTo-Json | Set-Content -LiteralPath $sidecar -Encoding UTF8
        $message = Get-FailureMessage { Resolve-UmbfyPackedArtifact -Name $name -FailClosed }
        Add-Check 'fail-closed-when-the-file-changed' ($message -and $message -match 'has changed since it was packed') "$message"

        Remove-Item -LiteralPath $sidecar -Force
        $message = Get-FailureMessage { Resolve-UmbfyPackedArtifact -Name $name -FailClosed }
        Add-Check 'fail-closed-without-provenance' ($message -and $message -match 'carries no provenance') "$message"
    }
    finally {
        Set-Content -LiteralPath $sidecar -Value $backup -Encoding UTF8 -NoNewline
    }

    # ---------------------------------------------------------------------------------------------------------
    # 4. Packing again restores identity.
    # ---------------------------------------------------------------------------------------------------------
    if ($SkipRepack) {
        $checks.Add([ordered]@{ id = 'repack-restores-identity'; status = 'SKIPPED'; detail = '-SkipRepack was given' })
        Write-Host ("{0,-46} {1}" -f 'repack-restores-identity', 'SKIPPED') -ForegroundColor Yellow
    }
    else {
        Set-Content -LiteralPath $sidecar -Value ($backup -replace '"sourceId": "[^"]+"', '"sourceId": "stale:stale"') -Encoding UTF8 -NoNewline
        $repacked = Resolve-UmbfyPackedArtifact -Name $name
        $repackedRecord = Get-Content -LiteralPath (Get-Sidecar $repacked.Path) -Raw | ConvertFrom-Json
        $repackedHash = (Get-FileHash -LiteralPath $repacked.Path -Algorithm SHA256).Hash
        $good = $repacked.Repacked -and $repackedRecord.sourceId -eq $sourceId -and $repackedRecord.sha256 -eq $repackedHash
        Add-Check 'repack-restores-identity' $good "repacked=$($repacked.Repacked), sourceId=$($repackedRecord.sourceId), sha256=$repackedHash"
        $nupkg = $repacked.Path
    }

    # ---------------------------------------------------------------------------------------------------------
    # 4b. The package writes nothing into the project it is installed in (#266).
    #
    # "Never overwrite customer-owned Razor files" cannot be shown on a disposable host, whose project is
    # rebuilt on every start; it is a property of the package. A NuGet package can only put a file in a
    # consumer's project through content/, contentFiles/ or an MSBuild target under build/ or buildTransitive/,
    # so the artifact is opened and those are the things looked for. The views and client assets ship as
    # razor-class-library content under staticwebassets and the RCL's own views assembly, which the host reads
    # and a file of the customer's own overrides.
    # ---------------------------------------------------------------------------------------------------------
    Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction SilentlyContinue
    $zip = [System.IO.Compression.ZipFile]::OpenRead($nupkg)
    try {
        $entries = @($zip.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
    }
    finally {
        $zip.Dispose()
    }

    $projectWriters = @($entries | Where-Object { $_ -match '^(content|contentFiles)/' })
    Add-Check 'the-package-ships-no-content-files' ($projectWriters.Count -eq 0) $(
        if ($projectWriters.Count -eq 0) { "no content/ or contentFiles/ entry in $($entries.Count) files" }
        else { "would be copied into the consumer's project: $($projectWriters -join ', ')" })

    # The other way a package can write into a consumer's project is an MSBuild file under build/. Every Razor
    # class library carries the SDK's static-web-asset props, which declare items and properties; what would
    # actually run a task is a <Target>, so that is the thing to refuse. A .targets file, or a target inside a
    # props file, has to be read by a person before this check is relaxed.
    $buildFiles = @($entries | Where-Object { $_ -match '^(build|buildTransitive|buildMultiTargeting)/.+\.(targets|props)$' })
    $executing = [System.Collections.Generic.List[string]]::new()
    $zip = [System.IO.Compression.ZipFile]::OpenRead($nupkg)
    try {
        foreach ($name in $buildFiles) {
            if ($name -match '\.targets$') { $executing.Add($name); continue }
            $entry = $zip.GetEntry($name)
            if (-not $entry) { continue }
            $reader = New-Object System.IO.StreamReader($entry.Open())
            try { $xml = $reader.ReadToEnd() } finally { $reader.Dispose() }
            if ($xml -match '<Target[\s>]') { $executing.Add($name) }
        }
    }
    finally {
        $zip.Dispose()
    }

    Add-Check 'no-build-file-runs-in-the-consumer-build' ($executing.Count -eq 0) $(
        if ($executing.Count -eq 0) { "$($buildFiles.Count) build file(s), all of them the SDK's static-web-asset declarations, no target to run" }
        else { "would run in the consumer's build: $($executing -join ', ')" })

    $cshtml = @($entries | Where-Object { $_ -match '\.cshtml$' })
    Add-Check 'views-ship-inside-the-library' ($cshtml.Count -eq 0) $(
        if ($cshtml.Count -eq 0) { 'the Razor views are compiled into the library, so nothing lands next to the customer''s own' }
        else { "loose view files in the package: $(($cshtml | Select-Object -First 5) -join ', ')" })

    # ---------------------------------------------------------------------------------------------------------
    # 5. The local feed wins over the NuGet global package cache, and only the feed's packages are dropped.
    # ---------------------------------------------------------------------------------------------------------
    $feed = Join-Path ([System.IO.Path]::GetTempPath()) ("umbfy-sk001-integrity-" + [Guid]::NewGuid().ToString('N').Substring(0, 8))
    New-Item -ItemType Directory -Force -Path $feed | Out-Null
    try {
        Copy-Item -LiteralPath $nupkg -Destination $feed

        $listed = & dotnet nuget locals global-packages --list 2>$null
        $globalPackages = $null
        foreach ($line in @($listed)) {
            if ($line -match 'global-packages:\s*(?<path>.+)$') { $globalPackages = $Matches['path'].Trim() }
        }

        if (-not $globalPackages -or -not (Test-Path -LiteralPath $globalPackages)) {
            Add-Check 'cache-isolation-drops-the-feed-packages' $false 'the NuGet global packages folder could not be located'
        }
        else {
            $leaf = Split-Path $nupkg -Leaf
            $null = $leaf -match '^(?<id>UMBFY\.Umbraco\.[^.]+)\.(?<version>[0-9].*)\.nupkg$'
            $cached = Join-Path $globalPackages (Join-Path $Matches['id'].ToLowerInvariant() $Matches['version'])
            $bystander = Join-Path $globalPackages (Join-Path 'umbfy.integrity.bystander' '1.0.0')

            New-Item -ItemType Directory -Force -Path $cached | Out-Null
            Set-Content -LiteralPath (Join-Path $cached 'stale.marker') -Value 'an older build of the same version' -Encoding UTF8
            New-Item -ItemType Directory -Force -Path $bystander | Out-Null

            try {
                Clear-UmbfyGlobalPackageCache -FeedDir $feed
                Add-Check 'cache-isolation-drops-the-feed-packages' (-not (Test-Path -LiteralPath $cached)) "$cached"
                Add-Check 'cache-isolation-keeps-everything-else' (Test-Path -LiteralPath $bystander) "$bystander"
            }
            finally {
                Remove-Item -LiteralPath $bystander -Recurse -Force -ErrorAction SilentlyContinue
            }
        }
    }
    finally {
        Remove-Item -LiteralPath $feed -Recurse -Force -ErrorAction SilentlyContinue
    }
}
catch {
    Add-Check 'the-artifact-could-be-packed-and-inspected' $false $_.Exception.Message
}

# ---------------------------------------------------------------------------------------------------------

$failed = @($checks | Where-Object { $_.status -eq 'FAIL' })
$report = [ordered]@{
    runId     = $runId
    utc       = [DateTimeOffset]::UtcNow.ToString('o')
    commit    = $head
    package   = 'UMBFY.Umbraco.StarterKit'
    sourceId  = $sourceId
    nupkg     = if ($nupkg) { Split-Path $nupkg -Leaf } else { $null }
    sha256    = if ($nupkg) { (Get-FileHash -LiteralPath $nupkg -Algorithm SHA256).Hash } else { $null }
    totals    = [ordered]@{
        pass    = @($checks | Where-Object { $_.status -eq 'PASS' }).Count
        fail    = $failed.Count
        skipped = @($checks | Where-Object { $_.status -eq 'SKIPPED' }).Count
    }
    checks    = $checks
}

New-Item -ItemType Directory -Force -Path (Split-Path $ReportPath -Parent) | Out-Null
$report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $ReportPath -Encoding UTF8
Write-Host ""
Write-Host "Report: $ReportPath"

if ($failed.Count -gt 0) {
    throw "$($failed.Count) artifact-integrity check(s) failed: $(($failed | ForEach-Object { $_.id }) -join ', ')"
}
