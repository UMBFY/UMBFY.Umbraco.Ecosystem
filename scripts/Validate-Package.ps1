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
$isLibrary = Test-IsLibraryPackage $Name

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
        # Packages link to www.umbfy.com only and carry no repository link (docs/publishing/LICENCE-DECISION.md).
        if (-not ($meta.PSObject.Properties.Name -contains 'projectUrl') -or $meta.projectUrl -notmatch '^https://www\.umbfy\.com/?$') {
            $failures.Add('Project URL must be https://www.umbfy.com')
        }
        if ($meta.PSObject.Properties.Name -contains 'repository') { $failures.Add('Repository element must not be published') }
        if ((Get-Content $nuspec.FullName -Raw) -match 'github\.com') { $failures.Add('The .nuspec must not link to GitHub') }
        if (-not $meta.license -and -not $meta.licenseUrl) { $failures.Add('License missing') }
        if (-not $meta.readme) { $failures.Add('README missing from package metadata') }
        if ($Name -ne 'Shared' -and -not $isLibrary -and -not $meta.icon) { $failures.Add('Package icon missing from nuspec metadata') }

        $dependencies = @($meta.dependencies.group.dependency)
        $umbracoPackages = @('Umbraco.Cms.Core', 'Umbraco.Cms.Web.Common', 'Umbraco.Cms.Infrastructure')
        if ($isLibrary) {
            # A provider needs Umbraco's core only, and the contracts need no Umbraco at all.
            $umbracoPackages = @(if ($expectedPackageId -ne $UmbfyContentStudioAiAbstractionsPackageId) { 'Umbraco.Cms.Core' })
        }
        if ($Name -ne 'Shared') {
            foreach ($packageId in $umbracoPackages) {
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
            # An extension brings the Hub and Shared with it (backoffice section, portal connection, licences, updates),
            # Content Studio and its providers the AI contracts, and nothing brings a UMBFY package that is not listed.
            $required = Get-UmbfyRequiredDependency $Name
            foreach ($id in $required.Keys) {
                $dependency = $dependencies | Where-Object { $_.id -eq $id } | Select-Object -First 1
                if (-not $dependency) {
                    $failures.Add("$id dependency missing from nuspec")
                }
                elseif ($dependency.version -ne $required[$id]) {
                    $failures.Add("$id version is '$($dependency.version)', expected $($required[$id])")
                }
            }
            foreach ($dependency in $dependencies | Where-Object { $_.id -like 'UMBFY.*' -and -not $required.Contains($_.id) }) {
                $failures.Add("Unexpected UMBFY dependency $($dependency.id) '$($dependency.version)'")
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

    if ($isLibrary) {
        if (-not (Get-ChildItem $extract -Filter "$expectedPackageId.dll" -Recurse | Select-Object -First 1)) {
            $failures.Add("$expectedPackageId.dll missing from nupkg")
        }
    }
    elseif ($Name -ne 'Shared') {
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

    if ($Name -in @('Collaboration', 'StarterKit')) {
        $maps = @(Get-ChildItem $extract -Recurse -Filter '*.map' -ErrorAction SilentlyContinue)
        if ($maps.Count -gt 0) {
            $failures.Add("$Name package must not include source maps ($($maps.Count) found)")
        }
    }

    if ($Name -eq 'Collaboration') {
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

    if ($Name -eq 'ContentStudio' -or $isLibrary) {
        foreach ($bad in Get-ChildItem $extract -Recurse -File | Where-Object {
                $_.Name -match '\.(cs|ts|map|pdb|pem|pfx|p12)$|^\.env|^appsettings' -or
                $_.FullName.Substring($extract.Length) -match '[\\/](bin|obj|tests?|node_modules)[\\/]' }) {
            $failures.Add("Forbidden entry: $($bad.FullName.Substring($extract.Length))")
        }
        $dlls = @(Get-ChildItem $extract -Recurse -Filter '*.dll')
        if ($dlls.Count -ne 1) { $failures.Add("Expected one assembly, found: $(($dlls | ForEach-Object Name) -join ', ')") }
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
