<#
.SYNOPSIS
  Starts (or reuses) a disposable SQL Server container for Content Studio validation.

.DESCRIPTION
  Default container: umbfy-cs-validation-sql on host port 14333.
  With -ReuseEnvironment, also accepts an already-running umbfy-cs-m37b-sql on the same port.

  Password is read from MSSQL_SA_PASSWORD or CONTENT_STUDIO_SQL_SA_PASSWORD (never commit).
  On success, sets process env CONTENT_STUDIO_SQLSERVER_CONNECTION from a template (password from env).

  Docker: prefers `docker`; falls back to `sudo docker` when the user is not in the docker group.
#>
[CmdletBinding()]
param(
    [string]$ContainerName = 'umbfy-cs-validation-sql',

    [int]$HostPort = 14333,

    [switch]$ReuseEnvironment,

    [switch]$Cleanup
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path (Join-Path $PSScriptRoot '..') 'common.ps1')

$repo = Get-RepoRoot
$composeFile = Join-Path $repo 'docker-compose.content-studio-validation.yml'
$reuseNames = @($ContainerName, 'umbfy-cs-m37b-sql') | Select-Object -Unique

function Resolve-DockerCommand {
    $probe = & docker info 2>$null
    if ($LASTEXITCODE -eq 0) {
        return @{ Exe = 'docker'; Prefix = @() }
    }
    $probe = & sudo docker info 2>$null
    if ($LASTEXITCODE -eq 0) {
        Write-Host "Using 'sudo docker' (user not in docker group)."
        return @{ Exe = 'sudo'; Prefix = @('docker') }
    }
    throw "Neither 'docker' nor 'sudo docker' can talk to the daemon."
}

function Invoke-Docker {
    param([Parameter(Mandatory)][string[]]$Args)
    $d = Resolve-DockerCommand
    $all = @($d.Prefix) + $Args
    Write-Host "-> $($d.Exe) $($all -join ' ')"
    & $d.Exe @all
    if ($LASTEXITCODE -ne 0) {
        throw "Docker command failed ($LASTEXITCODE): $($d.Exe) $($all -join ' ')"
    }
}

function Get-RunningContainer([string]$Name) {
    $d = Resolve-DockerCommand
    $all = @($d.Prefix) + @('ps', '--filter', "name=^/$Name$", '--format', '{{.Names}}')
    $out = & $d.Exe @all 2>$null
    if ($LASTEXITCODE -ne 0) { return $null }
    $line = ($out | Select-Object -First 1)
    if ([string]::IsNullOrWhiteSpace($line)) { return $null }
    return $line.Trim()
}

function Get-SaPassword {
    $pwd = $env:MSSQL_SA_PASSWORD
    if ([string]::IsNullOrWhiteSpace($pwd)) {
        $pwd = $env:CONTENT_STUDIO_SQL_SA_PASSWORD
    }
    if ([string]::IsNullOrWhiteSpace($pwd)) {
        throw "Set MSSQL_SA_PASSWORD or CONTENT_STUDIO_SQL_SA_PASSWORD in the environment (do not commit)."
    }
    return $pwd
}

function Set-ConnectionEnv([string]$Password, [int]$Port) {
    $catalog = if ($env:CONTENT_STUDIO_SQL_CATALOG) { $env:CONTENT_STUDIO_SQL_CATALOG } else { 'master' }
    $template = if ($env:CONTENT_STUDIO_SQLSERVER_CONNECTION_TEMPLATE) {
        $env:CONTENT_STUDIO_SQLSERVER_CONNECTION_TEMPLATE
    } else {
        "Server=127.0.0.1,$Port;User Id=sa;Password={PASSWORD};TrustServerCertificate=True;Encrypt=False;Initial Catalog=$catalog"
    }
    $conn = $template.Replace('{PASSWORD}', $Password)
    $env:CONTENT_STUDIO_SQLSERVER_CONNECTION = $conn
    Write-Host "CONTENT_STUDIO_SQLSERVER_CONNECTION set for this process (password redacted)."
}

if ($Cleanup) {
    foreach ($name in $reuseNames) {
        $running = Get-RunningContainer $name
        if ($running) {
            Write-Host "Stopping/removing $name"
            Invoke-Docker @('rm', '-f', $name)
        }
    }
    Write-Host "Cleanup complete."
    return
}

$password = Get-SaPassword
$env:MSSQL_SA_PASSWORD = $password
$env:CONTENT_STUDIO_SQL_HOST_PORT = "$HostPort"

$existing = $null
if ($ReuseEnvironment) {
    foreach ($name in $reuseNames) {
        $hit = Get-RunningContainer $name
        if ($hit) {
            $existing = $hit
            Write-Host "Reusing running container: $existing"
            break
        }
    }
}

if (-not $existing) {
    if (-not (Test-Path -LiteralPath $composeFile)) {
        throw "Compose file missing: $composeFile"
    }
    $d = Resolve-DockerCommand
    $composeArgs = @($d.Prefix) + @(
        'compose', '-f', $composeFile,
        'up', '-d', '--wait'
    )
    Write-Host "-> $($d.Exe) $($composeArgs -join ' ')"
    & $d.Exe @composeArgs
    if ($LASTEXITCODE -ne 0) {
        # --wait may be unavailable on older compose; fall back to up -d + sleep probe
        Write-Host "Compose --wait failed; falling back to up -d"
        $composeArgs = @($d.Prefix) + @('compose', '-f', $composeFile, 'up', '-d')
        & $d.Exe @composeArgs
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to start SQL container via compose."
        }
        Start-Sleep -Seconds 25
    }
    $existing = $ContainerName
}

Set-ConnectionEnv -Password $password -Port $HostPort
Write-Host "SQL Server ready on 127.0.0.1:$HostPort (container=$existing)."
