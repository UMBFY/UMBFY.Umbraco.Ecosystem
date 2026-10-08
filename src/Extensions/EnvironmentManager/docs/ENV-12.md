# ENV-12 — Dashboard, Setup & Operator UX

Package-local companion to `/docs/ENV-12.md`. ENV-12 ships the operator backoffice for Environment Manager on top of existing ENV-00…ENV-11 APIs plus dashboard/setup/routes/credentials/diagnostics/bootstrap endpoints.

## Client modules

| Module | Functions |
| --- | --- |
| `dashboard.api.ts` | `fetchDashboard`, topology helpers |
| `setup.api.ts` | `getSetup`, `saveSetup` |
| `routes.api.ts` | list / create / delete promotion routes |
| `credentials.api.ts` | list, rotate, revoke, generateLocal |
| `diagnostics.api.ts` | `fetchDiagnostics` |
| `bootstrap.api.ts` | `previewBootstrap`, `createBootstrapPlan` |
| `deployments.api.ts` | + `listDeployments` |

Auth follows the shared `authHeaders` / `baseUrl` pattern used by ENV-09+ client modules.

## UI surfaces

- **Overview** — real dashboard only (counts, topology strip, approvals, drift, activity, setup CTA)
- **Setup** — wizard steps = `SetupStep`; resume from `completedSteps`
- **Environments** — Diagnostics matrix + Credentials (rotate shows one-time secret once; revoke confirms)
- **Deployments** — list + poll Running; History nav aliases this view
- **Recovery** — recent executions via `GET /recovery/executions`; assess via deployment picker + Compare link
- **Bootstrap** — source/target → preview → plan id → Compare for approve/execute
- **Settings** — safety, routes CRUD, local inbound credential generate, diagnostics note

## Bootstrap vs uSync

Honest scope: bootstrap uses comparison + ENV-09 `MutationSupportMatrix` without requiring uSync. It does **not** sync content/media, and Composition/Domain remain unsupported for standalone mutation.

Same-host live proof uses a synthetic empty target snapshot (preview + plan only). Full bootstrap execute against a second empty Umbraco host is dual-host Scenario C.

## Tests

Client: `manifests.test.ts` aliases/weights; API module tests for dashboard/setup/deployments list. Run `npm test`, `npm run lint`, `npm run build` in `Client/`.
