# Media Order 2.0 — Features

Module index for V2. Status is honest about Browse vs Collections wiring.

| Module | Area | Status | Notes |
| --- | --- | --- | --- |
| A | Sorting | Done | Native + index-backed fields; list-view decorator; Hub default sort includes `updateDate` |
| B | Filtering / search | Partial | Server query API complete; Collections uses it; Browse advanced filter chips not fully wired |
| C | Grid / table / preview | Done | Metadata enrichment + preview modal |
| D | Media Picker | Done | Package modal override reuses list/query path |
| E | Bulk management | Done | Rename preview/execute, move, favorites; CSV export API (`bulk/export-csv`) |
| F | Favorites / collections | Done | Per-user favorites + saved searches / smart collections workspace |
| G | Duplicates | Done | SHA-256 groups; no auto-delete |
| H | Replacement | Done | Binary replace preserving media identity |
| I | Insights | Done | Aggregates + optional largest-files list; index CSV export (`insights/export`) |
| J | Content Guard | Partial | Soft adapter; Null registered by default |

## CSV export

- `POST umbfy/media-order/bulk/export-csv` — selected keys, per-key auth, `text/csv` attachment
- `GET umbfy/media-order/insights/export` — paged index export for authorized rows (cap `min(MaxBatchSize, 1000)`)

No storage paths are included in CSV payloads.
