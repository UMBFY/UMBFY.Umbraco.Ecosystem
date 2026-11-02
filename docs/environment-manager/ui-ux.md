# Environment Manager UI/UX

**Branch:** `feature/environment-manager-ui-refinement`  
**Base:** `develop`  
**Package version:** `1.0.0-rc.1`

## Information architecture

```text
Environment Manager
├── Overview          Health, active ops, needs attention, recent activity
├── Environments      Register / edit (modal), snapshots, diagnostics
├── Sync & Deploy     Schema compare → plan → approve → execute
├── Activity          Deployments + operational events
└── Settings (gear)   Routes, credentials, licensing, setup, bootstrap
```

Legacy pathnames (`compare`, `deployments`, `verification`, `recovery`, …) remain routable for bookmarks.

## Design system

Scoped Lit components under `Client/src/ui/` plus Hub-style custom section host.

Modals: `Client/src/modals/*` using `umbOpenModal` / `UmbModalBaseElement`.

## Real-time monitoring

Authenticated Management API polling (4s). No SignalR / Redis requirement.

## Documentation pack

- `EM-UI-01-AUDIT.md`
- `EM-UI-02-IMPLEMENTATION.md`
- `EM-UI-03-MODALS.md`
- `EM-UI-04-SYNC-DEPLOY.md`
- `EM-UI-05-VALIDATION.md`
- `EM-UI-06-RELEASE-REPORT.md`
