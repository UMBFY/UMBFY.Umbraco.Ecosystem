#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$RunnerDirectory = 'C:\UMBFY\ActionsRunner',
    [switch]$Apply
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')
$runnerRoot = [IO.Path]::GetFullPath($RunnerDirectory)
if (-not (Test-Path -LiteralPath $runnerRoot)) {
    Write-Host "Nothing to remove at $runnerRoot."
    return
}
if (-not $Apply) {
    Write-Host @"
Removal is not performed without -Apply.
Preferred path: UMBFY organisation -> Settings -> Actions -> Runners -> this runner -> Remove.
Then run this script with -Apply. The script requests a short-lived remove token and does not store it.
It deletes the directory only after config.cmd remove succeeds, and only when the directory is $runnerRoot.
"@
    return
}
Push-Location $runnerRoot
try {
    if (Test-Path .\svc.cmd) { & .\svc.cmd stop; & .\svc.cmd uninstall }
    if (Test-Path .\.runner) {
        $tokenJson = & gh api --method POST orgs/UMBFY/actions/runners/remove-token
        if ($LASTEXITCODE -ne 0) {
            Write-ManualRunnerSteps
            throw 'Remove token was not issued. Directory left in place. Remove the runner from the GitHub UI first.'
        }
        $registration = $tokenJson | ConvertFrom-Json
        & .\config.cmd remove --token $registration.token
        $removeExit = $LASTEXITCODE
        $registration = $null
        $tokenJson = $null
        if ($removeExit -ne 0) { throw 'config.cmd remove failed. Directory left in place.' }
    }
}
finally { Pop-Location }
if ((Split-Path -Leaf $runnerRoot) -eq 'ActionsRunner' -and $runnerRoot -like 'C:\UMBFY\ActionsRunner') {
    Remove-Item -LiteralPath $runnerRoot -Recurse -Force
    Write-Host "Removed $runnerRoot."
}
else {
    throw "Refusing to delete unexpected directory $runnerRoot."
}
