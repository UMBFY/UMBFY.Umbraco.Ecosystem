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

## Plans, approvals, deployments

| Method | Path |
| --- | --- |
| Plans | `PlansController` |
| POST | `/plans/{planId}/approval-requests` |
| POST | `/approval-requests/{id}/approve` / `reject` / `cancel` |
| GET | `/plans/{planId}/execution-eligibility` |
| POST | `/plans/{planId}/execute` |
| GET | `/deployments`, `/deployments/{id}`, steps, events, cancel |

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
