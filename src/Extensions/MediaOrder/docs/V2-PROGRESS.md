# Media Order V2.0 — Progress

Branch: `feature/media-order-v2` (from `origin/develop`)  
Target package version: `2.0.0`  
PR target: `develop`

## Phase status

| Phase | Status | Notes |
| --- | --- | --- |
| 0 Audit & design | Done | `V2-AUDIT.md`, `V2-ARCHITECTURE.md` |
| 1 Sorting & filtering | Done | Extended sort fields + query API + list-view decorator |
| 2 Metadata & preview | Done | Metadata index, notifications, preview API/modal |
| 3 Favorites & collections | Done | Stores/services + Collections section view |
| 4 Bulk management | Done | Rename preview/execute, move, favorites bulk API |
| 5 Duplicates & replacement | Done | SHA-256 groups + replacement service/API |
| 6 Insights & integrations | Done | Insights view/API; Null Content Guard adapter (soft) |
| 7 Hardening & PR | Done (local) | CSV export APIs; Hub V2 flags/limits; rename/sort/migration tests; FEATURES/UPGRADE docs. Playwright host / pack still owner-run |

## Stash / WIP preservation

Unrelated `feature/starter-kit` working-tree changes were stashed as `wip-starter-kit-before-media-order-v2` before branching. Local untracked `deploy/docker/compose.override.yaml` left untouched.

## Validation log

```text
dotnet test ...MediaOrder.Tests -p:SkipClientBuild=true → 74 passed
dotnet test ...MediaOrder.Umbraco17.Tests -p:UmbracoChannel=17 -p:SkipClientBuild=true → 2 passed
```

### Not run in this session

- Full `scripts/verify.sh` / `verify.ps1`
- Live Playwright against a running validation host (needs env credentials)
- SQL Server + SQLite migration smoke on a fresh host DB
- 10k/50k media performance measurements
- NuGet pack publish (owner action)

## Hardening additions (phase 7)

- Bulk CSV: `POST umbfy/media-order/bulk/export-csv` (authorized keys only; no storage paths)
- Insights CSV: `GET umbfy/media-order/insights/export` (+ optional `largestFiles` on insights payload)
- Hub configuration: V2 feature flags + `maxBatchSize` / `hashingConcurrency` / `indexBatchSize` / `largeFileThresholdBytes`; `updateDate` + index-backed sort options
- Docs: `FEATURES.md`, `UPGRADE.md`; README known limitations clarified for Browse vs Collections

## Hardening (follow-up after #312)

- Default exports for Collections/Insights/Preview (blank section views without them).
- Browse filter toolbar chips + save search (Apply in Collections); bulk rename Lit modal.
- Client vitest **38 passed**; Playwright specs extended for filters/collections/insights (host-gated).

## Known remaining gaps (honest)

- Browse advanced filters do not replace the native Media collection query path — they persist as saved searches for Collections (by design to avoid blanking native Browse).
- Media replacement Lit UI remains API-first (preview modal covers metadata; replace uses management API).
- Content Guard HTTP adapter is soft; default DI registers Null adapter.
- Large-library performance numbers not measured yet; SQL Server/SQLite migration smoke and NuGet pack not run in this session.
- GitHub Actions org may still be billing-blocked (`runner_id: 0`); local evidence is authoritative.

## 2.0 finalization (`feature/media-order-v2-finalization`)

Audit: [`V2-FINALIZATION-AUDIT.md`](V2-FINALIZATION-AUDIT.md). Folder import guide: [`FOLDER-IMPORT.md`](FOLDER-IMPORT.md).

| Phase | Status | Evidence |
| --- | --- | --- |
| 0 Audit | Done | Defects D1–D10 confirmed in code |
| 1 Security + index reliability | Done | Section policies, SQL scoping, upload policy, background index job; unit tests |
| 2+3 Collections + Insights | Done | Live screenshots (17 and 18) |
| 4+5 Smart Folder Import | Done | Planner unit tests; live imports on 17 and 18, SQLite and SQL Server |
| 6 Browse filters, replace, labels | Done | Live Browse/Collections checks |
| 7 Validation | Done (local) | See below |
| 8 Docs + PR | Done | README, FEATURES, UPGRADE, TESTING, FOLDER-IMPORT, CHANGELOG |

### Validation (measured in this session)

