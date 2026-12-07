# Media Order 2.0 — Features

Module index for V2. Status is honest about Browse vs Collections wiring.

| Module | Area | Status | Notes |
| --- | --- | --- | --- |
| A | Sorting | Done | Native + index-backed fields; list-view decorator; Hub default sort includes `updateDate` |
| B | Filtering / search | Done | Server query API; Browse filters open Collections once (or save as a named search); scoped to the user's start nodes |
| C | Grid / table / preview | Done | Browse table shows media type names; Collections grid (thumbnails) and table |
| D | Media Picker | Done | Package modal override reuses list/query path |
| E | Bulk management | Done | Collections selection: favorite, rename (modal), move (folder picker), CSV export |
| F | Favorites / collections | Done | Per-user favorites, saved searches (create/delete), smart collections incl. *Needs attention*, server pagination |
| G | Duplicates | Done | SHA-256 groups (hashed in the background); no auto-delete |
| H | Replacement | Done | *Replace file…* action; site upload rules and media type enforced |
| I | Insights | Done | Index health center, admin rebuild, action cards, type breakdown, largest/recent files, CSV report |
| J | Content Guard | Partial | Soft adapter; Null registered by default (package works without it) |
| K | Smart Folder Import | Done | Folder upload with hierarchy, conflicts, preview, progress, retry, report — see [FOLDER-IMPORT.md](FOLDER-IMPORT.md) |
| M | Smart Media Picker | Done | Property editor UI on the native `Umbraco.MediaPicker3` schema with upload files / folder / drag-and-drop — see [SMART-MEDIA-PICKER.md](SMART-MEDIA-PICKER.md) |
| L | Security | Done | Section policies on every endpoint; SQL-scoped to media start nodes; recycle bin excluded |

## CSV export

- `POST umbfy/media-order/bulk/export-csv` — selected keys, per-key auth, `text/csv` attachment
- `GET umbfy/media-order/insights/export` — paged index export for authorized rows (cap `min(MaxBatchSize, 1000)`)

No storage paths are included in CSV payloads.
