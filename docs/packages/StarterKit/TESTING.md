# Starter Kit testing

## Unit / architecture

| Project | Coverage |
| --- | --- |
| `UMBFY.Umbraco.StarterKit.Tests` | Design system, theme engine, component registry, bootstrap, CSS generator, Umbraco 18 metadata |
| `UMBFY.Umbraco.StarterKit.ArchitectureTests` | Assembly dependency boundaries, module registration |
| `UMBFY.Umbraco.StarterKit.Umbraco17.Tests` | Umbraco 17 channel metadata / composer compatibility |

## Packaging

```powershell
.\scripts\Pack-Extension.ps1 -Name StarterKit
.\scripts\Validate-Package.ps1 -Name StarterKit
```

## Clean consumer installation

```powershell
.\scripts\Validate-StarterKit-CleanInstall.ps1 -UmbracoMajor Both
```

Creates temporary hosts under `artifacts/sk00-clean-install/` (gitignored), restores the packed nupkg from a local feed, builds against Umbraco 17.6.2 and 18.1.1, and smoke-checks package identity + static web assets.

## Ecosystem regression

```powershell
dotnet test UMBFY.Umbraco.Ecosystem.sln -c Release --filter "FullyQualifiedName!~SqlServerPersistenceTests"
```
