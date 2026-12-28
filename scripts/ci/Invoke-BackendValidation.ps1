#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$EvidenceDirectory,
    [switch]$FullSolution
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')
$repo = Get-CiRepoRoot
$evidence = [IO.Path]::GetFullPath($EvidenceDirectory)
$results = Join-Path $evidence 'test-results'
$logs = Join-Path $evidence 'logs'
New-Item -ItemType Directory -Path $results, $logs -Force | Out-Null
$projects = @(
    'tests/UMBFY.Ecosystem.Domain.Tests/UMBFY.Ecosystem.Domain.Tests.csproj',
    'tests/UMBFY.Umbraco.Architecture.Tests/UMBFY.Umbraco.Architecture.Tests.csproj'
)
if ($FullSolution) { $projects = @('UMBFY.Umbraco.Ecosystem.sln') }
$exitCode = 0
Push-Location $repo
try {
    foreach ($project in $projects) {
        $name = [IO.Path]::GetFileNameWithoutExtension($project)
        $log = Join-Path $logs "$name.log"
        $arguments = @('test', $project, '-c', 'Release', '--logger', "trx;LogFileName=$name.trx", '--results-directory', $results)
        # Redis/SQL Server suites need Docker services: — excluded on Windows self-hosted (MADNATX).
        # Those suites run on ubuntu-latest jobs (ci-redis / ecosystem-sqlserver).
        if ($FullSolution) {
            $arguments += @(
                '--filter',
                'FullyQualifiedName!~SqlServerPersistenceTests&FullyQualifiedName!~RedisPresenceStoreTests&FullyQualifiedName!~DistributedPresenceIntegrationTests&FullyQualifiedName!~ProductionHardening'
            )
        }
        & dotnet @arguments 2>&1 | Tee-Object -FilePath $log | Out-Host
        if ($LASTEXITCODE -ne 0) { $exitCode = $LASTEXITCODE }
    }
}
finally { Pop-Location }
& (Join-Path $PSScriptRoot 'Write-CiReport.ps1') -EvidenceDirectory $evidence -ExitCode $exitCode -StartupNote 'Backend validation does not capture UI screenshots.'
if ($exitCode -ne 0) { exit $exitCode }
