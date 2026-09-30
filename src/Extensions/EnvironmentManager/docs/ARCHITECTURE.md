# Environment Manager Architecture (ENV-00)

Structural reference package: **UMBFY Content Guard** (persistence + Management API), with Collaboration/Hub conventions for packaging, Hub discovery, and section UI.

## Boundaries

| Boundary | Location |
| --- | --- |
| Domain | `Domain/Environments`, `Domain/Capabilities`, `Domain/Snapshots`, `Domain/Comparison` |
| Contracts | `Contracts/` |
| Persistence | `Persistence/` |
| Safety | `Safety/` |
| Application services | `Services/` |
| Management API | `Api/` |
| Umbraco integration | `Composers/`, package migration plan |
| Hub discovery | `HubRegistration/`, `HubConfiguration/`, `HubDiagnostics/` |
| Backoffice | `Client/` |

Future engines (remote transport, snapshot, comparison, planning, promotion, verification) must remain outside Domain/Contracts.

## Environment identity

- Stable GUID identity is authoritative.
- Endpoint URLs are mutable references and must never become identity.
- `EnvironmentType.Production` is explicit for later safeguards.

## Persistence

- Package-owned table: `umbfyEnvironmentManagerEnvironments`
- Deterministic migration: `environment-manager-registry-v1`
- No credentials/secrets columns

## Safety

`IRemoteMutationGateway` has a single ENV-00 implementation: `DenyRemoteMutationGateway`.

Required future pipeline:

```text
Compare → Plan → Approve → Execute → Verify
```

## Hub

Environment Manager registers into the shared UMBFY package registry for local discovery. Hub server deployment is intentionally on hold and is not required for local development.
