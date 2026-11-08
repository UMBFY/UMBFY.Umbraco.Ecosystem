# Changelog

## 2.0.0

### Added

- Browse filter toolbar (chips + save search → Collections) and bulk rename preview modal.
- CSV export endpoints for selected media metadata and insights index dumps (authorized, no storage paths).
- Hub configuration fields for V2 feature flags and job limits.
- Metadata index (`umbfyMediaOrderMetadata`) with streaming SHA-256 hashing and package migrations for SQL Server/SQLite.
- Extended sort fields: last modified, image width/height/resolution, extension, media type, manual order (index-backed where required).
- Server-side media query API with advanced filters, smart collections, and accurate totals.
- Per-user favorites and saved searches; folder preferences persistence.
- Bulk rename (with preview), bulk move, and bulk favorite add/remove with per-item authorization and partial-failure reporting.
- Duplicate detection groups (no automatic deletion).
- Controlled media replacement preserving media identity (documents URL/crop caveats).
- Insights dashboard (Media → Insights) and Collections workspace view.
- Management API surface under `umbfy/media-order/*`.
- Optional Content Guard usage adapter (Null by default; package runs standalone).
- Feature flags and limits on `UMBFY:MediaOrder` options.

### Changed

- Package version target `2.0.0`.
- `MaxPageSize` validated range expanded to 1–200.
- Configuration endpoint exposes feature flags and full sort option catalog to the backoffice client.

### Compatibility

- Targets Umbraco 17.x and 18.x (`[17.0.0,19.0.0)`).
- Preserves V1 newest-first default (`createDate` desc) and Name / Upload Date / File Size sorting.

## 0.2.0

### Changed

- **Installs the UMBFY Hub:** the package now depends on `UMBFY.Umbraco.Hub` (`[1.0.0,2.0.0)`), so the UMBFY section, "Connect UMBFY Account", licences and update checks come with it. Nothing contacts the UMBFY portal until the site is connected.

## 0.1.0 - 2026-08-24

### Added

- Native Media library sort control for Name, Upload Date (`createDate`), and File Size (`umbracoBytes`).
- Default sort: Upload Date descending so newly uploaded media appears first.
- Upload completion re-applies Upload Date descending so new files stay at the top.
- Server-side collection ordering through Umbraco's media collection filter API.
- `IMediaListViewService` decorator for `createDate` / `umbracoBytes` without mutating Media list-view columns (uses `GetByIds` for Umbraco 17/18 parent resolution).
- Capability layer + invalid localStorage recovery so unsupported `orderBy` never blanks Media.
- Editor preference persistence via namespaced local storage (`umbfy.mediaOrder.field`, `umbfy.mediaOrder.direction`).
- Strongly typed package options with startup validation.
- Client unit tests, .NET unit tests, Playwright visual validation scaffold, and package validation integration.

### Compatibility

- Targets Umbraco 17.x and 18.x (`[17.0.0,19.0.0)`).
