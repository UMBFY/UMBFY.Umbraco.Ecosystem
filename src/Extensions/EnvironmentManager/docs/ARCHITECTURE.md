# Environment Manager Architecture

Structural reference package: **UMBFY Content Guard** (persistence + Management API), with Collaboration/Hub conventions for packaging, Hub discovery, and section UI.

## Boundaries

| Boundary | Location |
| --- | --- |
| Domain | `Domain/Environments`, `Domain/Connection`, `Domain/Capabilities`, `Domain/Health`, `Domain/Snapshots`, `Domain/Comparison` |
| Contracts | `Contracts/` |
| Persistence | `Persistence/` |
| Security | `Security/` (endpoint validation, redirect policy) |
| Remote transport | `Remote/` (`HttpRemoteEnvironmentClient`) |
| Safety | `Safety/` |
| Application services | `Services/` |
| Management API | `Api/` |
| Remote protocol API | `Api/Remote/` |
| Umbraco integration | `Composers/`, package migration plan |
| Hub discovery | `HubRegistration/`, `HubConfiguration/`, `HubDiagnostics/` |
| Backoffice | `Client/` |

Future engines (snapshot, comparison, planning, promotion, verification) must remain outside Domain/Contracts.

## Environment identity

- Stable local GUID identity is authoritative for registrations.
- Endpoint URLs are mutable references and must never become identity.
- Remote logical identity (`LocalIdentity` / verified remote identity) is separate and used for mismatch detection.
- `EnvironmentType.Production` is explicit for later safeguards.

## Persistence

- `umbfyEnvironmentManagerEnvironments` — metadata + non-secret connection state
- `umbfyEnvironmentManagerCredentials` — DataProtection-protected outbound secrets
- Migrations: `environment-manager-registry-v1` → `environment-manager-connectivity-v2`

## Safety

`IRemoteMutationGateway` has a single implementation: `DenyRemoteMutationGateway`.

ENV-01 remote communication is read-only.

Required future pipeline:

```text
Compare → Plan → Approve → Execute → Verify
```

## Hub

Environment Manager registers into the shared UMBFY package registry for local discovery. Hub server deployment is intentionally on hold and is not required for local development.
