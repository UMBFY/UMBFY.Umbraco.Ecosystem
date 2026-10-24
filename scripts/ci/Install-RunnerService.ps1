#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$RunnerDirectory = 'C:\UMBFY\ActionsRunner',
    [string]$ServiceAccount = '.\UMBFY-CiRunner',
    [switch]$Apply
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')
$runnerRoot = [IO.Path]::GetFullPath($RunnerDirectory)
if (-not (Test-Path -LiteralPath (Join-Path $runnerRoot '.runner'))) {
    throw "Configure the runner in $runnerRoot before installing a service."
}
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [Security.Principal.WindowsPrincipal]::new($identity)
$elevated = $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
Write-Host @"
Service installation is an administrator step.
Account: $ServiceAccount
The account must be a local user, not an administrator, with Log on as a service,
and read/execute rights on $runnerRoot plus its own Playwright browser cache.
Do not disable the firewall, TLS validation, or Windows security.
Do not forward inbound ports to this machine.
Password source: process environment UMBFY_CI_SERVICE_PASSWORD. This script does not store it.
"@
if (-not $Apply) {
    Write-Host 'Status only. Re-run from an elevated PowerShell 7 session with -Apply to install the service.'
    Write-Host "Elevated: $elevated"
    return
}
if (-not $elevated) { throw 'Service installation requires an elevated administrator session.' }
if ([string]::IsNullOrWhiteSpace($env:UMBFY_CI_SERVICE_PASSWORD)) {
    throw 'Set UMBFY_CI_SERVICE_PASSWORD in the process environment. It is not written to disk.'
}
$accountName = ($ServiceAccount -split '\\')[-1]
if (-not (Get-LocalUser -Name $accountName -ErrorAction SilentlyContinue)) {
    $secure = ConvertTo-SecureString -String $env:UMBFY_CI_SERVICE_PASSWORD -AsPlainText -Force
    New-LocalUser -Name $accountName -Password $secure -PasswordNeverExpires:$true -UserMayNotChangePassword:$true `
        -Description 'UMBFY GitHub Actions CI runner. Not an administrator.' | Out-Null
    $secure = $null
}
Push-Location $runnerRoot
try {
    & .\svc.cmd install $ServiceAccount
    if ($LASTEXITCODE -ne 0) { throw "svc.cmd install exited $LASTEXITCODE" }
    & .\svc.cmd start
    if ($LASTEXITCODE -ne 0) { throw "svc.cmd start exited $LASTEXITCODE" }
}
finally {
    Pop-Location
    Remove-Item Env:UMBFY_CI_SERVICE_PASSWORD -ErrorAction SilentlyContinue
}
Write-Host 'Service install command finished. Confirm the service account and browser cache before running UI jobs.'
