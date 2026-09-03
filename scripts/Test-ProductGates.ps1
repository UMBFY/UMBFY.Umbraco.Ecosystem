[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Push-Location $repositoryRoot
try {
    $npm = if (Get-Command npm.cmd -CommandType Application -ErrorAction SilentlyContinue) { 'npm.cmd' } else { 'npm' }
    $commands = @(
        @($npm, 'ci'),
        @($npm, 'run', 'lint'),
        @($npm, 'run', 'check'),
        @($npm, 'test'),
        @($npm, 'run', 'build'),
        @('dotnet', 'restore', 'UMBFY.Umbraco.Ecosystem.sln'),
        @('dotnet', 'build', 'UMBFY.Umbraco.Ecosystem.sln', '-c', 'Release', '--no-restore'),
        @('dotnet', 'test', 'UMBFY.Umbraco.Ecosystem.sln', '-c', 'Release', '--no-build'),
        @('pwsh', './scripts/Pack-Extension.ps1', '-Name', 'MediaOrder'),
        @('pwsh', './scripts/Validate-Package.ps1', '-Name', 'MediaOrder'),
        @('pwsh', './scripts/Pack-Extension.ps1', '-Name', 'Collaboration'),
        @('pwsh', './scripts/Validate-Package.ps1', '-Name', 'Collaboration')
    )
    foreach ($command in $commands) {
        $executable = [string]$command[0]
        $arguments = @($command | Select-Object -Skip 1)
        & $executable @arguments
        if ($LASTEXITCODE -ne 0) { throw "Product validation command failed ($LASTEXITCODE): $executable $($arguments -join ' ')" }
    }
}
finally { Pop-Location }
