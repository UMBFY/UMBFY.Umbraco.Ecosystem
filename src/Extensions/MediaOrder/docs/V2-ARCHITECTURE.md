# Media Order V2.0 — Architecture

## Principle

Extend the native Media section; do not replace it. Prefer `IMediaListViewService`, collection/toolbar extensions, management APIs, and UUI. Smart collections are **query definitions**, not physical folders.

## Modules

| Module | Backend | UI |
| --- | --- | --- |
| A Sorting | Extended decorator + index-backed order | Toolbar sort options |
| B Filtering / search | `IMediaQueryService` + index predicates | Filter toolbar + chips |
| C Grid / table / preview | Metadata enrichment API | Card/table columns + preview modal |
| D Media Picker | Same list-view / query path | Existing modal override + filters |
| E Bulk | `IMediaBulkOperationService` + operation tables | Selection toolbar + preview dialogs |
| F Favorites / collections | Favorites + saved-search stores | Collections workspace view |
| G Duplicates | Streaming SHA-256 + group query | Duplicate review UI |
| H Replacement | `IMediaReplacementService` via media/file services | Replace modal |
| I Insights | Aggregates over index | Insights workspace view |
| J Content Guard | Optional HTTP adapter | Hide / unavailable when absent |

## Persistence (`umbfyMediaOrder*`)

Tables (NPoco + `PackageMigrationPlan` + idempotent schema initializer, Content Guard pattern):

- `umbfyMediaOrderMetadata` — media key, fingerprint, SHA-256, size, MIME, width/height, extension, status
- `umbfyMediaOrderFavorite` — userKey + mediaKey
- `umbfyMediaOrderSavedSearch` — userKey, name, definition JSON
- `umbfyMediaOrderFolderPreference` — folderKey, optional userKey, sort/view
- `umbfyMediaOrderOperation` / `umbfyMediaOrderOperationItem` — bulk job audit
- `umbfyMediaOrderMeta` — schema/status key-value

Never store credentials or unrestricted storage paths. Guids projected through explicit DTO columns (no bare Guid materialization pitfalls).

## Services

- `IMediaOrderAuthorizationService` — root/item media permission checks
- `IMediaMetadataIndexService` — upsert/query/delete index rows; streaming hash
- `IMediaQueryService` — authorized paged filter/sort against index + media service
- `IMediaFavoritesService` / `IMediaSavedSearchService` / `IMediaFolderPreferenceService`
- `IMediaBulkOperationService` — rename/move/favorites/export with preview + per-item results
- `IMediaDuplicateService` / `IMediaReplacementService` / `IMediaInsightsService`
- `IContentGuardUsageAdapter` — optional; no-ops / unavailable when CG absent

## APIs

Management route prefix: `umbfy/media-order/*` (`ManagementApiControllerBase`).

All endpoints: backoffice auth + per-media authorization; forbidden collapsed to NotFound where appropriate.

## Background work

Index rebuild / hashing via bounded Umbraco background tasks with cooperative cancellation, max concurrency, and max file size from options. Multi-node safe: work items keyed in package tables; nodes claim rows with status transitions.

## Content Guard

Soft dependency only: try resolve/call Where Used management API or shared capability if present. Media Order must run standalone.

## Versioning

- Package `2.0.0`
- V1 config keys remain valid; new feature flags default on except heavy jobs (hashing concurrency bounded)
- Additive DB migrations; no Umbraco core table mutation
