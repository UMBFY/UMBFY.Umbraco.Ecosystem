# UMBFY Collaboration testing

## Test pyramid

### Level 1 — affected project build/tests

Run when changing Collaboration sources:

```powershell
npm run check --workspace @umbfy/umbraco-collaboration
npm test --workspace @umbfy/umbraco-collaboration
npm run build --workspace @umbfy/umbraco-collaboration

dotnet build src/Extensions/Collaboration/UMBFY.Umbraco.Collaboration/UMBFY.Umbraco.Collaboration.csproj -c Release
dotnet test src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.Tests/UMBFY.Umbraco.Collaboration.Tests.csproj -c Release
```

### Level 2 — milestone tests + architecture/frontend/package

```powershell
dotnet test src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.ArchitectureTests/UMBFY.Umbraco.Collaboration.ArchitectureTests.csproj -c Release
dotnet test src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.IntegrationTests/UMBFY.Umbraco.Collaboration.IntegrationTests.csproj -c Release

# Migrations, stores and cleanup in a real site: SQLite, or SQL Server when COLLABORATION_SQLSERVER_CONNECTION is set.
dotnet test src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.HostTests -c Release
dotnet test src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.HostTests -c Release -p:UmbracoChannel=17

.\scripts\Pack-Extension.ps1 -Name Collaboration
.\scripts\Validate-Package.ps1 -Name Collaboration
.\scripts\Validate-Collaboration-PackageContent.ps1
.\scripts\Validate-Collaboration-CleanInstall.ps1
.\scripts\Validate-Collaboration-SecurityScan.ps1
.\scripts\Validate-Collaboration-ReproduciblePack.ps1
.\scripts\Validate-Collaboration-Distribution.ps1
```

### Level 3 — full ecosystem + v17/v18 compatibility

From repository root:

```powershell
npm ci
npm run lint
npm run check
npm test
npm run build

dotnet restore UMBFY.Umbraco.Ecosystem.sln
dotnet build UMBFY.Umbraco.Ecosystem.sln -c Release --no-restore
dotnet test UMBFY.Umbraco.Ecosystem.sln -c Release --no-build

dotnet test src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.Umbraco17.Tests/UMBFY.Umbraco.Collaboration.Umbraco17.Tests.csproj -c Release
dotnet test src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.Tests/UMBFY.Umbraco.Collaboration.Tests.csproj -c Release
```

| Matrix | Host / packages | Coverage |
| --- | --- | --- |
| Umbraco 18.x | `UMBFY.Umbraco.Web` validation host (`18.1.1`) | Boot, unit, integration, pack |
| Umbraco 17.x | Package range `[17.0.0,19.0.0)` + `@umbraco-cms/backoffice@17.6.2` client compile | Compile, client tests, nuspec range, Umbraco17.Tests |

### Level 4 — production/release acceptance

COL-14 gate: full ecosystem regression, both Umbraco major versions, security/privacy checklist, marketplace/NuGet validation. See [PRODUCTION-ACCEPTANCE.md](PRODUCTION-ACCEPTANCE.md) and [ROADMAP.md](ROADMAP.md).

```powershell
.\scripts\Validate-Collaboration-ProductionAcceptance.ps1
```

## COL-13 distribution coverage

- Package content deny-list (no Client/bin/obj/tests/source maps/secrets)
- NuGet metadata Marketplace-ready (id/title/authors/license/repo/icon/readme)
- Clean install from generated nupkg against Umbraco 17.x and 18.x hosts
- Static web assets resolve after NuGet install; disappear after uninstall/clean
- Reproducible pack entry/metadata comparison
- Security + marketplace JSON + consumer docs scan
- Upgrade gate documented NOT APPLICABLE until a prior public distributable exists
- CI workflow `.github/workflows/collaboration-distribution.yml`

### Current release-candidate distribution gate