| Check | Result |
| --- | --- |
| `UMBFY.Umbraco.MediaOrder.Tests` (Umbraco 18 / 17) | 131 / 131 passed on each channel (incl. `MediaImportServiceTests`) |
| `UMBFY.Umbraco.MediaOrder.Umbraco17.Tests` | 2 / 2 passed |
| Client `tsc`, `eslint --max-warnings=0`, vitest | clean; 65 / 65 passed |
| Package migration on a fresh database | Reaches `media-order-v2-path-scope-import` on SQLite (18) and SQL Server 2022 (17 and 18) |
| `dotnet pack` | `UMBFY.Umbraco.MediaOrder.2.0.0.nupkg`, Umbraco range `[17.0.0, 19.0.0)`, no Hub dependency (not published) |
| Live UI, Umbraco 18.1.1 + SQL Server 2022 | Import 4 folders + 13 files (2 system files skipped, 1 `.exe` rejected); re-import merge + rename → 13 `name (1)`; merge + skip → nothing to import; Collections and Insights correct |
| Live UI, Umbraco 17.6.2 + SQL Server 2022 | Same scenario, same results |
| Live UI, Umbraco 18.1.1 + SQLite | Same scenario, same results |

Folder import timing (browser → finished, Playwright, single container, small generated PNGs, upload concurrency 3,
Umbraco 18.1.1 + SQL Server 2022 in Docker on the same machine):

| Files | Folders | Time | Failed |
| --- | --- | --- | --- |
| 100 | 2 | 6.8 s | 0 |
| 500 | 6 | 31.4 s | 0 |
| 1000 | 11 | 58.2 s | 0 |

SQLite (Umbraco 18.1.1, after start-up indexing settled): 100 files in 5.1 s and 500 in 29.2 s in one run. Under
sustained creation (from ~70 to 1000 items, run-dependent) Umbraco's cache-instruction messenger on SQLite stalls: the
blocked stacks are Umbraco core only (`BatchedDatabaseServerMessenger.SendMessages` vs
`CacheInstructionService.ProcessAllInstructions` → `LastSyncedRepository`). Affected items fail with a retryable error.
Mitigations in the package: uploads one at a time on SQLite, media creation serialised, index job paused during
imports. **Use SQL Server for large imports**; SQLite is fine for small folders and development.

Bugs found by live validation and fixed before the PR:

- Chrome sends a folder-picked file's relative path as the multipart file name → Umbraco `InvalidFileName`.
- The temporary-file value must be a `JsonObject`; a `JsonElement` is rejected by the upload value editors.
- Hash-queue database writes ran inside parallel tasks (Umbraco scopes are not safe there) → sequential writes.
- Store writes now take the media-tree write lock first; media creation is serialised per server.
- Checkbox labels rendered as visible text on Collections cards; the "index is being built" banner showed while only
  fingerprints were pending.

### Extended live checks (Umbraco 17.6.2 and 18.1.1, SQL Server 2022, fresh databases)

Each check passed on **both** versions (Playwright driving the real backoffice; users created through the Management API):

| Check | Result |
| --- | --- |
| Partial failure (one upload's network request aborted) | *Completed with errors*, 16 created, the failed file named with a reason |
| Retry failed | Only the failed file uploaded; *Completed*, no duplicates |
| Cancel during a 500-file import | *Cancelled*; 118–130 items imported were kept; no further uploads |
| Collections sort by name, quick preview, bulk rename preview, table view | Pass |
| Media Picker on a document (Home → Hero, Clean starter kit) | Media Order picker opens, browses into an imported folder, returns the selected image to the property (not saved) |
| Restricted user (Media section, start node = one imported folder) | Insights scoped (13 of 186–332 files), Collections limited to the folder, import into the Media root refused (403 with message), index rebuild 403 |
| Content-only user | `query` allowed (Umbraco's `SectionAccessForMediaTree`, needed by pickers; scoped to their start nodes); insights, bulk, import and index endpoints 403 |

Found and fixed by these runs: sorting a collection by name failed on SQL Server ("column specified more than once in
ORDER BY"; SQLite tolerated it) and the upload byte total was doubled after *Retry failed*.

### Not done / owner actions

- GitHub Actions is billing-blocked for the org; CI evidence is the local run above.
- 10k+ media library performance (query/Insights) not measured.
- Not exercised live: very large single files near the request limit, two editors importing into the same folder at the
  same moment (covered by the per-server create lock and unit tests only), browsers other than Chromium.
- NuGet publish, release and deployment are owner actions.
