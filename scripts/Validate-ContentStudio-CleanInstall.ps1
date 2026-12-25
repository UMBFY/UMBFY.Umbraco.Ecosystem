<#
.SYNOPSIS
    Installs the packed Content Studio packages in a new Umbraco site and starts it.
.DESCRIPTION
    Uses the packages only, as a customer does: no project reference, no file of this repository. The site installs
    itself on SQLite. The check then asks the running site whether the database is up to date, every AI provider is
    found, the backoffice files are served, and the API is there and refuses a visitor who is not signed in.
#>
[CmdletBinding()]
param(
    [Parameter()]
    [ValidateSet('17', '18', 'Both')]
    [string]$UmbracoMajor = 'Both'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$packages = @('ContentStudio', 'ContentStudio.AI.Abstractions', 'ContentStudio.AI.OpenAI', 'ContentStudio.AI.OpenAICompatible', 'ContentStudio.AI.OpenRouter')

# Outside the repository, so that its Directory.Build files do not apply.
$workRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("umbfy-content-studio-install-" + [Guid]::NewGuid().ToString('n'))
$feedDir = Join-Path $workRoot 'feed'
New-Item -ItemType Directory -Force -Path $feedDir | Out-Null

$program = @'
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Persistence;
using Umbraco.Cms.Core.Configuration;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.Migrations.Upgrade;
using Umbraco.Cms.Infrastructure.Scoping;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.CreateUmbracoBuilder().AddBackOffice().AddWebsite().AddComposers().Build();
WebApplication app = builder.Build();
await app.BootUmbracoAsync();

app.MapGet("/install-check", (IRuntimeState runtime, IUmbracoVersion umbraco, IKeyValueService keyValues, IScopeProvider scopes, IEnumerable<IContentStudioAiProvider> providers) =>
{
    using IScope scope = scopes.CreateScope(autoComplete: true);
    var plan = new Upgrader(new ContentStudioPackageMigrationPlan());
    return new
    {
        Level = runtime.Level.ToString(),
        Umbraco = umbraco.Version.ToString(),
        State = keyValues.GetValue(plan.StateValueKey),
        FinalState = plan.Plan.FinalState,
        Jobs = scope.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM " + ContentStudioPersistenceConstants.JobTableName),
        Providers = providers.Select(p => p.ProviderId).Order().ToArray(),
    };
});

app.UseUmbraco()
    .WithMiddleware(u => { u.UseBackOffice(); u.UseWebsite(); })
    .WithEndpoints(u => { u.UseBackOfficeEndpoints(); u.UseWebsiteEndpoints(); });
await app.RunAsync();
'@

function Assert-Equal {
    param($Expected, $Actual, [string]$What)
    if ("$Expected" -ne "$Actual") { throw "${What}: expected '$Expected', got '$Actual'" }
}

function Test-Install {
    param([string]$Major, [string]$UmbracoVersion, [hashtable]$Versions)

    $siteDir = Join-Path $workRoot "umbraco-$Major"
    New-Item -ItemType Directory -Force -Path $siteDir | Out-Null

    # Our packages come from the packed files only, also when the same version is on nuget.org.
    Set-Content (Join-Path $siteDir 'nuget.config') @"
<configuration>
  <packageSources>
    <clear />
    <add key="packed" value="$feedDir" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="packed"><package pattern="UMBFY.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
"@
    $references = ($Versions.Keys | Where-Object { $_ -ne 'ContentStudio.AI.Abstractions' } | ForEach-Object {
            "    <PackageReference Include=`"UMBFY.Umbraco.$_`" Version=`"$($Versions[$_])`" />" }) -join "`n"
    Set-Content (Join-Path $siteDir 'Site.csproj') @"
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <CompressionEnabled>false</CompressionEnabled>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Umbraco.Cms" Version="$UmbracoVersion" />
$references
  </ItemGroup>
</Project>
"@
    Set-Content (Join-Path $siteDir 'Program.cs') $program

    Invoke-Native -FilePath 'dotnet' -ArgumentList @('publish', 'Site.csproj', '-c', 'Release', '-o', 'out', '--nologo', '-v', 'quiet') -WorkingDirectory $siteDir

    $out = Join-Path $siteDir 'out'
    $url = "http://127.0.0.1:$(Get-Random -Minimum 51000 -Maximum 58000)"
    $start = [System.Diagnostics.ProcessStartInfo]::new('dotnet', "Site.dll --urls $url")
    $start.WorkingDirectory = $out
    $start.UseShellExecute = $false
    $settings = @{
        'ASPNETCORE_ENVIRONMENT'                               = 'Production'
        'ConnectionStrings__umbracoDbDSN'                      = 'Data Source=|DataDirectory|/Umbraco.sqlite.db;Cache=Shared;Foreign Keys=True;Pooling=True'
        'ConnectionStrings__umbracoDbDSN_ProviderName'         = 'Microsoft.Data.Sqlite'
        'Umbraco__CMS__Global__UseHttps'                       = 'false'
        'Umbraco__CMS__Unattended__InstallUnattended'          = 'true'
        'Umbraco__CMS__Unattended__PackageMigrationsUnattended' = 'true'
        'Umbraco__CMS__Unattended__UnattendedUserName'         = 'Install check'
        'Umbraco__CMS__Unattended__UnattendedUserEmail'        = 'install-check@example.invalid'
        'Umbraco__CMS__Unattended__UnattendedUserPassword'     = [Guid]::NewGuid().ToString('n') + 'aA1!'
    }
    foreach ($key in $settings.Keys) { $start.Environment[$key] = $settings[$key] }

    $site = [System.Diagnostics.Process]::Start($start)
    try {
        $check = $null
        $lastError = $null
        $deadline = [DateTime]::UtcNow.AddMinutes(4)
        # Umbraco answers while it still runs migrations in the background, so wait for the end of those.
        while ((-not $check -or $check.level -ne 'Run') -and -not $site.HasExited -and [DateTime]::UtcNow -lt $deadline) {
            Start-Sleep -Seconds 1
            try { $check = Invoke-RestMethod "$url/install-check" -TimeoutSec 20 } catch { $lastError = $_ }
        }
        if (-not $check) { throw "Umbraco $Major did not start. Last answer: $lastError" }

        Write-Host ($check | ConvertTo-Json -Compress)
        Assert-Equal 'Run' $check.level 'Umbraco runtime level'
        Assert-Equal $Major $check.umbraco.Split('.')[0] 'Umbraco version'
        Assert-Equal $check.finalState $check.state 'Content Studio database version'
        $providers = @($Versions.Keys | Where-Object { $_ -like 'ContentStudio.AI.*' -and $_ -ne 'ContentStudio.AI.Abstractions' })
        Assert-Equal $providers.Count @($check.providers).Count 'AI providers'

        $files = "$url/App_Plugins/UMBFY.ContentStudio"
        $manifest = Invoke-RestMethod "$files/umbraco-package.json" -TimeoutSec 20
        Assert-Equal 'UMBFY.Umbraco.ContentStudio' $manifest.id 'Backoffice manifest'
        foreach ($extension in $manifest.extensions) {
            $script = Invoke-WebRequest "$url$($extension.js)" -UseBasicParsing -TimeoutSec 20
            Assert-Equal 200 $script.StatusCode $extension.js
        }

        # 401 shows two things at once: the API is there (else 404), and it is closed.
        $api = Invoke-WebRequest "$url/umbraco/management/api/v1/umbfy/content-studio/ai/connections" -UseBasicParsing -SkipHttpErrorCheck -TimeoutSec 20
        Assert-Equal 401 $api.StatusCode 'API without a sign-in'

        Write-Host "PASS: Content Studio $($Versions['ContentStudio']) installs and starts on Umbraco $UmbracoVersion"
    }
    finally {
        if (-not $site.HasExited) {
            $site.Kill($true)
            $null = $site.WaitForExit(10000)
        }
        $site.Dispose()
    }
}

try {
    Add-UmbfyDependenciesToFeed -FeedDir $feedDir -Also $packages
    Clear-UmbfyGlobalPackageCache -FeedDir $feedDir
    $versions = @{}
    foreach ($name in $packages) { $versions[$name] = (Resolve-UmbfyPackedArtifact -Name $name -FailClosed).Version }

    # The same versions that the repository tests with.
    [xml]$props = Get-Content (Join-Path (Get-RepoRoot) 'Directory.Build.props')
    foreach ($major in @('17', '18') | Where-Object { $UmbracoMajor -in @($_, 'Both') }) {
        $version = $props.SelectSingleNode("//Umbraco${major}HostVersion").InnerText
        Test-Install -Major $major -UmbracoVersion $version -Versions $versions
    }
}
finally {
    Remove-Item $workRoot -Recurse -Force -ErrorAction SilentlyContinue
}
