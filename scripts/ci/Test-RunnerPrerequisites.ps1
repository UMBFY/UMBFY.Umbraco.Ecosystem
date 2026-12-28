#requires -Version 7.2
[CmdletBinding()]
param(
    [switch]$RequireGitHubCli,
    [switch]$SkipNetwork
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')
# Windows x64 (the self-hosted machine, windows-latest) or Linux x64 (ubuntu-latest).
if (-not ($IsWindows -or $IsLinux) -or [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64') {
    throw 'This runner profile requires Windows or Linux x64 and PowerShell 7.2+.'
}
$repo = Get-CiRepoRoot
$required = @('git', 'dotnet', 'node', $script:CiNpm, 'pwsh')
if ($RequireGitHubCli) { $required += 'gh' }
foreach ($tool in $required) {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "Missing prerequisite: $tool" }
}
Write-Host "Computer: $env:COMPUTERNAME"
Write-Host "Runner name: $($env:RUNNER_NAME)"
Write-Host "Runner OS: $($env:RUNNER_OS)"
Write-Host "Runner arch: $($env:RUNNER_ARCH)"
if ($IsWindows) {
    $os = Get-CimInstance Win32_OperatingSystem
    Write-Host ("Memory GiB total={0:N1} free={1:N1}" -f ($os.TotalVisibleMemorySize / 1MB), ($os.FreePhysicalMemory / 1MB))
}
else {
    $meminfo = @{}
    Get-Content /proc/meminfo | ForEach-Object { if ($_ -match '^(\w+):\s+(\d+)') { $meminfo[$Matches[1]] = [double]$Matches[2] } }
    Write-Host ("Memory GiB total={0:N1} free={1:N1}" -f ($meminfo['MemTotal'] / 1MB), ($meminfo['MemAvailable'] / 1MB))
}
Push-Location $repo
try {
    foreach ($command in @(@('git', '--version'), @('dotnet', '--version'), @('node', '--version'), @($script:CiNpm, '--version'))) {
        $program = $command[0]
        & $program $command[1]
        if ($LASTEXITCODE -ne 0) { throw "Prerequisite failed: $program" }
    }
    # dotnet --version above resolves global.json, including its roll-forward policy.
    $nodeVersion = & node -p 'process.versions.node'
    if ([int]($nodeVersion.Split('.')[0]) -lt 22) { throw 'Node.js 22+ is required.' }
    # The 20 GiB floor protects the persistent self-hosted machine, which fills up between runs. A GitHub-hosted
    # runner is a fresh image for every job, so there the free space is reported and only warned about.
    $githubHosted = $env:RUNNER_ENVIRONMENT -eq 'github-hosted'
    $paths = if ($githubHosted) { @($repo) } else { @($repo, $script:CiRunnerDirectory) }
    foreach ($path in $paths) {
        $root = [IO.Path]::GetPathRoot($path)
        if ([string]::IsNullOrWhiteSpace($root)) { continue }
        $drive = [pscustomobject]@{ Name = $root; Free = ([IO.DriveInfo]::new($root)).AvailableFreeSpace }
        Write-Host ("Drive {0} free GiB: {1:N1}" -f $drive.Name, ($drive.Free / 1GB))
        if ($drive.Free -lt 20GB) {
            if ($githubHosted) { Write-Warning "Only $([math]::Round($drive.Free / 1GB, 1)) GiB free on $($drive.Name)." }
            else { throw "Keep at least 20 GiB free on $($drive.Name) before executing builds." }
        }
    }
    if (-not $SkipNetwork) {
        Test-PackageFeed -Name 'nuget.org' -Uri 'https://api.nuget.org/v3/index.json'
        Test-PackageFeed -Name 'npmjs' -Uri 'https://registry.npmjs.org/playwright'
    }
    Write-Host 'Prerequisite checks passed.'
}
finally { Pop-Location }
