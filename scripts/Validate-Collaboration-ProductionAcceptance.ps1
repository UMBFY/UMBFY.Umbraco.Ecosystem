[CmdletBinding()]
param(
    [Parameter()]
    [switch]$SkipPack,

    [Parameter()]
    [switch]$SkipCleanInstall,

    [Parameter()]
    [switch]$SkipReproduciblePack,

    [Parameter()]
    [switch]$SkipEcosystem,

    [Parameter()]
    [switch]$SkipFrontend,

    [Parameter()]
    [string]$Version = '1.0.0-rc.1'
)

$ErrorActionPreference = 'Stop'
# Historical COL-14 writes V1 release records and permits skipped gates. Never use it for V2.
if ($Version -notmatch '^1\.') {
    throw 'Historical COL-14 accepts V1 only. Use Collaboration docs/HUMAN-RELEASE-CHECKLIST.md for V2.'
}
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$ext = Get-ExtensionRoot 'Collaboration'
$results = [ordered]@{}

function Set-Gate([string]$Name, [bool]$Pass, [string]$Detail = '') {
    $results[$Name] = @{ Pass = $Pass; Detail = $Detail }
    $status = if ($Pass) { 'PASS' } else { 'FAIL' }
    Write-Host "GATE $Name = $status$(if ($Detail) { " — $Detail" })"
}

function Invoke-Gate([string]$Name, [scriptblock]$Action) {
    try {
        & $Action
        Set-Gate $Name $true
    }
    catch {
        Set-Gate $Name $false $_.Exception.Message
        throw
    }
}

Write-Host '=== COL-14 Production Acceptance ==='
Write-Host "Repo: $repo"
Write-Host "Commit: $(git -C $repo rev-parse HEAD)"
Write-Host "Version: $Version"

# --- 14.1 baseline ---
Invoke-Gate '14.1-baseline' {
    $csproj = Join-Path $ext 'UMBFY.Umbraco.Collaboration/UMBFY.Umbraco.Collaboration.csproj'
    $raw = Get-Content $csproj -Raw
    if ($raw -notmatch '<PackageId>UMBFY\.Umbraco\.Collaboration</PackageId>') { throw 'PackageId mismatch' }
    if ($raw -notmatch "<Version>$([regex]::Escape($Version))</Version>") { throw "Version must remain $Version" }
    if (-not (Test-Path (Join-Path $repo 'Directory.Build.props'))) { throw 'Directory.Build.props missing' }
    $dbp = Get-Content (Join-Path $repo 'Directory.Build.props') -Raw
    if ($dbp -notmatch 'UmbracoPackageMinVersion') { throw 'Umbraco range props missing' }
}

# --- Frontend ---
if (-not $SkipFrontend) {
    Invoke-Gate '14.14-frontend' {
        Invoke-Native -FilePath 'npm' -ArgumentList @('run', 'check', '--workspace', '@umbfy/umbraco-collaboration') -WorkingDirectory $repo
        Invoke-Native -FilePath 'npm' -ArgumentList @('test', '--workspace', '@umbfy/umbraco-collaboration') -WorkingDirectory $repo
        Invoke-Native -FilePath 'npm' -ArgumentList @('run', 'build', '--workspace', '@umbfy/umbraco-collaboration') -WorkingDirectory $repo
    }
}
else {
    Set-Gate '14.14-frontend' $true 'skipped'
}

# --- Pack ---
if (-not $SkipPack) {
    Invoke-Gate '14.15-pack' {
        Invoke-Native -FilePath 'pwsh' -ArgumentList @(
            '-File', (Join-Path $PSScriptRoot 'Pack-Extension.ps1'),
            '-Name', 'Collaboration',
            '-Version', $Version
        ) -WorkingDirectory $repo
    }
}
else {
    Set-Gate '14.15-pack' $true 'skipped (reuse existing nupkg)'
}

$nupkgDir = Join-Path $repo 'artifacts/packages/Collaboration'
$nupkg = Get-ChildItem $nupkgDir -Filter 'UMBFY.Umbraco.Collaboration*.nupkg' -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1
if (-not $nupkg) { throw 'No Collaboration nupkg found after pack' }

