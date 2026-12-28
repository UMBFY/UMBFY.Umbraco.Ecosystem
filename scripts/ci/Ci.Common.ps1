# Shared helpers for UMBFY self-hosted CI. Do not log tokens, passwords, or connection strings.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$script:CiOrganisation = 'UMBFY'
$script:CiRepository = 'UMBFY/UMBFY.Umbraco.Ecosystem'
$script:CiRunnerDirectory = 'C:\UMBFY\ActionsRunner'
$script:CiRunnerName = 'umbfy-windows-01'
$script:CiRunnerLabel = 'umbfy-ci'
$script:CiRunnerGroup = 'umbfy-ci-windows'
$script:CiServiceAccount = 'UMBFY-CiRunner'

function Get-CiRepoRoot {
    return [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
}

function New-CiPassword {
    $bytes = [byte[]]::new(24)
    [Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
    $body = [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', 'A').Replace('/', 'b')
    return "Ci!$body" + '9a'
}

function Protect-CiText {
    param(
        [AllowNull()][string]$Text,
        [string[]]$Secrets
    )
    if ([string]::IsNullOrEmpty($Text)) { return $Text }
    $clean = $Text
    foreach ($secret in @($Secrets)) {
        if (-not [string]::IsNullOrWhiteSpace($secret) -and $secret.Length -ge 6) {
            $clean = $clean.Replace($secret, '***')
        }
    }
    $clean = [regex]::Replace($clean, '(?i)(password|pwd|token|connectionstring)\s*[=:]\s*\S+', '$1=***')
    $clean = [regex]::Replace($clean, '(?i)(ghp_|gho_|github_pat_)[A-Za-z0-9_]+', '***')
    return $clean
}

function Protect-CiFile {
    param(
        [Parameter(Mandatory)][string]$Path,
        [string[]]$Secrets
    )
    if (-not (Test-Path -LiteralPath $Path)) { return }
    try {
        $text = [IO.File]::ReadAllText($Path)
        $clean = Protect-CiText -Text $text -Secrets $Secrets
        if ($clean -ne $text) {
            [IO.File]::WriteAllText($Path, $clean)
        }
    }
    catch [IO.IOException] {
        Write-Host "Skipped locked log $Path"
    }
}

function Get-OfficialRunnerRelease {
    $releaseJson = & gh api repos/actions/runner/releases/latest
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($releaseJson)) {
        throw 'Cannot retrieve the official actions/runner release.'
    }
    $release = $releaseJson | ConvertFrom-Json
    $asset = @($release.assets | Where-Object { $_.name -match '^actions-runner-win-x64-[0-9.]+\.zip$' })
    if ($asset.Count -ne 1) { throw 'Expected exactly one official Windows x64 runner asset.' }
    $asset = $asset[0]
    $digest = ''
    $digestProperty = $asset.PSObject.Properties['digest']
    if ($digestProperty -and [string]$digestProperty.Value -match '^sha256:([a-fA-F0-9]{64})$') {
        $digest = $Matches[1]
    }
    if (-not $digest -and $release.body) {
        $escaped = [regex]::Escape([string]$asset.name)
        $match = [regex]::Match([string]$release.body, "$escaped[\s\S]{0,80}?([a-fA-F0-9]{64})")
        if ($match.Success) { $digest = $match.Groups[1].Value }
    }
    $downloadUri = [uri]$asset.browser_download_url
    if ($downloadUri.Scheme -ne 'https' -or $downloadUri.Host -ne 'github.com' -or
        -not $downloadUri.AbsolutePath.StartsWith('/actions/runner/releases/download/')) {
        throw 'Unexpected runner download origin.'
    }
    return [pscustomobject]@{
        Tag = [string]$release.tag_name
        Name = [string]$asset.name
        Uri = $downloadUri
        Sha256 = $digest.ToUpperInvariant()
    }
}

function Save-VerifiedRunnerArchive {
    param(
        [Parameter(Mandatory)]$Release,
        [string]$ExpectedSha256 = ''
    )
    if (-not $Release.Sha256 -and -not $ExpectedSha256) {
        throw 'Official release has no SHA256 digest. Rerun with -ExpectedSha256 from the GitHub runner setup page. No download executed.'
    }
    if ($ExpectedSha256 -and $Release.Sha256 -and ($ExpectedSha256.ToUpperInvariant() -ne $Release.Sha256)) {
        throw 'Provided hash conflicts with the official asset digest.'
    }
    $expected = if ($Release.Sha256) { $Release.Sha256 } else { $ExpectedSha256.ToUpperInvariant() }
    $archive = Join-Path ([IO.Path]::GetTempPath()) ("umbfy-runner-$([guid]::NewGuid().ToString('N')).zip")
    Invoke-WebRequest -Uri $Release.Uri -OutFile $archive
    $actual = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToUpperInvariant()
    if ($actual -ne $expected.ToUpperInvariant()) {
        Remove-Item -LiteralPath $archive -Force
        throw 'Runner checksum verification failed. The archive was deleted.'
    }
    return $archive
}

function Test-PackageFeed {
    param([Parameter(Mandatory)][string]$Name, [Parameter(Mandatory)][uri]$Uri)
    try {
        $response = Invoke-WebRequest -Uri $Uri -Method Head -UseBasicParsing -TimeoutSec 30
        Write-Host "$Name reachable: HTTP $([int]$response.StatusCode)"
    }
    catch {
        $status = $null
        if ($_.Exception.Response) { $status = [int]$_.Exception.Response.StatusCode }
        if ($status -eq 405 -or $status -eq 404) {
            Write-Host "$Name responded: HTTP $status (endpoint reachable, HEAD not supported)."
            return
        }
        throw "$Name is not reachable ($Uri). No credentials were sent."
    }
}

# The CI scripts run on Windows (self-hosted machine, windows-latest) and on Linux (ubuntu-latest).
# npm and npx are batch shims on Windows and plain executables elsewhere.
$script:CiNpm = if ($IsWindows) { 'npm.cmd' } else { 'npm' }
$script:CiNpx = if ($IsWindows) { 'npx.cmd' } else { 'npx' }

function Get-CiRuntimeIdentifier {
    $arch = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant()
    $os = if ($IsWindows) { 'win' } elseif ($IsMacOS) { 'osx' } else { 'linux' }
    return "$os-$arch"
}

function Get-CiProcessTable {
    if ($IsWindows) {
        return @(Get-CimInstance Win32_Process | ForEach-Object {
            [pscustomobject]@{ ProcessId = [int]$_.ProcessId; ParentProcessId = [int]$_.ParentProcessId; CommandLine = [string]$_.CommandLine }
        })
    }
    return @(& ps -eo 'pid=,ppid=,args=' | ForEach-Object {
        $parts = $_.Trim() -split '\s+', 3
        if ($parts.Count -ge 2) {
            [pscustomobject]@{ ProcessId = [int]$parts[0]; ParentProcessId = [int]$parts[1]; CommandLine = if ($parts.Count -eq 3) { $parts[2] } else { '' } }
        }
    })
}

function Get-FreeTcpPort {
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $listener.Start()
    try { return ([Net.IPEndPoint]$listener.LocalEndpoint).Port }
    finally { $listener.Stop() }
}

function Stop-OwnedProcessTree {
    param([Parameter(Mandatory)][int]$RootProcessId, [Parameter(Mandatory)][string]$OwnedPath)
    $owned = [IO.Path]::GetFullPath($OwnedPath)
    $processes = Get-CiProcessTable
    $byParent = @{}
    foreach ($process in $processes) {
        $parent = [int]$process.ParentProcessId
        if (-not $byParent.ContainsKey($parent)) { $byParent[$parent] = [System.Collections.Generic.List[int]]::new() }
        $byParent[$parent].Add([int]$process.ProcessId)
    }
    $pending = [System.Collections.Generic.Stack[int]]::new()
    $pending.Push($RootProcessId)
    $ordered = [System.Collections.Generic.List[int]]::new()
    while ($pending.Count -gt 0) {
        $current = $pending.Pop()
        $ordered.Add($current)
        if ($byParent.ContainsKey($current)) {
            foreach ($child in $byParent[$current]) { $pending.Push($child) }
        }
    }
    for ($index = $ordered.Count - 1; $index -ge 0; $index--) {
        $processId = $ordered[$index]
        $match = @($processes | Where-Object { [int]$_.ProcessId -eq $processId })
        if ($match.Count -ne 1) { continue }
        $command = [string]$match[0].CommandLine
        $isRoot = $processId -eq $RootProcessId
        if (-not $isRoot -and $command -notlike "*$owned*") { continue }
        if ($isRoot -and $command -notlike "*$owned*") {
            throw "Refusing to stop process $processId because its command line is outside $owned."
        }
        Stop-Process -Id $processId -Force -ErrorAction SilentlyContinue
    }
}

function Write-ManualRunnerSteps {
    Write-Host @'

BLOCKED: this session cannot register a repository-restricted organisation runner.

Do not register an unrestricted organisation runner.

Manual steps:
1. Sign in as an owner of the UMBFY organisation.
2. UMBFY organisation -> Settings -> Actions -> Runners.
3. Where the plan supports groups, create runner group umbfy-ci-windows with access limited to UMBFY.Umbraco.Ecosystem.
4. New self-hosted runner -> Windows -> x64.
5. Run the displayed commands in C:\UMBFY\ActionsRunner.
   Name: umbfy-windows-01. Label: umbfy-ci. Group: umbfy-ci-windows.
6. Do not paste the registration token into chat, files, or logs.
7. Install the Windows service as the dedicated non-admin account UMBFY-CiRunner.
'@
}
