[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Name,

    [Parameter()]
    [string]$Version,

    [Parameter()]
    [switch]$SkipRestore
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$project = Get-ExtensionProject $Name
$isShared = Test-IsSharedPackage $Name
$isLibrary = Test-IsLibraryPackage $Name
# The tests of a library package are in the folder of the extension that it belongs to.
$testRoot = if ($isLibrary) { Split-Path (Get-ExtensionRoot $Name) -Parent } else { Get-ExtensionRoot $Name }
$tests = @(Get-ChildItem -Path $testRoot -Recurse -Filter "UMBFY.Umbraco.$Name.Tests.csproj")

if (-not $isShared -and -not $isLibrary) {
    $client = Get-ExtensionClient $Name
    $workspace = (Get-Content (Join-Path $client 'package.json') | ConvertFrom-Json).name
    Invoke-Native -FilePath 'npm' -ArgumentList @('run', 'build', '--workspace', $workspace) -WorkingDirectory $repo
}

$buildArgs = @('build', $project.FullName, '-c', 'Release')
if ($SkipRestore) {
    $buildArgs += '--no-restore'
}
if ($Version) {
    $buildArgs += "-p:Version=$Version"
}
Invoke-Native -FilePath 'dotnet' -ArgumentList $buildArgs -WorkingDirectory $repo

if ($tests.Count -gt 0) {
    # Build the test project explicitly: packing only builds the extension csproj,
    # so --no-build here left no test DLL and failed CI with "argument ...dll is invalid".
    $testBuildArgs = @('build', $tests[0].FullName, '-c', 'Release')
    if ($SkipRestore) {
        $testBuildArgs += '--no-restore'
    }
    if ($Version) {
        $testBuildArgs += "-p:Version=$Version"
    }
    Invoke-Native -FilePath 'dotnet' -ArgumentList $testBuildArgs -WorkingDirectory $repo
    $testArgs = @('test', $tests[0].FullName, '-c', 'Release')
    if ($SkipRestore) {
        $testArgs += @('--no-build', '--no-restore')
    }
    Invoke-Native -FilePath 'dotnet' -ArgumentList $testArgs -WorkingDirectory $repo
}

$output = Join-Path $repo "artifacts/packages/$Name"
# Always start from a clean package output so stale nupkgs cannot be selected or published.
if (Test-Path $output) {
    Remove-Item -LiteralPath $output -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $output | Out-Null

$packArgs = @('pack', $project.FullName, '-c', 'Release', '--no-build', '-o', $output)
if ($Version) {
    $packArgs += "-p:Version=$Version"
}
Invoke-Native -FilePath 'dotnet' -ArgumentList $packArgs -WorkingDirectory $repo

$primary = @(Get-ChildItem $output -Filter '*.nupkg' -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' })

if ($primary.Count -eq 0) {
    throw "No primary nupkg was produced for $Name in $output."
}
if ($primary.Count -ne 1) {
    $names = ($primary | ForEach-Object { $_.Name }) -join ', '
    throw "Expected exactly one primary nupkg for $Name, found $($primary.Count): $names"
}

$nupkg = $primary[0]
$expectedPackageId = "UMBFY.Umbraco.$Name"

if ($Version) {
    $expectedName = "$expectedPackageId.$Version.nupkg"
    if ($nupkg.Name -ne $expectedName) {
        throw "Expected package file '$expectedName' but got '$($nupkg.Name)'."
    }
}
elseif ($nupkg.Name -notlike "$expectedPackageId.*.nupkg") {
    throw "Expected package id prefix '$expectedPackageId' but got '$($nupkg.Name)'."
}

# ProjectReferences pack as minimum versions; rewrite Shared and Hub to the compatible public ranges.
# ADR-0019 D1: a free standalone package has no UMBFY dependency to rewrite, so skip it rather than require
# Python 3 on the publishing machine for a no-op.
if (-not $isShared -and -not (Test-IsStandalonePackage $Name)) {
    # 'python3' is not a command on Windows; Resolve-Python3 finds whichever name this machine uses.
    $python = Resolve-Python3
    $rewriteArgs = @((Join-Path $repo 'scripts/rewrite-nupkg-shared-range.py'))
    # Content Studio and its AI providers also reference AI.Abstractions. That one keeps its own version: a
    # -p:Version for the package that is packed would otherwise end up in the nuspec for both.
    $required = Get-UmbfyRequiredDependency $Name
    foreach ($id in $required.Keys | Where-Object { $_ -ne 'UMBFY.Umbraco.Shared' }) {
        $rewriteArgs += @('--dep', "$id=$($required[$id])")
    }
    $rewriteArgs += @((Get-UmbfySharedDependencyRange $Name), $nupkg.FullName)
    Invoke-Native -FilePath $python.File -ArgumentList ($python.Prefix + $rewriteArgs) -WorkingDirectory $repo
}

# V1 issue #266: record what this artifact was built from, so a later clean-host run can prove it is the
# current head instead of silently installing a nupkg left over from an earlier day.
$provenance = Write-UmbfyPackageProvenance -Name $Name -NupkgPath $nupkg.FullName
Write-Host "PACKAGE: $($nupkg.FullName)"
Write-Host "SOURCE-ID: $($provenance.sourceId)"
