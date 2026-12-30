# Upgrade Media Order 0.x / 1.x → 2.0

1. Update the NuGet package to `UMBFY.Umbraco.MediaOrder` `2.0.0`.
2. Restart the site so `MediaOrderPackageMigrationPlan` creates `umbfyMediaOrder*` tables (SQL Server and SQLite). Schema creation is idempotent.
3. Existing browser sort preferences for `name` / `createDate` / `umbracoBytes` continue to work.
4. New feature flags default to **enabled**. Disable via `appsettings` or Hub configuration if needed:
   - `FolderPreferencesEnabled`, `AdvancedFiltersEnabled`, `FavoritesEnabled`, `SmartCollectionsEnabled`
   - `DuplicateDetectionEnabled`, `MetadataIndexingEnabled`, `InsightsEnabled`, `ContentGuardIntegrationEnabled`
5. Saves and moves only write metadata. SHA-256 hashing, the initial backfill of existing media, stale-row cleanup and
   admin-requested rebuilds run in a background job on the single / scheduling server (first run about 45 s after
   start, then every 30 s, at most 20 s per run). Watch progress in **Media → Insights**.
6. Optional: tune `MaxBatchSize`, `HashingConcurrency`, `IndexBatchSize`, `LargeFileThresholdBytes` and the folder
   import options (`FolderImportEnabled`, `MaxImportFiles`, `MaxImportFolders`, `MaxImportDepth`,
   `ImportUploadConcurrency`).

### Smart Media Picker (optional)

New property editor UI *UMBFY Smart Media Picker* on the native `Umbraco.MediaPicker3` schema. Nothing is switched
automatically. An existing Media Picker data type can be switched to it (and back) without migrating content; see
[SMART-MEDIA-PICKER.md](SMART-MEDIA-PICKER.md#switching-an-existing-property-to-the-smart-media-picker).

### 2.0 finalization (from a 2.0 preview build)

- Additive migration step `media-order-v2-path-scope-import` adds `path`, `isFolder` and `importOperationKey` to
  `umbfyMediaOrderMetadata` and creates `umbfyMediaOrderImport` / `umbfyMediaOrderImportItem`. Existing rows get their
  path on the first background run; until then they are visible only to users with access to the Media root.
- Every Media Order endpoint now requires Media section access (reads: `SectionAccessForMediaTree`, so pickers keep
  working; changes and library-wide figures: `SectionAccessMedia`). Users without the Media section lose access.
- Results, totals, duplicates and exports are limited to the user's media start nodes and exclude the recycle bin.
- Replacement follows the site's upload settings and requires a file that matches the item's media type.

## Behavioural changes

- `MaxPageSize` upper bound is **200** (was 100).
- Additional sort fields may require a warm metadata index; the list-view falls back safely until indexed.
- Insights totals are **logical indexed sizes**, not physical disk usage.
- Browse keeps native collection sorting; "Apply in Collections" runs the Browse filters once in Collections and no
  longer creates a saved search per click.

## Known issue: new sites on Umbraco 17.3.0

A new Umbraco 17.3.0 site without a `wwwroot/media` folder stops at startup with `DirectoryNotFoundException` when this
package is installed. Create the folder, or use another 17.x version (17.2.2, 17.3.5 and 17.4.0 start normally). Sites that
already have the folder are not affected.

## Rollback notes

Downgrading to 0.x leaves V2 tables in place (harmless). Remove the package and drop `umbfyMediaOrder*` tables only if you intentionally discard index/favorites data.
