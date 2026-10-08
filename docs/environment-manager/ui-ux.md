# Environment Manager UI/UX

**Branch:** `cursor/environment-manager-ui-e755`  
**Base:** `feature/environment-manager` (PR #134 still open to `develop`)  
**Package version:** `1.0.0-rc.1`

## Information architecture

```text
Environment Manager
├── Overview          Live metrics, topology, cluster, alerts, activity snippet
├── Environments      Register, connect, snapshot, diagnostics, credentials
├── Compare           Diff → dependencies → impact → plan → approve → execute
├── Deployments       Active/history list, durable transfer progress, cancel request
├── Verification      Independent post-promotion verification
├── Recovery          Assessments and recovery executions
├── Activity          Operational event feed from dashboard API
├── Setup             Guided first-time wizard
├── Bootstrap         Fresh-target bootstrap preview/plan
├── Licensing         Edition / entitlements
└── Settings          Safety, routes, inbound credentials
```

Legacy **History** nav alias was removed; history lives under Deployments tabs.

## Design system

Scoped Lit components under `Client/src/ui/`:

| Component | Purpose |
| --- | --- |
| `umbfy-em-page-header` | Brand optional, title, subtitle, refresh timestamp, actions slot |
| `umbfy-em-status-badge` | Accessible status + tone (success/warning/danger/running) |
| `umbfy-em-metric-card` | Dashboard metric tile |
| `umbfy-em-empty-state` | Empty / onboarding panels |
| `umbfy-em-transfer-progress` | Durable deployment progress from server step counts |
| `emShellStyles` | Shared spacing/responsive shell tokens (UUI theme aware) |

Brand icon: `/App_Plugins/UMBFY.EnvironmentManager/assets/environment-manager-icon.png`.

Colors prefer UUI CSS variables for light/dark theme support. Hard-coded risk colors remain only inside the legacy Compare detail borders until that view is fully extracted.

## Real-time monitoring

| Concern | Implementation |
| --- | --- |
| Transport | Authenticated Management API polling (4s) while status ∈ Running/Pending/Queued/Cancelling |
| Durable state | `GET …/deployments/{id}` |
| Progress | `succeededSteps` / `totalSteps` (indeterminate when total is 0) |
| Cancel | `POST …/cancel` — requests stop of remaining steps; **does not** roll back |
| Browser refresh | Reloads list + reconstructs selected deployment from server |
| Disconnect | Stops polling only; server execution continues |
| SignalR | Not introduced (no Redis assumption); polling is the supported transport |

## Responsive behavior

- Desktop (≥1024): multi-column metrics, side-by-side deployment detail
- Tablet: stacked layout for Deployments/Verification
- Mobile (≤599): single-column metrics, full-width forms, vertical topology

## Accessibility

- Status badges use `role="status"` and text labels (not color alone)
- Focus-visible outlines on selectable rows
- `prefers-reduced-motion` disables progress animations
- Live regions for refresh timestamps and transfer progress

## Live validation evidence (disposable Umbraco 18)

Captured against `https://127.0.0.1:44372/umbraco` with Environment Manager App_Plugins loaded.

| View | Artifact |
| --- | --- |
| Overview (desktop) | `/opt/cursor/artifacts/em-overview-desktop.png` |
| Environments | `/opt/cursor/artifacts/em-environments-desktop.png` |
| Deployments | `/opt/cursor/artifacts/em-deployments-desktop.png` |
| Verification | `/opt/cursor/artifacts/em-verification-desktop.png` |
| Overview (mobile ~375px) | `/opt/cursor/artifacts/em-overview-mobile.png` |

**Note:** On a fresh install the Environment Manager section must be granted to a user group (Users → User Groups → Administrators → Sections). Without that grant the package loads but the section is hidden.

## Known limitations

1. Compare still hosts the full plan→approve→execute panel (not yet split into a separate wizard shell).
2. No SignalR backplane; polling only.
3. Activity feed is the dashboard `recentActivity` aggregate (not a dedicated audit store UI).
4. Section ACL is not auto-granted to Administrators on install.
5. Marketplace marketing screenshots under `marketplace/screenshots/` are separate from these live captures.

## Testing

```bash
npm run lint --workspace @umbfy/umbraco-environment-manager
npm run check --workspace @umbfy/umbraco-environment-manager
npm run test --workspace @umbfy/umbraco-environment-manager
npm run build --workspace @umbfy/umbraco-environment-manager
```
