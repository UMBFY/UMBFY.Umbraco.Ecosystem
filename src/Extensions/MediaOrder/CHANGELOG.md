# Changelog

## 2.0.1

### Fixed

- Media section: users limited to certain media folders saw their folders in the sidebar but a blank centre. The section
  now opens the first folder they may use, in sidebar order, with its items; their other folders stay in the sidebar.
- Media picker: folders that only lead to a folder the user may use are greyed out, as in the content tree, in the grid,
  the table and the breadcrumb. They can still be opened, not selected.

## 2.0.0

### Added (finalization)

- **UMBFY Smart Media Picker** property editor (`Umbfy.MediaOrder.SmartMediaPicker`, schema `Umbraco.MediaPicker3`):
  choose existing media, upload files, upload folders (Smart Folder Import wizard) and drag-and-drop from the content
  editor; configurable upload folder with `{ContentKey}`/`{Year}`/`{Month}` sub-folders; uploads selected within the
  property's accepted types and limits, with every item that was not selected reported. Values are native Media Picker
  values (Razor, Delivery API, crops and focal points unchanged). New `import/destination` endpoint.

- **Smart Folder Import:** upload a whole folder and keep its hierarchy — destination choice, include/omit root,
  folder (merge / unique name / skip) and file (rename / keep both / skip) conflict policies, preview tree, progress,
  cancel, retry failed, completion summary and CSV report. Idempotent per item; import history persisted.
  Identical-content hints from browser-side SHA-256 against the existing index (informational, never blocking).
- Insights health center: index state and progress, admin **Rebuild index**, action cards that open the matching
  collection, type breakdown with sizes, largest files and recent uploads.
- Collections redesign: grid with thumbnails and table, server pagination, search, friendly media type names,
  selection with bulk favorite / rename / move / CSV export, empty states, *Needs attention* collection, sort and
  media type filter, quick preview.
- *Replace file…* (with current vs new comparison and URL/crop warnings) and *Import folder…* actions; save-search
  dialog; rebuilt preview modal.
- Background index job: initial backfill, rebuild, stale-row reconciliation and SHA-256 hashing off the request path.

### Fixed (finalization)

- **Umbraco 17.0 and 17.1:** the Media section was blank, because the grid used a backoffice class those versions don't
  export. The grid now works from 17.0.0, with image thumbnails on every supported version. 0.1.1 has the same fault.
- **Media picker and media start nodes:** users without media root access (start node set on the user or on a user group)
  saw an empty picker with Upload disabled. The picker now lists what the native picker lists: their start nodes and the
  way to them, or everything when the data type has *Ignore User Start Nodes* on. With one start node it opens there.
- The picker's breadcrumb no longer leads above the start node configured on the property.
- **Uploads go to a folder the user can use:** *Upload files*, *Upload folder* and *Import folder* start from the
  configured folder when the user may use it, otherwise from their own media start node (the first by name when there are
  several). Before, they pointed at the Media root or the configured folder and the upload was refused.
- *Change* (upload folder) no longer offers the Media root or folders the user can only pass through. New
  `GET import/destination` endpoint.
- The index job no longer writes to the database when a run has nothing to do. Before, it wrote a "last success" time every 30 seconds.
- It stands aside for 60 seconds after any content or media change.
- It pauses its run when the database is busy, instead of moving on to the next item.
- Why: on SQLite, a background commit during Umbraco's after-save relations update could hang the save for minutes. See the Starter Kit's RELEASE-GATES §26.
- Endpoints had no section policy: any backoffice user could rename, move or replace media.
- Replacement accepted file types the site disallows and files that did not match the media type.
- "Include sub-folders" returned the whole library; totals and aggregates ignored media start nodes; trashed media and
  folders were counted; existing media were never indexed ("Insights shows 3 items").
- Hashing up to 100 MB ran synchronously inside media save.
- Browse "Apply in Collections" created a new saved search per click; "Save search" used `window.prompt`;
  "Open Collections" used a hash URL that does not route.
- CSV exports now escape spreadsheet formulas.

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

- Collections paging now uses the shared UMBFY paging model (`@umbfy/umbraco-shared-backoffice`) instead of its
  own copy of the page arithmetic, so page counts, offsets and item ranges behave identically to the other UMBFY
  lists. No change to behaviour or to the rendered pager.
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
