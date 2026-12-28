# Media Order V2.0 — Audit (Phase 0)

Audited on `feature/media-order-v2` from `origin/develop`.

## Current package (V1 / 0.1.0 on develop)

### What works

- Server-side Media collection sorting via `IMediaListViewService` decorator (`MediaOrderMediaListViewService`)
- Sort fields: `name`, `createDate`, `umbracoBytes` (numeric in-memory for file size)
- Client toolbar: search + sort field popover + direction toggle
- Grid/table collection view overrides (size badge / Size column)
- Media Picker modal override with same sort behaviour
- Namespaced localStorage preference persistence
- Strongly typed `UMBFY:MediaOrder` options + Hub configuration/diagnostics via Shared contracts
- Unit tests (.NET 17/18 metadata), vitest, Playwright scaffold

### Undocumented / internal

- Full Media Picker modal fork (`media-order-media-picker-modal.element.ts`)
- Capability / `OrderByNotPartOfCollectionConfiguration` recovery layer
- Dead legacy element `media-order.element.ts` (unreferenced)
- Server `IMediaOrderConfigurationService` exists but **no management API** — client uses hardcoded defaults

### Related remote branches (not merged into this work)

- `origin/fix/media-order-file-size-sort`
- `origin/cursor/fix-media-order-filesize-tests-b44b`
- `origin/cursor/mediaorder-marketplace-release-0018`
- `origin/cursor/mediaorder-icon-update-0018`

## Reusable components

| Component | Reuse |
| --- | --- |
| `MediaOrderMediaListViewService` | Extend for additional native orderBy fields + index-backed sorts |
| `MediaFileSizeSort` | Keep; file-size path migrates to metadata index when available |
| Toolbar / collection / grid / table | Evolve in place; do not replace native Media section |
| Content Guard NPoco migration pattern | Copy for package-owned tables |
| Content Guard Where Used HTTP API | Soft optional client/server adapter (no package reference) |

## Missing for V2

Advanced sort fields (updateDate, dimensions, extension, media type, manual), server-side filters, metadata index, favorites, saved searches, smart collections, bulk ops, duplicate hashing, replacement, insights, settings workspace, config API, Content Guard soft integration.

## Risks

1. File-size sort loads entire folder into memory — fix via metadata index numeric column.
2. Media Picker is a large core fork — keep alias override; minimize behavioural drift; validate selection preservation.
3. Entry-point unregister/re-register conflicts if another package does the same.
4. `umbracoBytes` / dimension properties are Label text — index must parse to numeric.
5. Multi-node background hashing needs Umbraco-coordinated work, not an in-process timer alone.
6. Usage/"unused" claims must stay advisory without complete Content Guard coverage.

## Compatibility constraints

- Packages must not reference Web/Core/sibling packages (ADR-0002).
- No mandatory Content Guard or licensing dependency for V2.
- Preserve V1 sort behaviour as defaults (`createDate` desc).
- SQL Server + SQLite migrations.
