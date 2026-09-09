# Package guides

This repository (**UMBFY.Umbraco.Ecosystem**) is the development monorepo and the source of truth for package guides and install instructions.

Published packages are independently installable from NuGet and listed on the Umbraco Marketplace. Consumers do not need this monorepo or Node.js.

## Packages

| Package | NuGet | Marketplace title | Source | Guide |
| --- | --- | --- | --- | --- |
| Media Order | `UMBFY.Umbraco.MediaOrder` | Media Order for Umbraco | [`src/Extensions/MediaOrder`](../../src/Extensions/MediaOrder) | [MediaOrder](MediaOrder/README.md) |
| Collaboration | `UMBFY.Umbraco.Collaboration` | UMBFY Collaboration for Umbraco | [`src/Extensions/Collaboration`](../../src/Extensions/Collaboration) | See package [README](../../src/Extensions/Collaboration/README.md) |
| Content Guard | `UMBFY.Umbraco.ContentGuard` | UMBFY Content Guard | [`src/Extensions/ContentGuard`](../../src/Extensions/ContentGuard) | See package [README](../../src/Extensions/ContentGuard/README.md) |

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
