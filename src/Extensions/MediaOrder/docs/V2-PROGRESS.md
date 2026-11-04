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
| 7 Hardening & PR | In progress | Unit/vitest/U17 green; Playwright host not run in this session |

## Stash / WIP preservation

Unrelated `feature/starter-kit` working-tree changes were stashed as `wip-starter-kit-before-media-order-v2` before branching. Local untracked `deploy/docker/compose.override.yaml` left untouched.

## Validation log

```text
dotnet build ...MediaOrder.csproj -p:SkipClientBuild=true  → 0 errors (U18)
dotnet test ...MediaOrder.Tests -p:SkipClientBuild=true → 19 passed
dotnet test ...MediaOrder.Umbraco17.Tests -p:UmbracoChannel=17 -p:SkipClientBuild=true → 2 passed
npm run build --workspace @umbfy/umbraco-media-order → success
npm test --workspace @umbfy/umbraco-media-order → 25 passed
dotnet test tests/UMBFY.Umbraco.Architecture.Tests --filter MediaOrder|Boundary → exit 0
```

### Not run in this session

- Full `scripts/verify.sh` / `verify.ps1`
- Live Playwright against a running validation host (needs env credentials)
- SQL Server + SQLite migration smoke on a fresh host DB
- 10k/50k media performance measurements
- NuGet pack publish (owner action)

## Known remaining gaps (honest)

- Advanced filter chips on the Browse toolbar are not fully wired to the query API (Collections view uses the query API; Browse keeps native collection sorting).
- Bulk rename / replace UI dialogs are API-complete; dedicated Lit dialogs are minimal/preview-modal only.
- Content Guard HTTP adapter is soft; default DI registers Null adapter.
- Large-library performance numbers not measured yet.
- GitHub Actions org may still be billing-blocked (`runner_id: 0`); local evidence is authoritative.
