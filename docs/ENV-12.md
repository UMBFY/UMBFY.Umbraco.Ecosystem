# ENV-12 — Dashboard, Setup & Operator UX

ENV-12 is the backoffice operator surface for Environment Manager: dashboard summary, guided setup, promotion routes, credential administration, diagnostics, deployments list, recovery entry, and fresh-target bootstrap.

Backend APIs and domain services ship with this phase; the Client UI consumes them only — no fake data, no dead buttons.

## What ENV-12 adds

| Area | Purpose |
| --- | --- |
| Dashboard | Aggregated environment, deployment, approval, drift, and activity summary |
| Setup wizard | Resumeable steps matching `SetupStep` enum |
| Promotion routes | Allowed source → target paths |
| Credentials | Metadata list, rotate (one-time plaintext), revoke, local inbound generate |
| Diagnostics | Per-environment readiness matrix |
| Bootstrap | Preview + plan for near-empty targets via ENV-07 PromotionPlan |
| Deployments / Recovery / Settings UX | Operator navigation beyond Compare-only workflows |

## Pipeline (unchanged)

```text
Compare → Plan → Approve → Execute → Verify → Recover
```

ENV-12 does not weaken deny-by-default mutation. Remote mutation still requires an approved, eligible plan and ENV-09 execution.

## Management API

| Method | Path |
| --- | --- |
| GET | `/dashboard` |
| GET / PUT | `/setup` |
| GET / POST / DELETE | `/promotion-routes` |
| GET | `/environments/{id}/credentials` |
| POST | `/environments/{id}/credentials/rotate` |
| POST | `/environments/{id}/credentials/revoke` |
| POST | `/local/credentials/generate` |
| GET | `/environments/{id}/diagnostics` |
| POST | `/bootstrap/preview` |
| POST | `/bootstrap/plan` |
| GET | `/deployments` (list; existing detail/execute remain) |

Live-validation disposable proof:

| Method | Path |
| --- | --- |
| POST | `/live-validation/proof/dashboard` |

## Dashboard

Returns counts and recent items only — no secrets. Topology items include type for LOCAL → DEV → STAGING → PROD ordering (custom names allowed). `SetupIncomplete` drives the Overview CTA into the Setup wizard.

## Setup steps

```text
CurrentEnvironmentIdentified
RemoteAccessConfigured
RemoteRegistered
ConnectionTested
RoutesDefined
InitialSnapshotCaptured
Completed
```

Progress is persisted via `PUT /setup` with the completed step list. The UI resumes at the first incomplete step.

## Credentials

- **GET never returns plaintext secrets** — metadata and scopes only.
- Rotate / generate return plaintext **once** in the response body.
- Local generate creates an inbound API key so remotes can authenticate against this site.

## Topology

Environment types are ordered for display: Local → Development → Testing → Staging → Production → Custom/other. Display names are free-form; type drives strip order.

## Bootstrap (uSync independence)

Bootstrap **does not require a uSync package**. It evaluates source/target snapshots, uses the ENV-09 mutation support matrix, and produces a normal server-side `PromotionPlan`. Operators then approve/execute/verify through the existing Compare path.

### In scope

Managed schema kinds aligned with ENV-02 / ENV-09: DocumentType, ElementType, DataType, Template, DictionaryItem, Language.

### Out of scope / limitations

- **Composition** and **Domain** standalone CUD remain unsupported (blocked, never faked)
- **Content** and **media** are not bootstrapped
- Filesystem, package binaries, and arbitrary database state are not included
- Target must be empty / near-empty per bootstrap candidate rules
- Unsupported required operations surface as blockers or warnings — never silent success

## Client navigation

| View | Weight | Element |
| --- | --- | --- |
| Overview | 100 | `overview.element.ts` |
| Setup | 95 | `setup.element.ts` |
| Environments | 90 | `environments.element.ts` (+ diagnostics / credentials) |
| Compare | 80 | `compare.element.ts` |
| Promotions | 70 | `deployments.element.ts` |
| Recovery | 65 | `recovery.element.ts` |
| Bootstrap | 60 | `bootstrap.element.ts` |
| History | 55 | alias → deployments (history tab) |
| Settings | 50 | `settings.element.ts` |

Deployments poll while status is Running; closing the browser **stops polling only** and does not cancel the server transfer.

## Live proof

`RunDashboardProofAsync` proves dashboard aggregation, setup persistence, route upsert, credential rotate without secret leakage on GET, and bootstrap **preview + plan** on a synthetic empty target.

Same-host reality: after ENV-09/10/11 the local Umbraco DB already has managed schema, so the proof cannot execute a full live bootstrap without Create collisions. Instead it:

1. Registers disposable target `aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0d01` ("ENV12 Bootstrap Target")
2. Saves an empty Completed snapshot for that env id
3. Captures the seeded local environment as source (latest)
4. Asserts `PreviewAsync` → `ReadyForReview` / `isBootstrapCandidate`
5. Asserts `GenerateBootstrapPlanAsync` yields Create steps

Full dual-host bootstrap execute remains Scenario C when Host B is a fresh Clean starter.

Success detail: `LIVE DASHBOARD: PASS (bootstrap=preview+plan on synthetic empty target; no same-host execute)`.

Validate script banner: **ENV-12 RESULT**.

## Next

Operator polish and packaging beyond ENV-12 scope (marketplace UX, multi-tenant ops) as needed.
