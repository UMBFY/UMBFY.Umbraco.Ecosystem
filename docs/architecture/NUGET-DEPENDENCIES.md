# UMBFY NuGet dependency architecture

## Dependency graph

```text
UMBFY.Umbraco.Shared (1.1.0)
  └─ Microsoft.Extensions.DependencyInjection.Abstractions

UMBFY.Umbraco.Hub (1.0.0)
  ├─ UMBFY.Umbraco.Shared [1.1.0,2.0.0)
  └─ Umbraco.Cms.* [17.0.0,19.0.0)

UMBFY.Umbraco.Collaboration / ContentGuard / EnvironmentManager / MediaOrder / StarterKit
  ├─ UMBFY.Umbraco.Shared [1.1.0,2.0.0)
  ├─ UMBFY.Umbraco.Hub [1.0.0,2.0.0)
  └─ Umbraco.Cms.* [17.0.0,19.0.0) (+ package-specific deps)
```

Installing any UMBFY package installs the **UMBFY Hub**: the UMBFY backoffice section, the portal connection
("Connect UMBFY Account"), licences and update checks. The Hub only contacts the UMBFY portal once it is configured
(`UMBFY:Ecosystem`) and connected, so Free capabilities need no portal connection.

## How the dependency is declared

- Each extension `.csproj` has `ProjectReferences` to Shared and Hub; `dotnet pack` turns them into NuGet dependencies.
  Do not add `ReferenceOutputAssembly="false"`: that drops Hub from the nuspec.
- `scripts/Pack-Extension.ps1` rewrites the packed minimum versions to the public ranges in `scripts/common.ps1`
  (`$UmbfySharedDependencyRange`, `$UmbfyHubDependencyRange`, mirrored in `Directory.Build.targets`).
  A package that uses newer contracts gets its own minimum there (`…ByPackage`). Set it in the same change that starts to use
  them: NuGet installs the lowest version a package accepts.
- Shared keeps `AssemblyVersion` at the lowest Shared that any package accepts, whatever its package version is. .NET does not
  load an assembly older than the one a package was built against, so a higher number stops the site from starting.
- Package code uses Shared contracts only (`IUmbfyLicenseContext`, `IUmbfyLicenseRefresher`, `AddUmbfyPackage<T>`).
  `tests/UMBFY.Umbraco.Architecture.Tests` fails when a package references a Hub type, or when a package `.csproj`
  stops declaring the Hub dependency.
- A package's stand-in licence context implements `IUmbfyFallbackLicenseContext`; the Hub replaces it whichever
  composer runs first.

## Publish order

1. `Shared/v1.1.0`
2. `Hub/v1.0.0`
3. Extensions (`Collaboration/v1.1.0`, `ContentGuard/v1.1.0`, `MediaOrder/v0.2.0`, `EnvironmentManager/…`, `StarterKit/…`)
4. Content Studio: `ContentStudio.AI.Abstractions/v0.3.1`, then `ContentStudio/…`, `ContentStudio.AI.OpenAI/…`,
   `ContentStudio.AI.OpenAICompatible/…` and `ContentStudio.AI.OpenRouter/…`

`scripts/Validate-ReleaseDependencies.ps1` refuses a release unless the UMBFY packages it needs are declared with the
right versions and are already on nuget.org. `scripts/Validate-Package.ps1` checks the same versions in the nuspec.
`Get-UmbfyRequiredDependency` in `scripts/common.ps1` lists them for both.

## Uninstalling

NuGet keeps transitive dependencies: removing every UMBFY package leaves `UMBFY.Umbraco.Hub` installed. Remove it
last.

## Package-specific

- Redis and other host infrastructure used by sibling packages remain package-specific.
- Content Studio AI family (independently versioned):

```text
UMBFY.Umbraco.ContentStudio.AI.Abstractions (0.3.1)
  └─ Microsoft.Extensions.DependencyInjection.Abstractions

UMBFY.Umbraco.ContentStudio (0.4.1)
  ├─ UMBFY.Umbraco.Shared [1.1.0,2.0.0)
  ├─ UMBFY.Umbraco.Hub [1.0.0,2.0.0)
  ├─ UMBFY.Umbraco.ContentStudio.AI.Abstractions 0.3.1
  └─ Umbraco.Cms.* [17.0.0,19.0.0)

UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible (0.1.0)
  ├─ UMBFY.Umbraco.ContentStudio.AI.Abstractions 0.3.1
  └─ Umbraco.Cms.Core [17.0.0,19.0.0)

UMBFY.Umbraco.ContentStudio.AI.OpenRouter (0.1.0)
  ├─ UMBFY.Umbraco.ContentStudio.AI.Abstractions 0.3.1
  └─ Umbraco.Cms.Core [17.0.0,19.0.0)

UMBFY.Umbraco.ContentStudio.AI.OpenAI (0.1.1)
  ├─ UMBFY.Umbraco.ContentStudio.AI.Abstractions 0.3.1
  └─ Umbraco.Cms.Core [17.0.0,19.0.0)
```

  The AI packages live in the folder of Content Studio, but are packed and released under their own name:
  `scripts/Pack-Extension.ps1 -Name ContentStudio.AI.OpenAI`, tag `ContentStudio.AI.OpenAI/v…`. The script sets the
  dependency on AI.Abstractions to **0.3.1**, whatever `-Version` the packed package gets.
  `scripts/Validate-ContentStudio-CleanInstall.ps1` installs the packed files in a new Umbraco 17 and 18 site.