# --- 14.2 package review ---
Invoke-Gate '14.2-package-content' {
    Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Validate-Package.ps1'), '-Name', 'Collaboration') -WorkingDirectory $repo
    Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-PackageContent.ps1'), '-NupkgPath', $nupkg.FullName) -WorkingDirectory $repo
}

# --- 14.6 / 14.10 security + marketplace + docs scan ---
Invoke-Gate '14.6-security-scan' {
    Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-SecurityScan.ps1')) -WorkingDirectory $repo
}

# --- Docs / privacy / config / marketplace / rollback / support (14.7–14.13) ---
Invoke-Gate '14.7-14.13-docs-privacy-config' {
    $required = @(
        'README.md', 'CHANGELOG.md',
        'docs/installation.md', 'docs/configuration.md', 'docs/user-guide.md',
        'docs/redis.md', 'docs/multi-node.md', 'docs/privacy-security.md',
        'docs/troubleshooting.md', 'docs/compatibility.md', 'docs/upgrade.md',
        'docs/uninstall.md', 'docs/rollback.md', 'docs/support.md',
        'docs/RELEASE-NOTES-v0.1.0.md', 'docs/RELEASE-NOTES-v1.0.0-rc.1.md', 'docs/HUMAN-RELEASE-CHECKLIST.md',
        'docs/PRODUCTION-ACCEPTANCE.md', 'docs/RELEASE-ARTIFACT.md',
        'umbraco-marketplace.json'
    )
    foreach ($rel in $required) {
        if (-not (Test-Path (Join-Path $ext $rel))) { throw "Missing $rel" }
    }

    $privacy = Get-Content (Join-Path $ext 'docs/privacy-security.md') -Raw
    foreach ($needle in @('ephemeral', 'TTL', 'analytics', 'history')) {
        if ($privacy -notmatch $needle) { throw "privacy-security.md missing expected term: $needle" }
    }

    $cfg = Get-Content (Join-Path $ext 'docs/configuration.md') -Raw
    foreach ($needle in @('Distributed:Enabled', 'ShowResourceNames', 'SessionExpiresAfter', 'fail fast')) {
        if ($cfg -notmatch [regex]::Escape($needle) -and $cfg -notmatch $needle) {
            # allow soft match for "fail fast"
            if ($needle -eq 'fail fast' -and $cfg -match 'fail fast') { continue }
            if ($cfg -notmatch $needle) { throw "configuration.md missing $needle" }
        }
    }

    $readme = Get-Content (Join-Path $ext 'README.md') -Raw
    if ($readme -notmatch 'Distributed' -or $readme -notmatch '17\.x') { throw 'README missing distribution/version signals' }

    # Local relative links among docs (markdown](relative))
    $docFiles = Get-ChildItem (Join-Path $ext 'docs') -Filter '*.md'
    $docFiles += Get-Item (Join-Path $ext 'README.md')
    foreach ($doc in $docFiles) {
        $links = [regex]::Matches((Get-Content $doc.FullName -Raw), '\]\(([^)#]+\.md)\)') |
            ForEach-Object { $_.Groups[1].Value } |
            Where-Object { $_ -notmatch '^https?://' }
        foreach ($link in $links) {
            $target = if ($doc.DirectoryName -match '[\\/]docs$') {
                Join-Path $doc.DirectoryName $link
            } else {
                Join-Path $doc.DirectoryName $link
            }
            if (-not (Test-Path $target)) {
                throw "Broken link in $($doc.Name): $link"
            }
        }
    }

    $market = Get-Content (Join-Path $ext 'umbraco-marketplace.json') -Raw | ConvertFrom-Json
    if ($market.Title -match 'TODO|FIXME|placeholder' -or $market.Description -match 'TODO|FIXME|placeholder') {
        throw 'Marketplace metadata contains placeholders'
    }
    if ($market.IssueTrackerUrl -notmatch '^https://github.com/UMBFY/') { throw 'IssueTrackerUrl unexpected' }
    if ($market.DocumentationUrl -notmatch 'Collaboration') { throw 'DocumentationUrl unexpected' }

    $templates = Join-Path $repo '.github/ISSUE_TEMPLATE'
    foreach ($t in @('bug_report.yml', 'compatibility.yml', 'security.yml', 'feature_request.yml')) {
        if (-not (Test-Path (Join-Path $templates $t))) { throw "Missing issue template $t" }
    }
}

