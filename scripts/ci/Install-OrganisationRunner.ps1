#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$RunnerDirectory = 'C:\UMBFY\ActionsRunner',
    [ValidatePattern('^[a-zA-Z0-9-]+$')][string]$RunnerName = 'umbfy-windows-01',
    [string]$RunnerGroup = 'umbfy-ci-windows',
    [ValidatePattern('^$|^[a-fA-F0-9]{64}$')][string]$ExpectedSha256 = '',
    [switch]$VerifyDownloadOnly
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')
& (Join-Path $PSScriptRoot 'Test-RunnerPrerequisites.ps1') -RequireGitHubCli
$release = Get-OfficialRunnerRelease
Write-Host "Official runner $($release.Tag) asset $($release.Name)."
if ($VerifyDownloadOnly) {
    $archive = Save-VerifiedRunnerArchive -Release $release -ExpectedSha256 $ExpectedSha256
    Remove-Item -LiteralPath $archive -Force
    Write-Host 'Download checksum verified. Archive deleted. Runner was not installed or registered.'
    return
}

$runnerRoot = [IO.Path]::GetFullPath($RunnerDirectory)
New-Item -ItemType Directory -Path $runnerRoot -Force | Out-Null
$configured = Join-Path $runnerRoot '.runner'
if (Test-Path -LiteralPath $configured) {
    throw "Runner is already configured in $runnerRoot. Refusing to register a duplicate."
}
if (-not (Test-Path -LiteralPath (Join-Path $runnerRoot 'config.cmd'))) {
    $archive = Save-VerifiedRunnerArchive -Release $release -ExpectedSha256 $ExpectedSha256
    try {
        Expand-Archive -LiteralPath $archive -DestinationPath $runnerRoot -Force
    }
    finally {
        Remove-Item -LiteralPath $archive -Force
    }
}

$groupOk = $false
try {
    $groupsJson = & gh api "orgs/$($script:CiOrganisation)/actions/runner-groups"
    if ($LASTEXITCODE -ne 0) { throw 'runner group list failed' }
    $groups = @((($groupsJson | ConvertFrom-Json).runner_groups))
    $group = @($groups | Where-Object { $_.name -eq $RunnerGroup })
    if ($group.Count -eq 0) {
        $createJson = & gh api --method POST "orgs/$($script:CiOrganisation)/actions/runner-groups" -f name=$RunnerGroup -f visibility=selected -F allows_public_repositories=false
        if ($LASTEXITCODE -ne 0) { throw 'runner group create failed' }
        $group = @($createJson | ConvertFrom-Json)
    }
    $groupId = $group[0].id
    $repoJson = & gh api "repos/$($script:CiRepository)" --jq '.id'
    if ($LASTEXITCODE -ne 0) { throw 'repository lookup failed' }
    $repoId = [int]($repoJson | ConvertFrom-Json)
    & gh api --method PUT "orgs/$($script:CiOrganisation)/actions/runner-groups/$groupId/repositories/$repoId" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'runner group repository assignment failed' }
    $selectedJson = & gh api "orgs/$($script:CiOrganisation)/actions/runner-groups/$groupId/repositories"
    if ($LASTEXITCODE -ne 0) { throw 'runner group repository list failed' }
    $selected = @((($selectedJson | ConvertFrom-Json).repositories))
    $names = @($selected | ForEach-Object { $_.full_name })
    if ($names.Count -ne 1 -or $names[0] -ne $script:CiRepository) {
        throw "Runner group $RunnerGroup is not limited to $($script:CiRepository)."
    }
    $groupOk = $true
}
catch {
    Write-ManualRunnerSteps
    throw "Organisation runner registration stopped before config.cmd. $($_.Exception.Message)"
}
if (-not $groupOk) { throw 'Runner group restriction was not verified.' }

$tokenJson = & gh api --method POST "orgs/$($script:CiOrganisation)/actions/runners/registration-token"
if ($LASTEXITCODE -ne 0) {
    Write-ManualRunnerSteps
    throw 'Organisation registration token was not issued. No runner was registered.'
}
$registration = $tokenJson | ConvertFrom-Json
$arguments = @(
    '--unattended', '--url', "https://github.com/$($script:CiOrganisation)", '--token', [string]$registration.token,
    '--name', $RunnerName, '--labels', $script:CiRunnerLabel, '--runnergroup', $RunnerGroup,
    '--work', '_work', '--replace'
)
Push-Location $runnerRoot
try {
    & .\config.cmd @arguments
    if ($LASTEXITCODE -ne 0) { throw 'Runner configuration failed. The directory was left in place for inspection.' }
    Write-Host "Registered $RunnerName in group $RunnerGroup for $($script:CiRepository) only."
}
finally {
    $arguments = $null
    $registration = $null
    $tokenJson = $null
    Pop-Location
}
