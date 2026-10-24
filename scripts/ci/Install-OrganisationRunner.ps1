#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$RunnerDirectory = 'C:\UMBFY\ActionsRunner',
    [ValidatePattern('^[a-zA-Z0-9-]+$')][string]$RunnerName = 'umbfy-windows-01',
    [string]$RunnerGroup = '',
    [ValidatePattern('^$|^[a-fA-F0-9]{64}$')][string]$ExpectedSha256 = ''
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
& (Join-Path $PSScriptRoot 'Test-RunnerPrerequisites.ps1') -RequireGitHubCli
$runnerRoot = [IO.Path]::GetFullPath($RunnerDirectory)
if (Test-Path $runnerRoot) {
    throw 'Runner directory already exists. Inspect/reuse the existing installation; this installer never overwrites one.'
}
& gh auth status
if ($LASTEXITCODE -ne 0) { throw 'Authenticate GitHub CLI as an authorized UMBFY organisation administrator first.' }
$releaseJson = & gh api repos/actions/runner/releases/latest
if ($LASTEXITCODE -ne 0) { throw 'Cannot retrieve official runner release.' }
$release = $releaseJson | ConvertFrom-Json
$asset = @($release.assets | Where-Object { $_.name -match '^actions-runner-win-x64-[0-9.]+\.zip$' })
if ($asset.Count -ne 1) { throw 'Expected exactly one Windows x64 runner asset.' }
$asset = $asset[0]
$digestProperty = $asset.PSObject.Properties['digest']
$digest = if ($digestProperty) { [string]$digestProperty.Value } else { '' }
if ($digest -match '^sha256:([a-fA-F0-9]{64})$') {
    $officialHash = $Matches[1]
    if ($ExpectedSha256 -and $ExpectedSha256 -ne $officialHash) { throw 'Provided hash conflicts with the official asset digest.' }
    $ExpectedSha256 = $officialHash
}
if (-not $ExpectedSha256) {
    throw 'Release asset has no SHA256 digest. Verify the official release checksum and rerun with -ExpectedSha256. No download executed.'
}
$downloadUri = [uri]$asset.browser_download_url
if ($downloadUri.Scheme -ne 'https' -or $downloadUri.Host -ne 'github.com' -or
    -not $downloadUri.AbsolutePath.StartsWith('/actions/runner/releases/download/')) {
    throw 'Unexpected runner download origin.'
}
$archive = Join-Path ([IO.Path]::GetTempPath()) ("umbfy-runner-$([guid]::NewGuid().ToString('N')).zip")
try {
    Invoke-WebRequest -Uri $downloadUri -OutFile $archive
    if ((Get-FileHash $archive -Algorithm SHA256).Hash -ne $ExpectedSha256) { throw 'Runner checksum verification failed.' }
    New-Item -ItemType Directory -Path $runnerRoot | Out-Null
    Expand-Archive -LiteralPath $archive -DestinationPath $runnerRoot
    # Keep the short-lived token in memory. Do not enable PowerShell transcription or debug tracing.
    $tokenJson = & gh api --method POST orgs/UMBFY/actions/runners/registration-token
    if ($LASTEXITCODE -ne 0) { throw 'Organisation runner registration requires additional GitHub permissions.' }
    $registration = $tokenJson | ConvertFrom-Json
    $arguments = @('--url', 'https://github.com/UMBFY', '--token', $registration.token,
        '--name', $RunnerName, '--labels', 'umbfy-ci', '--work', '_work')
    if ($RunnerGroup) { $arguments += @('--runnergroup', $RunnerGroup) }
    Push-Location $runnerRoot
    try {
        # Interactive configuration permits GitHub's supported Windows service/account prompts.
        & .\config.cmd @arguments
        if ($LASTEXITCODE -ne 0) { throw 'Runner configuration failed. Inspect the directory before retrying.' }
    }
    finally { Pop-Location }
    Write-Host 'Registration completed. Restrict repository access in GitHub before accepting jobs.'
}
finally {
    $arguments = $null
    $registration = $null
    $tokenJson = $null
    if (Test-Path $archive) { Remove-Item -LiteralPath $archive -Force }
}
