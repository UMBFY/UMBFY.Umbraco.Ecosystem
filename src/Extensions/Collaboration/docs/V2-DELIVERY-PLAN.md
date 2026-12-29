# Collaboration V2 — implementation and acceptance plan

Status: **In development — discussions and notification inbox, release validation pending**. This document establishes the full target scope for
`feature/collaboration-v2`, based on `develop` at `6a480501`. No V2 runtime feature is release-certified yet. On 2026-12-26 the owner approved proceeding with additive schema and APIs, keeping existing V1 behavior.

## Delivery and compatibility

- Target package: `UMBFY.Umbraco.Collaboration` 2.0.0; retain Umbraco 17/18 and .NET 10 support.
- All Collaboration V2 work stays on this integration branch, with small reviewable commits. One draft PR targets develop;
  it is not ready to merge until every accepted requirement and release gate is complete. The owner merges/releases.
- Do not introduce unrelated Starter Kit, Content Studio, Media Order, Hub or platform changes.
- Keep V1 presence and conflict awareness, its SignalR contracts, Redis opt-in and permission boundaries functional.
  This is an upgrade, not a replacement. No hard dependency on another feature package.
- Keep the MIT licence and all V1 functionality unchanged unless the owner explicitly approves a licensing decision.

## Owner decisions (required before production changes)

| Decision | Proposed safe default | Status |
| --- | --- | --- |
| COL-OD-01: durable collaboration schema | Additive package migrations in the customer's SQL Server/SQLite database for discussion, task, review and notification records; no persistence of heartbeat, navigation or keystroke data | Approved for discussion tables; further tables follow the approved scope |
| COL-OD-02: permissions and API contracts | Native Umbraco resource permissions on every operation; narrowly scoped additive actions for authorized team collaboration; no anonymous or unscoped access | Approved for scoped discussion operations |
| COL-OD-03: activity history | Explicit opt-in, operational event metadata only; configurable bounded retention; disable by default | Approved and implemented in #585 |
| COL-OD-04: edit reservation | Optional advisory reservations first; default off. Hard server-enforced locking requires separate owner approval and supported lifecycle proof | Advisory scope approved and implemented; hard locking not approved |
| COL-OD-05: licensing | Entire V2 remains free/MIT initially; do not introduce licence calls or entitlement gates without approval | Proposed |
| COL-OD-06: shared integration contracts | Design and prove an additive versioned integration interface; Shared/hub changes only if separately approved | Awaiting owner direction |

Do not change an ADR, public contract, permissions, stored schema or licence without required direction per AGENTS.md.
Approved changes to previously locked behaviour must document the superseding decision as applicable.

## Functional requirements

### COL-V2-01 — Reliable presence and editing awareness
Use a single Collaboration header app with Messages, Changes and Team grouped buttons, an unread-only badge, and persistent conflict actions. Preserve Team Pulse and current-resource priority, viewing/editing/unsaved/away states, transport status, session TTL,
same-user multi-tab distinction, and server-resolved identity. Improve supported culture/variant awareness when version
compatibility is proven; aggregate only users the caller may see. No tree-item override, DOM patch or polling of keystrokes.
An own save/publish must not trigger a reload prompt in the actor's clean tab; dirty secondary tabs still see genuine risk.
Offline Redis, expired sessions, fast navigation and reconnect must not affect normal save or publish.

Acceptance: both channels, independent tabs, two editors, same user, two nodes, Redis outage/recovery, live permission
revocation, restricted start nodes, stale event ordering. Verify no resource names leak.

### COL-V2-02 — Content and media discussions

