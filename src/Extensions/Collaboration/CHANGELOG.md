# Changelog

## Unreleased

### Release readiness (V2 preview)

- Recorded successful development validation for packed farm, durable load and Redis presence soak, packaged SQLite/SQL Server upgrade and authorized browser security on Umbraco 17 and 18 (PRs #596, #597, #599 and #601). Final version, exact candidate artifact evidence and human publishing approval remain pending.
- Refreshed release, upgrade, rollback, installation and Marketplace guidance for durable Collaboration. Browser package identity validation accepts stable V2 while checking that the installed assembly and served manifest match.

### Fixed

- Scope the Collaboration Redis backplane to its own SignalR hub, preventing a Collaboration Redis outage from breaking native Umbraco preview/cache notifications and save/publish. Existing host-configured hub managers are preserved.

- Activity history discards its entire pending queue when a node observes the disabled policy, preventing stale backlog from being written after re-enabling.

- Conflict revision identity includes the persisted update date as well as the Umbraco version id so an in-place save of an existing draft can invalidate another editor’s baseline. Existing revision tokens remain opaque.

- Presence heartbeats that arrive in a burst (queued behind a server or network stall) are acknowledged without reprocessing instead of throwing `HubException: Collaboration request rate exceeded.` and logging errors.

### Added (V2 development preview)

- **Optional Activity History:** permission-scoped editorial metadata with native invariant save/publish/unpublish, media save and discussion/task lifecycle events, date/resource/event/my-activity filters, and existing conversation sidebars. Disabled by default; configurable 90-day retention. Native variant save events are omitted when their exact language cannot be verified.

- **Team Workspace Overview:** one native dashboard tab in Content and Media showing bounded, permission-filtered previews of assigned active tasks, tasks the editor created awaiting review, open discussions and recent personal notifications. Open existing activity sidebars or navigate to the corresponding filtered list; no new storage, permissions or publication workflow.

- **Optional advisory edit reservations:** configurable, culture-scoped leases in the Collaboration Team header, owner/admin release, active-editor renewal, expiry and shared database coordination. Disabled by default; no native save or publish interception.

- **Personal notification preferences and expiry:** the native Inbox Preferences sidebar saves each authenticated editor's optional mentions, replies and deadline reminder choices. Assignments and task updates are always on. New notifications honor the saved settings; existing inbox rows are unchanged. Read or dismissed inbox notifications older than 90 days are removed in bounded background batches (configurable/disableable). Minimal separate mention/reminder receipts preserve participants and reminder deduplication; unread notifications and all discussions, tasks and replies remain intact. Additive migration creates two tables and an expiry index.

- **Block discussions:** native Block Grid/List actions and the parent field sidebar target an individual saved block, including nested Grid area entries. Notes, assignments, status, replies, and the unified inbox/tasks retain the exact resource, root property, culture, block and element-type GUID. Reordered blocks keep their history; removed/retyped blocks are marked unavailable without silently reattaching. Existing rows remain intact through an idempotent nullable-column migration. No automatic content edits, publish locks or settings-element/segmented anchors.

- **Unified activity sidebar:** header Messages and Changes and the dashboard Inbox open the same native discussion/task details sidebar as the discussion catalog and task board. Reply, review and task actions remain available without leaving the current page. Opening a header message still marks its grouped notifications read; the sidebar rechecks access and refreshes on live inbox updates and while visible. The item workspace is now a list, with native New discussion, activity and task create/edit sidebars. Authors retain comment/reply edit and removal inside the activity sidebar. Full workspace links remain available from dashboard/header and property links retain the exact field target.

- **Saved-change review:** a native Collaboration sidebar compares the original, unsaved and latest saved top-level property values on the current authorized page/media scope. Identifies overlapping, identical, remote-only and local-only changes. Supported text, number and boolean editors can be reviewed; complex, missing or segmented fields are manual-only. No automatic merge or save; copy local text or return to editing, with explicit confirmation before a dirty reload. Conflict warnings no longer disappear because another editor left or used the same account; a native persisted-data change, not clearing a dirty flag, establishes own-workspace persistence evidence. No schema or server contract changes.

- **Consistent fonts:** the header popup, the item workspace and the field sidebar now use the backoffice font and text sizes everywhere. Message, change and discussion rows fell back to the browser's default font.

- **Assignee sidebar:** tasks and field change requests pick their assignee in a sidebar that lists the users with access to the item, their user groups and a name search. It does not need access to the Users section. New endpoint `discussions/{kind}/{key}/assignees`; `IDiscussionMentionDirectory` gains `BrowseAssigneesAsync`.

- **Administrators can finish tasks for others:** an active Umbraco administrator with access to the item can resolve, cancel, reopen, send back, edit and reassign any task or field request, so a task is not stuck when its creator leaves. The timeline shows who did it, and the creator is notified when still active. Starting and submitting the work stays with the assignee; other people's text stays theirs.

- **Cleanup of deleted items:** permanently deleting a content or media item, or emptying the recycle bin, removes its discussions, replies, tasks and notifications from the database. Items in the recycle bin keep them.

- **Lighter header:** the Changes tab reads the signed-in editor's own active tasks from the database instead of checking every open discussion on the site. The preview-only `mine` parameter of `discussion-catalog` is gone; use `tasks?scope=all&status=active`.

- **Database tests:** package install, upgrade, all discussion stores and the cleanup run in a real Umbraco 17 and 18 site, on SQLite and SQL Server.

- **Language-specific page collaboration:** newly created whole-page discussions and tasks target one saved, authorized language variant on multilingual documents. The workspace defaults to the active saved language; global task creation requires a language choice when multiple are available. Existing item-wide records and invariant content/media remain unscoped; field requests keep their existing anchor. Language permissions apply to lists, direct access, assignments, mentions, inbox and reminders. A nullable additive migration preserves existing records without retargeting.

- **Discussion and task scope:** labels distinguish entire-item tasks/discussions, shared fields and specific language variants in the workspace, dashboard, activity sidebar, inbox and header. Field and discussion routes prioritize the persisted field language; focus refuses a different culture or segment. Native access checks, API contracts and storage are unchanged.

- **Task deadline highlights:** active overdue tasks are red, while due-today and upcoming (next three calendar days) tasks are amber with explicit relative-date labels. The list, board, Inbox, header Messages/Changes, the content/media workspace and task activity sidebar reuse the same browser-local deadline presentation. Completed and cancelled tasks remain neutral; long-lived views refresh at calendar rollover. No changes to reminder emission or permissions.

- **Automatic task reminders:** one upcoming and one overdue in-app event per task/assignee/deadline, using the existing recipient inbox, permissions and durable event-key index. Site-wide enablement, calendar time zone, lead days and scan interval are configurable; completed, reassigned or rescheduled reminders are hidden. No additional schema or native content writes.

- **Unified Collaboration dashboard:** one native dashboard per Content/Media section with native Inbox, Discussions and Tasks navigation tabs above the content. The selected view survives a refresh; the existing inbox URL redirects to the Inbox view, and the header shortcuts open the appropriate navigation tab.

- **Collaboration workspace and dashboard:** renamed the Discussions entry to Collaboration (existing internal aliases and URLs stay compatible). Task creation and metadata editing open a native sidebar with resource context, visible assignee search, grouped priority choices, optional due date and fixed Create/Cancel actions. The Tasks view also creates tasks globally using native content/media pickers.

- Editorial task slice (`2.0.0-preview.2`): create an assigned task from a saved content/media Discussions workspace; existing assigned field requests are automatically tasks, not duplicated records. Title, priority, optional calendar due date, creator-only detail updates/reassignment, cancellation, optimistic versions, and immutable task update events.
- Collaboration dashboard includes native Inbox / Discussions / Tasks navigation tabs, ownership/status/search/overdue filters, paged list and keyboard-operable board, and the existing activity sidebar. Changes in the header includes resource tasks and field requests after their notifications are read.
- Additive nullable task metadata columns; existing discussion and inbox records remain unchanged. Resource tasks are resource-wide; property requests retain their existing culture permissions. Revision-bound approvals remain pending.

- Unified Collaboration header: one icon, unread-message badge, native Messages / Changes / Team grouped buttons, persistent field requests and live Team Pulse. Conflict alerts and review actions remain visible across tabs; messages keep refreshing while Team is open.

- Native field discussion actions on installed content/media property editor UIs. Notes and assigned change requests use a server-resolved stable property GUID and saved culture; the same discussion timeline, header notifications and catalog display the property context.
- Field requests support Open, In progress, Awaiting review and Resolved, with creator/assignee roles, optimistic transitions, immutable status events and notifications on assignment/status updates. The header Changes tab keeps pending requests visible independently of notification read state.
- Additive nullable field/request/activity metadata migration; existing page discussions remain unchanged. Variant permissions are rechecked before lists, unread counts, replies and mutations. Removed or incompatible properties retain an orphaned history marker.

- Collaboration Messages tab with unread badge, native new-message peek, grouped conversations and inline replies. Recipient-only, metadata-free SignalR invalidation is backed by periodic authorized refreshes.
- Permission-filtered Discussions dashboard listing content/media, author, status and last activity; native sidebar for discussion/reply timeline, reply composer and current status. Replaced the workspace HTML dropdown with native status buttons.
- Reply events now include existing permitted participants (thread owner, up to 50 previous commenters or mentioned editors), with sender exclusion and mention precedence.

- Persistent document and media Discussions workspace views: start a discussion, read paged threads, reply, edit/remove your own text and resolve/reopen your own discussion. Native resource access is checked on every request. Optimistic versions prevent stale edits; removal clears the text but retains replies and the discussion marker.
- Additive package migrations for collaboration threads and replies. Presence, heartbeats and navigation remain ephemeral; no change to native content save/publish.
- Explicit mentions with permission-filtered editor search on new discussions and replies; durable per-recipient notification for mentions and replies to a thread owner, deduplicated per event and committed with the discussion.
- Personal Inbox view in the Collaboration dashboard in Content and Media with permission-filtered all/unread views, unread count, read/unread, dismiss, pagination and discussion links. Only the authenticated recipient can access notifications, and access loss suppresses linked records.
- Target package version `2.0.0-preview.1`. Discussions passed real-host browser validation on both channels; the inbox/mention journey passed local Umbraco 18 browser validation and targeted tests on both channels; prior chat/catalog CI passed both channels. Background due reminders, revision-bound reviews/approvals, nested block/segment anchors, expiry and broader release gates remain pending.


### Changed

- **Installs the UMBFY Hub:** the package now depends on `UMBFY.Umbraco.Hub` (`[1.0.0,2.0.0)`), so the UMBFY section, "Connect UMBFY Account", licences and update checks come with it. Nothing contacts the UMBFY portal until the site is connected.

## 1.0.2 - 2026-11-03

### Fixed

- Team Pulse no longer stays on the Connecting loader without an online badge after a successful hub connect (presence hydration was notified before the ready flag flipped).
- Snapshot failures still clear the Connecting state so the badge can leave the loading spinner.

## 1.0.1 - 2026-11-02

### Fixed

- Solo editor own save/publish no longer surfaces ConflictRisk / “Review latest” when the tab still briefly reports UnsavedChanges (server accepts the new baseline for the only actor session on the resource).
- Team Pulse “Unavailable” is reserved for a disconnected transport; Connected/Connecting without a snapshot shows “Connecting…” and clarifies that editing/publishing still work when Collaboration is down.
- Own-persist grace extended; solo-on-resource conflict pushes settle quietly without reload prompts.
- Team Pulse labels the authenticated session as “You”.
- Presence snapshot returns server-verified `selfUserKey` so self-filtering works before the first heartbeat.
- Resource/activity intent and authenticated identity survive hub teardown/retry so reconnect reclaim works after drops.
- Change actor resolution falls back to the authenticated HTTP principal when `CurrentUser` is missing (avoids originless System treating the editor’s own publish as remote).
- Own save/publish no longer prompts Conflict Guard “Review latest” for the actor’s clean tab; other collaborators still get review/reload awareness, and the actor’s dirty other tabs still get ConflictRisk.
- Collaboration `SetActivity`: client coalesce + server soft-ack for duplicate activity so normal editing no longer throws HubException rate-limit noise; unauthorized resource enter/snapshot denials logged at Debug.

## 1.0.0 - 2026-08-29

### Added

- Final V1 release of UMBFY Collaboration for Umbraco CMS 17.x and 18.x.
- Real-time presence, Team Pulse, and Content/Media resource awareness.
- Viewing / Editing / UnsavedChanges editing indicators.
- Save and publish change notifications.
- Conflict Guard for session-scoped remote-change awareness.
- Optional Redis multi-node support (off by default).
- Security and privacy hardening for authorized resource access and display controls.

### Fixed

- Includes RC stabilization: post-login / first-load SignalR race no longer leaves Collaboration “unavailable until refresh”.

## 1.0.0-rc.1 - 2026-08-27

### Added

- COL-14 final V1 production acceptance for artifact `1.0.0-rc.1` (U17/U18 clean-install gates, package certification, release record).

### Fixed

- Post-login Collaboration “unavailable until refresh”: shared SignalR start promise survives connect teardown; auth wait + quiet retry while Connecting so late token / duplicate observers cannot leave the client stuck Disconnected.

## 0.1.0 - 2026-08-27

### Added

- COL-14 production acceptance: release baseline, U17/U18 customer-install gates, Redis/multi-node smoke, security/privacy/docs/marketplace sign-off, rollback/support baseline, human release checklist, and final RC artifact record.
- COL-13 distribution readiness: production NuGet metadata, package content validation, U17/U18 clean-install proofs, reproducible pack checks, and consumer documentation set.
- Optional Redis remains off by default; multi-node guidance documented for administrators.

### Fixed

- COL-12: SignalR reconnect force-reclaims last resource/activity (no same-key no-op after connection id change).
- COL-12: rapid navigation ignores stale SetCurrentResource/SetActivity responses via claim generation.
- COL-12: Redis connect uses bounded exponential backoff (no hot retry loop); unavailable warning logged once.

### Changed

- Production package no longer ships JavaScript source maps.
- README and Marketplace metadata productionized for Umbraco 17.x / 18.x consumers.

## 0.1.0 - 2026-08-27 (hardening)

### Added

- COL-12 production hardening suite + reusable `HardeningLoadHarness` (Users/SessionsPerUser/NodeCount/ReconnectCycles/EventCount).
- CI-fast concurrency/reconnect/Redis/lifecycle proofs; optional extended soak via `COLLABORATION_COL12_EXTENDED=1`.

## 0.1.0 - 2026-08-26

### Added

- COL-09 security & privacy: `ICollaborationResourceAuthorizationService` (Umbraco content/media browse).
- Resource enter/snapshots deny unauthorized GUIDs without disclosure; resource events scoped to on-resource sessions.
- Privacy options `ShowResourceNames` / `ShowEditingState`; email-safe display names; hub throttle.
- COL-08 distributed presence: `RedisPresenceStore` behind `IPresenceStore` with TTL-bound namespaced keys.
- `UMBFY:Collaboration:Distributed` options (`Enabled`, connection string / ConnectionStrings indirection, key prefix).
- Official ASP.NET Core SignalR Redis backplane when distributed mode is enabled.
- Bounded EventId dedupe on change notification publish; Redis outage degrades Collaboration only.
- COL-07 Team Pulse UX: native Header App (`icon-users` + count badge) and popover Team Pulse.
- Current-resource-first collaborator awareness with Editing / Unsaved / Away hierarchy.
- Conflict Review latest / Dismiss actions in Team Pulse (dismiss does not clear baseline).
- Quiet reconnect after failed initial hub connect; unavailable vs connecting status copy.
- Own-save ConflictRisk toast race: settle + RefreshBaseline when workspace is already clean (no false “changed while you were editing” on save).
- Umbraco 18 resource lookup via `IContentServiceBase<T>.GetById(Guid)` (avoids MissingMethodException).
- Display-name/revision resolvers keep `IContentServiceBase<T>` fields so hub `SetCurrentResource` cannot bind the removed `IContentService.GetById(Guid)`.
- Central resource presence index + `requestOpenTeamPulse({ resourceKey })` for filtered Team Pulse (future tree-ready).
- Live Content/Media **tree** presence indicators deferred: no stable public U17+U18 decoration API without replacing official `treeItem` or DOM patching (see ARCHITECTURE.md).
- COL-06 session-scoped Conflict Guard with opaque `ResourceRevision` tokens.
- `IConflictDetectionService` + Umbraco `VersionId` revision resolver (content/media).
- Conflict states `None` / `RemoteChangeAvailable` / `ConflictRisk`; baseline captured on resource entry.
- COL-05 change events evaluate conflict for all same-resource sessions (including actor other tabs).
- Explicit `RefreshBaseline` hub method; dismiss UI does not clear stale baseline.
- Persistent conflict warning UX; no hard locking / default save cancellation / DOM save interception.
- COL-05 ephemeral content/media save and content publish change notifications.
- `IChangeNotificationService` with resource-scoped delivery, actor exclusion, and Saved/Published coalescing.
- Umbraco post-success notification handlers; server-resolved actors; no client spoof endpoints.
- Frontend change peek with cross-tab EventId dedupe (no auto-reload).
- COL-04 per-session editing awareness (`Viewing` / `Editing` / `UnsavedChanges`).
- `IEditingAwarenessService` with strongest-state user aggregation and bounded realtime events.
- Frontend editing context using supported Umbraco dirty-state APIs; non-blocking same-resource warning.
- COL-03 resource-scoped presence for content/media GUID identities.
- Per-session `CurrentResource` with multi-tab independence and user-level aggregation.
- `IResourcePresenceService`, resource resolver validation, and scoped realtime enter/leave events.
- Workspace-context frontend tracker and minimal header location labels.
- COL-02 authenticated ephemeral user presence (`Online` / `Away` / `Offline`).
- `InMemoryPresenceStore` + `PresenceService` with multi-tab session aggregation.
- Bounded presence heartbeat, injectable `TimeProvider`, and background stale-session cleanup.
- Initial presence snapshot and meaningful `PresenceChanged` broadcasts only.
- Header app online collaborator count with a minimal development presence list.
- COL-01 authenticated SignalR realtime runtime behind `ICollaborationRealtimeTransport`.
- `CollaborationHub` at `/umbraco/collaborationHub` with `BackOfficeAccess` authorization.
- Server-derived Umbraco user identity; client-claimed identifiers are ignored.
- Bounded transport ping/ack contracts and connection lifecycle tracking.
- Backoffice realtime client with start/stop/reconnect and duplicate-init protection.

### Compatibility

- Targets Umbraco 17.x and 18.x (`[17.0.0,19.0.0)`).

## 0.1.0-col00 - 2026-08-25

### Added

- COL-00 dual-version package foundation for Umbraco 17.x and 18.x.
- Domain models for collaboration resources, sessions, and presence.
- Minimal service contracts for presence, sessions, resource resolution, and realtime transport abstraction.
- Umbraco composer registration with null foundation implementations.
- Backoffice header app proof extension (`👥 Collaboration`).
- Unit, architecture, integration, and Umbraco 17/18 compatibility test projects.
- NuGet packaging, marketplace metadata, and documentation source of truth.

### Compatibility

- Targets Umbraco 17.x and 18.x (`[17.0.0,19.0.0)`).
