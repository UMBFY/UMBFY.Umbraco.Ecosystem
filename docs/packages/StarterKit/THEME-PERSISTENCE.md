# Theme persistence

> **Retired in 0.69.0.** The theme store (`IThemeManagementService`, revisions, site activations), the asset
> publisher, manifests, rollback/recovery and the theme activation API were removed: nothing in the package used
> them to render a page. Websites are designed with **Theme** nodes (Theme Designer), compiled to hashed
> `themes/*.css` files by `UmbfyThemeAssets`; a page without one uses the built-in theme its website picks under
> **Fallback Style** (`IBuiltInThemes`, compiled inline). The `umbfyStarterKitTheme*` tables are left in place
> (not read, not dropped). This page is kept as history.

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
