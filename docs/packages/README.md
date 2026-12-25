# Package guides

This repository (**UMBFY.Umbraco.Ecosystem**) is the development monorepo. **Public** consumer documentation, NuGet package README sources, and the shared issue tracker live in [UMBFY-Packages](https://github.com/UMBFY/UMBFY-Packages) and on [docs.umbfy.com](https://docs.umbfy.com).

Published packages are independently installable from NuGet and listed on the Umbraco Marketplace. Consumers do not need this monorepo or Node.js.

## Start here: per-package quick starts

One page per package — install, first run, where it appears in the backoffice, the settings that matter, and the
problems people actually hit. Written for whoever is setting the package up.

| Package | Quick start | Published to nuget.org |
| --- | --- | --- |
| UMBFY Hub | [Hub/QUICKSTART.md](Hub/QUICKSTART.md) | Not yet |
| Content Guard | [ContentGuard/QUICKSTART.md](ContentGuard/QUICKSTART.md) | Yes |
| Collaboration | [Collaboration/QUICKSTART.md](Collaboration/QUICKSTART.md) | Yes |
| Media Order | [MediaOrder/QUICKSTART.md](MediaOrder/QUICKSTART.md) | Yes |
| Environment Manager | [EnvironmentManager/QUICKSTART.md](EnvironmentManager/QUICKSTART.md) | Not yet (release candidate) |
| Starter Kit | [StarterKit/QUICKSTART.md](StarterKit/QUICKSTART.md) | Not yet (pre-release) |
| Property Rules | [PropertyRules/README.md](PropertyRules/README.md) | Not yet (pre-release) |

**Property Rules is the exception to the line below**: it is free and standalone, depends on
no UMBFY package, and needs no account or licence key. See its
[README](PropertyRules/README.md), [delivery status](PropertyRules/STATUS.md) and
[delivery report](PropertyRules/DELIVERY-REPORT.md).

Every other UMBFY package depends on Hub, so installing any of them installs Hub — read the
[Hub quick start](Hub/QUICKSTART.md) first, especially the step about granting the **UMBFY** section to a user group.

These pages are the authored source for the consumer-facing getting-started content; publishing them to
docs.umbfy.com is a separate step in [UMBFY-Packages](https://github.com/UMBFY/UMBFY-Packages).

## Planned packages (not published)

- **ContentStudio** (`UMBFY.Umbraco.ContentStudio`) — [architecture, backoffice wireframes, delivery and QA plan](ContentStudio/README.md). Independent Umbraco 17/18 package; M0 foundation only ([source](../../src/Extensions/ContentStudio/README.md): Hub registration and a status dashboard), no NuGet release or Marketplace listing yet. See [ADR-0018](../architecture/adr/0018-content-generation-schema-driven-byok.md) (Proposed).

## Packages

| Package | NuGet | Marketplace title | Source | Public docs | NuGet README source |
| --- | --- | --- | --- | --- | --- |
| Media Order | `UMBFY.Umbraco.MediaOrder` | Media Order for Umbraco | [`src/Extensions/MediaOrder`](../../src/Extensions/MediaOrder) | [docs.umbfy.com/media-order](https://docs.umbfy.com/media-order/) | [UMBFY-Packages/packages/…](https://github.com/UMBFY/UMBFY-Packages/blob/main/packages/UMBFY.Umbraco.MediaOrder/README.md) |
| Collaboration | `UMBFY.Umbraco.Collaboration` | UMBFY Collaboration for Umbraco | [`src/Extensions/Collaboration`](../../src/Extensions/Collaboration) | [docs.umbfy.com/collaboration](https://docs.umbfy.com/collaboration/) | [UMBFY-Packages/packages/…](https://github.com/UMBFY/UMBFY-Packages/blob/main/packages/UMBFY.Umbraco.Collaboration/README.md) |
| Content Guard | `UMBFY.Umbraco.ContentGuard` | UMBFY Content Guard | [`src/Extensions/ContentGuard`](../../src/Extensions/ContentGuard) | [docs.umbfy.com/content-guard](https://docs.umbfy.com/content-guard/) | [UMBFY-Packages/packages/…](https://github.com/UMBFY/UMBFY-Packages/blob/main/packages/UMBFY.Umbraco.ContentGuard/README.md) |
| Environment Manager | `UMBFY.Umbraco.EnvironmentManager` | UMBFY Environment Manager | [`src/Extensions/EnvironmentManager`](../../src/Extensions/EnvironmentManager) | [docs.umbfy.com/environment-manager](https://docs.umbfy.com/environment-manager/) | [package README](../../src/Extensions/EnvironmentManager/README.md) |
| Starter Kit | `UMBFY.Umbraco.StarterKit` | UMBFY Starter Kit for Umbraco | [`src/Extensions/StarterKit`](../../src/Extensions/StarterKit) | [docs/packages/StarterKit](StarterKit/README.md) | [package README](../../src/Extensions/StarterKit/README.md) |
| Property Rules | `UMBFY.Umbraco.PropertyRules` | UMBFY Property Rules | [`src/Extensions/PropertyRules`](../../src/Extensions/PropertyRules) | [docs/packages/PropertyRules](PropertyRules/README.md) | [package README](../../src/Extensions/PropertyRules/README.md) |

Deep consumer docs ship on docs.umbfy.com. The same NuGet README text is packed into each nupkg (`PackageReadmeFile` ← `src/Extensions/<Name>/README.md`, synced from UMBFY-Packages).

Contributor-oriented Media Order notes in this monorepo: [MediaOrder](MediaOrder/README.md).

## Issues, bugs, and suggestions

Use the shared packages issue tracker for all published UMBFY Umbraco packages:

**https://github.com/UMBFY/UMBFY-Packages/issues**

Use it for:

- Bugs and regressions
- Compatibility reports (Umbraco / .NET)
- Feature suggestions
- Marketplace / NuGet listing feedback

Do **not** file product feedback against this monorepo’s issue tracker by default. This Ecosystem repo is for package development, validation, and contributor PRs.

Each Marketplace listing’s `IssueTrackerUrl` and each package README **Support / Feedback** section point at the same tracker. Each Marketplace `DocumentationUrl` points at docs.umbfy.com.

## How this repo relates to packages

| Concern | Where |
| --- | --- |
| Source code & CI | This monorepo |
| Canonical NuGet README text | [UMBFY-Packages/packages](https://github.com/UMBFY/UMBFY-Packages/tree/main/packages) → copied to `src/Extensions/<Name>/README.md` |
| Consumer install / README on nuget.org | Packed from `src/Extensions/<Name>/README.md` |
| Full public docs | [docs.umbfy.com](https://docs.umbfy.com) (source: UMBFY-Packages `docs/`) |
| Marketplace listing metadata | `src/Extensions/<Name>/umbraco-marketplace.json` (`IssueTrackerUrl`, `DocumentationUrl`, description, tags) |
| Product issues / suggestions | [UMBFY-Packages issues](https://github.com/UMBFY/UMBFY-Packages/issues) |
| Contributor workflow | [CONTRIBUTING.md](../../CONTRIBUTING.md), [Development](../development/DEVELOPMENT.md) |
| Publishing | [Releasing](../publishing/RELEASING.md), [NuGet](../publishing/NUGET.md), [Marketplace](../publishing/MARKETPLACE.md), [SUPPORT.md](../publishing/SUPPORT.md) |