Run **Collaboration Distribution** manually on the exact candidate commit before release. It also runs on PRs to
`develop` that change the distribution machinery or package/build metadata; ordinary Collaboration source PRs retain
normal affected-project CI and the two-channel browser validation instead of repeating the full distribution suite.
The reproducibility script uses the Collaboration project version by default (or an explicit `-Version` for an
intentional historical check) and requires both packs to have that exact filename. The distribution wrapper resolves
its packed artifact with the existing provenance check, fails closed on stale or changed packages, and uses that
artifact's actual version for the reproducibility check. A missing release document fails
CI. Keep the generated package and its provenance together with the workflow result. A distribution PASS is not
V2 production acceptance: the standalone package smoke checks assembly/assets/install/uninstall, not live Umbraco
migrations or real multi-editor behavior. Require current SQL Server/SQLite, Redis/multi-node, browser and upgrade
acceptance separately; historical COL-14 artifacts are not evidence for a new package version.

## COL-12 minimum coverage

- Session lifecycle: register → heartbeat → resource/activity → leave/disconnect/expiry; duplicate disconnect/cleanup idempotent; reconnect without ghost sessions
- Multi-tab: unique user count; independent resources/activity; closing one tab keeps user online
- Rapid navigation ends on latest resource; stale responses suppressed (client claim generation)
- ~50 reconnect cycles: single session per user; client force-reclaims resource/activity
- Redis outage degrades without throwing; bounded connect backoff; no secret logging
- Redis concurrency (~50 ops) and multi-node expiry/restart converge without corrupt indexes
- Save/publish bursts (≤100) isolated; EventId dedupe bounded + TTL; publisher failure swallowed
- User load CI-fast: 10/25/50; optional extended soak (100 users) via `COLLABORATION_COL12_EXTENDED=1`
- Authorization/privacy invariants from COL-09 remain; Umbraco Content/Media path isolated from Collaboration failures
- Harness: `tests/.../Hardening/HardeningLoadHarness.cs` (no new test framework)

## COL-09 minimum coverage

- Anonymous hub rejected; authenticated BackOfficeAccess required on all hub methods
- Claimed UserKey/actor ignored; session ownership is server connection id only
- Content/media enter + snapshots require Umbraco browse permission; forged GUID discloses nothing
- Resource presence/editing events only to sessions on that resource (not Clients.All)
- DTO audit: no connection/session ids, claims, email, IP, Redis keys, property values
- Display names never fall back to email; privacy ShowResourceNames/ShowEditingState honored
- Input bounds centralized; hub throttle blocks abusive bursts without breaking normal heartbeat
- Client cannot fabricate save/publish; RefreshBaseline is own-session only
- Redis: namespaced TTL keys, no secrets in values/logs; outage does not bypass authorization
- No navigation history / editing-duration / analytics retention

## COL-08 minimum coverage

Requires Redis at `127.0.0.1:6379` (CI starts a `redis:7-alpine` service container; locally `redis-server` or Docker).

- `RedisPresenceStore` register/get/heartbeat/resource/activity/conflict/remove; duplicate remove safe
- Redis TTL grace + logical `LastSeenAt` expiry; crashed-node sessions disappear without permanent ghosts
- Multi-tab same user; closing one tab keeps the other; aggregation correct
- Two store instances / two hub nodes share Redis: Online, resource, Editing propagate
- SignalR Redis backplane delivers cross-node activity events; EventId dedupe suppresses spam
- Redis unavailable: store degrades without throwing; content save/publish handlers remain isolated
- Ownership: cannot overwrite another userKey on the same connection id
- No sensitive/history values in Redis payloads; domain Presence free of Redis
- InMemory path unchanged when `Distributed:Enabled=false`
- Manual two-node acceptance: shared DB + Redis, sticky optional with Redis backplane

## COL-07 minimum coverage

- Header App uses native `UmbHeaderAppButtonElement` + `icon-users` (no emoji / absolute panel)
- Unique online user count badge; initializing loader before first snapshot
- Team Pulse via `uui-popover-container` / `umb-popover-layout` (focus/Escape owned by Umbraco)
- Current resource section first; team list aggregates multi-location without session ids
- Team Pulse accepts optional `focusResourceKey` / `requestOpenTeamPulse` (same surface; no second dialog)
- Central `resourcePresenceIndex` unique-user-per-resource helpers (tabs do not inflate counts)
- Conflict Review latest / Dismiss; dismiss does not clear ConflictRisk/baseline
- Change notifications use native notification peeks
- Transport degraded states subtle; Umbraco remains usable when Collaboration disconnects
- **Live tree presence:** deferred — no DOM/treeItem replacement; document limitation in ARCHITECTURE.md
- Frontend check/test/build; U17+U18 visual Header App / Team Pulse proof when host available

