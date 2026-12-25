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

# A package id existing on a feed says nothing about whether the version this package needs is there.
# Parse the declared NuGet range and ask whether any published stable version actually falls inside it,
# so a dependency published only below the floor fails the gate instead of reporting FOUND.
function Get-UmbfyStableVersion {
    param([string]$Version)
    if ([string]::IsNullOrWhiteSpace($Version)) { return $null }
    $core = ($Version -split '[-+]', 2)[0]
    $parts = @($core -split '\.') | Where-Object { $_ -match '^\d+$' }
    if ($parts.Count -eq 0) { return $null }
    while ($parts.Count -lt 3) { $parts += '0' }
    try { return [version](($parts | Select-Object -First 4) -join '.') } catch { return $null }
}

function Test-UmbfyVersionSatisfiesRange {
    param([string]$Version, [string]$Range)
    $candidate = Get-UmbfyStableVersion $Version
    if (-not $candidate) { return $false }
    # Prerelease versions never satisfy a stable range unless the range itself names one.
    if (($Version -match '-') -and ($Range -notmatch '-')) { return $false }
    if ([string]::IsNullOrWhiteSpace($Range)) { return $true }
    $text = $Range.Trim()
    if ($text -notmatch '^[\[\(]') {
        $floor = Get-UmbfyStableVersion $text
        return ($null -ne $floor) -and ($candidate -ge $floor)
    }
    $minInclusive = $text.StartsWith('[')
    $maxInclusive = $text.EndsWith(']')
    $inner = $text.Substring(1, $text.Length - 2)
    $bounds = $inner -split ',', 2
    $min = Get-UmbfyStableVersion $bounds[0]
    $max = if ($bounds.Count -gt 1) { Get-UmbfyStableVersion $bounds[1] } else { $min }
    if ($bounds.Count -eq 1) { $maxInclusive = $true }
    if ($min) {
        if ($minInclusive) { if ($candidate -lt $min) { return $false } }
        elseif ($candidate -le $min) { return $false }
    }
    if ($max) {
        if ($maxInclusive) { if ($candidate -gt $max) { return $false } }
        elseif ($candidate -ge $max) { return $false }
    }
    return $true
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
        if ($required -eq 'UMBFY.Umbraco.Shared' -and $packageId.StartsWith('UMBFY.Umbraco.', [System.StringComparison]::Ordinal)) {
            $expected = Get-UmbfySharedDependencyRange $packageId.Substring('UMBFY.Umbraco.'.Length)
        }
        if ($required -eq 'UMBFY.Umbraco.Hub' -and $packageId.StartsWith('UMBFY.Umbraco.', [System.StringComparison]::Ordinal)) {
            $expected = Get-UmbfyHubDependencyRange $packageId.Substring('UMBFY.Umbraco.'.Length)
        }
        if ($expected -and $hit.version -ne $expected) {
            $failures.Add("$required version is '$($hit.version)', expected $expected")
        }

        $resolved = $false
        $outOfRange = $false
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
                        $published = @($versions.versions)
                        if ($published.Count -gt 0) {
                            $usable = @($published | Where-Object { Test-UmbfyVersionSatisfiesRange $_ $hit.version })
                            if ($usable.Count -gt 0) {
                                $resolved = $true
                                Write-Host "FOUND on nuget.org: $required versions=$($published -join ',') (satisfying $($hit.version): $($usable -join ','))"
                            }
                            else {
                                Write-Host "OUT OF RANGE on nuget.org: $required published=$($published -join ',') but none satisfies $($hit.version)"
                                $outOfRange = $true
                            }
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
            if ($outOfRange) {
                $failures.Add("Required dependency '$required' is published, but no available version satisfies the declared range $($hit.version) on: $($Sources -join ', ')")
            }
            else {
                $failures.Add("Required dependency '$required' is not available on configured sources: $($Sources -join ', ')")
            }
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
