#requires -Version 7.2
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')
$ui = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../tests/ci/ui'))
Push-Location $ui
try {
    if (-not (Test-Path (Join-Path $ui 'node_modules/@playwright/test'))) {
        & $script:CiNpm ci
        if ($LASTEXITCODE -ne 0) { throw "npm ci failed with $LASTEXITCODE" }
    }
    & $script:CiNpx playwright install chromium
    if ($LASTEXITCODE -ne 0) { throw "playwright install failed with $LASTEXITCODE" }
}
finally { Pop-Location }
Write-Host 'Chromium is installed for the current user profile. Repeat this command as the runner service account before UI jobs.'