**First slice (browser validated on Umbraco 17/18):** persisted document/media-level threads and replies, filtering/paging, owner editing/removal and resolve/reopen, optimistic versions, workspace tabs, native access recheck. The text is rendered as text, not HTML. The next slice adds permission-filtered editor mentions, transactional mention/reply events and a personal inbox. Property/block/culture anchors, live invalidation, retention configuration, SQL Server/upgrade testing and full V2 release validation remain pending. Resource and comment keys are not public cross-package contracts.
Persistent threads anchored to stable resource GUID and type; optional culture/segment, property GUID and block key.
Begin with page/media threads, then property/block anchors supported by native workspaces. No guessed block serialization.
Owner UX direction: a global list of accessible discussions with native sidebar activity timeline (actor, date, type,
current status), and a chat-style header app with unread badge, replies in the native activity sidebar and recipient-only notification peek.
The Inbox and header Messages/Changes open the same activity sidebar as the catalog and task board, without navigating away. The item workspace lists discussions/tasks; New discussion, task creation, activity and edit actions use native sidebars. Authors retain optimistic edit/remove operations inside activity. The item workspace and property editor remain available through explicit links.
Use the same inbox for review/approval requests and assigned tasks when those workflows exist.
Property-level slice (owner approved additive migration on 27 December 2026): native field action using the supported
property-action extension, all registered editor UI aliases, stable persisted property GUID and saved culture. Notes and
assigned change requests share discussions/inbox; status actions are role- and version-checked, status events immutable,
and the Requests header filter is independent of notification read state. A native property context handles field
navigation without DOM injection or save/publish changes. Restrict to saved top-level document/media properties;
reject nested blocks and segmented properties rather than guessing identities. Resolve the current alias by GUID,
mark removed/variation-changed properties orphaned, and check language permissions before counts/reads/mutations.
Full SQL Server, production language/role matrix and multi-node acceptance remain release gates.
Create/reply/edit own text, delete according to approved policy, resolve/reopen, mention authorized editors, page/filter
open/resolved threads, navigate to accessible resources. Plain-text comments; no raw HTML. An orphaned anchor is explained,
not silently retargeted. Rename/move preserves the stable anchor. Use optimistic versions and bounded message lengths;
recheck permissions for readers, writers and notification recipients, including after permissions change.

Acceptance: full thread round-trip across restart, concurrent reply/edit, delete/resolve, invalid anchor, missing/trashed
resource, inaccessible user, malformed payload, injection, mention of a user without resource access, paged history.

### COL-V2-03 — Editorial tasks

Owner approved proceeding with this milestone on 27 December 2026. First slice uses the existing assigned discussion
record rather than a duplicate task table: three nullable task metadata columns (title, priority, local calendar due date),
with resource-level assigned discussions, detail updates/reassignment/cancellation by the creator or an administrator with access, and existing field
requests participating automatically. Reassignment resets the lifecycle to open. Task list/board are grouped into the
single Collaboration dashboard in each Content/Media section with native Inbox, Discussions and Tasks navigation tabs, retained view deep links and legacy Inbox redirects, with native create/edit task sidebars and a native content/media picker for dashboard task creation; list pages and board counts are bounded to the displayed page. States are mapped from
Open/In progress/Awaiting review/Resolved/Cancelled to To do/In progress/In review/Completed/Cancelled. This preserves
existing field request semantics and notification delivery. Automatic deadline notifications use the existing durable
inbox. Variant-specific whole-page tasks/discussions are the next implementation slice below; revision-bound approval
and full production acceptance are still pending.
Task fields: stable key, title, description, resource anchor, creator, authorized assignee, optional due date, priority,
status, timestamps, optimistic version. Statuses ToDo/InProgress/InReview/Completed/Cancelled. Define permitted transitions
and actors explicitly; assignment must not convey access to the resource. My Tasks, Assigned by Me, overdue and completed
filters, search/pagination; list and keyboard-operable board. Notifications after committed changes only.

Acceptance: create/assign/reassign/status transitions, due dates in local timezone, version conflicts, disabled recipients,
permission revocation, cross-node updates, failed transaction, retry without duplicate notifications.

### Whole-page language scope — next approved implementation slice

Owner direction (27 December 2026): new discussions and editorial tasks on culture-variant documents belong to a
single saved language variant. Keep the flow simple; formal release and approval workflow remains a separate future
package, with an optional Collaboration integration. A task's existing submit-for-review / request-changes / resolve
actions continue to operate within the same language scope.

**Editor flow**

- In a document workspace, use the active saved language as the default when creating a discussion or task. Make
  the language visible before submission. If the layout has multiple available languages, let the editor explicitly
  select a different permitted saved language; do not silently create a discussion in the wrong variant.
- In the global task sidebar, select a resource first. Show a language selector for culture-variant documents, with
  only saved variants that the editor can access. Select the sole accessible variant automatically; with multiple,
  require a choice. Changing resource or language clears the selected assignee/mentions and reloads eligible editors.
