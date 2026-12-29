$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Get-RepoRoot {
    return (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
}

# The Umbraco host version a channel is pinned to (build/ChannelVersions.props). Scripts read it here instead of
# keeping their own copy, which once left the validation host on 17.6.2 / 18.1.1 after the pins moved on.
function Get-UmbracoHostVersion {
    param([Parameter(Mandatory)][ValidateSet('17', '18')][string]$Channel)
    $props = Join-Path (Get-RepoRoot) 'build/ChannelVersions.props'
    [xml]$pins = Get-Content -LiteralPath $props -Raw
    $name = "Umbraco${Channel}HostVersion"
    $version = @($pins.Project.PropertyGroup | ForEach-Object { $_.$name } | Where-Object { $_ })[0]
    if (-not $version) { throw "$name is missing from $props" }
    return [string]$version
}

function Test-IsSharedPackage {
    param([Parameter(Mandatory)][string]$Name)
    return $Name -eq 'Shared'
}

# Public dependency ranges every UMBFY extension package declares (keep in step with Directory.Build.targets).
$UmbfySharedDependencyRange = '[1.1.0,2.0.0)'
$UmbfyHubDependencyRange = '[1.0.0,2.0.0)'
# Content Studio core + AI.OpenAI must require the Abstractions package that ships AiProviderException (0.3.1+).
# Packing ContentStudio with -p:Version=… otherwise cascades that Version onto the ProjectReference nuspec entry.
$UmbfyContentStudioAiAbstractionsDependencyVersion = '0.3.1'
$UmbfyContentStudioAiAbstractionsPackageId = 'UMBFY.Umbraco.ContentStudio.AI.Abstractions'

# Packages released on their own that live in the folder of another extension: <Extension>.<Rest>, such as
# ContentStudio.AI.OpenAI. They are plain libraries, so they carry no client, no Hub and no Shared.
function Test-IsLibraryPackage {
    param([Parameter(Mandatory)][string]$Name)
    return $Name.StartsWith('ContentStudio.AI.', [System.StringComparison]::Ordinal)
}

# The UMBFY packages, with their declared versions, that a package must depend on.
function Get-UmbfyRequiredDependency {
    param([Parameter(Mandatory)][string]$Name)
    $required = [ordered]@{}
    if (-not (Test-IsSharedPackage $Name) -and -not (Test-IsStandalonePackage $Name) -and -not (Test-IsLibraryPackage $Name)) {
        $required['UMBFY.Umbraco.Shared'] = Get-UmbfySharedDependencyRange $Name
        if (-not (Test-IsHubPackage $Name)) { $required['UMBFY.Umbraco.Hub'] = Get-UmbfyHubDependencyRange $Name }
    }
    $usesAbstractions = $Name -eq 'ContentStudio' -or (Test-IsLibraryPackage $Name)
    if ($usesAbstractions -and "UMBFY.Umbraco.$Name" -ne $UmbfyContentStudioAiAbstractionsPackageId) {
        $required[$UmbfyContentStudioAiAbstractionsPackageId] = $UmbfyContentStudioAiAbstractionsDependencyVersion
    }
    return $required
}

# Packages that use contracts newer than the common floor. Only they wait for the newer Shared to be published.
$UmbfySharedDependencyRangeByPackage = @{
    'Hub' = '[1.2.0,2.0.0)' # IUmbfyAllowanceClient
    'ContentStudio' = '[1.2.0,2.0.0)'
    'StarterKit' = '[1.2.0,2.0.0)' # counts websites and pages
}
# An older Hub does not know the plan's limits, so they would not apply.
$UmbfyHubDependencyRangeByPackage = @{
    'ContentStudio' = '[1.1.0,2.0.0)'
    'StarterKit' = '[1.1.1,2.0.0)' # login images under dotnet run (Hub 1.1.1)
}

function Get-UmbfySharedDependencyRange {
    param([Parameter(Mandatory)][string]$Name)
    if ($UmbfySharedDependencyRangeByPackage.ContainsKey($Name)) { return $UmbfySharedDependencyRangeByPackage[$Name] }
    return $UmbfySharedDependencyRange
}

function Get-UmbfyHubDependencyRange {
    param([Parameter(Mandatory)][string]$Name)
    if ($UmbfyHubDependencyRangeByPackage.ContainsKey($Name)) { return $UmbfyHubDependencyRangeByPackage[$Name] }
    return $UmbfyHubDependencyRange
}

function Test-IsHubPackage {
    param([Parameter(Mandatory)][string]$Name)
    return $Name -eq 'Hub'
}

# ADR-0019 D1: a free standalone package ships without UMBFY.Umbraco.Shared, UMBFY.Umbraco.Hub or any other
# UMBFY assembly, so installing it never pulls in the Hub, licensing or portal connectivity. The release
# checks must therefore require the ABSENCE of those dependencies for these packages, not their presence.
# Keep in step with the architecture test PropertyRules_MustNotReferenceAnyUmbfyAssembly.
function Test-IsStandalonePackage {
    param([Parameter(Mandatory)][string]$Name)
    return @('PropertyRules') -contains $Name
}

function Test-IsStandalonePackageId {
    param([Parameter(Mandatory)][string]$PackageId)
    $prefix = 'UMBFY.Umbraco.'
    if (-not $PackageId.StartsWith($prefix, [System.StringComparison]::Ordinal)) { return $false }
    return (Test-IsStandalonePackage $PackageId.Substring($prefix.Length))
}

# --------------------------------------------------------------------- packed artifact identity (#266)
#
# A clean-host run is only evidence if it installed the package built from the code under test. The launcher
# used to take the newest nupkg in artifacts/packages and fail only when there was none, so a run could pass
# against a week-old artifact of the same version and report a schema stamp from that older build. These
# three functions make the artifact's identity explicit: Pack-Extension records what it packed from, and the
# resolver repacks (or, with -FailClosed, refuses to run) when that no longer matches the working tree.

function Get-UmbfyPackageSourceId {
    # Identity of the sources that end up in a package: the committed tree of the package's directory plus a
    # digest of any uncommitted change to it. Content, not timestamps, so a fresh clone or a touched file does
    # not force a pack and an edited file cannot pass as the packed one.
    param([Parameter(Mandatory)][string]$Name)

    $repo = Get-RepoRoot
    $rel = [System.IO.Path]::GetRelativePath($repo, (Get-ExtensionRoot $Name)).Replace('\', '/')

    $tree = (& git -C $repo rev-parse "HEAD:$rel" 2>$null)
    if ($LASTEXITCODE -ne 0 -or -not $tree) { $tree = 'no-commit' }

    # Staged, unstaged and untracked changes under the package, as one digest.
    $diff = (& git -C $repo diff HEAD -- $rel 2>$null) -join "`n"
    $untracked = (& git -C $repo ls-files --others --exclude-standard -- $rel 2>$null)
    foreach ($file in @($untracked)) {
        if (-not $file) { continue }
        $full = Join-Path $repo $file
        if (Test-Path -LiteralPath $full -PathType Leaf) {
            $diff += "`n$file`n" + (Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash
        }
    }

    $dirty = 'clean'
    if ($diff.Trim()) {
        $stream = [System.IO.MemoryStream]::new([System.Text.Encoding]::UTF8.GetBytes($diff))
        $dirty = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash.Substring(0, 16)
    }

    return "$($tree.Trim()):$dirty"
}

function Write-UmbfyPackageProvenance {
    # Sidecar beside the nupkg: what it was packed from, when, and its own hash.
    param(
        [Parameter(Mandatory)][string]$Name,
        [Parameter(Mandatory)][string]$NupkgPath
    )

    $record = [ordered]@{
        packageId = "UMBFY.Umbraco.$Name"
        nupkg     = Split-Path $NupkgPath -Leaf
        sha256    = (Get-FileHash -LiteralPath $NupkgPath -Algorithm SHA256).Hash
        sourceId  = Get-UmbfyPackageSourceId -Name $Name
        commit    = ((& git -C (Get-RepoRoot) rev-parse HEAD 2>$null) | Select-Object -First 1)
        builtUtc  = [DateTimeOffset]::UtcNow.ToString('o')
    }
    $record | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath "$NupkgPath.build.json" -Encoding utf8
    return $record
}

function Resolve-UmbfyPackedArtifact {
    # The nupkg for $Name that matches the working tree. Packs when there is none, when it carries no
    # provenance, or when what it was packed from has changed; with -FailClosed it throws instead, for a gate
    # that must not quietly pack over the artifact it was asked to verify.
    param(
        [Parameter(Mandatory)][string]$Name,
        [switch]$FailClosed
    )

    $repo = Get-RepoRoot
    $output = Join-Path $repo "artifacts/packages/$Name"
    $wanted = Get-UmbfyPackageSourceId -Name $Name

    $find = {
        Get-ChildItem $output -Filter "UMBFY.Umbraco.$Name*.nupkg" -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
            Sort-Object LastWriteTime -Descending |
            Select-Object -First 1
    }

    $nupkg = & $find
    $reason = $null
    if (-not $nupkg) {
        $reason = 'no packed artifact'
    }
    else {
        $sidecar = "$($nupkg.FullName).build.json"
        if (-not (Test-Path -LiteralPath $sidecar)) {
            $reason = "$($nupkg.Name) carries no provenance, so it cannot be shown to be this build"
        }
        else {
            $record = Get-Content -LiteralPath $sidecar -Raw | ConvertFrom-Json
            if ($record.sourceId -ne $wanted) {
                $reason = "$($nupkg.Name) was packed from $($record.sourceId), the working tree is $wanted"
            }
            elseif ($record.sha256 -ne (Get-FileHash -LiteralPath $nupkg.FullName -Algorithm SHA256).Hash) {
                $reason = "$($nupkg.Name) has changed since it was packed"
            }
        }
    }

    if ($reason) {
        if ($FailClosed) {
            throw "Packed artifact for $Name does not match the code under test: $reason. Run scripts/Pack-Extension.ps1 -Name $Name first."
        }
        Write-Host "Packing ${Name}: $reason" -ForegroundColor Yellow
        # Discard the pack's own output: this function returns one descriptor, and anything else on the
        # pipeline would make the caller's $artifact an array whose .Path does not exist.
        $null = Invoke-Native -FilePath 'pwsh' -ArgumentList @('-NoProfile', '-File', (Join-Path $repo 'scripts/Pack-Extension.ps1'), '-Name', $Name) -WorkingDirectory $repo
        $nupkg = & $find
        if (-not $nupkg) { throw "Packing $Name produced no primary nupkg in $output." }
    }

    $sidecar = "$($nupkg.FullName).build.json"
    $record = if (Test-Path -LiteralPath $sidecar) { Get-Content -LiteralPath $sidecar -Raw | ConvertFrom-Json } else { $null }

    return [pscustomobject]@{
        Path     = $nupkg.FullName
        Version  = [regex]::Match($nupkg.Name, "UMBFY\.Umbraco\.$Name\.(.+)\.nupkg").Groups[1].Value
        Sha256   = if ($record) { $record.sha256 } else { (Get-FileHash -LiteralPath $nupkg.FullName -Algorithm SHA256).Hash }
        SourceId = if ($record) { $record.sourceId } else { $wanted }
        Commit   = if ($record) { $record.commit } else { $null }
        BuiltUtc = if ($record) { $record.builtUtc } else { $nupkg.LastWriteTimeUtc.ToString('o') }
        Repacked = [bool]$reason
    }
}

function Assert-UmbfyArtifactIdentity {
    # Identity of a nupkg a validation host is about to install or restart on: the provenance sidecar beside
    # it, checked against the file's own bytes. Installation evidence is only evidence if the artifact can be
    # named, so this fails closed unless the caller says the package is deliberately unidentified (#266).
    param(
        [Parameter(Mandatory)][string]$Nupkg,
        [switch]$AllowUnidentified
    )

    $sha = (Get-FileHash -LiteralPath $Nupkg -Algorithm SHA256).Hash
    $sidecar = "$Nupkg.build.json"
    if (-not (Test-Path -LiteralPath $sidecar)) {
        if (-not $AllowUnidentified) {
            throw "$(Split-Path $Nupkg -Leaf) carries no provenance, so the host cannot say which build it is running. Pack it with scripts/Pack-Extension.ps1, or pass -AllowUnidentifiedPackage."
        }

        return [pscustomobject]@{ Sha256 = $sha; SourceId = $null; BuiltUtc = $null; Sidecar = $null }
    }

    $record = Get-Content -LiteralPath $sidecar -Raw | ConvertFrom-Json
    if ($record.sha256 -ne $sha) {
        throw "$(Split-Path $Nupkg -Leaf) does not match its provenance: the file hashes to $sha, the record says $($record.sha256)."
    }

    return [pscustomobject]@{ Sha256 = $sha; SourceId = $record.sourceId; BuiltUtc = $record.builtUtc; Sidecar = $sidecar }
}

function Add-UmbfyDependenciesToFeed {
    # Clean-install checks restore from a local feed: every extension needs Shared and Hub, so pack them when the
    # artifacts are missing and copy the primary nupkgs into the feed. -Also adds more packages of ours.
    param(
        [Parameter(Mandatory)][string]$FeedDir,
        [string[]]$Also = @()
    )
    # #266: resolve by what the artifact was packed from, not by whether a file happens to exist, so a run
    # cannot install last week's Shared or Hub against this week's package.
    foreach ($name in @('Shared', 'Hub') + $Also) {
        $artifact = Resolve-UmbfyPackedArtifact -Name $name
        Copy-Item -LiteralPath $artifact.Path -Destination $FeedDir
        $snupkg = [System.IO.Path]::ChangeExtension($artifact.Path, '.snupkg')
        if (Test-Path -LiteralPath $snupkg) { Copy-Item -LiteralPath $snupkg -Destination $FeedDir }
    }
}

function Clear-UmbfyGlobalPackageCache {
    # NuGet prefers a package it has already extracted into the global packages folder over one in a local feed,
    # so a freshly packed build published under a version that was validated before would be silently ignored and
    # the run would test the older binaries. Drop exactly the ids and versions this run feeds, and nothing else:
    # every other package (Umbraco itself) stays cached, so restores stay fast.
    param(
        [Parameter(Mandatory)][string]$FeedDir,
        # Ids to drop at every cached version as well: a dependency that must come from nuget.org, not from a
        # copy packed locally under the same version.
        [string[]]$AlsoIds = @()
    )

    $listed = & dotnet nuget locals global-packages --list 2>$null
    $globalPackages = $null
    foreach ($line in @($listed)) {
        if ($line -match 'global-packages:\s*(?<path>.+)$') { $globalPackages = $Matches['path'].Trim() }
    }

    if (-not $globalPackages -or -not (Test-Path -LiteralPath $globalPackages)) {
        Write-Warning "Could not locate the NuGet global packages folder; a stale cached package may be used."
        return
    }

    foreach ($id in $AlsoIds) {
        $cachedId = Join-Path $globalPackages $id.ToLowerInvariant()
        if (Test-Path -LiteralPath $cachedId) {
            Remove-Item -LiteralPath $cachedId -Recurse -Force
            Write-Host "Dropped every cached $id so it is restored from its package source"
        }
    }

    foreach ($package in Get-ChildItem $FeedDir -Filter 'UMBFY.Umbraco.*.nupkg' -ErrorAction SilentlyContinue) {
        if ($package.Name -notmatch '^(?<id>UMBFY\.Umbraco\..+?)\.(?<version>[0-9]+\.[0-9].*)\.nupkg$') { continue }
        $cached = Join-Path $globalPackages (Join-Path $Matches['id'].ToLowerInvariant() $Matches['version'])
        if (Test-Path -LiteralPath $cached) {
            Remove-Item -LiteralPath $cached -Recurse -Force
            Write-Host "Dropped cached $($Matches['id']) $($Matches['version']) so the local feed is used"
        }
    }
}

function Get-ExtensionRoot {
    param([Parameter(Mandatory)][string]$Name)
    if (Test-IsSharedPackage $Name) {
        $root = Join-Path (Get-RepoRoot) 'src/Shared'
        if (-not (Test-Path $root)) {
            throw "Shared package root was not found at $root"
        }
        return $root
    }

    $root = Join-Path (Get-RepoRoot) "src/Extensions/$Name"
    if (Test-IsLibraryPackage $Name) {
        $root = Join-Path (Get-RepoRoot) "src/Extensions/$($Name.Split('.')[0])/UMBFY.Umbraco.$Name"
    }
    if (-not (Test-Path $root)) {
        throw "Extension '$Name' was not found at $root"
    }
    return $root
}

function Get-ExtensionProject {
    param([Parameter(Mandatory)][string]$Name)
    $projects = @(Get-ChildItem -Path (Get-ExtensionRoot $Name) -Recurse -Filter "UMBFY.Umbraco.$Name.csproj" |
        Where-Object { $_.FullName -notmatch '[\\/]tests[\\/]' })
    if ($projects.Count -ne 1) {
        throw "Expected one packable project for '$Name', found $($projects.Count)."
    }
    return $projects[0]
}

function Get-ExtensionClient {
    param([Parameter(Mandatory)][string]$Name)
    if (Test-IsSharedPackage $Name) {
        throw "Shared package has no Client workspace."
    }
    $client = Join-Path (Get-ExtensionProject $Name).DirectoryName 'Client'
    if (-not (Test-Path (Join-Path $client 'package.json'))) {
        throw "Client package.json was not found for '$Name'."
    }
    return $client
}

<#
.SYNOPSIS
    Finds a Python 3 interpreter on this machine.
.DESCRIPTION
    Pack-Extension.ps1 hard-coded 'python3', which does not exist on Windows: the launcher is 'py' and
    the interpreter is usually 'python'. Packing therefore failed on the self-hosted Windows runner
    with "The term 'python3' is not recognized". It went unnoticed because ci stopped at the test step
    long before it ever reached packing.

    Each candidate is run rather than merely located. On Windows, 'python' is often an App Execution
    Alias that exists on PATH but only opens the Microsoft Store and exits non-zero, so Get-Command
    finding it proves nothing.
#>
function Resolve-Python3 {
    $candidates = @(
        @{ File = 'python3'; Prefix = @() },
        @{ File = 'python';  Prefix = @() },
        @{ File = 'py';      Prefix = @('-3') }
    )

    foreach ($candidate in $candidates) {
        if (-not (Get-Command $candidate.File -ErrorAction SilentlyContinue)) {
            continue
        }

        try {
            $version = & $candidate.File @($candidate.Prefix + '--version') 2>&1 | Out-String
        }
        catch {
            continue
        }

        if ($LASTEXITCODE -eq 0 -and $version -match 'Python\s+3\.') {
            return $candidate
        }
    }

    throw ("Python 3 was not found. Tried: " +
        (($candidates | ForEach-Object { ($_.File + ' ' + ($_.Prefix -join ' ')).Trim() }) -join ', ') +
        ". Install Python 3 and make sure it is on PATH for the account running this script " +
        "(on a self-hosted runner that is the runner service account, not your own).")
}

function Invoke-Native {
    param(
        [Parameter(Mandatory)][string]$FilePath,
        [Parameter(Mandatory)][string[]]$ArgumentList,
        [string]$WorkingDirectory
    )

    Write-Host "-> $FilePath $($ArgumentList -join ' ')"
    if ($WorkingDirectory) {
        Push-Location $WorkingDirectory
    }
    try {
        & $FilePath @ArgumentList
        if ($LASTEXITCODE -ne 0) {
            throw "Command failed ($LASTEXITCODE): $FilePath $($ArgumentList -join ' ')"
        }
    }
    finally {
        if ($WorkingDirectory) {
            Pop-Location
        }
    }
}

function Get-FreeLoopbackPort {
    # Ask the OS for a loopback port that is free now. A random pick in 51000-58000 can land on a port the runner's own
    # outgoing connections already hold (it is inside Linux's ephemeral range), and the host then fails to bind.
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $listener.Start()
    try { return ([Net.IPEndPoint]$listener.LocalEndpoint).Port }
    finally { $listener.Stop() }
}
