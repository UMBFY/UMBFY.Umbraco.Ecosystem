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

### Amendment 2026-12-27: one UMBFY section for every package

Each package with its own top-level section filled the top bar with long names. There is now **one** item, **UMBFY**,
with a side navigation like Settings: Dashboard, a group per package, and Account (packages, licences, settings, support).

- A package keeps its own `section` manifest and registers one manifest of type `umbfyPackageNavigation` next to it:
  `meta.label`, `meta.section` (its section alias) and `meta.items` (`label`, `icon`, `path`, optional `heading` and
  `requiresSection`). It is data only, copied and not imported, so the rule "no Hub types in packages" stands.
- The Hub shows that section's element inside `/umbraco/section/umbfy/<section pathname>` with its own section context,
  so the package's `sectionView`s and conditions stay as they are. It sets `umbfyHosted = true` on the element, which then
  leaves out its own navigation.
- A package without a section, with dashboards in Content or Settings (Content Guard, Property Rules), gives
  `meta.pathname` and names the `dashboard` of each item. `meta.section` is then the section those dashboards are in: it
  stays the permission. The Hub shows the dashboard at `/umbraco/section/umbfy/<pathname>/<path>` and takes its tab out of
  that section. Someone without an UMBFY item in the top bar (neither the Hub nor a package's own section) keeps the tab.
- The Starter Kit does the same for its management pages: Form submissions, Licence and Installation. Setting up a website
  is work on content, so Starter Sites and Getting Started stay tabs in Content.
- Property Rules stays free of the Hub (ADR-0019): the manifest is data that nothing reads without a Hub.
- **The section alias stays the permission.** User groups and the server's checks do not change: someone sees exactly the
  packages their group may open. The Hub's own pages need the Hub section, which also allows changing Hub settings; for
  someone without it their first package gives the UMBFY item its place, and no access is added.
- Old addresses (`/umbraco/section/<pathname>/…`) lead to the new ones, also from links in other packages.
- A package without the manifest, or with a Hub older than 1.1.0, keeps its own section in the top bar.

## Consequences

- A new package page belongs in the UMBFY section. Tools used while editing (workspace views, header apps, Media views)
  stay where the content is.

- A new cross-cutting capability is a Shared contract plus a Hub implementation, never a package-to-package call.
- Uninstall order for customers: packages first, Hub last.

## Enforced by

- `tests/UMBFY.Umbraco.Architecture.Tests/DependencyBoundaryTests.cs` (no Hub types in packages)
- `src/Extensions/Hub/UMBFY.Umbraco.Hub/Composers/HubComposer.cs` (`TryAdd` registrations packages can rely on)
- `src/Extensions/Hub/UMBFY.Umbraco.Hub/Client/src/shell/navigation.test.ts` (who sees what, old addresses)
- `scripts/Validate-ReleaseDependencies.ps1`
