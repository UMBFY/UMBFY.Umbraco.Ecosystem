---
name: umbfy-architecture
description: Orientation for the UMBFY.Umbraco.Ecosystem monorepo. Use before designing or placing any change that spans projects, adds a project or package, moves code between Shared/Hub/extensions, touches dependency references, or when unsure where something belongs or why it is built a certain way.
---

# UMBFY architecture: where things live and why

Read [docs/architecture/ARCHITECTURE.md](../../../docs/architecture/ARCHITECTURE.md) and the ADR index
[docs/architecture/adr/README.md](../../../docs/architecture/adr/README.md) when the change is non-trivial. This skill
is the short version.

## Map

| Path | What | Rule |
| --- | --- | --- |
| `src/Extensions/<Name>/UMBFY.Umbraco.<Name>` | A published package (RCL + `Client/`) | Owns its logic. Never references Web, Core or a sibling package |
| `src/Extensions/Hub` | UMBFY section, registry, portal connection, licences, updates | Every package depends on it as NuGet only; no Hub types in package code |
| `src/Shared/UMBFY.Umbraco.Shared` | Contracts: `IUmbfyPackage`, `IUmbfyLicenseContext`, config, diagnostics, feedback, signed-licence validation | Only what 2+ packages need. Public API: changes are versioned |
| `src/Shared/Backoffice` | `@umbfy/umbraco-shared-backoffice` TS helpers | Same rule as Shared |
| `src/Platform/UMBFY.Umbraco.Web` | The validation host (Umbraco 18 default, 17 via channel) | No reusable package logic here |
| `src/Platform/UMBFY.Umbraco.Core` | Host-only logic | Packages never depend on it |
| `src/Ecosystem/*` | Commercial platform: Domain, Application, Infrastructure, Api, Portal, Admin | No Umbraco/package references; Portal/Admin call the API over HTTP |
| `deploy/docker` | Production Linux stack for a site | See `docker-deploy` skill |
| `tests/UMBFY.Umbraco.Architecture.Tests` | Boundary rules | Must stay green |

## Decision guide

- **Feature for one package?** Put it in that package. Done.
- **Two packages need the same helper/contract?** Add it to Shared (additive, minor version), implement in each package.
- **Cross-cutting runtime capability (licences, updates, diagnostics, connection)?** Shared contract + Hub implementation (ADR-0005).
- **Selling/billing/licence issuing/installations?** `src/Ecosystem` (use the `ecosystem-platform` skill).
- **A paid feature in a package?** Use the `umbfy-licensing` skill.
- **A Starter Kit block or schema change?** Use `starterkit-component` / `starterkit-schema`.
- **New package?** `scripts/New-Extension.ps1 -Name <Name>`, then follow [NEW-EXTENSION.md](../../../docs/development/NEW-EXTENSION.md); add a Hub NuGet dependency `[1.0.0,2.0.0)` and Shared `[1.1.0,2.0.0)`, register an `IUmbfyPackage`.

## Non-negotiables

- Public packages target Umbraco 17 APIs with range `[17.0.0,19.0.0)` and must pass on both channels (ADR-0003).
- Backoffice UI: Lit + TS + Vite into `wwwroot/App_Plugins/UMBFY.<Name>/`; `@umbraco*` stays external (ADR-0004).
- Render paths never call third parties synchronously (ADR-0015).
- Nothing secret in the repo: no private keys, PEMs, connection strings, `deploy/docker/.env` or `deploy/docker/secrets/`.
- If a change contradicts an ADR, write a superseding ADR in the same PR.
