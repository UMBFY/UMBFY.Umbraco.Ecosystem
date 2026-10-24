[CmdletBinding()]
param([switch]$Force)
. "$PSScriptRoot/common.ps1"
if ((Test-Path $script:EnvFile) -and -not $Force) {
    throw "Refusing to overwrite $($script:EnvFile). Pass -Force to replace it."
}
& bash (Join-Path $PSScriptRoot "harness.sh") new-env $(if ($Force) { "--force" })