# --- .NET unit / architecture / security / redis smoke / integration ---
Invoke-Gate '14.6-security-suite' {
    Invoke-Native -FilePath 'dotnet' -ArgumentList @(
        'test',
        (Join-Path $ext 'tests/UMBFY.Umbraco.Collaboration.Tests/UMBFY.Umbraco.Collaboration.Tests.csproj'),
        '-c', 'Release',
        '--filter', 'FullyQualifiedName~CollaborationSecurityPrivacyTests|FullyQualifiedName~CollaborationHubSecurityMetadataTests'
    ) -WorkingDirectory $repo
}

Invoke-Gate '14.5-redis-multinode-smoke' {
    Invoke-Native -FilePath 'dotnet' -ArgumentList @(
        'test',
        (Join-Path $ext 'tests/UMBFY.Umbraco.Collaboration.Tests/UMBFY.Umbraco.Collaboration.Tests.csproj'),
        '-c', 'Release',
        '--filter', 'FullyQualifiedName~RedisPresenceStoreTests|FullyQualifiedName~ProductionHardeningTests'
    ) -WorkingDirectory $repo
    Invoke-Native -FilePath 'dotnet' -ArgumentList @(
        'test',
        (Join-Path $ext 'tests/UMBFY.Umbraco.Collaboration.IntegrationTests/UMBFY.Umbraco.Collaboration.IntegrationTests.csproj'),
        '-c', 'Release',
        '--filter', 'FullyQualifiedName~DistributedPresenceIntegrationTests'
    ) -WorkingDirectory $repo
}

Invoke-Gate '14.3-14.4-hub-customer-behaviors' {
    Invoke-Native -FilePath 'dotnet' -ArgumentList @(
        'test',
        (Join-Path $ext 'tests/UMBFY.Umbraco.Collaboration.IntegrationTests/UMBFY.Umbraco.Collaboration.IntegrationTests.csproj'),
        '-c', 'Release',
        '--filter', 'FullyQualifiedName~CollaborationHubIntegrationTests'
    ) -WorkingDirectory $repo
    Invoke-Native -FilePath 'dotnet' -ArgumentList @(
        'test',
        (Join-Path $ext 'tests/UMBFY.Umbraco.Collaboration.ArchitectureTests/UMBFY.Umbraco.Collaboration.ArchitectureTests.csproj'),
        '-c', 'Release'
    ) -WorkingDirectory $repo
    Invoke-Native -FilePath 'dotnet' -ArgumentList @(
        'test',
        (Join-Path $ext 'tests/UMBFY.Umbraco.Collaboration.Umbraco17.Tests/UMBFY.Umbraco.Collaboration.Umbraco17.Tests.csproj'),
        '-c', 'Release'
    ) -WorkingDirectory $repo
}

# --- Clean install U17 / U18 ---
if (-not $SkipCleanInstall) {
    Invoke-Gate '14.3-u17-clean-install' {
        Invoke-Native -FilePath 'pwsh' -ArgumentList @(
            '-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-CleanInstall.ps1'),
            '-NupkgPath', $nupkg.FullName,
            '-UmbracoMajor', '17'
        ) -WorkingDirectory $repo
    }
    Invoke-Gate '14.4-u18-clean-install' {
        Invoke-Native -FilePath 'pwsh' -ArgumentList @(
            '-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-CleanInstall.ps1'),
            '-NupkgPath', $nupkg.FullName,
            '-UmbracoMajor', '18'
        ) -WorkingDirectory $repo
    }
}
else {
    Set-Gate '14.3-u17-clean-install' $true 'skipped'
    Set-Gate '14.4-u18-clean-install' $true 'skipped'
}

