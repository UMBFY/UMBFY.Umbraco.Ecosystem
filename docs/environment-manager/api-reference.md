# API reference

Management API prefix (backoffice cookie auth):

```text
/umbraco/management/api/v1.0/umbfy/environment-manager
```

Remote protocol (API key):

```text
/umbraco/umbfy/environment-manager/v1
```

## Licensing

| Method | Path | Notes |
| --- | --- | --- |
| GET | `/licensing/status` | Edition, capabilities, offline warnings |
| POST | `/licensing/activate` | Admin; body `{ envelopeJson }` |
| POST | `/licensing/clear` | Admin |
| GET | `/licensing/entitlements/{capability}` | Probe one capability |

## Environments & credentials

| Method | Path |
| --- | --- |
| GET/POST | `/environments` |
| GET | `/environments/{id}` |
| POST | `/environments/{id}/test-connection` |
| GET | `/environments/{id}/health` |
| GET | `/environments/{id}/capabilities` |
| GET | `/environments/{id}/diagnostics` |
| GET | `/environments/{id}/credentials` |
| POST | `/environments/{id}/credentials/rotate` |
| POST | `/environments/{id}/credentials/revoke` |
| POST | `/local/credentials/generate` |

## Snapshots, compare, drift, dependencies, impact

| Area | Controllers |
| --- | --- |
| Snapshots | `SnapshotsController` |
| Comparisons | `ComparisonsController` |
| Drift / baselines | `DriftController` |
| Dependencies | `DependenciesController` |
| Impact | `ImpactController` |

## Deploying in one call

| Method | Route | Permission |
| --- | --- | --- |
| POST | `/deploy/preview` | Any backoffice user. Compares both sites now |
| POST | `/deploy` | `ExecutePromotion` |
| POST | `/deploy/approved/{approvalRequestId}` | `ExecutePromotion` |
| GET | `/deploy/pending` | Any backoffice user |

`POST /deploy` takes `{ "comparisonId", "differenceKeys", "confirmed" }` and answers 200 with a `status`:
`ConfirmationRequired` (send it again with `confirmed: true`), `WaitingForApproval`, `ReviewAgain` (a site changed),
`Refused`, `Deployed` or `Failed`. Once it starts applying it finishes, also when the caller disconnects.

## Plans, approvals, deployments

| Method | Path |
| --- | --- |
| Plans | `PlansController` |
| POST | `/plans/{planId}/approval-requests` |
| POST | `/approval-requests/{id}/approve` / `reject` / `cancel` |
| GET | `/plans/{planId}/execution-eligibility` |
| POST | `/plans/{planId}/execute` |
| GET | `/deployments`, `/deployments/{id}`, steps, events, cancel |

`GET /deployments` returns a page, not a bare array:

```json
{ "items": [ … ], "total": 312, "skip": 0, "take": 25 }
```

`total` counts every deployment matching the filters, ignoring paging, so the backoffice can page the whole history.
Filters: `sourceEnvironmentId`, `targetEnvironmentId`, `planId`, `status`, and `activeOnly` (`true` = still in flight,
`false` = terminal, omitted = both). `take` is clamped to 1–200. Each deployment carries `isActive`, decided
server-side from `DeploymentStatusGroups`, so clients do not keep their own list of in-flight status names.

## Verification, recovery, bootstrap

| Method | Path |
| --- | --- |
| POST | `/deployments/{id}/verify` |
| GET | `/verifications/{id}` (+ steps/findings) |
| Recovery | `/deployments/{id}/recovery/assess`, recovery plans/execute |
| POST | `/bootstrap/preview`, `/bootstrap/plan` |

## Dashboard, setup, cluster

| Method | Path |
| --- | --- |
| GET | `/dashboard` |
| GET/PUT | `/setup` |
| GET/POST/DELETE | `/promotion-routes` |
| GET | `/cluster` |

Exact routes follow `[VersionedApiBackOfficeRoute]` attributes in the package. Live-validation proof endpoints exist under the remote protocol and are **disabled by default**.
