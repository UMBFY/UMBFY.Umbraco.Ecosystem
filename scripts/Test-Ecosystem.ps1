[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
Invoke-Native -FilePath 'npm' -ArgumentList @('run', 'lint') -WorkingDirectory $repo
Invoke-Native -FilePath 'npm' -ArgumentList @('run', 'check') -WorkingDirectory $repo
Invoke-Native -FilePath 'npm' -ArgumentList @('run', 'test') -WorkingDirectory $repo
Invoke-Native -FilePath 'dotnet' -ArgumentList @('test', 'UMBFY.Umbraco.Ecosystem.sln', '-c', 'Release') -WorkingDirectory $repo
