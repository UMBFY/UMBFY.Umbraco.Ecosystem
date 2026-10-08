[CmdletBinding()]
param(
    [Parameter()]
    [string]$NupkgPath,

    [Parameter()]
    [ValidateSet('17', '18', 'Both')]
    [string]$UmbracoMajor = '18'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
if (-not $NupkgPath) {
    $output = Join-Path $repo 'artifacts/packages/EnvironmentManager'
    $nupkg = Get-ChildItem $output -Filter 'UMBFY.Umbraco.EnvironmentManager*.nupkg' -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if (-not $nupkg) { throw "No EnvironmentManager nupkg found. Pack first." }
    $NupkgPath = $nupkg.FullName
}

$packageVersion = [regex]::Match((Split-Path $NupkgPath -Leaf), 'UMBFY\.Umbraco\.EnvironmentManager\.(.+)\.nupkg').Groups[1].Value
if (-not $packageVersion) { throw "Could not parse package version from $NupkgPath" }

# Keep disposable hosts outside the monorepo so Directory.Build.props/targets do not apply.
$workRoot = Join-Path ([System.IO.Path]::GetTempPath()) 'umbfy-env14-clean-install'
$feedDir = Join-Path $workRoot 'local-feed'
Remove-Item $workRoot -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $feedDir | Out-Null
Copy-Item $NupkgPath $feedDir

# Shared is a required published dependency. Pack into the local feed when missing.
$sharedDir = Join-Path $repo 'artifacts/packages/Shared'
if (-not (Test-Path $sharedDir) -or -not (Get-ChildItem $sharedDir -Filter 'UMBFY.Umbraco.Shared*.nupkg' -ErrorAction SilentlyContinue)) {
    Invoke-Native -FilePath 'pwsh' -ArgumentList @(
        (Join-Path $repo 'scripts/Pack-Extension.ps1'),
        '-Name', 'Shared'
    ) -WorkingDirectory $repo
}
Get-ChildItem $sharedDir -Filter 'UMBFY.Umbraco.Shared*.nupkg' |
    Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
    ForEach-Object { Copy-Item $_.FullName $feedDir }

# Optional Hub integration scenario packages Hub beside EM when present.
$hubDir = Join-Path $repo 'artifacts/packages/Hub'
if (Test-Path $hubDir) {
    Get-ChildItem $hubDir -Filter 'UMBFY.Umbraco.Hub*.nupkg' |
        Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
        ForEach-Object { Copy-Item $_.FullName $feedDir }
}

$nugetConfig = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local-env14" value="$feedDir" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
"@

$scenarios = @()
if ($UmbracoMajor -in @('17', 'Both')) {
    $scenarios += @{ Name = 'U17'; UmbracoVersion = '17.6.2'; Label = 'Umbraco 17.x' }
}
if ($UmbracoMajor -in @('18', 'Both')) {
    $scenarios += @{ Name = 'U18'; UmbracoVersion = '18.1.1'; Label = 'Umbraco 18.x' }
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
    <PackageReference Include="Umbraco.Cms.Api.Management" Version="$($Scenario.UmbracoVersion)" />
    <PackageReference Include="UMBFY.Umbraco.EnvironmentManager" Version="$packageVersion" />
  </ItemGroup>
</Project>
"@
    Set-Content -Path (Join-Path $hostDir 'CleanHost.csproj') -Value $csproj -Encoding UTF8

    $program = @'
using UMBFY.Umbraco.EnvironmentManager;
using UMBFY.Umbraco.EnvironmentManager.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<IEnvironmentManagerModule, EnvironmentManagerModule>();
builder.Services.AddSingleton<IUmbfyEntitlementService, EnvironmentManagerEntitlementService>();
builder.Services.AddSingleton<IEnvironmentManagerLicenseStore, FileEnvironmentManagerLicenseStore>();
builder.Services.AddSingleton<ISignedLicenseValidator>(_ =>
    new RsaSignedLicenseValidator(EnvironmentManagerTrustedKeys.Load()));
builder.Services.AddSingleton<UMBFY.Umbraco.Shared.Licensing.IUmbfyLicenseContext, FallbackUmbfyLicenseContext>();

var app = builder.Build();
app.MapGet("/health", () => "ok");
app.MapGet("/environment-manager/identity", (IEnvironmentManagerModule module) => new
{
    module.PackageId,
    module.StaticAssetsPath,
    AliasPrefix = module.AliasPrefix,
});
app.MapGet("/environment-manager/entitlement/free", async (IUmbfyEntitlementService entitlements) =>
{
    var decision = await entitlements.EvaluateAsync(
        EnvironmentManagerConstants.PackageId,
        EnvironmentManagerCapabilities.Dashboard);
    return Results.Json(new { decision.Allowed, decision.Edition, decision.Reason });
});
app.MapGet("/environment-manager/entitlement/paid", async (IUmbfyEntitlementService entitlements) =>
{
    var decision = await entitlements.EvaluateAsync(
        EnvironmentManagerConstants.PackageId,
        EnvironmentManagerCapabilities.PromotionExecute);
    return Results.Json(new { decision.Allowed, decision.Edition, decision.Reason, decision.LicenseState });
});
app.Run();
'@
    Set-Content -Path (Join-Path $hostDir 'Program.cs') -Value $program -Encoding UTF8

    Invoke-Native -FilePath 'dotnet' -ArgumentList @('restore', 'CleanHost.csproj') -WorkingDirectory $hostDir
    Invoke-Native -FilePath 'dotnet' -ArgumentList @('build', 'CleanHost.csproj', '-c', 'Release', '--no-restore') -WorkingDirectory $hostDir

    # Confirm Shared restored and Hub is not a mandatory graph node.
    $assets = Get-Content (Join-Path $hostDir 'obj/project.assets.json') -Raw
    if ($assets -notmatch 'UMBFY\.Umbraco\.Shared/') {
        throw "$($Scenario.Name): UMBFY.Umbraco.Shared was not restored as a dependency"
    }
    if ($assets -match '"UMBFY\.Umbraco\.Hub/') {
        throw "$($Scenario.Name): UMBFY.Umbraco.Hub must not appear when only Environment Manager is installed"
    }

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
            $stderr = $proc.StandardError.ReadToEnd()
            $stdout = $proc.StandardOutput.ReadToEnd()
            throw "$($Scenario.Name): host failed to boot. stderr=$stderr stdout=$stdout"
        }

        $identityRaw = (Invoke-WebRequest -Uri "$urls/environment-manager/identity" -UseBasicParsing -TimeoutSec 5).Content
        if ($identityRaw -notmatch 'UMBFY\.Umbraco\.EnvironmentManager') {
            throw "$($Scenario.Name): identity endpoint missing Environment Manager package id"
        }

        $free = Invoke-RestMethod -Uri "$urls/environment-manager/entitlement/free" -TimeoutSec 5
        if (-not ($free.allowed -or $free.Allowed)) {
            throw "$($Scenario.Name): free Dashboard entitlement must be allowed without Hub/license"
        }

        $paid = Invoke-RestMethod -Uri "$urls/environment-manager/entitlement/paid" -TimeoutSec 5
        if ($paid.allowed -or $paid.Allowed) {
            throw "$($Scenario.Name): paid PromotionExecute entitlement must be denied without a valid license"
        }

        Write-Host "CLEAN-INSTALL OK: $($Scenario.Label) restore/build/boot without Hub for EnvironmentManager $packageVersion"
    }
    finally {
        if (-not $proc.HasExited) {
            $proc.Kill($true)
            $proc.WaitForExit(5000) | Out-Null
        }
    }

    # Optional Hub integration: install Hub beside EM when the local feed has it.
    $hubNupkg = Get-ChildItem $feedDir -Filter 'UMBFY.Umbraco.Hub*.nupkg' -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
        Select-Object -First 1
    if ($hubNupkg) {
        $hubVersion = [regex]::Match($hubNupkg.Name, 'UMBFY\.Umbraco\.Hub\.(.+)\.nupkg').Groups[1].Value
        $hubProj = @"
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
    <PackageReference Include="Umbraco.Cms.Api.Management" Version="$($Scenario.UmbracoVersion)" />
    <PackageReference Include="UMBFY.Umbraco.EnvironmentManager" Version="$packageVersion" />
    <PackageReference Include="UMBFY.Umbraco.Hub" Version="$hubVersion" />
  </ItemGroup>
</Project>
"@
        Set-Content -Path (Join-Path $hostDir 'CleanHost.WithHub.csproj') -Value $hubProj -Encoding UTF8
        Invoke-Native -FilePath 'dotnet' -ArgumentList @('restore', 'CleanHost.WithHub.csproj') -WorkingDirectory $hostDir
        Invoke-Native -FilePath 'dotnet' -ArgumentList @('build', 'CleanHost.WithHub.csproj', '-c', 'Release', '--no-restore') -WorkingDirectory $hostDir
        Write-Host "OPTIONAL-HUB OK: $($Scenario.Label) restored EnvironmentManager + Hub $hubVersion"
    }
}

foreach ($scenario in $scenarios) {
    Test-CleanHostScenario -Scenario $scenario
}

Write-Host "ENV-14 clean install validation passed for version $packageVersion"
