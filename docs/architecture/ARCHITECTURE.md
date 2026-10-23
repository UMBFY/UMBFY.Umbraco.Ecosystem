# Architecture

One repository for development and ecosystem validation; independently installable NuGet and Umbraco Marketplace packages for distribution.

## Layers

| Layer | Projects | Role |
| --- | --- | --- |
| Platform | `UMBFY.Umbraco.Web`, `UMBFY.Umbraco.Core` | Real Umbraco validation host (18 by default, 17 via `-p:UmbracoChannel=17`) and host-only logic |
| Shared | `UMBFY.Umbraco.Shared`, `@umbfy/umbraco-shared-backoffice` | Small reusable helpers and Hub package-registry contracts. Not a design system |
| Extensions | `src/Extensions/<Name>` | Independently buildable, packable, installable packages (including `UMBFY.Umbraco.Hub`) |

There is no umbrella NuGet package for the ecosystem.

## Host

`UMBFY.Umbraco.Web` is the only runnable Umbraco application. It references Core, Shared, and every in-development extension so packages can be validated together against one site.

Reusable package logic does not live in Web.

## Extensions

Each extension lives under `src/Extensions/<Name>`:

```text
src/Extensions/<Name>/
  UMBFY.Umbraco.<Name>/     # packable Razor Class Library + Client
  tests/
  docs/
  README.md
  CHANGELOG.md
  umbraco-marketplace.json
```


Public packages depend on `Umbraco.Cms.Core` and `Umbraco.Cms.Web.Common` with range `[17.0.0,19.0.0)`. They compile against Umbraco 17 APIs so they remain compatible with 17.x, and the range allows install on 18.x. The validation host defaults to Umbraco **18.1.1**. Restore/build with `-p:UmbracoChannel=17` to run the same host against **17.6.2** with a **new** SQLite database `Umbraco_v17.sqlite.db` (never the v18 file).

Backoffice UI is TypeScript + Lit + Vite. Umbraco/UUI packages stay external to the bundle. Consumers of the nupkg do not need Node.js.

## Boundaries

```text
Web -> Core
Web -> Shared
Web -> Extensions (including Hub)
Core -> Shared
Extension -> Shared   (required NuGet dependency: contracts, licensing SDK, registry helpers)
Hub -> Shared         (required NuGet dependency)
Extension -> Hub      (NuGet dependency only: installing any package installs the UMBFY Hub)

Extension -/-> Web
Extension -/-> Core
Extension -/-> Hub types (package code uses Shared contracts only; no Hub assembly reference)
Extension -/-> sibling Extension packages
Shared -/-> Web
Shared -/-> Extension
Hub -/-> sibling Extension packages
Core -/-> Web
```

`tests/UMBFY.Umbraco.Architecture.Tests` fails the build if these rules are broken.

## NuGet packaging rules

- Every public UMBFY package must restore from NuGet with all required dependencies resolvable on configured public sources.
- `UMBFY.Umbraco.Shared` is a published package. Extension packages declare a compatible Shared range (`[1.1.0,2.0.0)`).
- `UMBFY.Umbraco.Hub` depends on Shared only. Every extension declares Hub (`[1.0.0,2.0.0)`), so the UMBFY section, portal connection, licences and update checks come with any package. Free capabilities must still work when the site is not connected to the UMBFY portal.
- Never reference unpublished packages in a public release. Publish Shared before Hub, and Shared before any extension that depends on it.
- Package code must not use Hub types: the Hub project reference exists so it packs as a NuGet dependency. A package's stand-in licence context implements `IUmbfyFallbackLicenseContext`, which the Hub replaces.

## Hub / package versioning

Hub `1.x` is compatible with UMBFY packages `1.x` that implement the Shared registry and configuration contracts. Packages depend on Shared for registry participation and install Hub, the shell that discovers those registrations. Breaking Hub shell or Shared contract changes require a major bump; additive configuration fields and new package capabilities stay within `1.x`.

## Identity example: Media Order

- Marketplace: Media Order for Umbraco
- NuGet / assembly / namespace: `UMBFY.Umbraco.MediaOrder`
- Alias prefix: `Umbfy.MediaOrder`
- Static assets: `/App_Plugins/UMBFY.MediaOrder/`
