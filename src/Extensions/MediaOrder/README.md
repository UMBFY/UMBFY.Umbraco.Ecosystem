# Media Order for Umbraco

**UMBFY.Umbraco.MediaOrder 2.0** turns the native Media library into a productivity suite: advanced sorting and filtering, a metadata index, favorites, smart collections, duplicate detection, bulk rename/move, controlled media replacement, and library insights — without replacing Umbraco’s Media section.

**Documentation:** https://docs.umbfy.com/media-order/  
**Issues / feedback:** https://github.com/UMBFY/UMBFY-Packages/issues

## Supported Umbraco versions

- Umbraco CMS **17.x**
- Umbraco CMS **18.x**

NuGet dependency range: `[17.0.0,19.0.0)`.

## Install

```bash
dotnet add package UMBFY.Umbraco.MediaOrder
```

Media Order is **free**: every feature works without a licence, a licence key or an UMBFY account. The package also installs
the free UMBFY Hub, the shared backoffice section for UMBFY packages.

Consumers do not need Node.js.

## What’s in 2.0

| Area | Capability |
| --- | --- |
| Sorting | Name, upload date, last modified, file size, width, height, resolution, extension, media type, manual |
| Filtering / search | Server-side query API with pagination (type, extension, size/date/dimension ranges, aspect ratio, duplicates, missing metadata, favorites) |
| Collections | Virtual smart collections + per-user saved searches (Media → Collections) |
| Favorites | Per-user favorites |
| Duplicates | Streaming SHA-256 index + duplicate groups (no auto-delete) |
| Bulk | Rename preview/execute, move, favorite add/remove with per-item auth |
| Replacement | *Replace file…* keeps the media item (URLs/crops may still change); site upload rules enforced |
| Folder import | Upload a whole folder with its hierarchy, conflict handling, preview, progress, retry and report ([guide](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/src/Extensions/MediaOrder/docs/FOLDER-IMPORT.md)) |
| Smart Media Picker | Property editor: choose media, upload files or folders and drag-and-drop from the content editor; native Media Picker values ([guide](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/src/Extensions/MediaOrder/docs/SMART-MEDIA-PICKER.md)) |
| Insights | Index health and rebuild, totals, type breakdown, large files, missing metadata, duplicate groups, CSV report |
| Content Guard | Optional soft adapter — package works without Content Guard |

## Usage

Open **Media** in the backoffice:

- **Browse** — native library with the Media Order toolbar (search, sort, filters, *Import folder*)
- **Collections** — smart collections and saved searches, grid/table, bulk actions
- **Insights** — index health and library metrics
- **Actions menu** on media items: *Replace file…*; on the Media root and folders: *Import folder…*
- **Settings → Data Types:** *UMBFY Smart Media Picker* for properties that need upload from the content editor

Default sort remains **Upload Date descending** so newly uploaded media appears first.

## Configuration

```json
{
  "UMBFY": {
    "MediaOrder": {
      "DefaultSortField": "createDate",
      "DefaultSortDirection": "desc",
      "RememberUserChoice": true,
      "FolderPreferencesEnabled": true,
      "AdvancedFiltersEnabled": true,
      "FavoritesEnabled": true,
      "SmartCollectionsEnabled": true,
      "DuplicateDetectionEnabled": true,
      "MetadataIndexingEnabled": true,
      "InsightsEnabled": true,
      "ContentGuardIntegrationEnabled": true,
      "MaxPageSize": 100,
      "MaxBatchSize": 100,
      "HashingConcurrency": 2,
      "MaxIndexedFileSizeBytes": 104857600,
      "LargeFileThresholdBytes": 10485760,
      "IndexBatchSize": 50,
      "FolderImportEnabled": true,
      "MaxImportFiles": 1000,
      "MaxImportFolders": 250,
      "MaxImportDepth": 10,
      "ImportUploadConcurrency": 3
    }
  }
}
```

## Upgrade from 0.x / 1.x

1. Update the NuGet package to `2.0.0`.
2. Restart the site so package migrations create `umbfyMediaOrder*` tables (SQL Server and SQLite).
3. Existing sort preferences in localStorage continue to work for `name` / `createDate` / `umbracoBytes`.
4. New feature flags default to enabled; disable individually if needed.
5. Metadata hashing runs asynchronously after save/move; browsing does not block on hashing.

Breaking / behavioural notes:

- `MaxPageSize` upper bound is now **200** (was 100).
- Additional sort fields may require a warm metadata index; until indexed, the list-view falls back safely (no blank collections).
- Insights totals are **logical indexed sizes**, not guaranteed physical disk usage.

## Known limitations

- Does not replace the native Media section tree, upload, or permissions model.
- **Browse vs Collections:** Browse uses the native media collection + Media Order toolbar. Advanced filters run in **Collections** (Apply in Collections / Save search).
- Large folder imports need SQL Server; on SQLite, Umbraco's cache sync can stall under sustained media creation (see [docs/FOLDER-IMPORT.md](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/src/Extensions/MediaOrder/docs/FOLDER-IMPORT.md)).
- Folder import resolves name conflicts when it plans; items created by someone else during an import are not re-checked (nothing is ever overwritten).
- Requires Media section access. Users with restricted media start nodes see only their folders, and their figures are labelled as scoped.
- Media Picker uses a package modal override with the same alias — preserve selection values; re-validate after Umbraco upgrades.
- “Potentially unused” requires Content Guard; without it the query returns empty rather than inventing usage.
- Exact duplicates are binary (SHA-256); perceptual similarity is an extension point only.
- Multi-server hashing coordination uses package operation/index status rows — ensure a shared database.
- CSV exports omit storage paths and only include media keys the current user can access.

See also [`docs/FEATURES.md`](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/src/Extensions/MediaOrder/docs/FEATURES.md) and [`docs/UPGRADE.md`](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/src/Extensions/MediaOrder/docs/UPGRADE.md).

## Identity

| | |
| --- | --- |
| NuGet | `UMBFY.Umbraco.MediaOrder` |
| Alias prefix | `Umbfy.MediaOrder` |
| Static assets | `/App_Plugins/UMBFY.MediaOrder/` |
| Management API | `/umbraco/management/api/v1/umbfy/media-order/*` |

## License

MIT. No paid features.
