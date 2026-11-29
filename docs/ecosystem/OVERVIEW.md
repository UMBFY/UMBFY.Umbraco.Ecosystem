# UMBFY Ecosystem overview

**UMBFY Ecosystem** (UMBFY Enterprise) is the monorepo that develops and validates the UMBFY Umbraco packages and
the commercial platform that sells and licenses them. Packages are published independently to NuGet and the Umbraco
Marketplace; the platform is deployed as its own services.

## What it contains

| Layer | Path | Role |
| --- | --- | --- |
| Validation host | `src/Platform/UMBFY.Umbraco.Web` | Real Umbraco site used to exercise packages together (18 by default; 17 via `-p:UmbracoChannel=17`) |
| Host logic | `src/Platform/UMBFY.Umbraco.Core` | Host-only business logic (packages must not depend on this) |
| Shared | `src/Shared` | `UMBFY.Umbraco.Shared` contracts (registry, licensing, diagnostics) and the shared backoffice helpers |
| Extensions | `src/Extensions/<Name>` | Independently packable Razor Class Library packages, including the Hub |
| Commercial platform | `src/Ecosystem` | API, customer Portal and operator Admin: catalogue, billing, licences, installations, support. Portal and Admin share one design system, `UMBFY.Ecosystem.Ui` (tokens, light/dark theme, layout shell, tag helpers) |

There is **no** umbrella NuGet package. Each extension publishes on its own (`UMBFY.Umbraco.<Name>`).

Architecture and the decisions behind it: [ARCHITECTURE.md](../architecture/ARCHITECTURE.md) and
[ADRs](../architecture/adr/README.md).

## Current packages

| Package | Purpose |
| --- | --- |
| [Hub](../../src/Extensions/Hub/README.md) | The UMBFY backoffice section: package registry, portal connection, licences, update checks. Every package installs it |
| [Starter Kit](../packages/StarterKit/README.md) | Website-building foundation: Block Grid components, Theme Designer, header/footer builders, starter sites, licensed plans |
| [Environment Manager](../../src/Extensions/EnvironmentManager/README.md) | Compare, plan, approve, promote, verify and recover schema across environments |
| [Content Guard](../../src/Extensions/ContentGuard/README.md) | Where Used, Safe Delete, Publish Guard, Content Health, Impact |
| [Collaboration](../../src/Extensions/Collaboration/README.md) | Real-time presence, editing awareness, and conflict prevention |
| [Media Order](../packages/MediaOrder/README.md) | Newest-first Media listing with Name / Upload Date / File Size sorting |

Full index: [packages/README.md](../packages/README.md).

## Lifecycle

```text
feature branch → develop (validate) → main (release-ready) → tag <Name>/vX.Y.Z → NuGet + GitHub Release
```

See [Releasing](../publishing/RELEASING.md) for the exact tag and CI flow.

## Audience

| Audience | Start here |
| --- | --- |
| Package consumers (site builders) | [packages/README.md](../packages/README.md) |
| Contributors (people and AI assistants) | [CLAUDE.md](../../CLAUDE.md), [Development](../development/DEVELOPMENT.md), [ADRs](../architecture/adr/README.md) |
| Release managers | [Releasing](../publishing/RELEASING.md) |
| Operators of the platform | [Production operations](PRODUCTION-OPERATIONS.md), [runbooks](../runbooks/README.md) |
| Onboarding and licensing a site | [Licensing an installation](LICENSING-AN-INSTALLATION.md) |

## Support

Bugs, suggestions, and compatibility reports for published packages:

**https://github.com/UMBFY/UMBFY-Packages/issues**

See [Support](../publishing/SUPPORT.md).
