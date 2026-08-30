[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$root = Get-ExtensionRoot 'Collaboration'
$failures = [System.Collections.Generic.List[string]]::new()

$scanRoots = @(
    $root,
    (Join-Path $repo 'artifacts/packages/Collaboration')
)

$patterns = @(
    @{ Name = 'private-key'; Regex = 'BEGIN (RSA |OPENSSH )?PRIVATE KEY' },
    @{ Name = 'aws-key'; Regex = 'AKIA[0-9A-Z]{16}' },
    @{ Name = 'generic-api-key-assign'; Regex = '(?i)(api[_-]?key|secret[_-]?key)\s*=\s*[''"][^''"]{8,}' },
    @{ Name = 'redis-inline-password'; Regex = '(?i)redis://[^:\s]+:[^@\s]+@' },
    @{ Name = 'connection-string-password'; Regex = '(?i)(password|pwd)\s*=\s*[^;\s"''+]{4,}' },
    @{ Name = 'machine-path-users'; Regex = '(?i)(/Users/[A-Za-z0-9._-]+/|C:\\Users\\)' },
    @{ Name = 'debug-endpoint'; Regex = '(?i)/umbraco/collaboration.*(debug|test-only|dev-only)' }
)

$include = @('*.cs', '*.ts', '*.js', '*.json', '*.md', '*.yml', '*.yaml', '*.ps1', '*.csproj', '*.nuspec', '*.props', '*.targets', '*.xml')
$excludeDirNames = @('node_modules', 'bin', 'obj', '.git', 'wwwroot')

foreach ($scanRoot in $scanRoots) {
    if (-not (Test-Path $scanRoot)) { continue }
    $files = Get-ChildItem -Path $scanRoot -Recurse -File -Include $include | Where-Object {
        $parts = $_.FullName.Split([char[]]@('\', '/'))
        -not ($parts | Where-Object { $excludeDirNames -contains $_ })
    }

    foreach ($file in $files) {
        # Allow documented placeholders / test assertions that mention password= as negative checks.
        $rel = $file.FullName.Substring($repo.Length).TrimStart('\', '/')
        if ($rel -match 'ProductionHardeningTests\.cs$' -or $rel -match 'ChangeNotificationServiceTests\.cs$') {
            continue
        }
        if ($rel -match 'Validate-Collaboration-SecurityScan\.ps1$' -or $rel -match 'Validate-Collaboration-PackageContent\.ps1$') {
            continue
        }

        $raw = Get-Content $file.FullName -Raw -ErrorAction SilentlyContinue
        if ([string]::IsNullOrEmpty($raw)) { continue }

        foreach ($pattern in $patterns) {
            if ($raw -match $pattern.Regex) {
                # Redis docs may show ConnectionStrings key names without secrets — only fail on password-bearing forms.
                if ($pattern.Name -eq 'connection-string-password' -and $raw -notmatch '(?i)(password|pwd)\s*=\s*(?!["'']?\s*[<'']|["'']?\s*\$)') {
                    continue
                }
                $failures.Add("$($pattern.Name): $rel")
            }
        }
    }
}

# Marketplace + package metadata must not invent credentials.
$marketplace = Join-Path $root 'umbraco-marketplace.json'
if (-not (Test-Path $marketplace)) {
    $failures.Add('Missing umbraco-marketplace.json')
}
else {
    $json = Get-Content $marketplace -Raw | ConvertFrom-Json
    if ([string]::IsNullOrWhiteSpace($json.Title)) { $failures.Add('Marketplace Title missing') }
    if ([string]::IsNullOrWhiteSpace($json.Description)) { $failures.Add('Marketplace Description missing') }
    if (-not $json.Category) { $failures.Add('Marketplace Category missing') }
    if (-not $json.LicenseTypes) { $failures.Add('Marketplace LicenseTypes missing') }
    if (-not $json.IssueTrackerUrl) { $failures.Add('Marketplace IssueTrackerUrl missing') }
    if (-not $json.DocumentationUrl) { $failures.Add('Marketplace DocumentationUrl missing') }
    if ($json.AuthorDetails.Name -ne 'UMBFY') { $failures.Add('Marketplace AuthorDetails.Name must be UMBFY') }
}

$requiredDocs = @(
    'README.md',
    'CHANGELOG.md',
    'docs/installation.md',
    'docs/configuration.md',
    'docs/user-guide.md',
    'docs/redis.md',
    'docs/multi-node.md',
    'docs/privacy-security.md',
    'docs/troubleshooting.md',
    'docs/compatibility.md',
    'docs/upgrade.md',
    'docs/uninstall.md',
    'docs/rollback.md',
    'docs/support.md',
    'docs/RELEASE-NOTES-v0.1.0.md',
    'docs/RELEASE-NOTES-v1.0.0-rc.1.md',
    'docs/PRODUCTION-ACCEPTANCE.md',
    'docs/HUMAN-RELEASE-CHECKLIST.md',
    'docs/RELEASE-ARTIFACT.md'
)
foreach ($doc in $requiredDocs) {
    if (-not (Test-Path (Join-Path $root $doc))) {
        $failures.Add("Missing required doc: $doc")
    }
}

if ($failures.Count -gt 0) {
    $failures | Select-Object -Unique | ForEach-Object { Write-Host "FAIL: $_" }
    throw "COL-13 security/docs/marketplace scan failed ($($failures.Count) issues)"
}

Write-Host 'COL-13 SECURITY + MARKETPLACE + DOCS SCAN: PASS'
