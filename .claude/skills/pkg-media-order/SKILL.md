---
name: pkg-media-order
description: Working on UMBFY.Umbraco.MediaOrder (src/Extensions/MediaOrder) V2: advanced Media sorting/filtering, metadata index, favorites, smart collections, duplicates, bulk ops, replacement, insights, and backoffice UI. Use for any change there.
---

# Media Order (2.0)

Media library productivity suite on top of the **native** Media section (not a replacement). Default sort remains
Upload Date newest first. Persistence uses Content Guard–style NPoco package migrations (`umbfyMediaOrder*`).

## Structure (`UMBFY.Umbraco.MediaOrder/`)

`Services/` · `Persistence/` (DTOs, stores, migration, schema initializer) · `Authorization/` · `Api/` ·
`Indexing/` · `Integration/` (optional Content Guard adapter) · `Notifications/` ·
`Composers/MediaOrderComposer.cs` · Hub via Shared contracts · `Client/` (toolbar, collections, insights, picker).

## Invariants

- Do not replace the Media section; extend via `IMediaListViewService`, collection/toolbar, section views, management API.
- Sort fields include native-extended (`name`, `createDate`, `updateDate`, `umbracoBytes`) and index-backed
  (dimensions, resolution, extension, media type, manual). Never blank the collection for unsupported orderBy.
- Ordering/filtering is server-side and paged; `MaxPageSize` / `MaxBatchSize` bound requests.
- Streaming SHA-256 only; no full-file loads; hashing is async (not on browse path).
- Bulk ops re-check auth per item; partial failures reported; no silent ignore.
- No hard Content Guard / sibling package references; unused-media claims require CG or stay empty.
- Config section `UMBFY:MediaOrder` (feature flags + limits). Editor sort prefs: namespaced local storage when
  `RememberUserChoice` is on; folder prefs/favorites/saved searches are server-persisted.
- Entrypoint-loaded Lit elements must `export default` and `export { X as element }` or Media section views stay blank.

## Tests / docs

`src/Extensions/MediaOrder/tests/...`, Client vitest, Playwright scaffold.
Docs: `docs/packages/MediaOrder/`, `src/Extensions/MediaOrder/docs/` (`V2-*`, `FEATURES.md`, `UPGRADE.md`, `TESTING.md`).
