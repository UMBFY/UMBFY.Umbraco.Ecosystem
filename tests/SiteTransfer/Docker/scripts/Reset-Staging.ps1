[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Confirm,
    [switch]$IncludeBootstrap
)
. "$PSScriptRoot/common.ps1"
$extra = @()
if ($IncludeBootstrap) { $extra += "--include-bootstrap" }
& bash (Join-Path $PSScriptRoot "harness.sh") reset $Confirm @extra
