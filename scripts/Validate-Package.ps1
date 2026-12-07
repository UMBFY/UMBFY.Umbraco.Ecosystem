[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Name,

    [Parameter()]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$output = Join-Path $repo "artifacts/packages/$Name"
$expectedPackageId = "UMBFY.Umbraco.$Name"

if ($Version) {
    $expectedName = "$expectedPackageId.$Version.nupkg"
    $exact = Join-Path $output $expectedName
    if (-not (Test-Path -LiteralPath $exact)) {
        throw "Exact package not found: $exact"
    }
    $nupkg = Get-Item -LiteralPath $exact
}
else {
    $candidates = @(Get-ChildItem $output -Filter "$expectedPackageId*.nupkg" -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' })

    if ($candidates.Count -eq 0) {
        throw "No package found for $Name in $output"
    }
    if ($candidates.Count -ne 1) {
        $names = ($candidates | ForEach-Object { $_.Name }) -join ', '
        throw "Expected exactly one primary nupkg for $Name when -Version is omitted, found $($candidates.Count): $names"
    }
    $nupkg = $candidates[0]
}

$extract = Join-Path ([System.IO.Path]::GetTempPath()) ("umbfy-nupkg-" + [Guid]::NewGuid().ToString('n'))
New-Item -ItemType Directory -Path $extract | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::ExtractToDirectory($nupkg.FullName, $extract)

try {
    $failures = [System.Collections.Generic.List[string]]::new()
    $nuspec = Get-ChildItem $extract -Filter '*.nuspec' | Select-Object -First 1
    if (-not $nuspec) {
        $failures.Add('Missing .nuspec')
    }
    else {
        [xml]$spec = Get-Content $nuspec.FullName
        $meta = $spec.package.metadata
        if ($meta.id -ne $expectedPackageId) { $failures.Add("Package id is '$($meta.id)'") }
        if ($Version -and $meta.version -ne $Version) {
            $failures.Add("Package version is '$($meta.version)', expected '$Version'")
        }
        if ([string]::IsNullOrWhiteSpace($meta.authors) -or $meta.authors -notmatch 'UMBFY') { $failures.Add('Authors must include UMBFY') }
        # Collaboration brand author is UMBFY only; other packages still require krishparmar + UMBFY.
        if ($Name -ne 'Collaboration' -and $meta.authors -notmatch 'krishparmar') { $failures.Add('Authors must include krishparmar') }
        if (-not $meta.repository.url) { $failures.Add('Repository URL missing') }
        if (-not $meta.license -and -not $meta.licenseUrl) { $failures.Add('License missing') }
        if (-not $meta.readme) { $failures.Add('README missing from package metadata') }
        if ($Name -ne 'Shared' -and -not $meta.icon) { $failures.Add('Package icon missing from nuspec metadata') }

        $dependencies = @($meta.dependencies.group.dependency)
        if ($Name -ne 'Shared') {
            foreach ($packageId in @('Umbraco.Cms.Core', 'Umbraco.Cms.Web.Common', 'Umbraco.Cms.Infrastructure')) {
                $dependency = $dependencies | Where-Object { $_.id -eq $packageId } | Select-Object -First 1
                if (-not $dependency) {
                    $failures.Add("$packageId dependency missing from nuspec")
                }
                elseif ($dependency.version -notmatch '\[17\.0\.0,\s*19\.0\.0\)') {
                    $failures.Add("$packageId version is '$($dependency.version)', expected [17.0.0,19.0.0)")
                }
            }
        }

        if (Test-IsStandalonePackage $Name) {
            # ADR-0019 D1: a free standalone package must pull in no UMBFY assembly at all, so that installing it
            # never brings the Hub, licensing or portal connectivity with it. Assert the absence, not the presence.
            $umbfyDependencies = @($dependencies | Where-Object { $_.id -like 'UMBFY.*' })
            foreach ($dependency in $umbfyDependencies) {
                $failures.Add("Standalone package must not depend on $($dependency.id) (found version '$($dependency.version)')")
            }
        }
        else {
            # Every other extension installs the UMBFY Hub with it (backoffice section, portal connection, licences, updates).
            if ($Name -ne 'Shared' -and $Name -ne 'Hub') {
                $hubDependency = $dependencies | Where-Object { $_.id -eq 'UMBFY.Umbraco.Hub' } | Select-Object -First 1
                if (-not $hubDependency) {
                    $failures.Add('UMBFY.Umbraco.Hub dependency missing from nuspec')
                }
                elseif ($hubDependency.version -ne $UmbfyHubDependencyRange) {
                    $failures.Add("UMBFY.Umbraco.Hub version is '$($hubDependency.version)', expected $UmbfyHubDependencyRange")
                }
            }

            if ($Name -ne 'Shared') {
                $sharedDependency = $dependencies | Where-Object { $_.id -eq 'UMBFY.Umbraco.Shared' } | Select-Object -First 1
                if (-not $sharedDependency) {
                    $failures.Add('UMBFY.Umbraco.Shared dependency missing from nuspec')
                }
                elseif ($sharedDependency.version -ne $UmbfySharedDependencyRange) {
                    $failures.Add("UMBFY.Umbraco.Shared version is '$($sharedDependency.version)', expected $UmbfySharedDependencyRange")
                }
            }
        }

        if ($Name -eq 'ContentStudio') {
            $aiAbs = $dependencies | Where-Object { $_.id -eq $UmbfyContentStudioAiAbstractionsPackageId } | Select-Object -First 1
            if (-not $aiAbs) {
                $failures.Add("$UmbfyContentStudioAiAbstractionsPackageId dependency missing from nuspec")
            }
            elseif ($aiAbs.version -ne $UmbfyContentStudioAiAbstractionsDependencyVersion) {
                $failures.Add("$UmbfyContentStudioAiAbstractionsPackageId version is '$($aiAbs.version)', expected $UmbfyContentStudioAiAbstractionsDependencyVersion")
            }
        }
    }

    if (-not (Get-ChildItem $extract -Filter 'README.md' -Recurse | Select-Object -First 1)) {
        $failures.Add('README.md not packed')
    }

    $packedLocks = @(Get-ChildItem $extract -Recurse -Filter 'packages*.lock.json' -ErrorAction SilentlyContinue)
    foreach ($lockFile in $packedLocks) {
        $failures.Add("NuGet lock file must not be packed: $($lockFile.FullName.Substring($extract.Length))")
    }

    if ($Name -ne 'Shared') {
        $packageJson = Get-ChildItem $extract -Filter 'umbraco-package.json' -Recurse | Select-Object -First 1
        if (-not $packageJson) {
            $failures.Add('umbraco-package.json missing from nupkg')
        }
        else {
            $json = Get-Content $packageJson.FullName -Raw | ConvertFrom-Json
            if ($json.id -ne $expectedPackageId) { $failures.Add('umbraco-package.json id mismatch') }
            $entry = $json.extensions[0]
            $jsPath = $entry.js
            if ([string]::IsNullOrWhiteSpace($jsPath)) { $jsPath = $entry.js }
            if ($jsPath -notmatch '/App_Plugins/') { $failures.Add('js entry is not under /App_Plugins/') }
        }

        $js = Get-ChildItem $extract -Filter '*.js' -Recurse | Where-Object { $_.Name -like 'umbfy-*.js' }
        if (-not $js) {
            $failures.Add('Compiled JS entry point missing')
        }
    }
    else {
        $sharedDll = Get-ChildItem $extract -Filter 'UMBFY.Umbraco.Shared.dll' -Recurse | Select-Object -First 1
        if (-not $sharedDll) {
            $failures.Add('UMBFY.Umbraco.Shared.dll missing from Shared nupkg')
        }
    }

    if ($Name -eq 'Collaboration') {
        $maps = @(Get-ChildItem $extract -Recurse -Filter '*.map' -ErrorAction SilentlyContinue)
        if ($maps.Count -gt 0) {
            $failures.Add("Collaboration package must not include source maps ($($maps.Count) found)")
        }
        if (-not (Get-ChildItem $extract -Filter 'icon.png' -Recurse | Select-Object -First 1)) {
            $failures.Add('Collaboration PackageIcon (icon.png) missing from nupkg')
        }
        $forbidden = @(Get-ChildItem $extract -Recurse -File | Where-Object {
                $_.FullName -match '[\\/](bin|obj|tests?|node_modules)[\\/]' -or
                $_.Name -match '\.(cs|ts|tsx|pdb)$' -or
                $_.Name -eq '.env'
            })
        foreach ($bad in $forbidden) {
            $failures.Add("Collaboration forbidden entry: $($bad.FullName.Substring($extract.Length))")
        }
    }

    if ($Name -eq 'EnvironmentManager') {
        if (-not (Get-ChildItem $extract -Filter 'icon.png' -Recurse | Select-Object -First 1)) {
            $failures.Add('EnvironmentManager PackageIcon (icon.png) missing from nupkg')
        }
        $secretHits = @(Get-ChildItem $extract -Recurse -File | Where-Object {
                $_.Name -match '(?i)(^private\.pem$|\.pfx$|\.p12$|^\.env$|^appsettings\..*secrets|connectionstrings\.json$)' -or
                $_.FullName -match '[\\/](bin|obj|node_modules)[\\/]' -or
                ($_.FullName -match '[\\/]tests?[\\/]' -and $_.FullName -notmatch 'EnvironmentManager')
            })
        foreach ($bad in $secretHits) {
            $failures.Add("EnvironmentManager forbidden secret/dev entry: $($bad.FullName.Substring($extract.Length))")
        }
        $pemFiles = @(Get-ChildItem $extract -Recurse -Filter '*.pem' -File -ErrorAction SilentlyContinue)
        foreach ($pem in $pemFiles) {
            $text = Get-Content -LiteralPath $pem.FullName -Raw -ErrorAction SilentlyContinue
            if ($text -match 'PRIVATE KEY') {
                $failures.Add("EnvironmentManager nupkg must not contain private key PEM: $($pem.FullName.Substring($extract.Length))")
            }
        }
    }

    if ($failures.Count -gt 0) {
        $failures | ForEach-Object { Write-Host "FAIL: $_" }
        throw "Package validation failed for $Name ($($failures.Count) issues). File: $($nupkg.FullName)"
    }

    Write-Host "VALID: $($nupkg.FullName)"
}
finally {
    Remove-Item $extract -Recurse -Force
}
