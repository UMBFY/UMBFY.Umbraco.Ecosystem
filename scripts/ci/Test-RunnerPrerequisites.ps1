#requires -Version 7.2
[CmdletBinding()]
param([switch]$RequireGitHubCli)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (-not $IsWindows -or [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64') {
    throw 'This runner profile requires Windows x64 and PowerShell 7.2+.'
}
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$required = @('git', 'dotnet', 'node', 'npm.cmd')
if ($RequireGitHubCli) { $required += 'gh' }
foreach ($tool in $required) {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "Missing prerequisite: $tool" }
}
Push-Location $repo
try {
    foreach ($command in @(@('git', '--version'), @('dotnet', '--version'), @('node', '--version'), @('npm.cmd', '--version'))) {
        $program = $command[0]
        & $program $command[1]
        if ($LASTEXITCODE -ne 0) { throw "Prerequisite failed: $program" }
    }
    # dotnet --version above resolves global.json, including its roll-forward policy.
    $nodeVersion = & node -p 'process.versions.node'
    if ([int]($nodeVersion.Split('.')[0]) -lt 22) { throw 'Node.js 22+ is required.' }
    $drive = Get-PSDrive -Name ([IO.Path]::GetPathRoot($repo).TrimEnd('\').TrimEnd(':'))
    if ($drive.Free -lt 20GB) { throw 'Keep at least 20 GiB free before executing builds.' }
    Write-Host 'Prerequisite checks passed. Network access, browser installation and service identity still need verification.'
}
finally { Pop-Location }
