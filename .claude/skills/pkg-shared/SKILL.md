---
name: pkg-shared
description: Working on UMBFY.Umbraco.Shared (src/Shared) or @umbfy/umbraco-shared-backoffice: the public contracts every package and the Hub use (package registry, configuration, diagnostics, support, feedback, ratings, licensing and signed-licence validation, ecosystem client). Use before adding or changing any Shared type.
---

# UMBFY Shared contracts

`UMBFY.Umbraco.Shared` is a **published package** that every UMBFY package and the platform reference
(`[1.1.0,2.0.0)`). Every public type is API for all of them.

## Contents (`src/Shared/UMBFY.Umbraco.Shared/`)

| Folder | Contracts |
| --- | --- |
| `PackageRegistry/` | `IUmbfyPackage`, `IUmbfyPackageRegistry`, `UmbfyPackageInfo`, capabilities, status, version |
| `Configuration/` | `IUmbfyPackageConfigurationProvider`, field/definition/validation types, `UmbfyOptionsOverrideStore` |
| `Diagnostics/` | `IUmbfyPackageDiagnosticsProvider`, snapshot, `UmbfyDiagnosticsSanitizer` |
| `Licensing/` | `IUmbfyLicenseContext`, `IUmbfyFallbackLicenseContext`, `UmbfyLicenseInfo`, `Entitlements/` (RS256 validator, payload, hosts, entitlement service, key writer) |
| `Ecosystem/` | `IUmbfyEcosystemClient`, options, submission results |
| `Support/`, `Feedback/`, `Ratings/`, `Health/` | Support info, feedback submission/validation, ratings, health reports |
| `DependencyInjection/` | `UmbfyPackageServiceCollectionExtensions` (how a package registers itself) |

## Rules

1. Add to Shared only what **two or more** packages (or Hub + packages) need. Package-specific logic stays in the package.
2. No Umbraco-version-specific APIs, no UI, no design system, no dependency on Hub or any package.
3. **Additive only within 1.x**: new types, new optional members with defaults. Never remove/rename/re-type a public
   member; never change an enum's numeric values. Breaking = Shared 2.0 + Hub 2.0 + every package, planned as an ADR.
4. Version bump order for a release: Shared → Hub → packages. Packages must not reference an unpublished Shared.
5. Licensing types are security-sensitive: changes need tests for tampered payloads, wrong key id, expiry and host rules.

## Tests

- Shared behaviour is exercised through Hub and package tests plus `tests/UMBFY.Umbraco.Architecture.Tests`.
- Run the Hub tests and at least one consumer package's tests on both channels after any Shared change.
- `scripts/Validate-ReleaseDependencies.ps1` checks version ranges before a release.
