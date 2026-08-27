# UMBFY Collaboration architecture

## Product identity

| Item | Value |
| --- | --- |
| Product | UMBFY Collaboration |
| NuGet | `UMBFY.Umbraco.Collaboration` |
| Namespace | `UMBFY.Umbraco.Collaboration` |
| Alias prefix | `UMBFY.Collaboration.` |
| App_Plugins | `/App_Plugins/UMBFY.Collaboration/` |

Tagline: *Real-time presence, editing awareness and conflict prevention for Umbraco teams.*

## COL-12 production hardening

- Session lifecycle + multi-tab aggregation remain connection-scoped; stale sessions expire via cleanup/TTL (no permanent ghosts).
- SignalR automatic reconnect re-registers presence via hub `OnConnectedAsync`; the client **force-reclaims** the last known resource/activity so collaborators converge without navigation.
- Rapid workspace navigation uses monotonic claim generations so stale `SetCurrentResource` / `SetActivity` responses cannot overwrite the latest intent.
- Redis outage degrades Collaboration only (bounded connect backoff, no hot retry loop, connection strings never logged); Umbraco save/publish handlers stay isolated.
- Load harness (`HardeningLoadHarness`) parameterizes Users / SessionsPerUser / NodeCount / ReconnectCycles / EventCount for CI-fast and optional extended soak.

## Locked principles

- **One product, one source codebase** — shared implementation compiled and tested against Umbraco 17 and 18.
- **Umbraco 17 + 18 support** — NuGet range `[17.0.0,19.0.0)`; independent validation per major version.
- **Resource-based collaboration model** — generic keys such as `content:<guid>`, not integer Umbraco IDs in domain logic.
- **SignalR behind abstraction** — `ICollaborationRealtimeTransport`; no hub logic in domain.
- **Distributed-store abstraction** — `IPresenceStore` isolates future Redis/backplane implementations.
- **Non-blocking editing by default** — awareness over hard locks unless explicitly configured later.
- **Privacy-first presence** — collaboration awareness, not employee monitoring.
- **Load-balancer readiness** — ephemeral presence designed for horizontal scale (COL-08).
- **Ecosystem integration capability** — extension SDK surface planned (COL-11).

## Dependency boundaries

```text
Collaboration domain/contracts
    must not depend on Platform/Web

Collaboration package
    must not depend on UMBFY Ecosystem application Web code

Frontend
    communicates through Collaboration contracts/API surface

Umbraco-specific code
    stays at infrastructure/integration edge (Composers, Umbraco/, Api/)
```

Version-specific API differences, if encountered, are isolated in a small compatibility layer — never scattered through business logic.

## Security invariants

- Never trust a user ID supplied by browser JavaScript.
- Realtime identity must come from authenticated Umbraco identity.
- Presence data is scoped to authenticated backoffice users.
- No anonymous presence endpoint.
- No user-history tracking by default.
- Heartbeats are ephemeral and must not become an audit log.
- No arbitrary resource access granted merely because presence exists.

## Privacy foundation

UMBFY Collaboration is a **collaboration-awareness product, not employee monitoring software.**

Default future behaviour:

| Data | Default |
| --- | --- |
| Active presence | Ephemeral |
| Heartbeat history | Not persisted as audit data |
| Navigation history | Not retained |
| Idle state | Coarse |
| Activity retention | Configurable/opt-in if introduced |

## Realtime and presence

```text
Backoffice UI
    → authenticated SignalR connection (`/umbraco/collaborationHub`)
    → CollaborationHub (Authorize: BackOfficeAccess)
    → ICollaborationRealtimeTransport
    → IPresenceService / IPresenceStore (ephemeral, in-memory for COL-02)
```

COL-01 registers `SignalRCollaborationRealtimeTransport` and maps the authenticated hub.

Identity is always derived from the authenticated Umbraco backoffice principal (`sub` claim). Client-claimed user identifiers are ignored.

### COL-02 user presence

User-level states (`Online` / `Away` / `Offline`) are separate from transport states (`Connecting` / `Connected` / `Reconnecting` / `Disconnected`).

- Sessions are keyed by SignalR connection id internally; multiple tabs aggregate to one `UserPresence`.
- Heartbeats refresh session TTL; coarse `isActive` drives Online vs Away.
- Stale sessions expire via `PresenceCleanupHostedService` (do not rely only on `OnDisconnectedAsync`).
- Clients receive an initial snapshot plus meaningful `PresenceChanged` events only (not every heartbeat).
- Public DTOs omit connection ids, session ids, and auth claims.
## COL-03 Resource Presence

