# Environment Manager UI/UX

**Branch:** `cursor/environment-manager-dashboard-ui-e755`  
**Base:** `develop` (PR #134 merged)  
**Package version:** `1.0.0-rc.1`

## Information architecture

```text
Environment Manager
├── Overview          Centered dashboard: metrics, topology, live transfer, table, activity, health, cluster
├── Environments      Register, connect, snapshot, diagnostics, credentials
├── Compare           Diff → dependencies → impact → plan → approve → execute
├── Deployments       Active/history list, durable transfer progress, cancel request
├── Verification      Independent post-promotion verification
├── Recovery          Assessments and recovery executions
├── Activity          Operational event feed from dashboard API
├── Settings          Safety, routes, inbound credentials (+ links to Setup/Bootstrap/Licensing)
├── Setup             Guided first-time wizard (secondary nav)
├── Bootstrap         Fresh-target bootstrap preview/plan (secondary nav)
└── Licensing         Edition / entitlements (secondary nav)
```

Legacy **History** nav alias was removed; history lives under Deployments tabs.

## Dashboard layout

Centered fluid shell (`max-width: 1600px`):

1. Header — brand icon, title, package version, readiness badge, refresh, Add Environment  
2. Six metric cards — Environments, Active Transfers, Pending Approvals, Failed Operations, Verified Deployments (7d), Cluster Nodes  
3. Mid grid — Environment Topology (Local → Staging → Production templates) + Active Transfer  
4. Lower grid — Environments table, Recent Activity, Environment Health + Cluster Status  

Unconfigured Staging/Production appear as dashed template cards (“Not configured”) — never marked healthy until a successful connection test.

Local auto-registration uses `POST …/environments/ensure-local` (`AuthenticationType.None`). Duplicate Local for the same `LocalIdentity` is prevented server-side.

## Design system

Scoped Lit components under `Client/src/ui/`:

| Component | Purpose |
| --- | --- |
| `umbfy-em-page-header` | Brand icon, title, version, subtitle, refresh timestamp, actions slot |
| `umbfy-em-status-badge` | Accessible status + tone (success/warning/danger/running) |
| `umbfy-em-metric-card` | Navigable dashboard metric tile with icon |
| `umbfy-em-empty-state` | Empty / onboarding panels |
| `umbfy-em-transfer-progress` | Durable deployment progress from server step counts |
| `status-copy` | Humanized connection/cluster/activity labels |
| `emShellStyles` | Shared spacing/responsive shell tokens (UUI theme aware) |

Brand icon: `/App_Plugins/UMBFY.EnvironmentManager/assets/environment-manager-icon.png`.

Colors prefer UUI CSS variables for light/dark theme support.

## Real-time monitoring

| Concern | Implementation |
| --- | --- |
| Transport | Authenticated Management API polling (4s) while Overview is open / Deployments detail is active |
| Durable state | `GET …/deployments/{id}` |
| Progress | `succeededSteps` / `totalSteps` (indeterminate when total is 0) |
| Cancel | `POST …/cancel` — requests stop of remaining steps; **does not** roll back |
| Browser refresh | Reloads dashboard + reconstructs active deployment from server |
| Disconnect | Stops polling only; server execution continues |
| SignalR | Not introduced (no Redis assumption); polling is the supported transport |

## Responsive behavior

- Desktop (≥1024): multi-column metrics, topology + transfer side-by-side, three-column lower grid  
- Tablet (≥768): horizontal topology, stacked secondary panels  
- Mobile (≤767): single column, vertical topology, environment cards instead of table  

## Accessibility

- Status badges use `role="status"` and text labels (not color alone)
- Metric cards are keyboard-focusable links where navigable
- `prefers-reduced-motion` disables progress animations
- Live regions for refresh timestamps and transfer progress
- Semantic headings on each dashboard panel

## Live validation evidence

Captured against a disposable Umbraco 18 validation host with Environment Manager App_Plugins loaded.

| View | Artifact |
| --- | --- |
| Overview 1440px | `/opt/cursor/artifacts/em-dashboard-1440.png` |
| Overview 1920px | `/opt/cursor/artifacts/em-dashboard-1920.png` |
| Overview 768px | `/opt/cursor/artifacts/em-dashboard-768.png` |
| Overview 375px | `/opt/cursor/artifacts/em-dashboard-375.png` |

**Note:** On a fresh install the Environment Manager section must be granted to a user group (Users → User Groups → Administrators → Sections). Without that grant the package loads but the section is hidden.

## Known limitations

1. Compare still hosts the full plan→approve→execute panel (not yet split into a separate wizard shell).
2. No SignalR backplane; polling only.
3. Activity feed is the dashboard `recentActivity` aggregate (not a dedicated audit store UI).
4. Section ACL is not auto-granted to Administrators on install.
5. Marketplace marketing screenshots under `marketplace/screenshots/` are separate from these live captures.

## Testing

```bash
cd src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/Client
npm run lint && npm run check && npm test && npm run build
```
