[CmdletBinding()]
param([ValidateSet("clean", "noclean")][string]$Variant = "clean")
. "$PSScriptRoot/common.ps1"
& bash (Join-Path $PSScriptRoot "harness.sh") build $Variant