```text
session CurrentResource (per connection)
    → IResourcePresenceService
    → scoped ResourcePresenceChanged / ResourcePresenceSnapshot
```

- Canonical identity: `content:<guid>` / `media:<guid>` (GUID normalized). Display name is metadata only.
- Client claims are validated/normalized by `ICollaborationResourceResolver`; claimed display names are ignored.
- Optional Umbraco display-name lookup loads names only (no property values). Resource presence requires Umbraco browse access (COL-09).
- Multiple tabs keep independent session resources while user-level presence remains aggregated.
- Session disconnect/expiry clears attached resource presence (no second expiry system).

## COL-04 Editing Awareness

```text
session ResourceActivity (Viewing | Editing | UnsavedChanges)
    → IEditingAwarenessService
    → ResourceActivityChanged / ResourceAwarenessSnapshot
```

- Resource presence and editing awareness are separate: opening an editor defaults to **Viewing**.
- Activity is stored **per session** (multi-tab independence). User-facing DTOs aggregate with precedence `UnsavedChanges > Editing > Viewing`.
- Client activity claims are hints only; identity remains server-derived; property/content values are never transmitted.
- Frontend `CollaborationEditingContextService` uses supported entity-detail `getHasUnpersistedChanges()` — no DOM scraping or per-keystroke SignalR.
- Meaningful transitions only (duplicate state is idempotent). Disconnect/navigation/expiry clear awareness through the existing session lifecycle.
- Same-resource warning is informational and non-blocking (no locks, save blocking, or conflict prevention — those are COL-06).
- Save/publish notifications are **not** implemented here (COL-05).

## COL-05 Change Notifications

```text
Umbraco ContentSaved / ContentPublished / MediaSaved
    → notification handlers (integration)
    → IChangeNotificationService
    → resource-scoped SignalR ChangeNotificationReceived
    → ephemeral backoffice peek
```

- Post-success Umbraco notifications only (never pre-operation).
- Actor from `IBackOfficeSecurityAccessor` (System when absent). Never from browser/session spoofing.
- Recipients: active COL-03 sessions on the same resource; actor user excluded across tabs.
- HTTP requests defer Saved until response completion so Publish suppresses paired Saved.
- No client-callable hub publish methods. No property values. No persistence/history.
- Culture/variant labels omitted in COL-05 (U17/U18 notification culture APIs differ); resource-level awareness only.
- Incoming remote change does not clear COL-04 dirty state or auto-reload.
- Handler/publisher failures are logged and never fail Umbraco save/publish.
- Resource change/editing broadcasts target only sessions currently on that resource (not `Clients.All`).
- Resource visibility uses `ICollaborationResourceAuthorizationService` (Umbraco content/media permissions) — COL-09.

## COL-09 Security & Privacy

```text
authenticated Backoffice principal
    → server-derived UserKey / safe DisplayName
    → ICollaborationResourceAuthorizationService (Umbraco permissions)
    → resource-scoped hub ops + scoped SignalR recipients
```

- Hub requires `BackOfficeAccess`; every method re-resolves identity from the principal; client UserKey/actor/session claims are ignored.
- Content/media enter and snapshots call `IContentPermissionService` / `IMediaPermissionService` (browse). Unauthorized forged GUIDs return denial without disclosing names/presence.
- Resource presence/editing events are delivered only to connections currently on that resource (no global resource metadata broadcast).
- Privacy options (`UMBFY:Collaboration:Privacy`): `ShowResourceNames`, `ShowEditingState` — cannot bypass Umbraco permissions.
- Display names never fall back to email; neutral label is `Backoffice user`.
- Lightweight per-connection hub throttle (heartbeat/resource/activity/snapshots).
- Collaboration remains awareness-only: ephemeral presence, no navigation history, no editing-duration analytics, no productivity metrics.
- Permission revocation is eventual: sessions already on a resource may briefly retain association until clear/disconnect/next authorized enter/snapshot; meaningful ops re-check access. Heartbeats do not re-poll permissions.
- Redis remains infrastructure-only (TTL keys, no secrets/content in values, connection strings not logged).

## COL-06 Conflict Guard

```text
session BaselineRevision + ConflictState
    → IConflictDetectionService
    → ICollaborationResourceRevisionResolver (Umbraco VersionId adapter)
    → ConflictStateChanged (per connection)
```

