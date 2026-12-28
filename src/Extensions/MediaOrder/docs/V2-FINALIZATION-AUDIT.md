# Media Order 2.0 — Finalization audit

Audited on `feature/media-order-v2-finalization`, branched from `origin/develop` at `9e0f7ac4` (PR #313 merged on top of
#312). Read-only audit first; every item below was confirmed in code, not assumed from earlier notes.

Baseline before any change: `UMBFY.Umbraco.MediaOrder.Tests` 74/74 (Umbraco 18), `…Umbraco17.Tests` 2/2, client vitest
38/38, client `tsc` + Vite build clean.

## Implemented and working

| Area | Where |
| --- | --- |
| Native Browse sort (name, upload date, modified, size, dimensions, resolution, extension, type, manual) | `MediaOrderMediaListViewService` decorator, toolbar |
| Server query API with filters, smart collections, stable ordering, parameterized SQL | `MediaQueryService`, `NPocoMediaMetadataStore` |
| Metadata index table, SHA-256 streaming hash, save/move/delete handlers | `MediaMetadataIndexService`, `Notifications/` |
| Favorites, saved searches, folder preferences (server-persisted per user) | `*Store`, `*Service`, controllers |
| Bulk rename (preview + execute), move, favorites; per-item auth; partial failure report | `MediaBulkOperationService` |
| Duplicate groups (exact SHA-256, no auto-delete) | `MediaDuplicateService` |
| Replacement API preserving media identity | `MediaReplacementService` |
| CSV exports without storage paths | `bulk/export-csv`, `insights/export` |
| Media Picker modal override, preview modal, bulk rename modal | `Client/src/modals` |

## Partially implemented

| Area | State |
| --- | --- |
| Browse advanced filters | Chips are drafts; "Apply in Collections" creates a new saved search named "Browse filters" on every click; "Save search" uses `window.prompt` |
| Collections | Sidebar of buttons + raw HTML `<table>`, fixed `skip 0 / take 50`, no pagination, no thumbnails, raw aliases (`umbracoMediaVectorGraphics`), no actions |
| Insights | Four static cards + a type list; no index health, no rebuild, no actionable navigation |
| Replacement | API only; no editor workflow |
| Content Guard | `HttpContentGuardUsageAdapter` exists but is never registered (Null adapter is hard-wired); "Potentially unused" is always empty and its candidate set is capped at 500 |

## Confirmed defects

| # | Severity | Defect | Evidence |
| --- | --- | --- | --- |
| D1 | Blocker | No section policy on any controller; any backoffice user (e.g. Content-only editor) can rename, move and replace media | Controllers derive `ManagementApiControllerBase` with no `[Authorize(Policy = …)]` |
| D2 | Blocker | Replacement bypasses Umbraco upload rules (own 12-item denylist; `.svg`, `.html`, `.cshtml`, `.config` pass) and never checks the file fits the media type | `MediaReplacementService.DisallowedExtensions` |
| D3 | Major | `IncludeDescendants = true` with a folder drops the parent filter: the whole library is returned | `NPocoMediaMetadataStore.BuildWhere` |
| D4 | Major | Totals and aggregates are not scoped to the user's media start nodes; restricted users get either nothing (root-gated) or counts that include media they cannot open | Post-paging `FilterAuthorizedMediaKeysAsync`; Insights/Duplicates gated on `CanAccessRootAsync` |
| D5 | Major | SHA-256 (up to 100 MB) runs synchronously inside `MediaSavedNotification`; moves re-hash unchanged files | `MediaOrderMediaSavedNotificationHandler` → `IndexMediaAsync` |
| D6 | Major | No initial index / backfill: existing media are never indexed until saved again. Root cause of "Insights shows 3 items for a large tree" | `EnsureIndexedAsync` has no caller; no background job |
| D7 | Major | Trashed media (recycle bin) stay in the index and appear in Collections/Insights | No recycle-bin handling; no path column |
| D8 | Minor | Folders are counted as indexed media in Insights totals | Aggregates count every row |
| D9 | Minor | Stale rows are never cleaned up (media deleted while the package was disabled) | No reconciliation |
| D10 | Minor | Per-item permission checks: one `IMediaPermissionService` call per row (up to 200 per page) | `MediaOrderAuthorizationService.FilterAuthorizedMediaKeysAsync` |

## Security review

- SQL: parameterized; sort fields allow-listed; no injection found.
- AuthZ: D1, D4 above. Bulk operations re-check each key (good) but rely on browse access only.
- Uploads: D2. Folder import (new) must use Umbraco's temporary-file endpoint (which enforces
  `ContentSettings.AllowedUploadedFileExtensions` / `DisallowedUploadedFileExtensions`) and `IMediaEditingService`
  (allowed child types, validation, notifications).
- Exports: no storage paths (good).

## Performance

- D5 blocks uploads; D10 multiplies permission checks; duplicate groups are paged in memory after a full GROUP BY
  (acceptable at current scale, documented).
- No measurements existed. Large-library behaviour depends on D6 being fixed first.

## Native Umbraco folder upload (17.6 / 18.1)

`UmbMediaDropzoneManager` already accepts dropped folders: it uploads each file through the temporary-file API, then
creates media via the management API, choosing a media type from the extension and the parent's allowed children.
It has no destination choice, no preview, no conflict handling (always creates new items), no cancel/retry summary and
no report. Smart Folder Import reuses the same native building blocks (temporary files + `IMediaEditingService`) and adds
planning, conflict policies, idempotent per-item operations, progress and reporting.

## Decisions

1. Add `path` and `isFolder` columns to the index (additive migration). All queries and aggregates are scoped in SQL
   by the user's media start-node paths and exclude the recycle bin; descendants use a path prefix.
2. Move hashing and backfill to a background job on the scheduling server (Single / SchedulingPublisher); save and move
   only write metadata. Rebuild is an explicit, admin-triggered action with persisted progress.
3. Read endpoints require `SectionAccessForMediaTree` (pickers keep working); every mutation requires
   `SectionAccessMedia`.
4. Replacement uses `ContentSettings.IsFileAllowedForUpload` and requires the incoming extension to map to the item's
   current media type.
5. Folder import: client parses the selection; the server plans (conflicts, permissions, media types), creates folders
   under a media-tree write lock (resolve-or-create, idempotent), and creates each file from an uploaded temporary file.
   Items are keyed by a client item id per operation (unique index) so retries and double submits never duplicate.
6. Hub stays optional (no package dependency), Content Guard stays optional (Null adapter by default).
