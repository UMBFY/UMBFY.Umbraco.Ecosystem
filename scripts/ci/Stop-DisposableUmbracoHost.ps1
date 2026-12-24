#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Workspace,
    [switch]$KeepWorkspace
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')
$workspace = [IO.Path]::GetFullPath($Workspace)
$statePath = Join-Path $workspace 'run.json'
if (-not (Test-Path -LiteralPath $statePath)) {
    Write-Host "No run state at $statePath."
    return
}
$state = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
$publishDir = [string]$state.publishDir
if ($state.pid) {
    Stop-OwnedProcessTree -RootProcessId ([int]$state.pid) -OwnedPath $publishDir
}
$credential = Join-Path $workspace 'credential.env'
if (Test-Path -LiteralPath $credential) { Remove-Item -LiteralPath $credential -Force }
if (-not $KeepWorkspace -and (Test-Path -LiteralPath $workspace) -and ($workspace -replace '\\', '/') -like '*/artifacts/ci-workspaces/*') {
    Start-Sleep -Seconds 1
    Remove-Item -LiteralPath $workspace -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "Removed disposable workspace $workspace."
}
else {
    Write-Host "Stopped owned host process. Workspace retained at $workspace."
}
