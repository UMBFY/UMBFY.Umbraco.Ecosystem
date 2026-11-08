# Upgrade Media Order 0.x / 1.x → 2.0

1. Update the NuGet package to `UMBFY.Umbraco.MediaOrder` `2.0.0`.
2. Restart the site so `MediaOrderPackageMigrationPlan` creates `umbfyMediaOrder*` tables (SQL Server and SQLite). Schema creation is idempotent.
3. Existing browser sort preferences for `name` / `createDate` / `umbracoBytes` continue to work.
4. New feature flags default to **enabled**. Disable via `appsettings` or Hub configuration if needed:
   - `FolderPreferencesEnabled`, `AdvancedFiltersEnabled`, `FavoritesEnabled`, `SmartCollectionsEnabled`
   - `DuplicateDetectionEnabled`, `MetadataIndexingEnabled`, `InsightsEnabled`, `ContentGuardIntegrationEnabled`
5. Metadata hashing runs asynchronously after save/move; browsing does not block on hashing.
6. Optional: tune `MaxBatchSize`, `HashingConcurrency`, `IndexBatchSize`, `LargeFileThresholdBytes`.

## Behavioural changes

- `MaxPageSize` upper bound is **200** (was 100).
- Additional sort fields may require a warm metadata index; the list-view falls back safely until indexed.
- Insights totals are **logical indexed sizes**, not physical disk usage.
- Browse keeps native collection sorting; full filter/query UX is on **Collections**.

## Rollback notes

Downgrading to 0.x leaves V2 tables in place (harmless). Remove the package and drop `umbfyMediaOrder*` tables only if you intentionally discard index/favorites data.