## COL-06 minimum coverage

- Server captures current revision on resource entry; client cannot choose baseline
- Opaque `ResourceRevision` equality; invalid revision not fabricated; content + media resolution
- Clean remote change → RemoteChangeAvailable; dirty → ConflictRisk; baseline match → None
- Multiple remote changes stay stale against latest; refresh re-resolves latest (no false clear on older event)
- Multi-tab independence; refreshing one tab does not clear another
- Own-save advances only explicitly refreshed session (no session guessing)
- COL-04 dirty recalculation; COL-05 Saved/Published evaluate conflict; self-toast exclusion does not suppress same-user other-tab ConflictRisk
- Dismiss UI does not clear baseline; navigation/disconnect/expiry clear conflict; no history
- Fake client revision/clear rejected; no content values; domain Conflicts free of SignalR/Umbraco
- Frontend: clean/dirty warnings, dismiss keeps stale state, no auto-reload, dedupe, disposal

## COL-05 minimum coverage

- ContentSaved → Saved; ContentPublished → Published; MediaSaved → Saved
- GUID resource keys; safe display name; server-resolved actor (System when absent)
- Recipients scoped to same-resource collaborators; actor excluded; unrelated resources silent
- HTTP Save+Publish coalesces to Published only (no Saved+Published toast pair)
- Multi-tab recipients share EventId; frontend cross-tab dedupe for one user-facing peek
- Remote change does not clear UnsavedChanges / does not auto-reload
- Publisher failure isolated; no client-callable fake change hub methods
- DTO omits connection/session/content values; no SQL/history
- Domain/Changes free of SignalR; Umbraco handlers stay integration-side

## COL-04 minimum coverage

- Entering resource defaults to Viewing; Viewing → Editing → UnsavedChanges transitions
- Duplicate activity update idempotent (no broadcast spam)
- Per-session state; same-user multi-tab independence; strongest-state aggregation
- Closing strongest tab falls back to remaining session; navigation/disconnect/expiry clear awareness
- Multi-user isolation; concurrent activity updates safe
- Client cannot update another user/session; invalid activity rejected; resource required
- DTO omits connection/session ids and content/property values
- Initial awareness snapshot + meaningful `ResourceActivityChanged` only
- Domain/Presence free of SignalR/Redis; Umbraco dirty detection stays frontend-side
- Non-blocking same-resource warning; no save/publish notification or conflict lock behaviour

## COL-03 minimum coverage

- Valid content/media GUID identity; invalid/unsupported rejected
- Display name not part of canonical key; claimed names ignored
- Per-session resource enter/change/clear; disconnect/expiry clear resource
- Multi-tab different resources; same resource user-deduped; session count may be >1
- Multi-user isolation; concurrent updates safe
- Initial resource snapshot + meaningful enter/leave only
- Domain/Presence free of SignalR/Redis; Umbraco lookup stays in Services
- Frontend workspace entity context → resource claim; header optional location label

## COL-02 minimum coverage

- Anonymous hub connection rejected; presence uses authenticated identity only
- Browser cannot claim another user on heartbeat
- First connection → Online; multi-tab aggregation; last tab → offline/removed
- Duplicate disconnect idempotent; reconnect without ghost sessions
- Heartbeat extends TTL without broadcast spam; stale expiry via `TimeProvider`
- Away threshold + activity restore; cleanup detects Away without client traffic
- Concurrent register/disconnect/heartbeat safety
- Initial presence snapshot + meaningful `PresenceChanged` only
- Domain/Presence free of SignalR and Redis; no Platform/Web leak
- Header online count; client heartbeat stops on dispose

## COL-01 minimum coverage

- Anonymous hub connection rejected
- Authenticated hub connection accepted
- Server-derived identity (`sub` claim); impersonation ignored
- Transport connect/disconnect lifecycle + cancellation
- Bounded ping message validation
- Domain/contracts free of SignalR
- Client start/stop/dispose + duplicate init protection
- NuGet pack contains App_Plugins assets

## COL-00 minimum coverage

- Domain value validation (resources, users, sessions, presence)
- Resource identity parsing and key format
- Dependency architecture (domain free of Umbraco/Web)
- Package registration (composer discoverable)
- Frontend manifest/header app unit test
- NuGet pack contains App_Plugins assets
