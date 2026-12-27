. "$PSScriptRoot/common.ps1"
& python3 (Join-Path $PSScriptRoot "invoke_e2e.py") --check-install
