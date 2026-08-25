[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Name,

    [Parameter()]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$project = Get-ExtensionProject $Name
$client = Get-ExtensionClient $Name
$workspace = (Get-Content (Join-Path $client 'package.json') | ConvertFrom-Json).name
$tests = @(Get-ChildItem -Path (Get-ExtensionRoot $Name) -Recurse -Filter "UMBFY.Umbraco.$Name.Tests.csproj")

Invoke-Native -FilePath 'npm' -ArgumentList @('run', 'build', '--workspace', $workspace) -WorkingDirectory $repo

$buildArgs = @('build', $project.FullName, '-c', 'Release')
if ($Version) {
    $buildArgs += "-p:Version=$Version"
}
Invoke-Native -FilePath 'dotnet' -ArgumentList $buildArgs -WorkingDirectory $repo

if ($tests.Count -gt 0) {
    # Build the test project explicitly: packing only builds the extension csproj,
    # so --no-build here left no test DLL and failed CI with "argument ...dll is invalid".
    $testBuildArgs = @('build', $tests[0].FullName, '-c', 'Release')
    if ($Version) {
        $testBuildArgs += "-p:Version=$Version"
    }
    Invoke-Native -FilePath 'dotnet' -ArgumentList $testBuildArgs -WorkingDirectory $repo
    Invoke-Native -FilePath 'dotnet' -ArgumentList @('test', $tests[0].FullName, '-c', 'Release', '--no-build') -WorkingDirectory $repo
}

$output = Join-Path $repo "artifacts/packages/$Name"
New-Item -ItemType Directory -Force -Path $output | Out-Null

$packArgs = @('pack', $project.FullName, '-c', 'Release', '--no-build', '-o', $output)
if ($Version) {
    $packArgs += "-p:Version=$Version"
}
Invoke-Native -FilePath 'dotnet' -ArgumentList $packArgs -WorkingDirectory $repo

$nupkg = Get-ChildItem $output -Filter '*.nupkg' |
    Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1

if (-not $nupkg) {
    throw "No nupkg was produced for $Name."
}

if ($Version -and $nupkg.Name -notlike "*$Version*") {
    throw "Expected package version '$Version' but got '$($nupkg.Name)'."
}

Write-Host "PACKAGE: $($nupkg.FullName)"
