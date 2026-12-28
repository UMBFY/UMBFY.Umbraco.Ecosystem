# ENV-01 — Environment Registration, Secure Connectivity & Health

ENV-01 turns the ENV-00 local metadata registry into a functional **read-only** environment connection system.

> ENV-01 remote communication is read-only. Environment Manager cannot modify a remote Umbraco environment in this phase.

## Capabilities delivered

1. Register / update / delete local environment registrations
2. Configure secure outbound authentication (API key via DataProtection)
3. Test connection against a remote Environment Manager installation
4. Verify remote logical identity (with mismatch detection)
5. Read Umbraco / package / protocol versions
6. Discover ENV-01 capabilities (`Health`, `Identity`, `CapabilityDiscovery`)
7. Evaluate remote health (overall + individual checks)

## Environment registration

A registration stores:

- stable local GUID identity (never the URL)
- display name and explicit `EnvironmentType`
- base endpoint
- enabled state
- authentication type + credential **reference**
- expected / verified remote identity
- connection status and last probe metadata

Production must be selected explicitly as `EnvironmentType.Production`. It is never inferred from hostnames such as `prod.example.com`.

## Remote identity

Each installation advertises a logical identity via configuration:

```json
{
  "UMBFY": {
    "EnvironmentManager": {
      "LocalIdentity": "ENV-PROD-001",
      "LocalEnvironmentType": "Production",
      "RemoteApiKey": "<from user-secrets or environment variables>"
    }
  }
}
```

If a previously verified remote identity changes, the probe result is `IdentityMismatch`. The verified identity is **not** auto-replaced.

## Authentication / secrets

| Concern | Behavior |
| --- | --- |
| Auth modes (ENV-01) | `None` (constrained localhost/dev), `ApiKey` |
| Outbound secrets | Stored as ASP.NET Core DataProtection payloads in `umbfyEnvironmentManagerCredentials.protectedSecret` |
| Credential reference | Opaque `envcred:{guid}` on the environment row |
| Incoming remote API key | Configuration / user-secrets / env vars (`RemoteApiKey`) — not package-table plaintext |

## Remote protocol API

Read-only endpoints (machine auth via `X-UMBFY-EM-ApiKey` or `Authorization: Bearer`):

```text
GET /umbraco/umbfy/environment-manager/v1/identity
GET /umbraco/umbfy/environment-manager/v1/health
GET /umbraco/umbfy/environment-manager/v1/capabilities
```

These endpoints do not expose secrets, connection strings, filesystem paths, or mutation operations.

## Management API

Backoffice Management API (existing conventions):

```text
GET/POST    .../environment-manager/environments
GET/PUT/DELETE .../environment-manager/environments/{id}
POST        .../environment-manager/environments/{id}/test-connection
GET         .../environment-manager/environments/{id}/health
GET         .../environment-manager/environments/{id}/capabilities
```

`DELETE` removes **local registration only** and never contacts the remote environment.

## Compatibility

- Local protocol version: `1`
- Compatible remote protocol versions: `1`
- Incompatible remote versions → `ConnectionStatus.Incompatible`

## Security

- HTTPS is required except constrained localhost HTTP when `AllowHttpForLocalhost` is enabled
- TLS validation is never globally bypassed
- SSRF controls: scheme allow-list, reject credentials-in-URL, block link-local/metadata hosts, same-host redirect only
- `DenyRemoteMutationGateway` remains in force

### SSRF threat model

Operators can point Environment Manager at arbitrary URLs. ENV-01 therefore:

- rejects non-http(s) schemes (`file://`, custom protocols)
- rejects embedded URL credentials
- blocks common cloud metadata / link-local targets
- does not follow cross-host redirects
- bounds timeouts

Backoffice administrators are not treated as unrestricted server-network access.

## Persistence

- Migration `environment-manager-registry-v1` (ENV-00) → `environment-manager-connectivity-v2` (ENV-01)
- ENV-00 rows are preserved; new columns default safely
- Credentials table stores protected secrets only

## Non-goals

Snapshots, comparison, drift, promotion, synchronization, rollback, and any remote writes belong to later ENV phases.
