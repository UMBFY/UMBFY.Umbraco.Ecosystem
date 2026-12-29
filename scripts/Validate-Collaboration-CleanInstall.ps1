[CmdletBinding()]
param(
    [Parameter()]
    [string]$NupkgPath,

    [Parameter()]
    [ValidateSet('17', '18', 'Both')]
    [string]$UmbracoMajor = 'Both'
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
    if (-not $nupkg) { throw "No Collaboration nupkg found. Pack first." }
    $NupkgPath = $nupkg.FullName
}

$packageVersion = [regex]::Match((Split-Path $NupkgPath -Leaf), 'UMBFY\.Umbraco\.Collaboration\.(.+)\.nupkg').Groups[1].Value
if (-not $packageVersion) { throw "Could not parse package version from $NupkgPath" }

$workRoot = Join-Path $repo 'artifacts/col13-clean-install'
$feedDir = Join-Path $workRoot 'local-feed'
$packageCache = Join-Path $workRoot 'packages'
Remove-Item $workRoot -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $feedDir | Out-Null
Copy-Item $NupkgPath $feedDir
$snupkg = [System.IO.Path]::ChangeExtension($NupkgPath, '.snupkg')
if (Test-Path $snupkg) { Copy-Item $snupkg $feedDir }
# Shared and Hub are required published dependencies of every extension. Pack them into the local feed.
Add-UmbfyDependenciesToFeed -FeedDir $feedDir

$nugetConfig = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local-collaboration" value="$feedDir" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local-collaboration">
      <package pattern="UMBFY.Umbraco.Collaboration" />
      <package pattern="UMBFY.Umbraco.Shared" />
      <package pattern="UMBFY.Umbraco.Hub" />
    </packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
"@

$scenarios = @()
if ($UmbracoMajor -in @('17', 'Both')) {
    $scenarios += @{ Name = 'U17'; UmbracoVersion = (Get-UmbracoHostVersion -Channel '17'); Label = 'Umbraco 17.x' }
}
if ($UmbracoMajor -in @('18', 'Both')) {
    $scenarios += @{ Name = 'U18'; UmbracoVersion = (Get-UmbracoHostVersion -Channel '18'); Label = 'Umbraco 18.x' }
}

