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

`scripts/Validate-ReleaseDependencies.ps1` refuses an extension release unless Shared and Hub are declared with the
public ranges and are already on nuget.org. `scripts/Validate-Package.ps1` checks the same ranges in the nuspec.

## Uninstalling

NuGet keeps transitive dependencies: removing every UMBFY package leaves `UMBFY.Umbraco.Hub` installed. Remove it
last.

## Package-specific

- Redis and other host infrastructure used by sibling packages remain package-specific.
