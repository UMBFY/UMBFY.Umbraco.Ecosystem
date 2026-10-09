# Starter Kit testing

## Unit / architecture

| Project | Coverage |
| --- | --- |
| `UMBFY.Umbraco.StarterKit.Tests` | Design system, theme engine, property editors/auth, **asset pipeline** (compile/minify/hash/storage/publish/rollback/preview/CDN/2-node shared-store), bootstrap, Umbraco 18 metadata |
| `UMBFY.Umbraco.StarterKit.ArchitectureTests` | Assembly dependency boundaries, module registration |
| `UMBFY.Umbraco.StarterKit.Umbraco17.Tests` | Umbraco 17 channel metadata / composer compatibility |

## Packaging

```powershell
.\scripts\Pack-Extension.ps1 -Name StarterKit
.\scripts\Validate-Package.ps1 -Name StarterKit
```

## Clean consumer installation (NuGet smoke)

```powershell
.\scripts\Validate-StarterKit-CleanInstall.ps1 -UmbracoMajor Both
```

Creates temporary hosts outside the monorepo, restores the packed nupkg from a local feed, builds against Umbraco 17.6.2 and 18.1.1, and smoke-checks package identity + static web assets. This is **not** a CMS RuntimeLevel proof.

## Clean CMS installation (SK-00.1)

```powershell
.\scripts\Pack-Extension.ps1 -Name Shared
.\scripts\Pack-Extension.ps1 -Name StarterKit
$env:UMBFY_SK001_ADMIN_PASSWORD = '…'
.\scripts\Validate-StarterKitCmsInstall.ps1 -UmbracoMajor Both
```

Provisions isolated SQLite databases under `artifacts/starter-kit/runs/`, boots real Umbraco hosts (vanilla + Starter Kit installed) for channels 17 and 18, verifies `RuntimeLevel.Run`, backoffice auth, absence of third-party Clean schema, theme/component registration, static assets, and restart persistence. Full design: [CLEAN-VALIDATION.md](./CLEAN-VALIDATION.md).

## Ecosystem regression

```powershell
dotnet test UMBFY.Umbraco.Ecosystem.sln -c Release --filter "FullyQualifiedName!~SqlServerPersistenceTests"
```
