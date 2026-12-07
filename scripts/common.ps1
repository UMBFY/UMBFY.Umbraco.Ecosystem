$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Get-RepoRoot {
    return (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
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

function Add-UmbfyDependenciesToFeed {
    # Clean-install checks restore from a local feed: every extension needs Shared and Hub, so pack them when the
    # artifacts are missing and copy the primary nupkgs into the feed.
    param([Parameter(Mandatory)][string]$FeedDir)
    $repo = Get-RepoRoot
    foreach ($name in @('Shared', 'Hub')) {
        $dir = Join-Path $repo "artifacts/packages/$name"
        if (-not (Test-Path $dir) -or -not (Get-ChildItem $dir -Filter "UMBFY.Umbraco.$name*.nupkg" -ErrorAction SilentlyContinue)) {
            Invoke-Native -FilePath 'pwsh' -ArgumentList @((Join-Path $repo 'scripts/Pack-Extension.ps1'), '-Name', $name) -WorkingDirectory $repo
        }
        Get-ChildItem $dir -Filter "UMBFY.Umbraco.$name*.nupkg" |
            Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
            ForEach-Object { Copy-Item $_.FullName $FeedDir }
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