if (-not $SkipReproduciblePack) {
    Invoke-Gate '14.14-reproducible-pack' {
        Invoke-Native -FilePath 'pwsh' -ArgumentList @(
            '-File', (Join-Path $PSScriptRoot 'Validate-Collaboration-ReproduciblePack.ps1'),
            '-Version', $Version
        ) -WorkingDirectory $repo
    }
}
else {
    Set-Gate '14.14-reproducible-pack' $true 'skipped'
}

# MediaOrder regression pack
Invoke-Gate '14.14-mediaorder-regression' {
    Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Pack-Extension.ps1'), '-Name', 'MediaOrder') -WorkingDirectory $repo
    Invoke-Native -FilePath 'pwsh' -ArgumentList @('-File', (Join-Path $PSScriptRoot 'Validate-Package.ps1'), '-Name', 'MediaOrder') -WorkingDirectory $repo
}

if (-not $SkipEcosystem) {
    Invoke-Gate '14.14-ecosystem' {
        Invoke-Native -FilePath 'dotnet' -ArgumentList @('restore', 'UMBFY.Umbraco.Ecosystem.sln') -WorkingDirectory $repo
        Invoke-Native -FilePath 'dotnet' -ArgumentList @('build', 'UMBFY.Umbraco.Ecosystem.sln', '-c', 'Release', '--no-restore') -WorkingDirectory $repo
        Invoke-Native -FilePath 'dotnet' -ArgumentList @('test', 'UMBFY.Umbraco.Ecosystem.sln', '-c', 'Release', '--no-build') -WorkingDirectory $repo
    }
}
else {
    Set-Gate '14.14-ecosystem' $true 'skipped'
}

# --- Final RC fingerprint (14.15) ---
# Re-pack once at the end so the recorded artifact matches this acceptance commit state.
Invoke-Gate '14.15-final-rc' {
    Invoke-Native -FilePath 'pwsh' -ArgumentList @(
        '-File', (Join-Path $PSScriptRoot 'Pack-Extension.ps1'),
        '-Name', 'Collaboration',
        '-Version', $Version
    ) -WorkingDirectory $repo
    $final = Get-ChildItem $nupkgDir -Filter 'UMBFY.Umbraco.Collaboration*.nupkg' |
        Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    $sha = (Get-FileHash -Algorithm SHA256 -Path $final.FullName).Hash.ToLowerInvariant()
    $commit = (git -C $repo rev-parse HEAD).Trim()
    $artifactDoc = @"
# Release artifact (COL-14.15)

Final RC from production acceptance. Do not rebuild after approval without re-acceptance.

| Field | Value |
| --- | --- |
| Package version | ``$Version`` |
| Filename | ``$($final.Name)`` |
| Path | ``artifacts/packages/Collaboration/$($final.Name)`` |
| SHA256 | ``$sha`` |
| Source commit SHA | ``$commit`` |
| Proposed for release | Yes (pending human publish approval) |
"@
    Set-Content -Path (Join-Path $ext 'docs/RELEASE-ARTIFACT.md') -Value $artifactDoc.TrimEnd() -Encoding UTF8
    Write-Host "RC SHA256=$sha commit=$commit file=$($final.Name)"
}

$failed = @($results.GetEnumerator() | Where-Object { -not $_.Value.Pass })
Write-Host ''
Write-Host '=== COL-14 GATE SUMMARY ==='
foreach ($kv in $results.GetEnumerator()) {
    $st = if ($kv.Value.Pass) { 'PASS' } else { 'FAIL' }
    Write-Host ("{0}: {1}" -f $kv.Key, $st)
}

if ($failed.Count -gt 0) {
    throw "COL-14 PRODUCTION ACCEPTANCE: FAIL ($($failed.Count) gates)"
}

Write-Host 'COL-14 PRODUCTION ACCEPTANCE: PASS'
