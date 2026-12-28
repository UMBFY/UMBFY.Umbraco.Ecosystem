---
name: pkg-collaboration
description: Working on UMBFY.Umbraco.Collaboration (src/Extensions/Collaboration): real-time presence, resource presence, editing awareness, change notifications, conflict guard, SignalR hub, Redis distributed mode, privacy. Use for any change there.
---

# Collaboration

Real-time awareness for backoffice editors, privacy-first and non-blocking. Docs:
`src/Extensions/Collaboration/docs/` (`ARCHITECTURE.md`, `configuration.md`, `multi-node.md`, `redis.md`,
`privacy-security.md`, `TESTING.md`).

## Structure (`UMBFY.Umbraco.Collaboration/`)

`Collaboration/` (Domain, Contracts, Sessions, Presence, Resources, Changes, Conflicts) · `Realtime/`
(`CollaborationHub` at `/umbraco/collaborationHub`, `ICollaborationRealtimeTransport`, SignalR transport, throttle) ·
`Infrastructure/` (stores, Redis) · `Services/` · `Notifications/` · Hub integration folders · `Client/`.

## Invariants

- Identity comes only from the authenticated backoffice principal (`sub`); client-supplied user ids and display names
  are ignored. Hub is `[Authorize]` with BackOfficeAccess; no anonymous endpoints.
- Resources are generic keys (`content:<guid>`, `media:<guid>`), never integer ids in domain logic; resource presence
  requires browse access to that item.
- SignalR stays behind `ICollaborationRealtimeTransport`; storage behind `IPresenceStore`. No hub logic in the domain.
- Presence is ephemeral: no heartbeat/navigation history, no audit log of activity. Public DTOs never contain
  connection ids, session ids or claims.
- Stale sessions expire by TTL cleanup (`PresenceCleanupHostedService`), not only on disconnect.
- Reconnect re-claims the last resource/activity; claim generations prevent stale responses overwriting newer intent.
- Distributed mode (`UMBFY:Collaboration:Distributed:Enabled`) uses Redis presence + SignalR Redis backplane; a Redis
  outage degrades Collaboration only, never save/publish. Connection strings are never logged.
- Non-blocking by default (awareness, not locks). The actor's own save must not prompt their own clean tab.

## Tests

`tests/` under the package: `.Tests`, `.Umbraco17.Tests`, `.ArchitectureTests`, `.IntegrationTests`;
`HardeningLoadHarness` for load/soak (`collaboration-col12-soak.yml`); scripts `Validate-Collaboration-*.ps1`.
Follow the test pyramid in `src/Extensions/Collaboration/docs/TESTING.md`.
