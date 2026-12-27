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
| GET | `/setup/readiness` |
| GET/POST/DELETE | `/promotion-routes` |
| GET | `/cluster` |

### `GET /setup/readiness`

Readiness checks for this installation. Each check carries `id`, `category`, `status`
(`Pass` / `Warn` / `Fail` / `Skipped`), `detail`, an optional `fixHint`, an in-app `fixPath`,
a `docsPath`, and `isBlocking`. The report's `isReady` is false when any blocking check fails.
Read-only and safe to poll; a failing probe degrades one check rather than the response.

## Settings (backoffice-owned configuration)

| Method | Path | Notes |
| --- | --- | --- |
| GET | `/settings` | Effective values plus per-key provenance (`Configuration` / `Database` / `Default`) |
| PUT | `/settings` | Administrator only. Members left out are unchanged |

Precedence is **configuration > backoffice (database) > package default**. A key present in
`appsettings.json` (or environment variables / user-secrets) is reported with `isEditable: false`
and a `PUT` that tries to change it is rejected with `SettingPinnedByConfiguration`, so
infrastructure-as-code stays authoritative. Saves apply without an application restart.

Backoffice-owned keys: `LocalIdentity`, `LocalEnvironmentType`, `NodeInstanceIdentity`,
`AllowHttpForLocalhost`, `AllowPrivateNetworkEndpoints`, `ConnectionTimeoutSeconds`,
`SnapshotRetentionCount`, `RequireConfirmedClusterTopologyForMutation`, plus a local `DisplayName`.
`RemoteApiKey`, `AllowUnauthenticatedRemoteReads`, `TrustTestLicenseKey` and `LiveValidation`
remain configuration-only by design.

## Pairing (one-paste environment connection)

| Method | Path | Notes |
| --- | --- | --- |
| POST | `/pairing/code` | Administrator only. Issued **on the environment to be read** |
| POST | `/pairing/redeem` | Administrator only. Run **on the managing environment** |

`POST /pairing/code` accepts `{ "baseUrl": "https://staging.example.com", "lifetimeMinutes": 60 }`
(both optional; the request origin and 60 minutes are the defaults) and returns a `code`, its
`expiresUtc`, and `warnings` for plain HTTP, loopback URLs, or a placeholder identity. The code
embeds this site's base URL, identity, type, protocol version, and **inbound API key** — treat it
like a password. An existing inbound key is reused rather than rotated, so environments already
paired keep working.

`POST /pairing/redeem` accepts `{ "code": "UMBFY-EM1.…", "name": "optional", "createRouteFromLocal": true,
"createRouteToLocal": false }`. It decodes the code, applies the normal SSRF endpoint policy,
registers (or updates) the peer, probes the connection immediately, and optionally creates
promotion routes. Rejections use stable codes: `PairingCodeMissing`, `PairingCodeMalformed`,
`PairingCodeExpired`, `PairingCodeVersionMismatch`, `PairingCodeIncomplete`, `PairingSelfReference`,
`PairingEndpointRejected`, `PairingRegistrationRejected`.

Exact routes follow `[VersionedApiBackOfficeRoute]` attributes in the package. Live-validation proof endpoints exist under the remote protocol and are **disabled by default**.
