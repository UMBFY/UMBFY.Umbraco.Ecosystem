#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$NupkgPath,
    [ValidateSet('17', '18', 'Both')][string]$UmbracoMajor = 'Both',
    [string]$PreviousVersion = '1.0.2',
    [string]$Python = 'python3'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

if ([string]::IsNullOrWhiteSpace($env:COLLABORATION_FARM_SQLSERVER_CONNECTION)) {
    throw 'A dedicated disposable loopback SQL Server connection is required in COLLABORATION_FARM_SQLSERVER_CONNECTION.'
}
$repo = Get-RepoRoot
$NupkgPath = (Resolve-Path -LiteralPath $NupkgPath).Path
$candidateVersion = [regex]::Match((Split-Path $NupkgPath -Leaf), '^UMBFY\.Umbraco\.Collaboration\.(.+)\.nupkg$').Groups[1].Value
if (-not $candidateVersion -or $candidateVersion -eq $PreviousVersion) {
    throw 'A distinct candidate Collaboration nupkg and previous published version are required.'
}
if ($PreviousVersion -notmatch '^\d+\.\d+\.\d+$' -or $candidateVersion -notmatch '^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$') {
    throw 'Invalid package version.'
}

$work = Join-Path $repo 'artifacts/collaboration-packaged-farm'
$feed = Join-Path $work 'local-feed'
$evidence = Join-Path $work 'evidence'
if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
New-Item -ItemType Directory -Path $feed, $evidence -Force | Out-Null
Copy-Item -LiteralPath $NupkgPath -Destination $feed
Add-UmbfyDependenciesToFeed -FeedDir $feed
$candidateHash = (Get-FileHash -LiteralPath $NupkgPath -Algorithm SHA256).Hash.ToLowerInvariant()
$sourceCommit = (& git -C $repo rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Cannot establish source commit for evidence.' }
$props = [Security.SecurityElement]::Escape((Join-Path $repo 'Directory.Packages.props'))
$feedXml = [Security.SecurityElement]::Escape($feed)
$template = Join-Path $PSScriptRoot 'validation/CollaborationPackagedFarm'

function New-PackagedProject([string]$channel, [bool]$candidate) {
    $label = if ($candidate) { 'candidate' } else { 'previous' }
    $version = if ($candidate) { $candidateVersion } else { $PreviousVersion }
    $projectDir = Join-Path $work "$channel/$label"
    $cache = Join-Path $work "packages-$label"
    New-Item -ItemType Directory -Path $projectDir -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $template 'PackagedHost.csproj'), (Join-Path $template 'Program.cs') -Destination $projectDir
    # Keep the repository's exact channel pins, but import ONLY NuGet dependencies into this consumer.
    $central = @"
<Project>
  <Import Project="$props" />
  <ItemGroup>
    <PackageVersion Include="UMBFY.Umbraco.Collaboration" Version="[$version]" />
  </ItemGroup>
</Project>
"@
    Set-Content -LiteralPath (Join-Path $projectDir 'Directory.Packages.props') -Value $central -Encoding utf8
    $localSource = if ($candidate) { "<add key=`"candidate`" value=`"$feedXml`" />" } else { '' }
    $mapping = if ($candidate) {
        @'
  <packageSourceMapping>
    <packageSource key="candidate">
      <package pattern="UMBFY.Umbraco.Collaboration" />
      <package pattern="UMBFY.Umbraco.Shared" />
      <package pattern="UMBFY.Umbraco.Hub" />
    </packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
'@
    } else { '' }
    $config = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    $localSource
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  $mapping
</configuration>
"@
    $configPath = Join-Path $projectDir 'nuget.config'
    Set-Content -LiteralPath $configPath -Value $config -Encoding utf8

    $flags = @("-p:UmbracoChannel=$channel", "-p:CollaborationTestCandidate=$($candidate.ToString().ToLowerInvariant())")
    Invoke-Native -FilePath 'dotnet' -ArgumentList (@('restore', 'PackagedHost.csproj', '--configfile', $configPath, '--packages', $cache) + $flags) -WorkingDirectory $projectDir | Out-Host
    $assetsPath = Join-Path $projectDir "obj/$channel/project.assets.json"
    $assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json -AsHashtable
    $packageKey = "UMBFY.Umbraco.Collaboration/$version"
    if (-not $assets.libraries.Contains($packageKey) -or $assets.libraries[$packageKey].type -ne 'package') {
        throw "Consumer did not resolve exact NuGet package $packageKey."
    }
    if (@($assets.libraries.Values | Where-Object { $_.type -eq 'project' }).Count -ne 0) {
        throw 'Packaged consumer must have no project-reference fallback.'
    }
    $packageDir = Join-Path $cache "umbfy.umbraco.collaboration/$($version.ToLowerInvariant())"
    $restored = @(Get-ChildItem -LiteralPath $packageDir -Filter '*.nupkg' -File)
    if ($restored.Count -ne 1) { throw "Expected one exact restored Collaboration artifact: $version" }
    $hash = (Get-FileHash -LiteralPath $restored[0].FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($candidate -and $hash -ne $candidateHash) { throw 'Restored candidate bytes do not match the packed artifact.' }

    Invoke-Native -FilePath 'dotnet' -ArgumentList (@('build', 'PackagedHost.csproj', '-c', 'Release', '--no-restore') + $flags) -WorkingDirectory $projectDir | Out-Host
    $dll = Join-Path $projectDir "bin/$channel/Release/net10.0/PackagedHost.dll"
    if (-not (Test-Path -LiteralPath $dll)) { throw "Packaged consumer was not built: $label U$channel" }
    return [pscustomobject]@{ Dll = $dll; Directory = $projectDir; Hash = $hash }
}

$channels = if ($UmbracoMajor -eq 'Both') { @('17', '18') } else { @($UmbracoMajor) }
foreach ($channel in $channels) {
    $record = [ordered]@{
        channel = $channel
        umbracoVersion = Get-UmbracoHostVersion -Channel $channel
        sourceCommit = $sourceCommit
        provider = 'SQL Server + Redis'
        previousVersion = $PreviousVersion
        previousSha256 = $null
        candidateVersion = $candidateVersion
        candidateSha256 = $candidateHash
        phases = [ordered]@{}
        passed = $false
    }
    $path = Join-Path $evidence "packaged-farm-U$channel.json"
    function Save-Record { $record | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $path -Encoding utf8 }
    Save-Record
    try {
        $record.phases['restore-build'] = 'running'
        Save-Record
        $previous = New-PackagedProject $channel $false
        $record.previousSha256 = $previous.Hash
        $candidate = New-PackagedProject $channel $true
        $record.phases['restore-build'] = 'passed'
        Save-Record
    }
    catch {
        $record.phases['restore-build'] = 'failed'
        Save-Record
        throw
    }

    Invoke-Native -FilePath $Python -ArgumentList @(
        (Join-Path $template 'run_farm.py'), '--previous', $previous.Dll, '--candidate', $candidate.Dll,
        '--site', (Join-Path $work "$channel/site"), '--evidence', $path
    ) -WorkingDirectory $repo
    $result = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json -AsHashtable
    if (-not $result.passed) { throw "Packaged two-process farm did not pass for U$channel." }
}
Write-Host 'COLLABORATION PACKAGED FARM: PASS'