- Create one independent record per chosen language, not one record copied into every language. Invariant documents and
  media retain the entire-item flow and do not show unnecessary selectors. Field requests continue to use stable saved
  property identity and property culture (including shared/invariant fields).
- Show language on list/board, Inbox, header, workspace and activity sidebar. Discussion workspace navigation must open
  the persisted language, independent of the current UI language. Filter the workspace to the selected language, with
  legacy item-wide and shared-field discussions explicitly distinguishable. Global views can show all permitted languages.
- Do not make language editable after creation: corrections use the appropriate variant rather than silently moving
  history. Preserve all assignee, due-date, priority, status and optimistic-version behavior.

**Contract and safety**

- Use an additive nullable whole-resource culture column and request/response field separate from property culture.
  Existing records remain entire-item and are never backfilled or inferred from an assignee's preferences.
- Server resolves a canonical saved culture against the selected content and native language permissions after native
  resource authorization. Reject missing/unsupported cultures for new variant-document items, and reject a language
  for invariant content/media or a competing whole-page culture on a field request. Never use the browser selection
  as an authorization decision.
- Recheck the effective persisted culture for list/count/paging, detail, replies, author actions, task reassignment,
  transitions, mention/assignee lookup, inbox read/unread counts and reminder delivery. Filter before counts or pagination
  to avoid leaking inaccessible language records. Do not grant access through assignment or notification. An unavailable
  saved variant must not silently retarget another culture.
- No native content writes, publish interception, shared contracts or licence changes. Formal approvals and named
  content release versions remain parked until Collaboration V2 is complete.

**Acceptance before merge**

- Real English and Arabic (or another pair of configured languages) content variants on Umbraco 17 and 18; an invariant
  document and media item. Use distinct editors with different native language access.
- Create independent English and Arabic discussions/tasks on the same document, test task lifecycle and notification
  routing, verify correct language links from dashboard/header/inbox, and verify field/shared/legacy scope unchanged.
- Deny forged, omitted, unavailable and unauthorized culture selections and cross-language thread-key requests,
  mentions, assignment/reassignment, replies, transitions, unread counts and reminders. Verify permission revocation,
  no leakage across paging, and persistence across restart and additive database upgrade.
- Build, unit/security tests, browser validation and screenshots on both supported channels. Keep this milestone open
  until the actual backend/UI and acceptance evidence are complete.

### COL-V2-04 — Lightweight review
Request review against a specific resource revision and culture/segment. Reviewer may approve or request changes with
feedback, subject to native permissions. A newer saved revision makes approval stale; show actionable state. Withdraw/retry
with a new request, explicit status history. Never automatically publish, schedule, alter content or grant publish rights.
This is not a full workflow engine and does not intercept native publishing.

Acceptance: reviewer cannot access restricted resources; stale approval never applies to new revision; parallel decisions
conflict safely; draft stays intact; native save/publish remains unaffected.

### COL-V2-05 — Advanced conflict resolution
Investigate supported workspace revision/value access on both U17 and U18 before implementing. Compare original baseline,
local unsaved values and latest persisted values. Expose changed properties and overlaps; let editor keep mine, use latest,
or manually reconcile. Preserve unrelated unsaved properties and native editor formats. Begin with proven scalar editors;
unsupported complex editor/Block Grid/culture merge must be explicitly marked manual-only. Revalidate revision immediately
before apply; never auto-save, auto-reload dirty workspaces or silently overwrite. Baselines are session-local and not retained
as collaboration history. Do not send property values over presence broadcasts.

Acceptance: local-only, remote-only, same value, conflicting changes, revision changes during review, language variant,
multiple tabs, unsupported editors, permission revoked, unsaved data preserved.

Implementation slice: native read-only sidebar (original persisted, local draft, fresh native Management GET). Only
the selected saved authorized language plus invariant fields is projected; unknown and unsupported editors are
manual-only. Explicit reload is not presented as review itself; no native reload, refresh, or save occurs on opening.
Revalidate resource, workspace, language and latest revision around the read. Do not infer own persistence from
presence, same-account actor, or undo. No automatic per-field apply in this slice: a later implementation must prove
revision-conditional native workspace apply and safe preservation of unrelated dirt, including block editors, before
introducing writes.

