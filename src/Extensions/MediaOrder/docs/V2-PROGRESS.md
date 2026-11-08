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