- Opaque `ResourceRevision` tokens (equality only). Server captures baseline on resource entry; browser cannot forge baseline/revision.
- States: `None` | `RemoteChangeAvailable` | `ConflictRisk`. Session-scoped (multi-tab independent).
- COL-05 Saved/Published evaluate conflict for **all** same-resource sessions, including the actor’s other tabs (self-toast exclusion must not hide cross-tab stale risk).
- Own-save baseline advance requires explicit `RefreshBaseline` for the owning connection (no guessing which tab saved).
- Dismiss UI does not clear baseline/stale state. No auto-reload of dirty editors; workspace `reload()` + server re-resolve on explicit refresh.
- Non-blocking by default — no hard locks, no automatic save cancellation, no DOM/monkey-patch save interception.
- U17/U18: no supported cross-version save-action intercept; persistent pre-save conflict warning is the COL-06 guard. Ephemeral only (no SQL/history).

## COL-07 Backoffice UX / Team Pulse

```text
Header App (UmbHeaderAppButtonElement + icon-users)
    → uui-popover-container / umb-popover-layout
    → Team Pulse (current resource first, then team)
```

- Replaces COL-00..06 development header (emoji + absolute panel) with native Umbraco Header App + UUI.
- Compact header: `icon-users` + online count badge; attention indicators for remote/conflict/reconnect without transport spam.
- Team Pulse popover: Current resource collaborators, then Team list; conflict Review latest / Dismiss (dismiss does not clear baseline).
- Change peeks remain on native `UMB_NOTIFICATION_CONTEXT`.
- Consumes existing COL-01..06 client services — no duplicate stores.
- U18 resource GUID lookup uses `IContentServiceBase<T>.GetById(Guid)` (U18 removed Guid overloads from `IContentService`/`IMediaService`).
- Central `resourcePresenceIndex` (unique users per `content|media:<guid>`) feeds Team Pulse resource filter and is ready for a future tree indicator.
- `requestOpenTeamPulse({ resourceKey })` opens the same Team Pulse surface filtered to one resource.

### Live Tree Presence — DEFERRED (U17.6.2 + U18.1.1)

Inspected public backoffice extension surfaces on both majors. **No stable, supported, cross-version API can decorate Content/Media tree rows with a live interactive presence indicator** without replacing or monkey-patching Umbraco’s tree items.

| Candidate | U17 | U18 | Why insufficient for COL-07 tree UX |
| --- | --- | --- | --- |
| `treeItem` (`forEntityTypes`) | yes | yes | Resolver takes **first** matching manifest only (`umb-tree-item` TODO). A package `treeItem` for `document`/`media` **replaces** `Umb.TreeItem.Document` / Media — not decoration. Would require forking the whole official item (navigation, draft, collections, flags). |
| `entitySign` + server `flags` | yes | yes | Driven by **static server entity flags** (e.g. pending changes), rendered as small **icon overlays** with `pointer-events: none`. Not live SignalR state, not a count beside the label, not clickable to open Team Pulse, not keyboard-activatable as a separate control. |
| `entityAction` / `treeAction` | yes | yes | Actions menus / tree chrome — not an inline presence badge beside the node label. |
| DOM injection / MutationObserver | n/a | n/a | **Forbidden** for COL-07. |

**Production UX for COL-07 remains:** Header App + Team Pulse + workspace resource/editing/conflict awareness.

**Follow-up:** ship Live Tree Presence when Umbraco exposes a supported tree-item decoration/slot (or multi-`treeItem` composition) on both supported majors — consuming `resourcePresenceIndex` + `requestOpenTeamPulse` without DOM patching.

## COL-08 Distributed Presence

```text
IPresenceStore
    ├─ InMemoryPresenceStore   (Distributed:Enabled = false — single-node/dev)
    └─ RedisPresenceStore      (Distributed:Enabled = true — multi-node)

SignalR
    └─ AddStackExchangeRedis backplane when distributed is enabled
```

- Configuration section: `UMBFY:Collaboration:Distributed` (`Enabled`, `ConnectionString` or `ConnectionStrings` indirection via `ConnectionStringName`, `KeyPrefix` / `InstanceName`).
- Redis keys are namespaced and TTL-bound (`session` / `user` / `resource` indexes). No content values, claims, email, IP, or history.
- Session ownership: upsert rejects userKey mutation for an existing connection id.
- Logical expiry remains `LastSeenAt` + cleanup hosted service (any node); Redis TTL is a grace safety net so crashed nodes cannot leave permanent ghosts.
- Domain/Presence/Contracts/Conflicts/Changes stay Redis-free; Redis types live under `Infrastructure` (+ composer wiring).
- Redis outage: Collaboration degrades (empty/unavailable presence); Umbraco save/publish handlers still swallow Collaboration failures.
- EventId dedupe: bounded publisher-side set + existing frontend cross-tab EventId dedupe.
- Sticky sessions are **not** required when the Redis SignalR backplane is enabled (WebSockets may still benefit from sticky routing at the load balancer, but presence/events converge via Redis).
