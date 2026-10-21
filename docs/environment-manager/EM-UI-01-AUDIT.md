# EM-UI-01 — Environment Manager UI Audit

**Branch:** `feature/environment-manager-ui-refinement`  
**Base:** `develop` @ `e3c9189`  
**Package:** `src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager`  
**Backoffice:** Lit + `@umbraco-cms/backoffice` 17.6.2 (UUI tokens; hosts Umbraco 17/18)

## 1. Current architecture

| Layer | Location | Notes |
| --- | --- | --- |
| Extension registration | `Client/src/manifests.ts`, `bundle.manifests.ts`, `entrypoints/entrypoint.ts` | Section + 11 `sectionView`s; no modals |
| Views | `Client/src/components/*.element.ts` | Large god-views (Compare ~1746 LOC, Environments ~1067, Overview ~1093) |
| Shared UI | `Client/src/ui/*` | page-header, metric-card, status-badge, empty-state, transfer-progress, status-copy, emShellStyles |
| API clients | `Client/src/api/*.ts` | Management API under `/umbraco/management/api/v1.0/umbfy/environment-manager` |
| Backend | `Api/*`, `Services/*`, `Domain/*` | ENV-00–15 execution, approval, recovery, cluster — **do not rewrite** |

Reference pattern for custom section chrome: `UMBFY.Umbraco.Hub` (`umbfy-hub-section` + main-views).

## 2. UI component inventory

| Component | Role | Reuse |
| --- | --- | --- |
| `umbfy-em-page-header` | Title, brand, refresh stamp, actions | Keep; add settings gear slot usage |
| `umbfy-em-status-badge` | Tone + accessible status text | Keep |
| `umbfy-em-metric-card` | Metric tile with optional href | Keep; Overview reduces to 3 |
| `umbfy-em-empty-state` | Empty / onboarding | Keep |
| `umbfy-em-transfer-progress` | Durable deployment progress | Keep |
| `status-copy` | Humanize enums / relative time | Keep |
| `emShellStyles` | Centered shell, reduced-motion | Keep / extend lightly |

**Missing:** Umbraco modal tokens/elements (Content Guard already uses `umbOpenModal` + `UmbModalBaseElement` — adopt that pattern).

## 3. Navigation and route inventory

| Pathname | Alias | Weight | Disposition |
| --- | --- | --- | --- |
| `overview` | SectionView.Overview | 100 | **Primary** |
| `environments` | SectionView.Environments | 90 | **Primary** |
| `compare` | SectionView.Compare | 80 | Rename → Sync & Deploy; keep `compare` as legacy alias |
| `deployments` | SectionView.Deployments | 70 | Legacy → Activity (hidden from primary tabs) |
| `verification` | SectionView.Verification | 68 | Legacy → Activity |
| `recovery` | SectionView.Recovery | 65 | Legacy → Activity (contextual) |
| `activity` | SectionView.Activity | 58 | **Primary** |
| `settings` | SectionView.Settings | 56 | Gear / Help — not primary tab |
| `setup` | SectionView.Setup | 48 | Settings / onboarding |
| `bootstrap` | SectionView.Bootstrap | 46 | Settings / Sync workflow |
| `licensing` | SectionView.Licensing | 44 | Settings |

Default Umbraco section tab chrome shows **all** sectionViews → excessive navigation.

## 4. Existing operational workflows

1. Register / edit environment, test connection, snapshots, drift, diagnostics, credentials (Environments)
2. Compare → dependencies → impact → plan → approve → execute → verify → recover (Compare god-view)
3. Deployment list + durable poll (Deployments)
4. Independent verification list (Verification)
5. Recovery assessment / execute (Recovery)
6. Dashboard activity feed (Activity / Overview)
7. Guided setup wizard (Setup)
8. Bootstrap fresh target (Bootstrap)
9. Licensing activate/status (Licensing)
10. Routes, local credentials, safety messaging (Settings)

## 5. Duplicated or unnecessary UI

- Overlapping deployment/verification/recovery surfaces across Compare + dedicated views
- Overview metric density (6 cards) vs operator need for “what needs attention”
- Inline forms/panels in Environments instead of modals
- Setup / Bootstrap / Licensing as peer nav to daily workflows
- No shared modal shell → inconsistent overlays (some pages use expand-in-page panels)

## 6. Technical debt

- Compare element owns entire promotion pipeline UI (hard to test / navigate)
- Environments mixes listing with form, snapshots, drift, diagnostics, credentials
- No `umbOpenModal` usage in EM Client
- Entrypoint empty (no wiring for shared contexts)
- Section ACL still not auto-granted (documented; preserve Umbraco user-group model)

## 7. Accessibility issues

- Dense Compare page: limited focus management for nested panels
- Inline expand panels lack dialog semantics / focus trap
- Some status still relies on badge color + short labels (status-copy helps)
- Live polling can update often — must keep polite live regions

## 8. Responsive layout issues

- Overview grid improved (1600px shell) but Environments / Compare still left-heavy forms
- Wide tables without mobile card fallback outside Overview
- Compare steps not presented as a progressive wizard

## 9. Existing reusable components

Listed in §2. Hub section host is the template for filtering primary tabs while keeping legacy routes.

## 10. Required improvements (this branch)

1. Four primary destinations: Overview, Environments, Sync & Deploy, Activity  
2. Settings via gear (settings route retained, hidden from primary tabs)  
3. Native Umbraco modals for environment add/edit/details and settings  
4. Minimal Overview (3 metrics, env summary, activity, active transfer, first-run empty state)  
5. Sync & Deploy guided steps wrapping existing compare/plan/execute APIs  
6. Activity consolidates history + deep links to verification/recovery where eligible  
7. Docs EM-UI-01…06 + tests + disposable host evidence  

## 11. Proposed implementation mapping

| Capability | New home |
| --- | --- |
| Dashboard / health / active ops | Overview |
| CRUD env, probe, snapshots, diagnostics | Environments + modals |
| Compare → plan → approve → execute → verify | Sync & Deploy (`sync-deploy`, legacy `compare`) |
| Deployment/verification/recovery history | Activity (+ detail modal / contextual actions) |
| Setup, bootstrap, licensing, routes, credentials admin | Settings (gear) |
| Transfer progress | Overview + Sync & Deploy + Activity detail |

## Must not modify (backend safety)

- Execution engine, fencing, plan freshness, approval eligibility  
- Credential storage / remote mutation deny-by-default  
- Entitlement evaluation server-side  
- Recovery assessment rules and verification independence  
- Cluster coordination contracts  

UI is not the security boundary; privileged actions remain Management-API authorized.

## Out of scope

Content/media sync, app binary deploy, full DB backup/restore, NuGet publish, production changes, unrelated packages.
