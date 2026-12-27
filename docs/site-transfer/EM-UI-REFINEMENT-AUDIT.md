# EM-UI Refinement Audit

**Branch:** `feature/environment-manager-ui-refinement`  
**Starting SHA (this refinement iteration):** `9b69e99` (post PR #243 merge into develop)  
**Prior modernization:** EM-UI-01…06 (four-tab nav, overview metrics, form/settings modals)

## Already implemented (preserve)

| Area | Status |
|------|--------|
| Four primary destinations + settings gear | Done (`umbfy-em-section-main-views`) |
| Overview three metrics + activity preview | Done (env list not capped) |
| Environment create/edit sidebar modal | Done |
| Settings help modal launcher | Done |
| Sync & Deploy step chrome wrapping compare | Done |
| Activity consolidating deployments + events | Partial (split panels) |
| Legacy redirects for compare/deployments/verification/recovery | Done |
| Dashboard local→Healthy remap | Done (dashboard only) |

## Gaps vs this assignment

| Requirement | Gap |
|-------------|-----|
| Overview rich cards (snapshot count, drift, actions, placeholders) | Env list is name/status only |
| Environments compact UUI table + action menu | Stacked 10-button layout |
| Details/diagnostics/drift/credentials in modals | Inline panels |
| Activity unified history + detail modal | Two empty-prone panels; inline expand |
| Setup guided wizard modal | Full-page checklist; overview deep-links `/view/setup` |
| Bootstrap contextual | Standalone page only |
| Licensing friendly labels + activate modal | Raw capability IDs + JSON textarea |
| Local connection Unknown on Environments | Registry seeds Unknown; mapper does not apply trusted-local display rule |
| Snapshot complete without baseline guidance | UI does not surface readiness warning clearly |
| New multi-size icon + SVG source | Single PNG; needs SVG + size set |
| Legacy setup/bootstrap/licensing redirects | Manifests still mount full pages (redirects unused) |

## Screenshot discrepancies (from live validation)

1. Overview shows Local Healthy via dashboard remap; Environments shows Connection Unknown for same Local instance.
2. Environments wastes horizontal space (meta left, buttons far right / stacked).
3. Activity shows two sparse panels instead of one coherent feed.
4. Licensing surfaces technical entitlement strings as primary UX.
5. Setup is a button-heavy wizard page, not a contextual modal.

## Defect root-cause notes (investigation targets)

1. **Local Unknown** — intentional seed status; dashboard remaps for Local+None auth; Environments API does not. Fix: shared display helper in `EnvironmentMapper`.
2. **Missing baseline guidance** — snapshot success ≠ baseline; surface warning when latest snapshot exists and `baselineSnapshotId` is null.
3. **Bootstrap same source/target** — server should reject; ensure UI disables identical selection.
4. **Empty Activity** — feed is dashboard aggregate (cap 20) + deployments list; not exhaustive history. Clarify copy; unify rows.
5. **Free-license restrictions** — surface humanized restricted capabilities in Sync & Deploy / deploy review.
6. **Setup progress** — prefer authoritative setup API state over manual “mark complete” where possible.
7. **Legacy routes** — keep setup/bootstrap/licensing pages routable OR redirect to settings + open modal; prefer contextual modal from Settings/Overview.
8. **Icon** — replace package + App_Plugins assets; update references; remove unused sizes only when unreferenced.

## Implementation mapping

| Workstream | Primary files |
|------------|---------------|
| Dashboard enrichment | `DashboardEnvironmentItem`, `EnvironmentDashboardService`, `DashboardMapper`, client `dashboard.api.ts` |
| Local status display | `EnvironmentMapper.cs` |
| Overview redesign | `overview.element.ts` |
| Environments table + menus | `environments.element.ts`, `environment-details.modal.*` |
| Activity unify | `activity.element.ts`, `activity-details.modal.*` |
| Setup wizard | `setup-wizard.modal.*`, settings/overview entry points |
| Licensing | `licensing.element.ts`, `license-activate.modal.*` |
| Icon | `assets/icons/*`, `icon.png`, `Client/public/assets/*` |
| Tests | Client vitest + `DashboardAggregationTests` / Environments mapping tests |
