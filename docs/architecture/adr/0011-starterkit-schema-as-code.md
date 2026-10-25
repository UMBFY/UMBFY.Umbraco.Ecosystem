# ADR-0011: Starter Kit schema as code: fixed keys, idempotent, additive, stamped

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded; stamp includes the package version since 0.70)
- **Scope:** Starter Kit

## Context

The Starter Kit installs dozens of document types, element types, data types and Block Grid configurations into
customer databases and must upgrade them across releases, across environments (Environment Manager compares them by
key), and on load-balanced sites, without losing content or an agency's own customisations.

## Decision

- Every package-owned item has a **fixed GUID key** declared in code (`ComponentSchemaAliases`, `SiteBuilderAliases`,
  `SchemaFolderCatalog`). Installs are idempotent and identical across environments.
- `StarterKitSchemaStartupHandler` runs the installer on `UmbracoApplicationStartedNotification`:
  - only on the **SchedulingPublisher / Single** server;
  - only when the stored stamp (`UMBFY.StarterKit.SchemaStamp` in `umbracoKeyValue`) differs from
    `SchemaInstallerVersion | SiteBuilderAliases.SchemaVersion | PackageVersion` (`|demo` when demo types are on);
  - never blocks startup; failures are logged and retried on the next start.
- Upgrades are **additive**:
  - properties are added with `EnsureMissingPropertiesAsync`, never removed or renamed;
  - a property's data type changes only via `RepointPropertyAsync`, and only while it still uses the package's
    previous data type (a site's own choice is kept), with compatible value storage;
  - package-owned labels, dropdown items, block names/icons and Block Grid configuration are reconciled in place;
  - retiring something is an explicit, tested clean-up step that first proves nothing uses it.
- Version-specific steps live in partial classes named for the feature
  (`StarterKitComponentSchemaInstaller.<Feature>.cs`, e.g. `.Maps.cs`, `.Instagram.cs`).

## Consequences

- **A schema change only reaches existing installs when the stamp changes.** Bump the package `<Version>` (or a
  schema constant) in the release that carries it; installs already on the same version will not re-run.
- Every step must be safe to run again on an already-upgraded database.
- Tests that pin `SchemaInstallerVersion` / `SiteBuilderAliases.SchemaVersion` are updated when a constant moves.

## Enforced by

- `src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Composers/StarterKitSchemaStartupHandler.cs`
- `src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/`
- `SchemaAuditTests`, `HeadingEditorTests`, `ComponentFrameworkTests` in `UMBFY.Umbraco.StarterKit.Tests`
- [docs/packages/StarterKit/SITE-BUILDER.md §7](../../packages/StarterKit/SITE-BUILDER.md), [SCHEMA-AUDIT.md](../../packages/StarterKit/SCHEMA-AUDIT.md)
