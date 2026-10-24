#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$RunnerDirectory = 'C:\UMBFY\ActionsRunner',
    [string]$RunnerName = 'umbfy-windows-01'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$runnerRoot = [IO.Path]::GetFullPath($RunnerDirectory)
Write-Host "Directory: $runnerRoot"
Write-Host "config.cmd: $(Test-Path -LiteralPath (Join-Path $runnerRoot 'config.cmd'))"
Write-Host "configured: $(Test-Path -LiteralPath (Join-Path $runnerRoot '.runner'))"
$services = @(Get-Service -ErrorAction SilentlyContinue | Where-Object {
    $_.Name -like 'actions.runner.*' -and $_.Name -like "*$RunnerName*"
})
if ($services.Count -eq 0) {
    Write-Host "No Windows service matched actions.runner.*$RunnerName*."
}
else {
    $services | Select-Object Name, Status, StartType | Format-Table | Out-String | Write-Host
}
try {
    $json = & gh api orgs/UMBFY/actions/runners --jq '.runners[] | {name,status,busy,labels:[.labels[].name]}'
    if ($LASTEXITCODE -eq 0) { Write-Host $json }
    else { Write-Host 'GitHub runner list is not available to this login. Check the organisation Runners page.' }
}
catch {
    Write-Host 'GitHub runner list is not available to this login. Check the organisation Runners page.'
}
