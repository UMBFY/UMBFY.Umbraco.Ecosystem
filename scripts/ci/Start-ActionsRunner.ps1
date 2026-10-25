#requires -Version 7.2
[CmdletBinding()]
param([string]$RunnerDirectory = 'C:\UMBFY\ActionsRunner')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$runnerRoot = [IO.Path]::GetFullPath($RunnerDirectory)
$run = Join-Path $runnerRoot 'run.cmd'
if (-not (Test-Path -LiteralPath $run)) { throw "Runner is not installed at $runnerRoot." }
if (-not (Test-Path -LiteralPath (Join-Path $runnerRoot '.runner'))) {
    throw 'Runner bits are present but config.cmd has not completed. Do not start an unregistered runner.'
}
Write-Host "Starting $runnerRoot interactively. This process stays in the foreground."
Push-Location $runnerRoot
try { & .\run.cmd; if ($LASTEXITCODE -ne 0) { throw "run.cmd exited $LASTEXITCODE" } }
finally { Pop-Location }