### COL-V2-06 — Optional reservations
Advisory reservations initially (explicit owner approval required). Resource/culture scope, unique ownership lease,
bounded expiry, renewal and administrator release, native authorization, deterministic concurrency across nodes. Explain
who holds a reservation only when caller is permitted. Redis loss or expired lease cannot break native content operations.
Hard locks are a separate policy decision and may not be promised without demonstrated safe interception in both channels.

Acceptance: simultaneous acquisition, release/expiry, owner reconnect, administrator release, permission loss, node failure,
Redis/database outage, uninstalled feature, unchanged V1 default.

### COL-V2-07 — Inbox
Durable recipient-scoped notifications for mentions, assignments, replies, due reminders and review events. Unread count,
mark read/unread, dismiss, direct navigation, separate preferences. Use committed idempotent event keys and deduplication;
authorized recipients only; revoke access to linked resource and suppress/disclose nothing. Never persist transient
presence or raw conflict payloads. Prefer scoped live invalidation backed by the database read model over broadcast payloads.

Acceptance: retries, notification count accuracy, authorized user only, permissions rechecked on read, paging, expiry,
restart, multiple nodes. Background reminders run once per due event.

Reminder slice (owner approved 27 December 2026): upcoming and overdue notifications for the current authorized
assignee, using existing notification table and deterministic task/assignee/date/stage identity. The site calendar
zone, lead days and scan interval are configurable; no additional schema, external delivery or content mutation.
The background sweep is bounded and resumes by thread key. A conditional parent-row write serializes duplicate
emission and guards against stale task snapshots; inbox reads/counts/actions suppress completed, reassigned or
rescheduled reminders. Per-user preferences and age-based expiry slice (owner approved 28 December 2026): the native Inbox Preferences
sidebar stores the authenticated editor's choices for new mentions, replies and due reminders, defaulting to enabled.
Assignment and task updates remain mandatory. Existing inbox entries are unchanged by preferences.
A bounded worker removes only read or dismissed notification rows older than 90 days from creation (UTC); unread
entries and all discussion/task history are retained. Site operators may configure or disable this policy.
Separate minimal mention-participant and reminder-deduplication receipts preserve participation and exactly-once
reminders after delivery is muted or a notification expires. Receipts are not exposed through the inbox and are
removed with permanently deleted resources. Additive migration and dedicated SQLite/SQL Server host tests cover
preferences, expiry and upgrade. Distributed soak and release validation remain pending.

### COL-V2-08 — Team Workspace
Native backoffice dashboard with My Tasks, Pending Reviews, Discussions and recent permitted events. Reuse Team Pulse
rather than duplicate presence. Filters, clear loading/error/empty states, pagination, localization, accessible modals,
keyboard navigation, responsive layout. Show only actual authorized counts; no placeholder analytics.

Acceptance: empty/new site, populated site, editor/reviewer/admin, restricted site roots, keyboard and screen-reader checks,
desktop/mobile-width rendering, both channels.

### COL-V2-09 — Optional activity history
Opt-in only; meaningful editorial event metadata (saved, published, unpublished, task/discussion/review status changes).
Configurable retention and deletion; no heartbeat, navigation timeline, keystrokes, duration, productivity metrics, content
values or credentials. Permission-scoped access, user deletion policy documented; scheduled cleanup is idempotent.
Explicitly separate collaboration records needed for tasks/discussions from optional activity history.

Acceptance: default creates no activity history, enable/disable, retention boundary, unauthorized queries, user removal,
multi-node cleanup, failed persistence cannot cancel Umbraco save/publish.

### COL-V2-10 — Optional ecosystem integration
Approved additive interfaces to create suggested tasks/review requests for the actor after authorized human confirmation.
No sibling implementation references, no automatic publishing, no broad cross-package mutation, no dependency on
commercial entitlements. Integration absence does not disable core Collaboration. Version and document contract and prove a
sample adapter without requiring another feature package.

Acceptance: no sibling assembly reference, package works independently, invalid/unauthorized events rejected, retries
idempotent, permission checked again at execution, contract compatibility.

