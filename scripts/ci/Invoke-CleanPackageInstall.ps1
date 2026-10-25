#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Hub', 'MediaOrder', 'Collaboration', 'ContentGuard', 'EnvironmentManager', 'StarterKit')]
    [string]$Name,
    [switch]$Execute
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (-not $Execute) {
    Write-Host "NOT RUN. -Execute packs Shared, Hub and $Name with the existing pack scripts and validates the nupkg."
    Write-Host 'That validation still does not by itself prove a fresh Umbraco website install unless the package clean-install script is selected separately.'
    exit 2
}
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
Push-Location $repo
try {
    foreach ($package in @('Shared', 'Hub', $Name)) {
        & pwsh (Join-Path $repo 'scripts/Pack-Extension.ps1') -Name $package
        if ($LASTEXITCODE -ne 0) { throw "Pack $package failed with $LASTEXITCODE" }
    }
    if ($Name -ne 'Hub') {
        & pwsh (Join-Path $repo 'scripts/Validate-Package.ps1') -Name $Name
        if ($LASTEXITCODE -ne 0) { throw "Validate $Name failed with $LASTEXITCODE" }
    }
}
finally { Pop-Location }
