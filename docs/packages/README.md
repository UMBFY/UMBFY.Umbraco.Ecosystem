# Package guides

This repository (**UMBFY.Umbraco.Ecosystem**) is the development monorepo. **Public** consumer documentation, NuGet package README sources, and the shared issue tracker live in [UMBFY-Packages](https://github.com/UMBFY/UMBFY-Packages) and on [docs.umbfy.com](https://docs.umbfy.com).

Published packages are independently installable from NuGet and listed on the Umbraco Marketplace. Consumers do not need this monorepo or Node.js.

## Packages

| Package | NuGet | Marketplace title | Source | Public docs | NuGet README source |
| --- | --- | --- | --- | --- | --- |
| Media Order | `UMBFY.Umbraco.MediaOrder` | Media Order for Umbraco | [`src/Extensions/MediaOrder`](../../src/Extensions/MediaOrder) | [docs.umbfy.com/media-order](https://docs.umbfy.com/media-order/) | [UMBFY-Packages/packages/…](https://github.com/UMBFY/UMBFY-Packages/blob/main/packages/UMBFY.Umbraco.MediaOrder/README.md) |
| Collaboration | `UMBFY.Umbraco.Collaboration` | UMBFY Collaboration for Umbraco | [`src/Extensions/Collaboration`](../../src/Extensions/Collaboration) | [docs.umbfy.com/collaboration](https://docs.umbfy.com/collaboration/) | [UMBFY-Packages/packages/…](https://github.com/UMBFY/UMBFY-Packages/blob/main/packages/UMBFY.Umbraco.Collaboration/README.md) |
| Content Guard | `UMBFY.Umbraco.ContentGuard` | UMBFY Content Guard | [`src/Extensions/ContentGuard`](../../src/Extensions/ContentGuard) | [docs.umbfy.com/content-guard](https://docs.umbfy.com/content-guard/) | [UMBFY-Packages/packages/…](https://github.com/UMBFY/UMBFY-Packages/blob/main/packages/UMBFY.Umbraco.ContentGuard/README.md) |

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
<<<<<<< HEAD
| Publishing | [Releasing](../publishing/RELEASING.md), [NuGet](../publishing/NUGET.md), [Marketplace](../publishing/MARKETPLACE.md), [SUPPORT.md](../publishing/SUPPORT.md) |
=======
| Publishing | [Releasing](../publishing/RELEASING.md), [NuGet](../publishing/NUGET.md), [Marketplace](../publishing/MARKETPLACE.md) |
# Package guides

This repository (**UMBFY.Umbraco.Ecosystem**) is the development monorepo and the source of truth for package guides and install instructions.

Published packages are independently installable from NuGet and listed on the Umbraco Marketplace. Consumers do not need this monorepo or Node.js.

## Packages

| Package | NuGet | Marketplace title | Source | Guide |
| --- | --- | --- | --- | --- |
| Media Order | `UMBFY.Umbraco.MediaOrder` | Media Order for Umbraco | [`src/Extensions/MediaOrder`](../../src/Extensions/MediaOrder) | [MediaOrder](MediaOrder/README.md) |
| Collaboration | `UMBFY.Umbraco.Collaboration` | UMBFY Collaboration for Umbraco | [`src/Extensions/Collaboration`](../../src/Extensions/Collaboration) | See package [README](../../src/Extensions/Collaboration/README.md) |

Content Guard (`UMBFY.Umbraco.ContentGuard`) is developed on `package/umbfy-content-guard` and will be listed here when merged to `develop`/`main`. Its Marketplace/NuGet support link will use the same issues tracker below.

Deep consumer docs also ship inside each nupkg (`PackageReadmeFile`).

## Issues, bugs, and suggestions

Use the shared packages issue tracker for all published UMBFY Umbraco packages:

**https://github.com/UMBFY/UMBFY-Packages/issues**

Use it for:

- Bugs and regressions
- Compatibility reports (Umbraco / .NET)
- Feature suggestions
- Marketplace / NuGet listing feedback

Do **not** file product feedback against this monorepo’s issue tracker by default. This Ecosystem repo is for package development, validation, and contributor PRs.

Each Marketplace listing’s `IssueTrackerUrl` and each package README **Support / Feedback** section point at the same tracker.

## How this repo relates to packages

| Concern | Where |
| --- | --- |
| Source code & CI | This monorepo |
| Consumer install / README on nuget.org | Packed from `src/Extensions/<Name>/README.md` |
| Marketplace listing metadata | `src/Extensions/<Name>/umbraco-marketplace.json` (`IssueTrackerUrl`, description, tags) |
| Product issues / suggestions | [UMBFY-Packages issues](https://github.com/UMBFY/UMBFY-Packages/issues) |
| Contributor workflow | [CONTRIBUTING.md](../../CONTRIBUTING.md), [Development](../development/DEVELOPMENT.md) |
| Publishing | [Releasing](../publishing/RELEASING.md), [NuGet](../publishing/NUGET.md), [Marketplace](../publishing/MARKETPLACE.md) |
>>>>>>> origin/main
