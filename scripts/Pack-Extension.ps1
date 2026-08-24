[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Name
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
Invoke-Native -FilePath 'dotnet' -ArgumentList @('build', $project.FullName, '-c', 'Release') -WorkingDirectory $repo

if ($tests.Count -gt 0) {
    Invoke-Native -FilePath 'dotnet' -ArgumentList @('test', $tests[0].FullName, '-c', 'Release') -WorkingDirectory $repo
}

$output = Join-Path $repo "artifacts/packages/$Name"
New-Item -ItemType Directory -Force -Path $output | Out-Null
Invoke-Native -FilePath 'dotnet' -ArgumentList @('pack', $project.FullName, '-c', 'Release', '--no-build', '-o', $output) -WorkingDirectory $repo

$nupkg = Get-ChildItem $output -Filter '*.nupkg' |
    Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1

if (-not $nupkg) {
    throw "No nupkg was produced for $Name."
}

Write-Host "PACKAGE: $($nupkg.FullName)"
