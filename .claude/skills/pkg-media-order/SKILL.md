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
- Every controller declares `[Authorize(Policy = …)]`: reads `SectionAccessForMediaTree`, changes and library-wide
  figures `SectionAccessMedia` (guarded by `MediaOrderSecurityTests`). Queries/aggregates are scoped in SQL with
  `MediaAccessScope` (start-node paths, recycle bin excluded); default query scope is `None`, never "all".
- Store writes use `_scopeProvider.CreateWriteScope()` (media-tree write lock first). Never create Umbraco scopes from
  parallel tasks (`Task.WhenAll` over DB work): do I/O in parallel, write results sequentially on one flow.
- Folder import: `IMediaEditingService` + temporary files only (no direct table/file-system writes). The upload value is
  a `JsonObject { temporaryFileId }` (a `JsonElement` is rejected by the image cropper/file upload editors). Re-wrap
  folder-picked `File`s under their bare name before upload (Chrome sends `webkitRelativePath` → `InvalidFileName`).
  Media creation is serialised per server (`CreateLock`); uploads stay parallel (1 on SQLite).
- Live validation on a fresh SQLite DB: wait ~5 min after boot (Umbraco's cold-boot Examine rebuild) before load tests,
  or SQLite contention shows up as Umbraco "stalled database connection" errors unrelated to the package.

## Tests / docs

`src/Extensions/MediaOrder/tests/...`, Client vitest, Playwright scaffold.
Docs: `docs/packages/MediaOrder/`, `src/Extensions/MediaOrder/docs/` (`V2-*`, `FEATURES.md`, `UPGRADE.md`, `TESTING.md`,
`FOLDER-IMPORT.md`). Live host: `UMBFY_CI_DISPOSABLE=true` + SQLite/SQL Server connection env vars (credentials from
the environment, never logged). Switching `-p:UmbracoChannel` can leave stale static-web-asset caches: delete
`obj/**/staticwebassets*` and build twice.
