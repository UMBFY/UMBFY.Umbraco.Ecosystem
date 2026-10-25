#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$RunnerDirectory = 'C:\UMBFY\ActionsRunner',
    [ValidatePattern('^$|^[a-fA-F0-9]{64}$')][string]$ExpectedSha256 = ''
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')
$runnerRoot = [IO.Path]::GetFullPath($RunnerDirectory)
if (-not (Test-Path -LiteralPath (Join-Path $runnerRoot '.runner'))) {
    throw "No configured runner at $runnerRoot."
}
$release = Get-OfficialRunnerRelease
$archive = Save-VerifiedRunnerArchive -Release $release -ExpectedSha256 $ExpectedSha256
$services = @(Get-Service -ErrorAction SilentlyContinue | Where-Object { $_.Name -like 'actions.runner.*umbfy-windows-01*' -and $_.Status -eq 'Running' })
Push-Location $runnerRoot
try {
    if (Test-Path -LiteralPath .\svc.cmd) { & .\svc.cmd stop }
    Expand-Archive -LiteralPath $archive -DestinationPath $runnerRoot -Force
    if ($services.Count -gt 0) { & .\svc.cmd start }
    Write-Host "Updated runner bits to $($release.Tag). Configuration files were left in place."
}
finally {
    Pop-Location
    Remove-Item -LiteralPath $archive -Force -ErrorAction SilentlyContinue
}
