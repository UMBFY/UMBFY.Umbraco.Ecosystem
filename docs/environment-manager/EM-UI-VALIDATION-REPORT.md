# EM-UI Validation Report

## Automated

| Check | Result |
|-------|--------|
| Client `npm run lint` | PASS |
| Client `npm run check` | PASS |
| Client `npm test` (32) | PASS |
| Client `npm run build` | PASS |
| .NET `DashboardAggregation*` + `ConnectionDisplayStatus*` | PASS (5) |

## Functional defect checks

| Item | Result | Notes |
|------|--------|-------|
| Local connection Unknown on Environments | PASS (code) | `EnvironmentMapper` uses `ConnectionDisplayStatus` |
| Snapshot without baseline guidance | PASS (code) | Dashboard warnings + Environments/Overview UI |
| Bootstrap same source/target | PASS (code) | Explicit error + disabled actions |
| Empty Activity clarity | PASS (code) | Unified empty state + non-exhaustive copy |
| Free-license restrictions explained | PASS (code) | Sync & Deploy note + Licensing restricted list |
| Setup progress from server state | PASS (code) | Wizard merges setup API + derived config |
| Legacy routes | PASS (existing) | Pathnames preserved; setup/bootstrap/licensing still routable |
| Icon uniqueness | PASS | New md5 ≠ Hub |

## Browser evidence (Umbraco 18)

Disposable host: Umbraco 18.1.1 unattended SQLite.

### Screenshot index

| File | Content |
|------|---------|
| `/opt/cursor/artifacts/em-refine2-overview.png` | Overview cards + Open setup |
| `/opt/cursor/artifacts/em-refine2-environments.png` | Compact table, Local Healthy |
| `/opt/cursor/artifacts/em-refine2-add-env-modal.png` | Add environment sidebar modal |
| `/opt/cursor/artifacts/em-refine2-sync-deploy.png` | Sync & Deploy steps + license note |
| `/opt/cursor/artifacts/em-refine2-activity.png` | Unified Activity empty state |
| `/opt/cursor/artifacts/em-refine2-settings.png` | Settings workspace |
| `/opt/cursor/artifacts/em-refine2-overview-375.png` | Overview @ 375px |
| `/opt/cursor/artifacts/em-refine2-icon-512.png` | New package icon |
| `/opt/cursor/artifacts/em-refine2-icon-48.png` | 48px icon |

| Viewport | Overview | Environments | Sync & Deploy | Activity | Modals |
|----------|----------|--------------|---------------|----------|--------|
| 1440 | PASS | PASS | PASS | PASS | PASS |
| 375 | PASS | — | — | — | — |

## Umbraco 17

| Item | Result |
|------|--------|
| Disposable Umbraco 17 browser matrix | NOT RUN / BLOCKED in this agent session (host validated on channel 18; 17 build not re-hosted here) |

Recommend CI `environment-manager-live-validation` / dual-channel jobs once org Actions billing allows.