## Proposed technical design — not approved or implemented

- Use the existing package domain and authorized resource resolution; keep presence ephemeral in IPresenceStore.
- Separate durable Teamwork domain/services from Realtime and Umbraco adapters. Keep SQL access in persistence stores and
  migrations in package migration plan; do not use direct Umbraco table/JSON mutation. Use transaction/version checks.
- Candidate additive tables: `umbfyCollaborationThreads`, `umbfyCollaborationComments`, `umbfyCollaborationTasks`,
  `umbfyCollaborationReviews`, `umbfyCollaborationNotifications`, `umbfyCollaborationActivity` (opt-in feature).
  Stable GUIDs, UTC timestamps, version/concurrency markers, bounded text fields; indexes for resource, recipient, status.
  Reservations need a separate vetted distributed lease design. No destructive upgrades.
- New Management API surface under `/umbraco/management/api/v1/umbfy/collaboration/` (route names to finalize).
  Authentication, native Browse and operation-specific authorization, content/media start nodes, permitted variant checks,
  validate lengths/enums and paging. Derive user identity from principal. Avoid disclosing whether forbidden resources exist.
- SignalR remains ephemeral and scoped. Durable notifications become available only after database commit. Do not put
  comment text or property values into global broadcasts.
- Client: Lit/TypeScript, UUI controls; add native workspace views/app and dashboard using supported manifests. Reuse
  existing connection, resource context and auth patterns. Implement transport-independent error states.
- Do not switch licence, defaults, existing contracts or V1 package behaviour without decision and upgrade tests.

## Milestones and exit criteria

