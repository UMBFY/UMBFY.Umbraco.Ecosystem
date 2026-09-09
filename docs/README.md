# UMBFY Ecosystem documentation

Documentation for **UMBFY Ecosystem** (also referred to as **UMBFY Enterprise**): the monorepo used to build, validate, and publish independently installable Umbraco packages.

## Quick links

| Area | Description |
| --- | --- |
| [Ecosystem overview](ecosystem/OVERVIEW.md) | What the monorepo is, how packages relate to the host |
| [Architecture](architecture/ARCHITECTURE.md) | Layering, dependency rules, Umbraco version strategy |
| [Development](development/DEVELOPMENT.md) | Local build, test, and validation workflow |
| [Branching](development/BRANCHING.md) | `main` / `develop` and release branches |
| [New extension](development/NEW-EXTENSION.md) | Scaffold and ship a new package |
| [Releasing](publishing/RELEASING.md) | Tag-based NuGet publish (`MediaOrder/vX.Y.Z`) |
| [NuGet](publishing/NUGET.md) | Pack, validate, and push packages |
| [Marketplace](publishing/MARKETPLACE.md) | Umbraco Marketplace listing notes |
| [Support / issues](publishing/SUPPORT.md) | Public package issue tracker (bugs & suggestions) |
| [Support / issues](publishing/SUPPORT.md) | Public package issue tracker (bugs & suggestions) |

## Packages

Each product package has its own guide under `docs/packages/<Name>/`. Start with the [packages index](packages/README.md).

| Package | NuGet | Guide |
| --- | --- | --- |
| Media Order for Umbraco | `UMBFY.Umbraco.MediaOrder` | [packages/MediaOrder](packages/MediaOrder/README.md) |
| Collaboration for Umbraco | `UMBFY.Umbraco.Collaboration` | [Collaboration README](../src/Extensions/Collaboration/README.md) |
| Content Guard | `UMBFY.Umbraco.ContentGuard` | [Content Guard README](../src/Extensions/ContentGuard/README.md) |
| Collaboration for Umbraco | `UMBFY.Umbraco.Collaboration` | [Collaboration README](../src/Extensions/Collaboration/README.md) |

Package source lives in `src/Extensions/<Name>/`. Consumer-facing install docs belong here; deep package READMEs also ship inside the nupkg.

**Issues / bugs / suggestions** for published packages: [UMBFY-Packages issues](https://github.com/UMBFY/UMBFY-Packages/issues).

## Principles

- One repo for development and ecosystem validation.
- Independently installable NuGet packages for distribution (no umbrella metapackage).
- Public publishing only from validated `main` via package-scoped release tags.
- Consumers of a nupkg do not need Node.js.
