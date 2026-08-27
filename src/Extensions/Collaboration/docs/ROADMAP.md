# UMBFY Collaboration roadmap

## Branching model

```text
develop
   │
   └── package/collaboration
          │
          ├── feature/collaboration-col-00-foundation
          ├── feature/collaboration-col-01-realtime
          ├── feature/collaboration-col-02-presence
          └── ...
```

Every COL milestone: `feature/collaboration-col-XX-*` → PR → `package/collaboration`.

Only after **COL-14 PASS** may `package/collaboration` → `develop`, then `develop` → `main` after full ecosystem validation.

---

## COL-00 Foundation

**Goal:** Establish dual-version package architecture, build pipeline, documentation, tests, NuGet packaging, and Umbraco 17/18 compatibility gates.

**Scope:** Domain/contracts foundation, minimal header app proof, CI integration, architecture boundaries, pack/validate scripts.

**Non-goals:** Realtime transport, presence runtime, editing awareness, conflict detection, distributed store, Team Pulse UX.

**Exit gate:** Package builds, tests pass, `dotnet pack` + validation succeed, v17/v18 compatibility tests pass, minimal backoffice extension renders.

---

## COL-01 Realtime Runtime

**Goal:** SignalR hub behind `ICollaborationRealtimeTransport` with authenticated connections.

**Scope:** Hub, connection lifecycle, transport abstraction implementation, foundation integration tests.

**Non-goals:** Presence persistence, resource tracking, conflict logic.

**Exit gate:** Authenticated realtime connection established from backoffice; no anonymous endpoints.

---

## COL-02 Presence

**Goal:** Ephemeral online presence for authenticated backoffice users.

**Scope:** Heartbeats, `IPresenceStore`/`IPresenceService` implementations, idle coarse state.

**Non-goals:** Resource-scoped presence, history/audit retention, Redis.

**Exit gate:** Users see who is online; heartbeats are ephemeral only.

---

## COL-03 Resource Presence

**Goal:** Resource-scoped presence using generic `CollaborationResource` identity.

**Scope:** Viewing state per resource key (`content:<guid>`, etc.), resolver integration.

**Non-goals:** Editing detection, notifications, conflict guard.

**Exit gate:** Presence reflects current resource context without integer Umbraco ID coupling.

---

## COL-04 Editing Awareness

**Goal:** Surface who is actively editing a resource.

**Scope:** Editing activity state, non-blocking default behaviour.

**Non-goals:** Locking, conflict resolution, publish/save notifications.

**Exit gate:** Editors see editing awareness on open resources.

**Status:** Implemented on `feature/collaboration-col-04-editing-awareness`.

---

## COL-05 Change Notifications

**Goal:** Notify collaborators of save/publish events on shared resources.

**Scope:** Save/publish activity signals through realtime transport.

**Non-goals:** Full activity history, comments, workflow integrations.

**Exit gate:** Subscribed clients receive ephemeral change notifications.

**Status:** Implemented on `feature/collaboration-col-05-change-notifications`.

---

## COL-06 Conflict Guard

**Goal:** Prevent silent overwrite conflicts with awareness prompts.

**Scope:** Conflict detection rules, guard UX hooks, non-blocking defaults.

**Non-goals:** Hard locks, workflow engine integration.

**Status:** Implemented on `feature/collaboration-col-06-conflict-guard`.

---

## COL-07 Backoffice UX / Team Pulse

**Goal:** Polished Team Pulse UI replacing COL-00 proof extension.

**Scope:** Header/sidebar presence UI, resource indicators, design system alignment.

**Non-goals:** Analytics dashboard, employee monitoring features; **Live Content/Media tree node decoration** (deferred — no stable public U17+U18 tree decoration API; see ARCHITECTURE.md).

**Status:** Implemented on `feature/collaboration-col-07-team-pulse-ux` (Header App + Team Pulse + workspace awareness). Tree Presence is the first UX follow-up when Umbraco adds a supported decoration surface.

---

## COL-08 Distributed Presence

**Goal:** Multi-node presence via distributed store abstraction.

**Scope:** Redis presence store + official SignalR Redis backplane behind existing abstractions.

**Non-goals:** Cross-region failover, activity archival, Live Tree Presence.

**Status:** Implemented on `feature/collaboration-col-08-distributed-presence`.

**Exit gate:** Presence, editing, change, and conflict awareness consistent across load-balanced Umbraco instances; single-node in-memory path retained.

---

## COL-09 Security & Privacy

**Goal:** Harden identity, authorization, and privacy defaults.

**Scope:** Server-side identity only, Umbraco resource permission checks, scoped realtime recipients, privacy configuration, security tests.

**Non-goals:** User history tracking, surveillance features, second permission system.

**Status:** Implemented on `feature/collaboration-col-09-security-privacy`.

**Exit gate:** Security review checklist pass; no trust of client-supplied user IDs; inaccessible resources disclose nothing.

---

## COL-10 Activity

**Goal:** Optional, opt-in activity retention where explicitly configured.

**Scope:** Configurable retention policies, no default audit log.

**Non-goals:** Mandatory surveillance, navigation history by default.

**Exit gate:** Activity features disabled by default; opt-in documented.

---

## COL-11 Ecosystem Integration SDK

**Goal:** Allow other UMBFY extensions to participate in collaboration events.

**Scope:** Public integration contracts, documented hooks, sample integration.

**Non-goals:** Forms/workflow deep integrations.

**Exit gate:** Third extension can publish/subscribe via documented SDK surface.

---

## COL-12 Hardening

**Goal:** Performance, resilience, and operational readiness.

**Scope:** Load testing, failure modes, observability, rate limits.

**Status:** Implemented on `feature/collaboration-col-12-hardening` — CI-fast hardening suite + optional extended soak (`COLLABORATION_COL12_EXTENDED=1`). Reconnect restores resource/activity; navigation races use claim generation; Redis connect uses bounded backoff.

**Non-goals:** New product features (COL-10/11 deferred).

**Exit gate:** Hardening checklist and soak test pass.

---

## COL-13 Distribution

**Goal:** Prove UMBFY Collaboration can be safely distributed as a production NuGet / Umbraco Marketplace package for Umbraco 17.x and 18.x (no public publish in this milestone).

**Scope:** Package content validation, NuGet metadata, U17/U18 clean install from generated nupkg, static assets, optional Redis docs, configuration reference, upgrade N/A evidence, uninstall docs, consumer docs, CHANGELOG, Marketplace metadata validation, security scan, CI distribution matrix, reproducible pack, local/CI release candidate.

**Non-goals:** New product features; public NuGet.org / Marketplace publish (COL-14).

**Status:** Implemented on `feature/collaboration-col-13-distribution`.

**Exit gate:** All COL-13 distribution gates PASS; RC nupkg validated as customer install; no public publish.

---

## COL-14 Production Acceptance

**Goal:** Final V1 production gate before merging `package/collaboration` → `develop`.

**Scope:** Full test pyramid, v17/v18 clean-install hosts, Redis/multi-node release smoke, security/privacy sign-off, docs/marketplace/rollback/support, release notes, final RC artifact **1.0.0-rc.1**. See [PRODUCTION-ACCEPTANCE.md](PRODUCTION-ACCEPTANCE.md).

**Non-goals:** New product features; public NuGet.org / Marketplace publish (human-approved only after PASS).

**Status:** Implemented on `feature/collaboration-col-14-production-acceptance` — COL-14 gates PASS for artifact `1.0.0-rc.1`; publish requires human approval.

**Exit gate:** COL-14 acceptance checklist PASS; human approval required before publish.
