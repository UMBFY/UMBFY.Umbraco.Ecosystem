#requires -Version 7.2
[CmdletBinding()]
param([Parameter(Mandatory)][string]$EvidenceDirectory)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$evidence = [IO.Path]::GetFullPath($EvidenceDirectory)
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
$results = [Collections.Generic.List[object]]::new()
function Invoke-Stage {
    param([string]$Name, [string]$Executable, [string[]]$Arguments)
    $started = [DateTimeOffset]::UtcNow
    & $Executable @Arguments 2>&1 | Tee-Object -FilePath (Join-Path $evidence "$Name.log") | Out-Host
    $exitCode = $LASTEXITCODE
    $results.Add([pscustomobject]@{ name = $Name; exitCode = $exitCode; started = $started; finished = [DateTimeOffset]::UtcNow })
    if ($exitCode -ne 0) { throw "$Name failed with exit code $exitCode. See evidence." }
}
Push-Location $repo
try {
    & (Join-Path $PSScriptRoot 'Test-RunnerPrerequisites.ps1')
    Invoke-Stage 'npm-ci' 'npm.cmd' @('ci')
    Invoke-Stage 'lint' 'npm.cmd' @('run', 'lint')
    Invoke-Stage 'typecheck' 'npm.cmd' @('run', 'check')
    Invoke-Stage 'client-tests' 'npm.cmd' @('test')
    Invoke-Stage 'client-build' 'npm.cmd' @('run', 'build')
    # Deliberately bounded: full integration suites require Redis and/or SQL Server.
    $project = 'tests/UMBFY.Ecosystem.Domain.Tests/UMBFY.Ecosystem.Domain.Tests.csproj'
    Invoke-Stage 'domain-tests' 'dotnet' @('test', $project, '-c', 'Release', '--logger', 'trx', '--results-directory', (Join-Path $evidence 'test-results'))
}
finally {
    Pop-Location
    $summary = [ordered]@{
        repository = $env:GITHUB_REPOSITORY
        commit = $env:GITHUB_SHA
        ref = $env:GITHUB_REF
        runner = $env:RUNNER_NAME
        stages = @($results.ToArray())
        notRun = @('Full solution build', 'Redis/SQL integration', 'Fresh NuGet installation', 'Frontend/backoffice browsers', 'Umbraco 17/18 compatibility matrix')
    }
    $summary | ConvertTo-Json -Depth 8 | Set-Content (Join-Path $evidence 'summary.json')
    $lines = @('## UMBFY Windows foundation', '', "Commit: $($env:GITHUB_SHA)", '', '| Stage | Exit code |', '|---|---:|')
    foreach ($result in $results) { $lines += "| $($result.name) | $($result.exitCode) |" }
    $lines += @('', 'NOT RUN: full solution build, Redis/SQL integration, package installation, browser tests and Umbraco compatibility matrix.', '', 'Screenshots are produced only by a browser suite; this foundation job does not claim UI coverage.')
    $lines | Set-Content (Join-Path $evidence 'summary.md')
    if ($env:GITHUB_STEP_SUMMARY) { $lines | Add-Content $env:GITHUB_STEP_SUMMARY }
}
