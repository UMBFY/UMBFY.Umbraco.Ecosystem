# ADR-0001: One monorepo, independently published packages

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded; in force since the repository was created)
- **Scope:** Repository

## Context

UMBFY ships several Umbraco packages (Hub, Starter Kit, Environment Manager, Content Guard, Collaboration,
Media Order) plus a commercial platform. They share contracts, a validation host and CI, but customers install them
one at a time from NuGet and the Umbraco Marketplace.

## Decision

- Develop everything in `UMBFY.Umbraco.Ecosystem`: packages under `src/Extensions/<Name>`, shared contracts under
  `src/Shared`, the validation host under `src/Platform`, the commercial platform under `src/Ecosystem`.
- Publish each package on its own as `UMBFY.Umbraco.<Name>`. There is **no** umbrella NuGet package.
- Every extension follows the same layout: `UMBFY.Umbraco.<Name>/` (Razor Class Library + `Client/`), `tests/`,
  `docs/`, `README.md`, `CHANGELOG.md`, `umbraco-marketplace.json`. New ones come from `scripts/New-Extension.ps1`.
- Identity per package: NuGet id = assembly = root namespace `UMBFY.Umbraco.<Name>`; static assets under
  `/App_Plugins/UMBFY.<Name>/`; backoffice aliases prefixed `Umbfy.<Name>` / `UMBFY.<Name>.`.
- Consumer docs and the issue tracker live in `UMBFY/UMBFY-Packages` and docs.umbfy.com; this repo holds source,
  contributor docs and CI.

## Consequences

- One PR can change a Shared contract and every package that uses it, validated together on one host.
- Package boundaries must be policed (ADR-0002), or the monorepo turns into one entangled product.
- Release tooling is per package (ADR-0006).

## Enforced by

- `scripts/New-Extension.ps1`, `scripts/Pack-Extension.ps1`, `scripts/Validate-Package.ps1`
- [docs/development/NEW-EXTENSION.md](../../development/NEW-EXTENSION.md), [docs/packages/README.md](../../packages/README.md)