function Test-CleanHostScenario {
    param($Scenario)

    $hostDir = Join-Path $workRoot $Scenario.Name
    New-Item -ItemType Directory -Force -Path $hostDir | Out-Null
    Set-Content -Path (Join-Path $hostDir 'nuget.config') -Value $nugetConfig -Encoding UTF8

    $csproj = @"
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>
    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Umbraco.Cms.Core" Version="$($Scenario.UmbracoVersion)" />
    <PackageReference Include="Umbraco.Cms.Infrastructure" Version="$($Scenario.UmbracoVersion)" />
    <PackageReference Include="Umbraco.Cms.Web.Common" Version="$($Scenario.UmbracoVersion)" />
    <PackageReference Include="UMBFY.Umbraco.Collaboration" Version="[$packageVersion]" />
  </ItemGroup>
</Project>
"@
    Set-Content -Path (Join-Path $hostDir 'CleanHost.csproj') -Value $csproj -Encoding UTF8

    $program = @'
using UMBFY.Umbraco.Collaboration;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<ICollaborationModule, CollaborationModule>();
var app = builder.Build();
app.MapGet("/health", () => "ok");
app.MapGet("/collaboration/identity", (ICollaborationModule module) => new
{
    module.PackageId,
    module.StaticAssetsPath,
    HubPath = CollaborationConstants.HubPath
});
app.Run();
'@
    Set-Content -Path (Join-Path $hostDir 'Program.cs') -Value $program -Encoding UTF8

    Invoke-Native -FilePath 'dotnet' -ArgumentList @('restore', 'CleanHost.csproj', '--configfile', (Join-Path $hostDir 'nuget.config'), '--packages', $packageCache) -WorkingDirectory $hostDir
    Invoke-Native -FilePath 'dotnet' -ArgumentList @('build', 'CleanHost.csproj', '-c', 'Release', '--no-restore') -WorkingDirectory $hostDir

    # Static web assets from NuGet install must resolve under App_Plugins.
    $swaFiles = @(Get-ChildItem -Path (Join-Path $hostDir 'obj') -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -like 'staticwebassets*.json' -or $_.Extension -eq '.props' -and $_.Name -match 'StaticWebAssets|staticwebassets' })
    if ($swaFiles.Count -eq 0) {
        throw "$($Scenario.Name): no static web asset manifests found after NuGet install"
    }
    $swaText = (@($swaFiles | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw -ErrorAction SilentlyContinue }) -join "`n")
    if ($swaText -notmatch 'App_Plugins[/\\]UMBFY\.Collaboration[/\\]umbfy-collaboration\.js') {
        throw "$($Scenario.Name): static web assets missing umbfy-collaboration.js after NuGet install"
    }
    if ($swaText -notmatch 'App_Plugins[/\\]UMBFY\.Collaboration[/\\]umbraco-package\.json') {
        throw "$($Scenario.Name): static web assets missing umbraco-package.json after NuGet install"
    }

    # Boot smoke (no Redis): package identity endpoint must respond.
    $urls = "http://127.0.0.1:$((Get-Random -Minimum 51000 -Maximum 58000))"
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = 'dotnet'
    $psi.Arguments = "run --project CleanHost.csproj -c Release --no-build --urls $urls"
    $psi.WorkingDirectory = $hostDir
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.UseShellExecute = $false
    $proc = [System.Diagnostics.Process]::Start($psi)
    try {
        $ready = $false
        for ($i = 0; $i -lt 40; $i++) {
            Start-Sleep -Milliseconds 250
            try {
                $health = Invoke-WebRequest -Uri "$urls/health" -UseBasicParsing -TimeoutSec 2
                if ($health.StatusCode -eq 200) { $ready = $true; break }
            }
            catch { }
            if ($proc.HasExited) { break }
        }
        if (-not $ready) {
            throw "$($Scenario.Name): host failed to boot for smoke check"
        }
        $identity = Invoke-RestMethod -Uri "$urls/collaboration/identity" -TimeoutSec 5
        if ($identity.packageId -ne 'UMBFY.Umbraco.Collaboration' -and $identity.PackageId -ne 'UMBFY.Umbraco.Collaboration') {
            # System.Text.Json camelCase vs Pascal
            $raw = Invoke-WebRequest -Uri "$urls/collaboration/identity" -UseBasicParsing -TimeoutSec 5
            if ($raw.Content -notmatch 'UMBFY\.Umbraco\.Collaboration') {
                throw "$($Scenario.Name): collaboration identity endpoint missing package id"
            }
        }
        if ((Invoke-WebRequest -Uri "$urls/collaboration/identity" -UseBasicParsing -TimeoutSec 5).Content -notmatch 'collaborationHub') {
            throw "$($Scenario.Name): hub path missing from identity endpoint"
        }
        Write-Host "$($Scenario.Name): boot smoke PASS (no Redis)"
    }
    finally {
        if (-not $proc.HasExited) {
            $proc.Kill($true)
            $proc.WaitForExit(5000) | Out-Null
        }
    }

    # Uninstall path: remove PackageReference, clean, rebuild without Collaboration.
    $uninstallProj = @"
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>
    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Umbraco.Cms.Core" Version="$($Scenario.UmbracoVersion)" />
    <PackageReference Include="Umbraco.Cms.Infrastructure" Version="$($Scenario.UmbracoVersion)" />
    <PackageReference Include="Umbraco.Cms.Web.Common" Version="$($Scenario.UmbracoVersion)" />
  </ItemGroup>
</Project>
"@
    Set-Content -Path (Join-Path $hostDir 'CleanHost.csproj') -Value $uninstallProj -Encoding UTF8
    $uninstallProgram = @'
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
app.MapGet("/health", () => "ok");
app.Run();
'@
    Set-Content -Path (Join-Path $hostDir 'Program.cs') -Value $uninstallProgram -Encoding UTF8
    Invoke-Native -FilePath 'dotnet' -ArgumentList @('clean', 'CleanHost.csproj', '-c', 'Release') -WorkingDirectory $hostDir
    Invoke-Native -FilePath 'dotnet' -ArgumentList @('restore', 'CleanHost.csproj', '--configfile', (Join-Path $hostDir 'nuget.config'), '--packages', $packageCache) -WorkingDirectory $hostDir
    Invoke-Native -FilePath 'dotnet' -ArgumentList @('build', 'CleanHost.csproj', '-c', 'Release', '--no-restore') -WorkingDirectory $hostDir

    $assetsAfter = @(Get-ChildItem -Path (Join-Path $hostDir 'obj') -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -like 'staticwebassets*.json' })
    $afterText = (@($assetsAfter | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw -ErrorAction SilentlyContinue }) -join "`n")
    if ($afterText -match 'UMBFY\.Collaboration') {
        throw "$($Scenario.Name): Collaboration assets still present after uninstall/clean"
    }

    # Confirm Collaboration assembly not copied into output after uninstall.
    $dll = Get-ChildItem -Path (Join-Path $hostDir 'bin') -Recurse -Filter 'UMBFY.Umbraco.Collaboration.dll' -ErrorAction SilentlyContinue
    if ($dll) {
        throw "$($Scenario.Name): Collaboration.dll still present after uninstall"
    }

    Write-Host "COL-13 CLEAN INSTALL $($Scenario.Name) ($($Scenario.Label) $($Scenario.UmbracoVersion)): PASS (install+assets+uninstall)"
}

foreach ($scenario in $scenarios) {
    Test-CleanHostScenario -Scenario $scenario
}

Write-Host "COL-13 CLEAN INSTALL: PASS"
