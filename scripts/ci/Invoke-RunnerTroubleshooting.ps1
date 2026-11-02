#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$RunnerDirectory = 'C:\UMBFY\ActionsRunner',
    [string]$RunnerName = 'umbfy-windows-01'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')
& (Join-Path $PSScriptRoot 'Get-RunnerStatus.ps1') -RunnerDirectory $RunnerDirectory -RunnerName $RunnerName
$runnerRoot = [IO.Path]::GetFullPath($RunnerDirectory)
Write-Host 'One self-hosted runner executes one job at a time. A queued job stays queued until this runner is Idle and the job labels match.'
Write-Host 'Required labels: self-hosted, Windows, X64, umbfy-ci. Group, when configured: umbfy-ci-windows.'
Write-Host 'Fork pull requests must not run on this persistent runner. Do not use pull_request_target to execute PR code.'
try { Test-PackageFeed -Name 'github.com' -Uri 'https://github.com' } catch { Write-Host $_.Exception.Message }
$diag = Join-Path $runnerRoot '_diag'
if (Test-Path -LiteralPath $diag) {
    $latest = Get-ChildItem -LiteralPath $diag -File | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($latest) {
        Write-Host "Latest diagnostic file: $($latest.Name)"
        $lines = @(Get-Content -LiteralPath $latest.FullName -Tail 40 | ForEach-Object { Protect-CiText -Text $_ -Secrets @() })
        $lines | ForEach-Object { Write-Host $_ }
    }
}
else {
    Write-Host 'No _diag directory yet.'
}
Write-Host 'If the service is stopped, start only the actions.runner service for this runner. Do not restart unrelated services.'
Write-Host 'If jobs stay queued, compare the workflow runs-on labels with the runner labels and confirm the runner group includes this repository only.'
