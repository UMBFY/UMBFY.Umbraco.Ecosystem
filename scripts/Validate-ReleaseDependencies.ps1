[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$NupkgPath,

    [Parameter()]
    [string[]]$Sources = @('https://api.nuget.org/v3/index.json'),

    [Parameter()]
    [string[]]$RequiredPackageIds = @('UMBFY.Umbraco.Shared', 'UMBFY.Umbraco.Hub'),

    [Parameter()]
    [string[]]$ForbiddenPackageIds = @()
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

# Every extension depends on Shared and Hub; Hub depends on Shared only; Shared depends on neither.
$expectedRanges = @{
    'UMBFY.Umbraco.Shared' = $UmbfySharedDependencyRange
    'UMBFY.Umbraco.Hub'    = $UmbfyHubDependencyRange
}

if (-not (Test-Path -LiteralPath $NupkgPath)) {
    throw "Package not found: $NupkgPath"
}

$extract = Join-Path ([System.IO.Path]::GetTempPath()) ("umbfy-dep-check-" + [Guid]::NewGuid().ToString('n'))
New-Item -ItemType Directory -Path $extract | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $NupkgPath).Path, $extract)

try {
    $nuspec = Get-ChildItem $extract -Filter '*.nuspec' | Select-Object -First 1
    if (-not $nuspec) { throw "Missing .nuspec in $NupkgPath" }

    [xml]$spec = Get-Content $nuspec.FullName
    $packageId = $spec.package.metadata.id
    $dependencies = @($spec.package.metadata.dependencies.group.dependency)

    $failures = [System.Collections.Generic.List[string]]::new()

    foreach ($forbidden in $ForbiddenPackageIds) {
        if ($packageId -eq $forbidden) { continue }
        $hit = $dependencies | Where-Object { $_.id -eq $forbidden } | Select-Object -First 1
        if ($hit) {
            $failures.Add("Forbidden dependency '$forbidden' version '$($hit.version)'.")
        }
    }

    # ADR-0019 D1: a free standalone package carries no UMBFY dependency at all, so there is nothing to resolve
    # on nuget.org. Assert the absence instead, and do not demand Shared or Hub of it.
    $isStandalone = Test-IsStandalonePackageId $packageId
    if ($isStandalone) {
        foreach ($dependency in @($dependencies | Where-Object { $_.id -like 'UMBFY.*' })) {
            $failures.Add("Standalone package $packageId must not depend on $($dependency.id) (found version '$($dependency.version)')")
        }
    }

    foreach ($required in $RequiredPackageIds) {
        if ($isStandalone) { break }
        if ($packageId -eq $required) { continue }
        $hit = $dependencies | Where-Object { $_.id -eq $required } | Select-Object -First 1
        # Shared needs nothing; Hub needs Shared only.
        if ($packageId -eq 'UMBFY.Umbraco.Shared') { continue }
        if ($packageId -eq 'UMBFY.Umbraco.Hub' -and $required -eq 'UMBFY.Umbraco.Hub') { continue }
        if (-not $hit) {
            if ($packageId -like 'UMBFY.Umbraco.*') {
                $failures.Add("Required dependency '$required' missing from $packageId")
            }
            continue
        }

        $expected = $expectedRanges[$required]
        if ($expected -and $hit.version -ne $expected) {
            $failures.Add("$required version is '$($hit.version)', expected $expected")
        }

        $resolved = $false
        foreach ($source in $Sources) {
            Write-Host "Checking $required@$($hit.version) on $source"
            $args = @('package', 'search', $required, '--source', $source, '--take', '5', '--format', 'json')
            $json = & dotnet @args 2>$null
            if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($json)) {
                continue
            }
            if ($json -match [regex]::Escape($required)) {
                # Exact existence check via flat container when nuget.org.
                if ($source -match 'nuget\.org') {
                    $idLower = $required.ToLowerInvariant()
                    $indexUrl = "https://api.nuget.org/v3-flatcontainer/$idLower/index.json"
                    try {
                        $versions = Invoke-RestMethod -Uri $indexUrl -Method Get
                        if (@($versions.versions).Count -gt 0) {
                            $resolved = $true
                            Write-Host "FOUND on nuget.org: $required versions=$($versions.versions -join ',')"
                        }
                    }
                    catch {
                        Write-Host "NOT FOUND on nuget.org: $required"
                    }
                }
                else {
                    $resolved = $true
                }
            }
            if ($resolved) { break }
        }

        if (-not $resolved) {
            $failures.Add("Required dependency '$required' is not available on configured sources: $($Sources -join ', ')")
        }
    }

    if ($failures.Count -gt 0) {
        $failures | ForEach-Object { Write-Host "FAIL: $_" }
        throw "Release dependency validation failed for $packageId ($($failures.Count) issues)."
    }

    Write-Host "RELEASE-DEPS OK: $packageId"
}
finally {
    Remove-Item $extract -Recurse -Force
}
