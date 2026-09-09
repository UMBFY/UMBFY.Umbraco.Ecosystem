# UMBFY Ecosystem overview

**UMBFY Ecosystem** (UMBFY Enterprise) is the monorepo that develops and validates Umbraco backoffice packages before they are published independently to NuGet and the Umbraco Marketplace.

## What it contains

| Layer | Path | Role |
| --- | --- | --- |
| Validation host | `src/Platform/UMBFY.Umbraco.Web` | Real Umbraco site used to exercise packages together (18 by default; 17 via `-p:UmbracoChannel=17`) |
| Host logic | `src/Platform/UMBFY.Umbraco.Core` | Host-only business logic (packages must not depend on this) |
| Shared helpers | `src/Shared` | Small shared .NET / TypeScript helpers used by more than one package |
| Extensions | `src/Extensions/<Name>` | Independently packable Razor Class Library packages |

There is **no** ecosystem NuGet package. Each extension publishes on its own (`UMBFY.Umbraco.<Name>`).

## Current packages

| Package | Purpose |
| --- | --- |
| [Media Order](../packages/MediaOrder/README.md) | Newest-first Media listing with Name / Upload Date / File Size sorting |
| [Collaboration](../../src/Extensions/Collaboration/README.md) | Real-time presence, editing awareness, and conflict prevention |
| [Content Guard](../../src/Extensions/ContentGuard/README.md) | Where Used, Safe Delete, Publish Guard, Content Health, Impact |

Full index: [packages/README.md](../packages/README.md).

## Support

Bugs, suggestions, and compatibility reports for published packages:

**https://github.com/UMBFY/UMBFY-Packages/issues**

See [Support](../publishing/SUPPORT.md).
| [Collaboration](../../src/Extensions/Collaboration/README.md) | Real-time presence, editing awareness, and conflict prevention |

Content Guard is developed on `package/umbfy-content-guard` and joins this list when merged.

Full index: [packages/README.md](../packages/README.md).

## Support

Bugs, suggestions, and compatibility reports for published packages:

**https://github.com/UMBFY/UMBFY-Packages/issues**

See [Support](../publishing/SUPPORT.md).

## Lifecycle

```text
feature branch → develop (validate) → main (release-ready) → tag <Name>/vX.Y.Z → NuGet + GitHub Release
```

See [Releasing](../publishing/RELEASING.md) for the exact tag and CI flow.

## Audience

| Audience | Start here |
| --- | --- |
| Package consumers (site builders) | [packages/MediaOrder](../packages/MediaOrder/README.md) |
| Contributors | [Development](../development/DEVELOPMENT.md) |
| Release managers | [Releasing](../publishing/RELEASING.md) |
