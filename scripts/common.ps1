$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Get-RepoRoot {
    return (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
}

function Test-IsSharedPackage {
    param([Parameter(Mandatory)][string]$Name)
    return $Name -eq 'Shared'
}

function Get-ExtensionRoot {
    param([Parameter(Mandatory)][string]$Name)
    if (Test-IsSharedPackage $Name) {
        $root = Join-Path (Get-RepoRoot) 'src/Shared'
        if (-not (Test-Path $root)) {
            throw "Shared package root was not found at $root"
        }
        return $root
    }

    $root = Join-Path (Get-RepoRoot) "src/Extensions/$Name"
    if (-not (Test-Path $root)) {
        throw "Extension '$Name' was not found at $root"
    }
    return $root
}

function Get-ExtensionProject {
    param([Parameter(Mandatory)][string]$Name)
    $projects = @(Get-ChildItem -Path (Get-ExtensionRoot $Name) -Recurse -Filter "UMBFY.Umbraco.$Name.csproj" |
        Where-Object { $_.FullName -notmatch '[\\/]tests[\\/]' })
    if ($projects.Count -ne 1) {
        throw "Expected one packable project for '$Name', found $($projects.Count)."
    }
    return $projects[0]
}

function Get-ExtensionClient {
    param([Parameter(Mandatory)][string]$Name)
    if (Test-IsSharedPackage $Name) {
        throw "Shared package has no Client workspace."
    }
    $client = Join-Path (Get-ExtensionProject $Name).DirectoryName 'Client'
    if (-not (Test-Path (Join-Path $client 'package.json'))) {
        throw "Client package.json was not found for '$Name'."
    }
    return $client
}

function Invoke-Native {
    param(
        [Parameter(Mandatory)][string]$FilePath,
        [Parameter(Mandatory)][string[]]$ArgumentList,
        [string]$WorkingDirectory
    )

    Write-Host "-> $FilePath $($ArgumentList -join ' ')"
    if ($WorkingDirectory) {
        Push-Location $WorkingDirectory
    }
    try {
        & $FilePath @ArgumentList
        if ($LASTEXITCODE -ne 0) {
            throw "Command failed ($LASTEXITCODE): $FilePath $($ArgumentList -join ' ')"
        }
    }
    finally {
        if ($WorkingDirectory) {
            Pop-Location
        }
    }
}
