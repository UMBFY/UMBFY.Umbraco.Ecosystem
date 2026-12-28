# ADR-0002: Layered dependency boundaries, enforced by tests

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded; in force since the repository was created, Ecosystem rules added with the platform)
- **Scope:** Repository

## Context

Independently installed packages break at the customer if they reference each other, the validation host, or an
unpublished assembly. The commercial platform must likewise stay free of Umbraco and package code.

## Decision

```text
Web -> Core, Shared, Extensions (incl. Hub)      Core -> Shared
Extension -> Shared (contracts)                  Extension -> Hub (NuGet dependency only, no Hub types)
Hub -> Shared
Extension -/-> Web, Core, sibling extensions     Shared -/-> Web, extensions      Core -/-> Web

Ecosystem.Api -> Application, Infrastructure, Shared
Ecosystem.Infrastructure -> Application, Domain  Ecosystem.Application -> Domain, Shared
Ecosystem.Domain -> nothing (no EF Core, Umbraco or Hub)
Ecosystem.* -/-> Umbraco extension packages, Web, Core
```

- Package-specific logic stays in its package. Something moves to Shared only when **two or more** packages need it,
  and Shared stays a contracts/helpers library, not a design system.
- Reusable package logic never lives in `UMBFY.Umbraco.Web` (it is only the validation host).

## Consequences

- Cross-package features go through Shared contracts (for example `IUmbfyPackage`, `IUmbfyLicenseContext`) and are
  discovered at runtime, never by referencing the other package.
- Adding a Shared type is a public API change for every package (see ADR-0005 for versioning).

## Enforced by

- `tests/UMBFY.Umbraco.Architecture.Tests/DependencyBoundaryTests.cs`
- `tests/UMBFY.Umbraco.Architecture.Tests/EcosystemBoundaryTests.cs`
- Per-package architecture tests, e.g. `src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.ArchitectureTests`
- PR template "Dependency boundaries" checklist (`.github/pull_request_template.md`)
