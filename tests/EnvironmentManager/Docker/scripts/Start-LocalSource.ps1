. "$PSScriptRoot/common.ps1"
if ($IsWindows) { throw "Start the published host with start-local-source.sh on Linux, or run the same environment variables against the published output on Windows." }
& bash (Join-Path $PSScriptRoot "harness.sh") start-local
