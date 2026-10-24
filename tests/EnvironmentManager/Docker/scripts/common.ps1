Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$script:RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..\..")).Path
$script:DockerDir = Join-Path $script:RepoRoot "tests\EnvironmentManager\Docker"
$script:EnvFile = Join-Path $script:DockerDir ".env"
$script:Image = "umbfy-platform-web:17.6.2"

function Invoke-Docker {
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Args)
    if (Get-Command docker -ErrorAction SilentlyContinue) {
        & docker @Args
    } else {
        & sudo docker @Args
    }
    if ($LASTEXITCODE -ne 0) { throw "docker exited $LASTEXITCODE" }
}

function Import-HarnessEnv {
    if (-not (Test-Path $script:EnvFile)) {
        throw "Missing $($script:EnvFile). Run New-EnvFile.ps1 first."
    }
    Get-Content $script:EnvFile | ForEach-Object {
        if ($_ -match '^\s*#' -or $_ -notmatch '=') { return }
        $name, $value = $_.Split('=', 2)
        Set-Item -Path "Env:$name" -Value $value
    }
}