| Milestone | Scope | Status |
| --- | --- | --- |
| COL2-00 | Audit, decisions, compatible schema/data/API/UI design, test plan | Proposed |
| COL2-01 | Presence regressions, persistence/permission foundation | Discussion persistence and access implemented; regression/upgrade verification pending |
| COL2-02 | Discussions, mentions and recipient inbox | Discussion journey validated; mention/inbox tests passed on both channels, real two-editor U18 browser journey passed; U17 browser and release gates pending |
| COL2-03 | Tasks, board, due-date notifications | Tasks, board and automatic due reminders implemented; production acceptance pending |
| COL2-04 | Revision-bound review flow and workspace dashboard | Field request review status implemented; revision-bound approval workflow pending |
| COL2-05 | Conflict reconciliation and culture awareness | Whole-page language scope passed both channels and merged (#560). Read-only three-way conflict review and native reload safeguards implemented; dual-channel verification pending. Per-field apply and complex merge remain. |
| COL2-06 | Advisory reservations, optional activity, integration contracts | Advisory reservations and activity implemented; integration contracts await owner direction |
| COL2-07 | Cross-package/upgrade/load/QA, docs, release candidate | In progress: activity-history upgrade, retention, native save and restricted-language release gates |

## Release gate (not passed)

- Run scripts/verify.sh against all changed areas; dual-channel builds, xUnit, architecture/integration tests, client
  typecheck/lint/Vitest, real backoffice Playwright acceptance and clean package installation on Umbraco 17/18.
- SQL Server and SQLite clean-install/upgrade/idempotent migrations; authorization and retention tests; Redis on/off and
  two-node operation; race, retry, stale revision, event ordering and outage tests. Avoid weakening any V1 tests.
- Validate native extension compatibility, accessibility, paging and localization. Benchmark large discussions/inboxes,
  soak Redis and notification delivery. Confirm no performance regression in normal editing/save/publish.
- Pack 2.0.0 and validate dependencies, static assets, licence, changelog, documentation and Marketplace metadata.
  Review schema and privacy model, all owner decisions, tests and CI before ready-for-review. Owner alone merges/releases.
- The first slice has real browser evidence for both Umbraco channels (see [screenshots](screenshots/v2/README.md)). The next adds a third additive table for notifications, resource-filtered editor lookup, and recipient-scoped list/count/read/unread/dismiss APIs. Notification metadata contains no discussion text or email. Mentions are explicit selections on new discussions and replies (up to 10); search returns up to 20 permitted names from a bounded set. Reply/mention overlap emits one event per recipient. The database guarantees uniqueness per committed event and recipient, not idempotency of repeated HTTP discussion-create requests. The header inbox uses recipient-scoped live invalidation with a visible-tab polling fallback; expiry/retention and broader load/SQL Server/upgrade coverage remain release work. Existing field anchors now have consistent scope labels and variant-first navigation; the language-aware focus matcher does not target a different culture or segment. The subsequent language-aware slice adds one persisted culture per new variant-page discussion or task (existing records remain item-wide), permission-filtered choices and assignments, and scoped review actions and notifications. The dedicated multilingual fixture and regression tests passed CI and browser validation on both U17 and U18 in PR #560. See the [scope screenshot evidence](screenshots/v2/umbraco-17-discussion-scope-tasks.png) from the preceding scope-label commit. Do not merge until all accepted milestones and gates pass.

### Scope-label browser evidence (preceding commit)

Captured by the successful [Collaboration browser run 52118137048](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52118137048) at commit `7a2e84c639b2ce04e19785edeaa28bbbc973cf38`. These screenshots validate the preceding labels and navigation, not the new multilingual page creation flow.

| View | U17 | U18 |
| --- | --- | --- |
| Field discussion | [Screenshot](screenshots/v2/umbraco-17-discussion-scope-field.png) | [Screenshot](screenshots/v2/umbraco-18-discussion-scope-field.png) |
| Header | [Screenshot](screenshots/v2/umbraco-17-discussion-scope-header.png) | [Screenshot](screenshots/v2/umbraco-18-discussion-scope-header.png) |
| Tasks | [Screenshot](screenshots/v2/umbraco-17-discussion-scope-tasks.png) | [Screenshot](screenshots/v2/umbraco-18-discussion-scope-tasks.png) |

## Optional edit reservations (development preview)

Owner-approved next slice: opt-in advisory reservations, default disabled, 30-minute configurable lease, per saved language, explicit acquire/extend/release, owner or authorized administrator release, active-editor auto-renewal, shared database arbitration and expiry. Additive migration: `collaboration-v2-edit-reservations`. No native edit/save/publish interception. Acceptance requires host tests on SQLite and SQL Server, two-editor browser verification, and green CI before merge/release.

## Team Workspace Overview (development preview)

COL-V2-08: native Overview tab in the existing Content/Media Collaboration dashboard. Reuse bounded authenticated task, catalog and personal inbox queries, existing scope/deadline labels, native activity sidebars and filtered list navigation. No new schema, API, access policy, global activity log or formal approval workflow. Keep old deep links and Team Pulse. Verify both channels, populated/empty and restricted editor views, keyboard navigation, partial failures and screenshot evidence before release.

## V2 release hardening — activity history

After #585 merged, the next approved slice is hardening existing behavior rather than creating new integration or formal approval contracts. The queue discards all pending metadata when the worker observes a disabled policy; re-enabling must not deliver a stale backlog. Tests cover the additive upgrade and retry, independent settings instances, validation, SQL/UTC boundary and bounded cleanup, preservation of discussions, native saves with history enabled, and a restricted-language reader with an inaccessible event ahead of an accessible event. These are release checks, not a change in storage schema or permission policy. Browser evidence is captured for the restricted-language dashboard. All results must be confirmed on both channels and supported databases before release; formal approvals, cross-package integrations and automatic per-property conflict application remain parked pending explicit direction and lifecycle proof.

## V2 release hardening — packed installation and upgrade

The previous source-host hardening work merged in #588. The next gate tests a genuine NuGet consumer, using the exact locally packed candidate and published 1.0.2, no Collaboration project reference and isolated restore caches. Five phases per Umbraco channel verify a clean SQLite installation, restart, prior installation, upgrade of the existing database, and restart after upgrade. Evidence is recorded per channel and tied to package SHA256 and source commit. Existing package asset, uninstall and security checks are retained. [Upgrade runbook](upgrade.md).

The packed SQLite gate passed both channels in merged PR #589, including the distribution ecosystem regression. The next increment extends that same NuGet-only harness to real SQL Server on both channels, with isolated databases, an explicit native-document query to prove the selected provider, cleanup on failure and per-channel/provider JSON evidence. SQL Server success is pending CI; two-node upgrade, load/soak and final acceptance remain separate gates. No version bump, publish or deployment is authorized here.
