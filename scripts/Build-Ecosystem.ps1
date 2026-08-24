[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
if (Test-Path (Join-Path $repo 'package-lock.json')) {
    Invoke-Native -FilePath 'npm' -ArgumentList @('ci') -WorkingDirectory $repo
}
else {
    Invoke-Native -FilePath 'npm' -ArgumentList @('install') -WorkingDirectory $repo
}

Invoke-Native -FilePath 'npm' -ArgumentList @('run', 'build') -WorkingDirectory $repo
Invoke-Native -FilePath 'dotnet' -ArgumentList @('restore', 'UMBFY.Umbraco.Ecosystem.sln') -WorkingDirectory $repo
Invoke-Native -FilePath 'dotnet' -ArgumentList @('build', 'UMBFY.Umbraco.Ecosystem.sln', '-c', 'Release', '--no-restore') -WorkingDirectory $repo
