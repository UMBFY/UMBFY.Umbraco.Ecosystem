# ADR-0003: Support Umbraco 17 and 18 from one codebase (dual channel)

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded)
- **Scope:** Repository, all packages

## Context

Customers run Umbraco 17 (LTS) and 18. Umbraco 18 moved members such as `Id`, `Name` and `CreateDate` from
`IPublishedContent` to `IPublishedElement`, and some services changed (for example `IContentService.GetById(Guid)`
is not available on 18; use `IIdKeyMap` to resolve keys).

## Decision

- Public packages compile against **Umbraco 17 APIs** and declare `Umbraco.Cms.*` in the range `[17.0.0,19.0.0)`,
  so one nupkg installs on 17.x and 18.x.
- The build switches host version with the MSBuild property `UmbracoChannel` (default `18`; `-p:UmbracoChannel=17`).
  Each channel gets its own `bin/<channel>/`, `obj/<channel>/` and `packages.<channel>.lock.json`.
- The validation host uses a separate SQLite file per channel (`Umbraco_v17.sqlite.db` / `Umbraco_v18.sqlite.db`).
- Code that touches APIs that moved between versions goes through a version-safe path (for example `IIdKeyMap`
  instead of `IContentService.GetById(Guid)`) and is covered by the package's `*.Umbraco17.Tests` project.

## Consequences

- Every change is tested on both channels before merge:
  `dotnet test <proj>` and `dotnet test <proj> -p:UmbracoChannel=17`.
- Never mix a restore from one channel with a build from the other.
- Lock files for both channels are committed; regenerate them only for a real dependency change.

## Enforced by

- `build/ChannelVersions.props`, `Directory.Build.props`
- `tests/UMBFY.Umbraco.Architecture.Tests/UmbracoCompatibilityTests.cs`
- `src/Extensions/*/tests/*.Umbraco17.Tests`
- [docs/development/DEVELOPMENT.md](../../development/DEVELOPMENT.md)
