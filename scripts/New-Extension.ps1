[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[A-Z][A-Za-z0-9]+$')]
    [string]$Name
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$extensionRoot = Join-Path $repo "src/Extensions/$Name"
if (Test-Path $extensionRoot) {
    throw "Extension '$Name' already exists."
}

$packageId = "UMBFY.Umbraco.$Name"
$aliasPrefix = "Umbfy.$Name"
$assetFolder = "UMBFY.$Name"
$title = "$Name for Umbraco"
$jsFile = "umbfy-$($Name.ToLowerInvariant())"
$workspaceName = "@umbfy/umbraco-$($Name.ToLowerInvariant())"
$projectDir = Join-Path $extensionRoot $packageId
$clientDir = Join-Path $projectDir 'Client'
$testsDir = Join-Path $extensionRoot "tests/$packageId.Tests"

New-Item -ItemType Directory -Force -Path @(
    "$projectDir/Composers",
    "$clientDir/src/entrypoints",
    "$clientDir/public",
    $testsDir,
    "$extensionRoot/docs"
) | Out-Null

@(
    @{ Path = Join-Path $projectDir "$packageId.csproj"; Content = @"
<Project Sdk="Microsoft.NET.Sdk.Razor">
  <PropertyGroup>
    <AddRazorSupportForMvc>true</AddRazorSupportForMvc>
    <StaticWebAssetBasePath>/</StaticWebAssetBasePath>
    <RootNamespace>$packageId</RootNamespace>
    <AssemblyName>$packageId</AssemblyName>
    <IsPackable>true</IsPackable>
    <Version>0.1.0</Version>
    <PackageId>$packageId</PackageId>
    <Title>$title</Title>
    <Description>$title. Independently installable into Umbraco 17 and Umbraco 18 sites.</Description>
    <PackageTags>umbraco;umbraco-marketplace;umbraco-v17;umbraco-v18</PackageTags>
    <PackageReadmeFile>README.md</PackageReadmeFile>
    <PackageOutputPath>`$(RepoRoot)artifacts/packages/$Name/</PackageOutputPath>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
    <NoWarn>`$(NoWarn);CS1591</NoWarn>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Umbraco.Cms.Core" />
    <PackageReference Include="Umbraco.Cms.Web.Common" />
  </ItemGroup>
  <ItemGroup>
    <Content Remove="Client\**" />
    <None Include="Client\**" Exclude="Client\node_modules\**;Client\dist\**" />
    <None Include="..\README.md" Pack="true" PackagePath="\" />
    <None Include="..\CHANGELOG.md" Pack="true" PackagePath="\" />
    <None Include="`$(RepoRoot)LICENSE" Pack="true" PackagePath="\" />
  </ItemGroup>
</Project>
"@ },
    @{ Path = Join-Path $projectDir "${Name}Constants.cs"; Content = @"
namespace $packageId;

public static class ${Name}Constants
{
    public const string PackageId = "$packageId";
    public const string PackageTitle = "$title";
    public const string AliasPrefix = "$aliasPrefix";
    public const string StaticAssetsPath = "/App_Plugins/$assetFolder/";
}
"@ },
    @{ Path = Join-Path $projectDir "I${Name}Module.cs"; Content = @"
namespace $packageId;

public interface I${Name}Module
{
    string PackageId { get; }
    string AliasPrefix { get; }
    string StaticAssetsPath { get; }
}
"@ },
    @{ Path = Join-Path $projectDir "${Name}Module.cs"; Content = @"
namespace $packageId;

public sealed class ${Name}Module : I${Name}Module
{
    public string PackageId => ${Name}Constants.PackageId;
    public string AliasPrefix => ${Name}Constants.AliasPrefix;
    public string StaticAssetsPath => ${Name}Constants.StaticAssetsPath;
}
"@ },
    @{ Path = Join-Path $projectDir "Composers/${Name}Composer.cs"; Content = @"
using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace $packageId.Composers;

public sealed class ${Name}Composer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services.AddSingleton<I${Name}Module, ${Name}Module>();
    }
}
"@ }
) | ForEach-Object { Set-Content -Path $_.Path -Value $_.Content -Encoding utf8 }

Set-Content -Path (Join-Path $clientDir 'package.json') -Encoding utf8 -Value @"
{
  "name": "$workspaceName",
  "private": true,
  "version": "0.1.0",
  "type": "module",
  "scripts": {
    "watch": "tsc && vite build --watch",
    "build": "tsc && vite build",
    "check": "tsc --noEmit",
    "lint": "eslint src --max-warnings=0",
    "test": "vitest run"
  },
  "devDependencies": {
    "@umbraco-cms/backoffice": "17.6.2",
    "eslint": "^9.34.0",
    "typescript": "^5.9.2",
    "vite": "^7.1.3",
    "vitest": "^3.2.4"
  }
}
"@

Copy-Item (Join-Path $repo 'src/Extensions/MediaOrder/UMBFY.Umbraco.MediaOrder/Client/tsconfig.json') (Join-Path $clientDir 'tsconfig.json')
Copy-Item (Join-Path $repo 'src/Extensions/MediaOrder/UMBFY.Umbraco.MediaOrder/Client/vitest.config.ts') (Join-Path $clientDir 'vitest.config.ts')

Set-Content -Path (Join-Path $clientDir 'vite.config.ts') -Encoding utf8 -Value @"
import { defineConfig } from "vite";

export default defineConfig({
  build: {
    lib: {
      entry: "src/bundle.manifests.ts",
      formats: ["es"],
      fileName: "$jsFile",
    },
    outDir: "../wwwroot/App_Plugins/$assetFolder",
    emptyOutDir: true,
    sourcemap: true,
    rollupOptions: {
      external: [/^@umbraco/, /^@umbraco-cms/],
    },
  },
});
"@

Set-Content -Path (Join-Path $clientDir 'public/umbraco-package.json') -Encoding utf8 -Value @"
{
  "id": "$packageId",
  "name": "$title",
  "version": "0.1.0",
  "allowTelemetry": true,
  "extensions": [
    {
      "name": "$Name Bundle",
      "alias": "$aliasPrefix.Bundle",
      "type": "bundle",
      "js": "/App_Plugins/$assetFolder/$jsFile.js"
    }
  ]
}
"@

Set-Content -Path (Join-Path $clientDir 'src/bundle.manifests.ts') -Encoding utf8 -Value @"
import { manifests as entrypoints } from "./entrypoints/manifest.js";

export const manifests: Array<UmbExtensionManifest> = [...entrypoints];
"@

Set-Content -Path (Join-Path $clientDir 'src/entrypoints/manifest.ts') -Encoding utf8 -Value @"
export const manifests: Array<UmbExtensionManifest> = [
  {
    name: "$Name Entrypoint",
    alias: "$aliasPrefix.Entrypoint",
    type: "backofficeEntryPoint",
    js: () => import("./entrypoint.js"),
  },
];
"@

Set-Content -Path (Join-Path $clientDir 'src/entrypoints/entrypoint.ts') -Encoding utf8 -Value @"
import type { UmbEntryPointOnInit } from "@umbraco-cms/backoffice/extension-api";

export const onInit: UmbEntryPointOnInit = (_host, _extensionRegistry) => {
};
"@

Set-Content -Path (Join-Path $clientDir 'src/bundle.manifests.test.ts') -Encoding utf8 -Value @"
import { describe, expect, it } from "vitest";
import { manifests } from "./bundle.manifests";

describe("$Name manifests", () => {
  it("registers a backoffice entry point", () => {
    const entry = manifests.find((manifest) => manifest.type === "backofficeEntryPoint");
    expect(entry?.alias).toBe("$aliasPrefix.Entrypoint");
  });
});
"@

Set-Content -Path (Join-Path $testsDir "$packageId.Tests.csproj") -Encoding utf8 -Value @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsPackable>false</IsPackable>
    <IsTestProject>true</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit" />
    <PackageReference Include="xunit.runner.visualstudio">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
    <PackageReference Include="coverlet.collector">
      <PrivateAssets>all</PrivateAssets>
      <IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>
    </PackageReference>
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\$packageId\$packageId.csproj" />
  </ItemGroup>
</Project>
"@

Set-Content -Path (Join-Path $testsDir "${Name}ModuleTests.cs") -Encoding utf8 -Value @"
using $packageId;
using $packageId.Composers;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace $packageId.Tests;

public sealed class ${Name}ModuleTests
{
    [Fact]
    public void Constants_UseStablePublicIdentity()
    {
        Assert.Equal("$packageId", ${Name}Constants.PackageId);
        Assert.Equal("$aliasPrefix", ${Name}Constants.AliasPrefix);
    }

    [Fact]
    public void Composer_ImplementsUmbracoComposerContract()
    {
        Assert.Contains(typeof(IComposer), typeof(${Name}Composer).GetInterfaces());
    }
}
"@

Set-Content -Path (Join-Path $extensionRoot 'README.md') -Encoding utf8 -Value @"
# $title

Independently installable Umbraco 17 and Umbraco 18 package.

- NuGet: ``$packageId``
- Alias prefix: ``$aliasPrefix``
- Static assets: ``/App_Plugins/$assetFolder/``
- Documentation: https://docs.umbfy.com/ (add package path when published)
- Canonical NuGet README source: https://github.com/UMBFY/UMBFY-Packages/tree/main/packages

## Support / Feedback

Bugs, suggestions, and compatibility reports:

- https://github.com/UMBFY/UMBFY-Packages/issues
"@

Set-Content -Path (Join-Path $extensionRoot 'CHANGELOG.md') -Encoding utf8 -Value @"
# Changelog

## 0.1.0

- Package foundation.
"@

Set-Content -Path (Join-Path $extensionRoot 'umbraco-marketplace.json') -Encoding utf8 -Value @"
{
  "`$schema": "https://marketplace.umbraco.com/umbraco-marketplace-schema.json",
  "AuthorDetails": { "Name": "UMBFY" },
  "Category": "Editor Tools",
  "LicenseTypes": ["Free"],
  "PackageType": "Package",
  "Title": "$title",
  "Description": "$title. Supports Umbraco 17 and Umbraco 18.",
  "VersionDependencyMode": "SemVer",
  "IssueTrackerUrl": "https://github.com/UMBFY/UMBFY-Packages/issues",
  "DocumentationUrl": "https://docs.umbfy.com/"
}
"@

Set-Content -Path (Join-Path $extensionRoot 'docs/README.md') -Encoding utf8 -Value "# $Name`n"

$webCsproj = Join-Path $repo 'src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj'
$relativeRef = "..\..\Extensions\$Name\$packageId\$packageId.csproj"
$web = [System.Xml.XmlDocument]::new()
$web.PreserveWhitespace = $true
$web.Load($webCsproj)
# StrictMode throws on property access for ItemGroups without ProjectReference children, so query by XPath.
$lastRef = @($web.SelectNodes('/Project/ItemGroup/ProjectReference'))[-1]
$ref = $web.CreateElement('ProjectReference')
$ref.SetAttribute('Include', $relativeRef)
$lastRef.ParentNode.InsertAfter($ref, $lastRef) | Out-Null
$lastRef.ParentNode.InsertAfter($lastRef.PreviousSibling.Clone(), $lastRef) | Out-Null
$web.Save($webCsproj)

$sln = Join-Path $repo 'UMBFY.Umbraco.Ecosystem.sln'
Invoke-Native -FilePath 'dotnet' -ArgumentList @('sln', $sln, 'add', (Join-Path $projectDir "$packageId.csproj"), '--solution-folder', "Extensions/$Name") -WorkingDirectory $repo
Invoke-Native -FilePath 'dotnet' -ArgumentList @('sln', $sln, 'add', (Join-Path $testsDir "$packageId.Tests.csproj"), '--solution-folder', "Extensions/$Name") -WorkingDirectory $repo

Write-Host "Created extension $Name at $extensionRoot"
Write-Host "Run npm install so the new Client workspace is linked."
