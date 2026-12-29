#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$NupkgPath,
    [ValidateSet('17', '18', 'Both')][string]$UmbracoMajor = 'Both',
    [string]$PreviousVersion = '1.0.2',
    [ValidateSet('SQLite', 'SqlServer')][string]$Provider = 'SQLite'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$NupkgPath = (Resolve-Path -LiteralPath $NupkgPath).Path
$candidateVersion = [regex]::Match((Split-Path $NupkgPath -Leaf), '^UMBFY\.Umbraco\.Collaboration\.(.+)\.nupkg$').Groups[1].Value
if (-not $candidateVersion -or $candidateVersion -eq $PreviousVersion) {
    throw 'A distinct candidate Collaboration nupkg and previous published version are required.'
}
if ($PreviousVersion -notmatch '^\d+\.\d+\.\d+$' -or $candidateVersion -notmatch '^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$') {
    throw 'Invalid package version.'
}

if ($Provider -eq 'SqlServer' -and [string]::IsNullOrWhiteSpace($env:COLLABORATION_UPGRADE_SQLSERVER_CONNECTION)) {
    throw 'A disposable loopback SQL Server connection is required in COLLABORATION_UPGRADE_SQLSERVER_CONNECTION.'
}
$workName = if ($Provider -eq 'SqlServer') { 'collaboration-packaged-host-sqlserver' } else { 'collaboration-packaged-host' }
$work = Join-Path $repo "artifacts/$workName"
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
$template = Join-Path $PSScriptRoot 'validation/CollaborationPackagedHost'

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
    $result = [ordered]@{
        channel = $channel
        umbracoVersion = Get-UmbracoHostVersion -Channel $channel
        provider = $Provider
        sourceCommit = $sourceCommit
        previousVersion = $PreviousVersion
        previousSha256 = $null
        candidateVersion = $candidateVersion
        candidateSha256 = $candidateHash
        phases = [ordered]@{}
        passed = $false
    }
    $recordPath = Join-Path $evidence "packaged-host-U$channel.json"
    function Save-Record { $result | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $recordPath -Encoding utf8 }
    $candidate = $null
    $databases = @{}
    try {
        $result.phases['restore-build'] = 'running'
        Save-Record
        $previous = New-PackagedProject $channel $false
        $result.previousSha256 = $previous.Hash
        $candidate = New-PackagedProject $channel $true
        $result.phases['restore-build'] = 'passed'
        Save-Record
        foreach ($scenario in @(
            @{ Name = 'fresh'; Root = 'fresh-site'; Phase = 'fresh'; Project = $candidate },
            @{ Name = 'fresh-restart'; Root = 'fresh-site'; Phase = 'restart'; Project = $candidate },
            @{ Name = 'previous'; Root = 'upgrade-site'; Phase = 'previous'; Project = $previous },
            @{ Name = 'upgrade'; Root = 'upgrade-site'; Phase = 'upgrade'; Project = $candidate },
            @{ Name = 'upgrade-restart'; Root = 'upgrade-site'; Phase = 'restart'; Project = $candidate }
        )) {
            $result.phases[$scenario.Name] = 'running'
            Save-Record
            $site = Join-Path $work "$channel/$($scenario.Root)"
            # No process shares the prior host's service provider or statics.
            $arguments = @($scenario.Project.Dll, $scenario.Phase, $site)
            if ($Provider -eq 'SqlServer') {
                if (-not $databases.ContainsKey($scenario.Root)) {
                    $databases[$scenario.Root] = 'collab_upgrade_' + [Guid]::NewGuid().ToString('N')
                }
                $arguments += $databases[$scenario.Root]
            }
            Invoke-Native -FilePath 'dotnet' -ArgumentList $arguments -WorkingDirectory $scenario.Project.Directory
            $result.phases[$scenario.Name] = 'passed'
            Save-Record
        }
    }
    catch {
        foreach ($name in @($result.phases.Keys)) {
            if ($result.phases[$name] -eq 'running') { $result.phases[$name] = 'failed' }
        }
        throw
    }
    finally {
        if ($Provider -eq 'SqlServer' -and $null -ne $candidate) {
            $result.phases['cleanup'] = 'running'
            Save-Record
            $cleanupFailed = $false
            foreach ($rootName in $databases.Keys) {
                try {
                    Invoke-Native -FilePath 'dotnet' -ArgumentList @($candidate.Dll, 'cleanup', (Join-Path $work "$channel/$rootName"), $databases[$rootName]) -WorkingDirectory $candidate.Directory
                }
                catch {
                    $cleanupFailed = $true
                    Write-Warning "Disposable SQL cleanup failed: $rootName"
                }
            }
            $result.phases['cleanup'] = if ($cleanupFailed) { 'failed' } else { 'passed' }
            Save-Record
            if ($cleanupFailed) { throw 'Disposable SQL cleanup failed.' }
        }
        Save-Record
    }
    $result.passed = $true
    Save-Record
}

Write-Host 'COLLABORATION V2 PACKAGED HOST VALIDATION: PASS'
