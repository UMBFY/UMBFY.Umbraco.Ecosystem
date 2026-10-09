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
    $output = Join-Path $repo 'artifacts/packages/StarterKit'
    $nupkg = Get-ChildItem $output -Filter 'UMBFY.Umbraco.StarterKit*.nupkg' -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -notlike '*.symbols.nupkg' -and $_.Name -notlike '*.snupkg' } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if (-not $nupkg) { throw "No StarterKit nupkg found. Pack first." }
    $NupkgPath = $nupkg.FullName
}

$packageVersion = [regex]::Match((Split-Path $NupkgPath -Leaf), 'UMBFY\.Umbraco\.StarterKit\.(.+)\.nupkg').Groups[1].Value
if (-not $packageVersion) { throw "Could not parse package version from $NupkgPath" }

# Keep disposable hosts outside the monorepo so Directory.Build.props/targets do not apply.
$workRoot = Join-Path ([System.IO.Path]::GetTempPath()) 'umbfy-sk00-clean-install'
$feedDir = Join-Path $workRoot 'local-feed'
Remove-Item $workRoot -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $feedDir | Out-Null
Copy-Item $NupkgPath $feedDir
$snupkg = [System.IO.Path]::ChangeExtension($NupkgPath, '.snupkg')
if (Test-Path $snupkg) { Copy-Item $snupkg $feedDir }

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

$nugetConfig = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local-starter-kit" value="$feedDir" />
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
    <PackageReference Include="UMBFY.Umbraco.StarterKit" Version="$packageVersion" />
  </ItemGroup>
</Project>
"@
    Set-Content -Path (Join-Path $hostDir 'CleanHost.csproj') -Value $csproj -Encoding UTF8

    $program = @'
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<IStarterKitModule, StarterKitModule>();
builder.Services.AddSingleton(Options.Create(new StarterKitOptions()));
builder.Services.AddSingleton<DesignTokenValidator>();
builder.Services.AddSingleton<AppearanceResolver>();
builder.Services.AddSingleton<ThemeConfigurationValidator>();
builder.Services.AddSingleton<IThemeRegistry, ThemeRegistry>();
builder.Services.AddSingleton<IThemeInheritanceResolver, ThemeInheritanceResolver>();
builder.Services.AddSingleton<IThemeResolver, ThemeResolver>();
builder.Services.AddSingleton<IComponentRegistry, ComponentRegistry>();
builder.Services.AddSingleton<ICssGenerator, CssVariableGenerator>();
builder.Services.AddSingleton<IThemeProvider, NeutralTestTheme>();

var app = builder.Build();

var themes = app.Services.GetRequiredService<IThemeRegistry>();
foreach (var theme in app.Services.GetRequiredService<IEnumerable<IThemeProvider>>().SelectMany(p => p.GetThemes()))
{
    themes.Register(theme);
}

var components = app.Services.GetRequiredService<IComponentRegistry>();
components.Register(TextSectionComponent.Instance);

app.MapGet("/health", () => "ok");
app.MapGet("/starter-kit/identity", (
    IStarterKitModule module,
    IThemeResolver themes,
    IComponentRegistry components,
    AppearanceResolver appearance,
    ICssGenerator css,
    DesignTokenValidator validator) =>
{
    var light = DesignPresets.NeutralLight();
    var dark = DesignPresets.NeutralDark();
    var resolved = appearance.Resolve(light, ComponentAppearanceSettings.TextSectionDefaults);
    var generated = css.GenerateFromDesignTokens(light);
    return new
    {
        module.PackageId,
        module.StaticAssetsPath,
        module.DefaultThemeId,
        ActiveThemeId = themes.ResolveActiveTheme().Metadata.Id,
        Accent = themes.TryGetTokenValue("color.accent"),
        Primary = themes.TryGetTokenValue("color.primary"),
        ComponentId = components.GetRequired(StarterKitConstants.TextSectionComponentId).Id,
        LightValid = validator.Validate(light).IsValid,
        DarkValid = validator.Validate(dark).IsValid,
        CssHasPrimary = generated.Contains("--umbfy-color-primary:", StringComparison.Ordinal),
        AppearanceSpacing = resolved.SpacingPreset.ToString()
    };
});
app.Run();
'@
    Set-Content -Path (Join-Path $hostDir 'Program.cs') -Value $program -Encoding UTF8

    Invoke-Native -FilePath 'dotnet' -ArgumentList @('restore', 'CleanHost.csproj') -WorkingDirectory $hostDir
    Invoke-Native -FilePath 'dotnet' -ArgumentList @('build', 'CleanHost.csproj', '-c', 'Release', '--no-restore') -WorkingDirectory $hostDir

    $swaFiles = @(Get-ChildItem -Path (Join-Path $hostDir 'obj') -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -like 'staticwebassets*.json' -or ($_.Extension -eq '.props' -and $_.Name -match 'StaticWebAssets|staticwebassets') })
    if ($swaFiles.Count -eq 0) {
        throw "$($Scenario.Name): no static web asset manifests found after NuGet install"
    }
    $swaText = (@($swaFiles | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw -ErrorAction SilentlyContinue }) -join "`n")
    if ($swaText -notmatch 'App_Plugins[/\\]UMBFY\.StarterKit[/\\]umbfy-starter-kit\.js') {
        throw "$($Scenario.Name): static web assets missing umbfy-starter-kit.js after NuGet install"
    }
    if ($swaText -notmatch 'App_Plugins[/\\]UMBFY\.StarterKit[/\\]umbraco-package\.json') {
        throw "$($Scenario.Name): static web assets missing umbraco-package.json after NuGet install"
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
            throw "$($Scenario.Name): host failed to boot for smoke check. STDOUT: $stdout STDERR: $stderr"
        }

        $raw = Invoke-WebRequest -Uri "$urls/starter-kit/identity" -UseBasicParsing -TimeoutSec 5
        if ($raw.Content -notmatch 'UMBFY\.Umbraco\.StarterKit') {
            throw "$($Scenario.Name): starter kit identity endpoint missing package id"
        }
        if ($raw.Content -notmatch 'umbfy\.theme\.neutral') {
            throw "$($Scenario.Name): neutral theme missing from identity endpoint"
        }
        if ($raw.Content -notmatch 'umbfy\.component\.text-section') {
            throw "$($Scenario.Name): text section component missing from identity endpoint"
        }
        if ($raw.Content -notmatch '"LightValid"\s*:\s*true' -and $raw.Content -notmatch '"lightValid"\s*:\s*true') {
            throw "$($Scenario.Name): neutral light design preset failed validation"
        }
        if ($raw.Content -notmatch '"DarkValid"\s*:\s*true' -and $raw.Content -notmatch '"darkValid"\s*:\s*true') {
            throw "$($Scenario.Name): neutral dark design preset failed validation"
        }
        if ($raw.Content -notmatch '"CssHasPrimary"\s*:\s*true' -and $raw.Content -notmatch '"cssHasPrimary"\s*:\s*true') {
            throw "$($Scenario.Name): CSS generation missing primary token"
        }

        Write-Host "PASS: $($Scenario.Label) clean install ($packageVersion)"
    }
    finally {
        if (-not $proc.HasExited) {
            try { $proc.Kill($true) } catch { $proc.Kill() }
            $null = $proc.WaitForExit(5000)
        }
        $proc.Dispose()
    }
}

foreach ($scenario in $scenarios) {
    Test-CleanHostScenario -Scenario $scenario
}

Write-Host "VALID: StarterKit clean install ($packageVersion) for $($scenarios.Count) channel(s)"
