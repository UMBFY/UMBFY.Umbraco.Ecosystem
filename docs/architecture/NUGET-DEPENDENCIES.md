# UMBFY NuGet dependency architecture

## Final dependency graph (RC)

```text
UMBFY.Umbraco.Shared (1.0.0)
  └─ Microsoft.Extensions.DependencyInjection.Abstractions

UMBFY.Umbraco.Hub (1.0.0-rc.1)
  ├─ UMBFY.Umbraco.Shared [1.0.0,2.0.0)
  └─ Umbraco.Cms.* [17.0.0,19.0.0)

UMBFY.Umbraco.EnvironmentManager (1.0.0-rc.1)
  ├─ UMBFY.Umbraco.Shared [1.0.0,2.0.0)
  └─ Umbraco.Cms.* [17.0.0,19.0.0)

UMBFY.Umbraco.Collaboration / ContentGuard / MediaOrder
  ├─ UMBFY.Umbraco.Shared [1.0.0,2.0.0)
  └─ Umbraco.Cms.* [17.0.0,19.0.0) (+ package-specific deps)
```

Hub is **optional** for Environment Manager Free capabilities. Install Hub beside an extension when the shared UMBFY backoffice shell is desired.

## Root cause of NU1101

Packing Environment Manager previously projected `ProjectReference`s to:

- `UMBFY.Umbraco.Shared` (not published; Shared was not packable by default)
- `UMBFY.Umbraco.Hub` (packable but not published)

Independent consumer restores then failed with `NU1101` for both IDs.

## Publish order

1. `Shared/v1.0.0`
2. `Hub/v1.0.0-rc.1` (optional shell)
3. `EnvironmentManager/v1.0.0-rc.1` (or later immutable prerelease if `rc.1` already exists)

Release workflow refuses to publish an extension when `UMBFY.Umbraco.Shared` is missing from nuget.org (or when Hub appears as a mandatory dependency).

## Intentionally optional

- `UMBFY.Umbraco.Hub` — optional integration / shell
- Redis and other host infrastructure used by sibling packages remain package-specific
