[CmdletBinding()]
param(
    [switch]$CheckInstall,
    [switch]$IncludeBootstrap
)
. "$PSScriptRoot/common.ps1"
$argsList = @((Join-Path $PSScriptRoot "invoke_e2e.py"))
if ($CheckInstall) { $argsList += "--check-install" }
if ($IncludeBootstrap) { $argsList += "--include-bootstrap" }
& python3 @argsList
