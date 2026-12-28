# ADR-0014: Starter sites are embedded JSON blueprints imported by one importer

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded; importer since 0.10, kit refresh 0.98)
- **Scope:** Starter Kit

## Context

Agencies sell by launching complete, production-ready sites in minutes. Kits must stay in step with the component
schema as it evolves, and must respect licensing.

## Decision

- Kits are JSON files in `StarterSites/Kits/*.json`, embedded in the assembly. They describe pages, blocks (by short
  type name), settings, menus, headers, footers, media and the theme.
- `BlueprintValueConverter.BlockTypes` maps short names (`map`, `gallery`, `instagram`, …) to element aliases; the
  importer writes property values through the same schema the installer created.
- Kits and looks are licensed features; the importer and API refuse a kit not in the plan.
- The **Blank** kit's component library page shows every component, so a fresh import exercises the full catalogue.

## Consequences

- A new component is not "done" until it has an importer alias and appears in the Blank kit.
- Kit JSON uses only properties that exist in the schema; tests load every kit and check every block type is known.

## Enforced by

- `Sk098KitRefreshTests` (`EveryKitBlock_HasAKnownType`, `BlankComponentLibrary_ShowsEveryNewBlock_…`)
- [docs/packages/StarterKit/STARTER-SITES.md](../../packages/StarterKit/STARTER-SITES.md)
