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

$workRoot = Join-Path $repo 'artifacts/env14-clean-install'
$feedDir = Join-Path $workRoot 'local-feed'
Remove-Item $workRoot -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $feedDir | Out-Null
Copy-Item $NupkgPath $feedDir

# Local transitive packages required by the RC.
foreach ($name in @('Hub', 'Shared')) {
    $dir = Join-Path $repo "artifacts/packages/$name"
    if (Test-Path $dir) {
        Get-ChildItem $dir -Filter 'UMBFY.Umbraco.*.nupkg' |
            Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
            ForEach-Object { Copy-Item $_.FullName $feedDir }
    }
}

# Ensure Shared is packable for local feed when missing.
if (-not (Get-ChildItem $feedDir -Filter 'UMBFY.Umbraco.Shared*.nupkg' -ErrorAction SilentlyContinue)) {
    Invoke-Native -FilePath 'dotnet' -ArgumentList @(
        'pack', (Join-Path $repo 'src/Shared/UMBFY.Umbraco.Shared/UMBFY.Umbraco.Shared.csproj'),
        '-c', 'Release', '-p:IsPackable=true', '-o', (Join-Path $repo 'artifacts/packages/Shared')
    ) -WorkingDirectory $repo
    Copy-Item (Join-Path $repo 'artifacts/packages/Shared/UMBFY.Umbraco.Shared*.nupkg') $feedDir -ErrorAction SilentlyContinue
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

    Write-Host "CLEAN-INSTALL OK: $($Scenario.Label) restored and built EnvironmentManager $packageVersion"
}

foreach ($scenario in $scenarios) {
    Test-CleanHostScenario -Scenario $scenario
}

Write-Host "ENV-14 clean install validation passed for version $packageVersion"
