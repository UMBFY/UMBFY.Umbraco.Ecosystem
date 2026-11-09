# ADR-0005: The Hub is the shared shell; packages talk to it through Shared contracts

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded; Hub in all packages since Hub 1.0.0 / PR #283)
- **Scope:** Hub, Shared, every package

## Context

Each package needs the same things: a place in the backoffice, licence state, update checks, diagnostics, feedback
and a connection to the UMBFY platform. Building them per package duplicates code; referencing a central assembly
directly would couple packages to each other.

## Decision

- `UMBFY.Umbraco.Hub` provides the **UMBFY** backoffice section, the package registry UI, "Connect UMBFY Account",
  licence and update sync with the platform, heartbeat, diagnostics and feedback.
- Every package depends on Hub **as a NuGet dependency only** (`[1.0.0,2.0.0)`), so installing any package installs
  Hub. Package code never uses Hub types.
- Packages participate through `UMBFY.Umbraco.Shared` contracts (`[1.1.0,2.0.0)`):
  `IUmbfyPackage` (registry), `IUmbfyPackageConfigurationProvider`, `IUmbfyPackageDiagnosticsProvider`,
  `IUmbfyPackageSupportProvider`, `IUmbfyLicenseContext`.
- A package ships a stand-in licence context implementing `IUmbfyFallbackLicenseContext`; the Hub replaces it with
  `CachedUmbfyLicenseContext` (portal licences, offline cache) when installed.
- Without a portal connection the Hub uses `LocalUmbfyEcosystemClient`: nothing is sent anywhere and free
  capabilities keep working. Connected, it uses `HttpUmbfyEcosystemClient` (`/api/ecosystem/v1`).
- Versioning: Hub `1.x` works with packages `1.x` that implement the Shared contracts. Additive fields and
  capabilities stay minor; breaking a Shared contract or the Hub shell is a major bump. Publish Shared before Hub,
  and Hub/Shared before any package that needs the new version.

## Consequences

- A new cross-cutting capability is a Shared contract plus a Hub implementation, never a package-to-package call.
- Uninstall order for customers: packages first, Hub last.

## Enforced by

- `tests/UMBFY.Umbraco.Architecture.Tests/DependencyBoundaryTests.cs` (no Hub types in packages)
- `src/Extensions/Hub/UMBFY.Umbraco.Hub/Composers/HubComposer.cs` (`TryAdd` registrations packages can rely on)
- `scripts/Validate-ReleaseDependencies.ps1`
