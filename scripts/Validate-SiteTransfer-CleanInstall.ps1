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
    $output = Join-Path $repo 'artifacts/packages/SiteTransfer'
    $nupkg = Get-ChildItem $output -Filter 'UMBFY.Umbraco.SiteTransfer*.nupkg' -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if (-not $nupkg) { throw "No SiteTransfer nupkg found. Pack first." }
    $NupkgPath = $nupkg.FullName
}

$packageVersion = [regex]::Match((Split-Path $NupkgPath -Leaf), 'UMBFY\.Umbraco\.SiteTransfer\.(.+)\.nupkg').Groups[1].Value
if (-not $packageVersion) { throw "Could not parse package version from $NupkgPath" }

# Keep disposable hosts outside the monorepo so Directory.Build.props/targets do not apply.
$workRoot = Join-Path ([System.IO.Path]::GetTempPath()) 'umbfy-env14-clean-install'
$feedDir = Join-Path $workRoot 'local-feed'
Remove-Item $workRoot -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $feedDir | Out-Null
Copy-Item $NupkgPath $feedDir

# Shared and Hub are required published dependencies of every extension. Pack them into the local feed.
Add-UmbfyDependenciesToFeed -FeedDir $feedDir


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
    <PackageReference Include="Umbraco.Cms.Api.Management" Version="$($Scenario.UmbracoVersion)" />
    <PackageReference Include="UMBFY.Umbraco.SiteTransfer" Version="$packageVersion" />
  </ItemGroup>
</Project>
"@
    Set-Content -Path (Join-Path $hostDir 'CleanHost.csproj') -Value $csproj -Encoding UTF8

    $program = @'
using UMBFY.Umbraco.SiteTransfer;
using UMBFY.Umbraco.SiteTransfer.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<ISiteTransferModule, SiteTransferModule>();
builder.Services.AddSingleton<IUmbfyEntitlementService, SiteTransferEntitlementService>();
builder.Services.AddSingleton<ISiteTransferLicenseStore, FileSiteTransferLicenseStore>();
builder.Services.AddSingleton<ISignedLicenseValidator>(_ =>
    new RsaSignedLicenseValidator(SiteTransferTrustedKeys.Load(includeTestKey: false)));
builder.Services.AddSingleton<UMBFY.Umbraco.Shared.Licensing.IUmbfyLicenseContext, FallbackUmbfyLicenseContext>();

var app = builder.Build();
app.MapGet("/health", () => "ok");
app.MapGet("/site-transfer/identity", (ISiteTransferModule module) => new
{
    module.PackageId,
    module.StaticAssetsPath,
    AliasPrefix = module.AliasPrefix,
});
app.MapGet("/site-transfer/entitlement/free", async (IUmbfyEntitlementService entitlements) =>
{
    var decision = await entitlements.EvaluateAsync(
        SiteTransferConstants.PackageId,
        SiteTransferCapabilities.Dashboard);
    return Results.Json(new { decision.Allowed, decision.Edition, decision.Reason });
});
app.MapGet("/site-transfer/entitlement/paid", async (IUmbfyEntitlementService entitlements) =>
{
    var decision = await entitlements.EvaluateAsync(
        SiteTransferConstants.PackageId,
        SiteTransferCapabilities.PromotionExecute);
    return Results.Json(new { decision.Allowed, decision.Edition, decision.Reason, decision.LicenseState });
});
app.Run();
'@
    Set-Content -Path (Join-Path $hostDir 'Program.cs') -Value $program -Encoding UTF8

    Invoke-Native -FilePath 'dotnet' -ArgumentList @('restore', 'CleanHost.csproj') -WorkingDirectory $hostDir
    Invoke-Native -FilePath 'dotnet' -ArgumentList @('build', 'CleanHost.csproj', '-c', 'Release', '--no-restore') -WorkingDirectory $hostDir

    # Confirm Shared and Hub restored as dependencies of Site Transfer alone.
    $assets = Get-Content (Join-Path $hostDir 'obj/project.assets.json') -Raw
    if ($assets -notmatch 'UMBFY\.Umbraco\.Shared/') {
        throw "$($Scenario.Name): UMBFY.Umbraco.Shared was not restored as a dependency"
    }
    if ($assets -notmatch '"UMBFY\.Umbraco\.Hub/') {
        throw "$($Scenario.Name): UMBFY.Umbraco.Hub was not restored as a dependency of Site Transfer"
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

        $identityRaw = (Invoke-WebRequest -Uri "$urls/site-transfer/identity" -UseBasicParsing -TimeoutSec 5).Content
        if ($identityRaw -notmatch 'UMBFY\.Umbraco\.SiteTransfer') {
            throw "$($Scenario.Name): identity endpoint missing Site Transfer package id"
        }

        $free = Invoke-RestMethod -Uri "$urls/site-transfer/entitlement/free" -TimeoutSec 5
        if (-not ($free.allowed -or $free.Allowed)) {
            throw "$($Scenario.Name): free Dashboard entitlement must be allowed without a portal licence"
        }

        $paid = Invoke-RestMethod -Uri "$urls/site-transfer/entitlement/paid" -TimeoutSec 5
        if ($paid.allowed -or $paid.Allowed) {
            throw "$($Scenario.Name): paid PromotionExecute entitlement must be denied without a valid license"
        }

        Write-Host "CLEAN-INSTALL OK: $($Scenario.Label) restore/build/boot for SiteTransfer $packageVersion (Hub installed with it)"
    }
    finally {
        if (-not $proc.HasExited) {
            $proc.Kill($true)
            $proc.WaitForExit(5000) | Out-Null
        }
    }
}

foreach ($scenario in $scenarios) {
    Test-CleanHostScenario -Scenario $scenario
}

Write-Host "ENV-14 clean install validation passed for version $packageVersion"
