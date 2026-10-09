# Theme persistence

## Tables (package namespace)

| Table | Purpose |
| --- | --- |
| `umbfyStarterKitTheme` | Theme definition + published/draft pointers + rowVersion |
| `umbfyStarterKitThemeRevision` | Immutable revisions (draft/published/archived) |
| `umbfyStarterKitThemeActivation` | Site-scope activation |

## Migration

`StarterKitThemePackageMigrationPlan` → `CreateStarterKitThemeTables` (`starter-kit-theme-engine-v1`).

Uses Umbraco `PackageMigrationPlan` + `AsyncMigrationBase` (same pattern as ContentGuard).

## Stores

- `NPocoThemeStore` — production (SQLite validation + SQL Server)
- `InMemoryThemeStore` — unit tests

Optimistic concurrency via `rowVersion` on theme and activation rows. Failed publish does not partially activate.
