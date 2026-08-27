[CmdletBinding()]
param(
    [Parameter()]
    [string]$NupkgPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
if (-not $NupkgPath) {
    $output = Join-Path $repo 'artifacts/packages/Collaboration'
    $nupkg = Get-ChildItem $output -Filter 'UMBFY.Umbraco.Collaboration*.nupkg' -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if (-not $nupkg) {
        throw "No Collaboration nupkg found in $output. Pack first."
    }
    $NupkgPath = $nupkg.FullName
}

if (-not (Test-Path $NupkgPath)) {
    throw "Nupkg not found: $NupkgPath"
}

$extract = Join-Path ([System.IO.Path]::GetTempPath()) ('umbfy-col13-content-' + [Guid]::NewGuid().ToString('n'))
New-Item -ItemType Directory -Path $extract | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::ExtractToDirectory($NupkgPath, $extract)

try {
    $failures = [System.Collections.Generic.List[string]]::new()
    $entries = @(Get-ChildItem -Path $extract -Recurse -File | ForEach-Object {
            $_.FullName.Substring($extract.Length).TrimStart('\', '/').Replace('\', '/')
        })

    $requiredPatterns = @(
        '^lib/net10\.0/UMBFY\.Umbraco\.Collaboration\.dll$',
        '^staticwebassets/App_Plugins/UMBFY\.Collaboration/umbraco-package\.json$',
        '^staticwebassets/App_Plugins/UMBFY\.Collaboration/umbfy-collaboration\.js$',
        '^README\.md$',
        '^icon\.png$',
        '^UMBFY\.Umbraco\.Collaboration\.nuspec$'
    )
    foreach ($pattern in $requiredPatterns) {
        if (-not ($entries | Where-Object { $_ -match $pattern })) {
            $failures.Add("Missing required package entry matching /$pattern/")
        }
    }

    $forbiddenPatterns = @(
        '(^|/)bin/',
        '(^|/)obj/',
        '(^|/)tests?/',
        '(^|/)node_modules/',
        '\.env($|\.)',
        '(^|/)(\.git|/)',
        'appsettings\..*\.json$',
        'docker-compose',
        '\.github/',
        'Pack-Extension\.ps1',
        'Validate-.*\.ps1',
        'screenshot',
        'credentials',
        'secret',
        '\.pdb$',
        '\.cs$',
        '\.ts$',
        '\.tsx$',
        'vite\.config',
        'package-lock\.json',
        'Client/',
        'ConnectionStrings',
        'redis.*password',
        '/Users/',
        'C:/Users/',
        'D:/'
    )
    foreach ($entry in $entries) {
        foreach ($pattern in $forbiddenPatterns) {
            if ($entry -match $pattern) {
                $failures.Add("Forbidden package entry: $entry (matched /$pattern/)")
            }
        }
    }

    # Source maps are not intentional for Marketplace distribution.
    $maps = @($entries | Where-Object { $_ -like '*.js.map' -or $_ -like '*.css.map' })
    foreach ($map in $maps) {
        $failures.Add("Source map must not ship in production package: $map")
    }

    $nuspec = Get-ChildItem $extract -Filter '*.nuspec' | Select-Object -First 1
    if ($nuspec) {
        [xml]$spec = Get-Content $nuspec.FullName
        $meta = $spec.package.metadata
        if ($meta.id -ne 'UMBFY.Umbraco.Collaboration') { $failures.Add("PackageId is '$($meta.id)'") }
        if ($meta.authors -notmatch 'UMBFY') { $failures.Add('Authors must include UMBFY') }
        if ($meta.title -notmatch 'UMBFY Collaboration') { $failures.Add("Title is '$($meta.title)'") }
        if (-not $meta.icon) { $failures.Add('PackageIcon missing') }
        if (-not $meta.readme) { $failures.Add('PackageReadmeFile missing') }
        if (-not $meta.license -and -not $meta.licenseUrl) { $failures.Add('License missing') }
        if (-not $meta.repository -or -not $meta.repository.url) { $failures.Add('RepositoryUrl missing') }
        if ($meta.repository -and $meta.repository.type -ne 'git') { $failures.Add("RepositoryType is '$($meta.repository.type)'") }
        if (-not $meta.projectUrl) { $failures.Add('PackageProjectUrl missing') }
        if ($meta.tags -notmatch 'umbraco-marketplace') { $failures.Add('PackageTags missing umbraco-marketplace') }
        if ([string]::IsNullOrWhiteSpace($meta.copyright) -or $meta.copyright -notmatch 'UMBFY') { $failures.Add('Copyright missing UMBFY') }
        if ([string]::IsNullOrWhiteSpace($meta.description)) { $failures.Add('Description missing') }

        $text = Get-Content $nuspec.FullName -Raw
        foreach ($needle in @('password=', 'redis://:', 'API_KEY', 'BEGIN PRIVATE', '/Users/', 'C:\\Users\\')) {
            if ($text -match [regex]::Escape($needle)) {
                $failures.Add("Nuspec contains sensitive/local marker: $needle")
            }
        }
    }
    else {
        $failures.Add('Missing .nuspec')
    }

    # Scan packed text for secrets / local paths.
    $textFiles = Get-ChildItem $extract -Recurse -File | Where-Object {
        $_.Extension -in @('.json', '.md', '.js', '.css', '.xml', '.nuspec', '.txt', '.props', '.targets')
    }
    foreach ($file in $textFiles) {
        $raw = Get-Content $file.FullName -Raw -ErrorAction SilentlyContinue
        if ([string]::IsNullOrEmpty($raw)) { continue }
        foreach ($needle in @(
                'password\s*=\s*\S+',
                'redis://[^:]+:[^@]+@',
                'API_KEY\s*=\s*\S+',
                'BEGIN OPENSSH PRIVATE KEY',
                '/Users/[A-Za-z0-9._-]+/',
                'C:\\Users\\',
                'ConnectionString["'']?\s*[:=]\s*["''][^"'']*(password|pwd)=')
        ) {
            if ($raw -match $needle) {
                $rel = $file.FullName.Substring($extract.Length).TrimStart('\', '/')
                $failures.Add("Sensitive content in $rel (/$needle/)")
            }
        }
    }

    $packageJson = Get-ChildItem $extract -Filter 'umbraco-package.json' -Recurse | Select-Object -First 1
    if ($packageJson) {
        $json = Get-Content $packageJson.FullName -Raw | ConvertFrom-Json
        if ($json.id -ne 'UMBFY.Umbraco.Collaboration') { $failures.Add('umbraco-package.json id mismatch') }
        $jsEntries = @($json.extensions | ForEach-Object { $_.js } | Where-Object { $_ })
        if ($jsEntries.Count -eq 0) { $failures.Add('umbraco-package.json has no js entries') }
        foreach ($js in $jsEntries) {
            if ($js -notmatch '^/App_Plugins/UMBFY\.Collaboration/') {
                $failures.Add("js entry not under App_Plugins: $js")
            }
        }
        if (($jsEntries | Select-Object -Unique).Count -ne $jsEntries.Count) {
            # Duplicate paths OK for bundle+entrypoint pointing at same file; reject duplicate aliases.
        }
        $aliases = @($json.extensions | ForEach-Object { $_.alias })
        if (($aliases | Select-Object -Unique).Count -ne $aliases.Count) {
            $failures.Add('Duplicate extension aliases in umbraco-package.json')
        }
    }

    if ($failures.Count -gt 0) {
        $failures | ForEach-Object { Write-Host "FAIL: $_" }
        throw "COL-13 package content validation failed ($($failures.Count) issues): $NupkgPath"
    }

    Write-Host "COL-13 PACKAGE CONTENT: PASS ($($entries.Count) files) — $NupkgPath"
}
finally {
    Remove-Item $extract -Recurse -Force -ErrorAction SilentlyContinue
}
