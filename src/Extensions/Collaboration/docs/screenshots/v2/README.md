# Collaboration V2 – live browser evidence

Real Playwright captures from the disposable validation host, not generated mockups. The host contains synthetic CI content only.

- Tested commit: `463f286947be40323e096c2bc3c8d10e7dd79160`
- Workflow: [Collaboration V2 browser validation, run 51926688282](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/51926688282)
- Package: 2.0.0-preview.1
- Browser: Chromium, 1440 × 900
- Umbraco 17.9.0: [successful job](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/51926688282/job/160546174338), captured 2026-12-26 09:17 UTC
- Umbraco 18.4.0: [successful job](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/51926688282/job/160546174569), captured 2026-12-26 09:18 UTC

| State | Umbraco 17 | Umbraco 18 |
| --- | --- | --- |
| Empty discussion list | [Screenshot](umbraco-17-empty.png) | [Screenshot](umbraco-18-empty.png) |
| Open discussion and reply | [Screenshot](umbraco-17-discussion-and-reply.png) | [Screenshot](umbraco-18-discussion-and-reply.png) |
| Resolved discussion | [Screenshot](umbraco-17-resolved.png) | [Screenshot](umbraco-18-resolved.png) |

Both tests assert the published manifest, bundle and native Discussions tab; an editor creates a thread and reply, reloads, verifies persistence, resolves the thread and finds it in the Resolved filter. These captures prove the document-workspace discussion journey on fresh SQLite project-reference hosts, not the media workspace, a clean NuGet install, SQL Server, permission matrix, load-balanced operation, or the rest of V2.

Local checks on this branch: Collaboration client build and TypeScript check succeeded, 64 frontend tests passed, 22 package-version architecture checks passed, and 5 Collaboration package-content metadata checks passed after updating a stale V1 version assertion.

No credentials, tokens, host database, login screen, or logs are included.

## Mentions and personal inbox — local Umbraco 18.4.0 evidence (26 December 2026)

- Source commit: `92c9ca471dd6c97e2998b4b4c3e4e2729e6056cf`
- Validation host: rebuilt Collaboration assembly and client deployed to the previously published disposable project-reference host; new SQLite database and synthetic CI accounts. Full fresh publication and Umbraco 17 browser QA are delegated to the branch workflow.
- Chromium 1440 × 900. Both Playwright journeys passed (40 seconds): discussions persisted across reload; an admin mentioned a second editor, the editor received only their notification, changed read state across reload, opened the linked discussion and replied, and the original author received and dismissed the reply notification.
- SQLite inspection confirmed the additive notification table, recipient/event unique index and committed mention/reply rows. No user credentials, tokens, host database or logs are included.

| State | Screenshot |
| --- | --- |
| Select a permitted editor for a mention | [Mention picker](umbraco-18-mention-picker.png) |
| Recipient inbox with unread mention | [Recipient inbox](umbraco-18-recipient-inbox.png) |
| Original author receives reply | [Reply inbox](umbraco-18-reply-inbox.png) |

The local host's existing header logo did not render; the native workspace and inbox functionality passed. No claim of SQL Server, clean NuGet installation, media or culture-variant navigation, or Redis/multi-node testing is made by these captures.

## Header messages and discussion catalog — Umbraco 18.4.0 (26 December 2026)

- Source commit: `a46a8041134437c3b4403b290cb25377868291c2`.
- Real disposable project-reference validation host, rebuilt Collaboration DLL/client, clean SQLite database and synthetic editor accounts. Chromium, 1440 × 900.
- Both Playwright journeys passed (33.9 seconds); persistence and resolution, mention/reply inbox, header unread count, inline reply, recipient notification peek, global catalog filters, and fully visible native sidebar.
- Targeted backend discussion tests passed on Umbraco 17 and 18 (14 per channel); client typecheck/lint/build and 66 frontend tests passed.

| State | Screenshot |
| --- | --- |
| New message in header | [Header messages](umbraco-18-message-header.png) |
| Inline chat conversation | [Chat](umbraco-18-chat-conversation.png) |
| New message notification | [Notification peek](umbraco-18-incoming-message-peek.png) |
| Global discussion list | [Catalog](umbraco-18-discussion-catalog.png) |
| Native discussion sidebar | [Activity sidebar](umbraco-18-discussion-activity-sidebar.png) |
| Native status buttons in workspace | [Discussion filters](umbraco-18-discussion-filters.png) |

The local host's existing header logo did not render. These captures do not establish clean NuGet install, media/culture variants, SQL Server, Redis/multi-node or U17 browser acceptance for this new slice. Field notes/requests and review/approval workflows remain future work. No credentials, logs or database included.

## Field-level notes and assigned requests — local Umbraco 18.4.0 evidence (27 December 2026)

- Source: `6f5c3c768c66be91a8a968e2c5621beefdafff5f`; typed status activity mapping and regression assertions: `2daec45781004e373cff0b35b2d8525afea73616`.
- First five screenshots: fresh SQLite disposable project-reference host, Chromium 1440 × 900, 1 browser test passed (1.4 minutes).
- Last two screenshots: same host on an upgraded copy of the prior chat-validation SQLite database, rebuilt Collaboration assembly, 1 browser test passed (2.0 minutes). Both legacy discussion rows remained intact with null property anchors after migration; the new nullable activity column was present.
- Backend: targeted discussion tests passed on Umbraco 17 and 18 (20 per channel); client typecheck/lint/build and 69 frontend tests passed. Browser assertions include exact property isolation, invalid field rejection, assigned recipient notifications, active requests after reading, start/submit/review/resolve, property navigation, typed status activity, persistence across reload.

| State | Screenshot |
| --- | --- |
| Native field action | [Field action](umbraco-18-field-action.png) |
| Field-specific notes | [Notes](umbraco-18-field-notes.png) |
| Assign a change request | [Request form](umbraco-18-field-request-form.png) |
| Recipient notification | [Notification](umbraco-18-assigned-field-notification.png) |
| Pending requests after reading messages | [Requests](umbraco-18-pending-field-requests.png) |
| Submitted for review | [Awaiting review](umbraco-18-field-awaiting-review.png) |
| Resolved request and typed history | [Activity](umbraco-18-field-resolved-activity.png) |

The first five captures precede the status-label mapping correction; that correction is visible in the final two captures. The pre-existing missing host header logo is unchanged. U17 browser and SQL Server, clean NuGet install, media/variant browser coverage, load and multi-node acceptance remain release gates. Full local verification was stopped because Redis was unavailable; targeted suites and architecture checks passed. Field requests are editorial feedback, not revision-bound publish approvals. No credentials, tokens, logs or database are included.

## Unified Collaboration header — local Umbraco 18.4.0 evidence (27 December 2026)

- Source commit: `efe1b90cafa6bbd4668c0bd825e2a1be72bd0509`. A single native header extension now contains Messages, Changes and Team tabs. The red icon badge counts unread messages only; the Team tab shows online users. Active field requests remain visible after reading notifications, and conflict alerts/review actions remain accessible across tabs.
- Real Chromium, 1440 × 900, disposable project-reference host and synthetic data. Two full Playwright journeys passed (3.5 minutes) against a fresh SQLite host: one native header entry, tab switching, inline replies, live notifications while Team is selected, field request assignment, review, resolution and persistence. After that run, the tab badges were aligned inline (CSS/markup only), the final bundle was rebuilt and a separate visual-layout smoke test passed (59.1 seconds) on a copy of the synthetic database. It reopened the synthetic request, verified the three tabs, and checked that both counters fit on one line.
- Client check, lint, build, 74 Vitest tests, and 20 targeted backend discussion tests per channel passed. Package architecture tests passed (6/6); local full verification was incomplete: Redis was not available (11 unit and 3 distributed integration failures), and the broader architecture build was cancelled at its timeout. CI is required for full dual-channel regression acceptance.

| Tab | Real browser screenshot |
| --- | --- |
| Messages | [Unified Messages](umbraco-18-unified-header-messages.png) |
| Changes | [Unified Changes](umbraco-18-unified-header-changes.png) |
| Team | [Unified Team](umbraco-18-unified-header-team.png) |

The pre-existing validation-host header logo did not render. No credentials, logs or host database are included.

## Native grouped Collaboration view buttons — local Umbraco 18.4.0 evidence (27 December 2026)

Replaces the previous header tabs with a native UUI button group: three equal-width, connected buttons, clear filled selected state, unread/online counts, and keyboard-accessible controls. The existing views and actions are unchanged.

- Actual Chromium, 1440 × 900, disposable project-reference host using a copy of the synthetic SQLite database. The final focused Playwright smoke passed (25.1 seconds), verifying equal widths, readable selected fill, Enter-key switching, active requests, team presence and reopening the messages view.
- Client typecheck, lint, 74 frontend tests and build passed; the final selected-state CSS correction was rebuilt and verified in the browser. Targeted backend discussion suites passed (20 per channel). Architecture tests passed (6/6); broader local verification remained incomplete because Redis was unavailable and the run timed out. Full CI on the new head is still required.

| View | Real browser screenshot |
| --- | --- |
| Messages | [Grouped Messages](umbraco-18-group-buttons-messages.png) |
| Changes | [Grouped Changes](umbraco-18-group-buttons-changes.png) |
| Team | [Grouped Team](umbraco-18-group-buttons-team.png) |

The pre-existing validation-host header logo did not render. No credentials, logs or database are included.

## Editorial task management (initial inline UI) — local Umbraco 18.4.0 evidence (27 December 2026)

- Version 2.0.0-preview.2, actual Chromium screen captures at 1440 × 900 in the disposable host. Upgraded a copy of the previous SQLite validation DB; all three prior discussion rows (including stable field anchors) were retained and the three nullable task columns added. The new two-editor task journey passed (41.3 seconds).
- Created and assigned a resource task through the workspace. Verified assignee dashboard list, overdue date, keyboard-operable board cards, submitted review, creator metadata update and resolution. The task shares the discussion timeline and identity.
- Actual screenshots:

| State | Screenshot |
| --- | --- |
| Task creation workspace | [New task](umbraco-18-task-create.png) |
| My Tasks list | [Task list](umbraco-18-task-list.png) |
| Board | [Task board](umbraco-18-task-board.png) |
| Review activity | [Task sidebar](umbraco-18-task-activity.png) |

The pre-existing validation host logo is unavailable. The host uses synthetic CI data; no credentials, logs or database are included. Automated due-date reminders, full SQL Server/clean-install and Redis/multi-node validation remain pending.

## Collaboration task sidebars — local Umbraco 18.4.0 evidence (27 December 2026)

The public dashboard and content/media workspace labels are now **Collaboration**; the existing route and extension aliases remain compatible. New and Edit task use the native sidebar, with contextual resource, visible assignee search, connected priority buttons and fixed footer actions. The dashboard's New task also uses Umbraco's native document/media pickers.

- Actual Chromium at 1440 × 900, disposable project-reference host, synthetic SQLite validation database. Final two-editor Playwright test passed (46.8 seconds; 48.7 seconds total). Verified required-field gating, workspace creation, assigned/overdue list and board, review, edit, resolution, native content picker search and selection, dashboard task submission and automatic list refresh. The media picker is implemented but not covered by this local browser test.
- Typecheck, lint, build, 76 Vitest tests, and 27 targeted backend tests per channel passed; package architecture tests passed (6/6). Full local verify was incomplete (15/18 integration passed; 3 failed with Redis absent; run timed out). Full CI on both channels is still required.

| State | Real browser screenshot |
| --- | --- |
| New task from the workspace | [Create task sidebar](umbraco-18-task-create-sidebar.png) |
| Edit existing task | [Edit task sidebar](umbraco-18-task-edit-sidebar.png) |
| New task from dashboard | [Dashboard task sidebar](umbraco-18-dashboard-task-sidebar.png) |
| Refreshed tasks dashboard | [Collaboration dashboard](umbraco-18-collaboration-tasks-dashboard.png) |

The existing validation-host header logo is unavailable. No credentials, logs, or database are included.

## Unified Collaboration dashboard — local Umbraco 18.4.0 evidence (27 December 2026)

The separate Inbox dashboard has been removed from both Content and Media. One Collaboration entry contains native grouped Inbox / Discussions / Tasks views, grouped All / Unread controls inside Inbox, and the existing task list/board and activity sidebars. Legacy Inbox bookmarks redirect to the same dashboard's Inbox view and header shortcuts target the appropriate group. The unqualified catalog URL still opens Discussions.

- Actual Chromium, 1440 × 900, disposable project-reference host using a copy of the synthetic SQLite task-validation database. Final focused Playwright journey passed (24.0 seconds, 27.0 seconds total). Verified one native Collaboration tab and no duplicate Inbox tab per section, legacy URL redirects on both, keyboard switching, active button states, refresh retention, real task rows, header shortcuts and returning to Inbox.
- Client typecheck, lint, build and 78 Vitest tests passed. Targeted backend tests passed (27 per channel); package architecture tests passed (6/6). Broader local verification was incomplete (15/18 integration tests passed, 3 failed with Redis unavailable; timed out). No schema or backend/API changes. Full new-head dual-channel CI is required; the previous-head dual-channel browser workflow passed.

| View | Real browser screenshot |
| --- | --- |
| Inbox | [Unified Inbox](umbraco-18-unified-dashboard-inbox.png) |
| Discussions | [Unified Discussions](umbraco-18-unified-dashboard-discussions.png) |
| Tasks | [Unified Tasks](umbraco-18-unified-dashboard-tasks.png) |
| Media section | [Media Collaboration](umbraco-18-unified-dashboard-media.png) |

The pre-existing validation host header logo did not render. No credentials, logs or database are included.

## Native Collaboration dashboard navigation — local Umbraco 18.4.0 evidence (27 December 2026)

Replaces the pill-shaped dashboard view switch with a full-width native Umbraco tab strip. Inbox, Discussions and Tasks have a native active underline above the content card. Grouped controls within each view and the existing sidebar actions remain unchanged.

- Actual Chromium, 1440 × 900, disposable project-reference host using synthetic SQLite data. Focused Playwright navigation journey passed (34.9 seconds; 39.3 seconds total), verifying one Collaboration dashboard in both Content and Media, native tabs, keyboard activation, reload retention, accessible tab panels, legacy Inbox bookmarks and header shortcuts.
- Client typecheck, lint, 78 Vitest tests and build passed. Targeted backend discussion/task tests passed (27 per channel); Collaboration architecture tests passed (6/6). Broader local verification requires Redis, unavailable in this host; full dual-channel CI remains necessary.

| View | Real browser screenshot |
| --- | --- |
| Inbox | [Inbox navigation](umbraco-18-dashboard-navigation-inbox.png) |
| Discussions | [Discussions navigation](umbraco-18-dashboard-navigation-discussions.png) |
| Tasks | [Tasks navigation](umbraco-18-dashboard-navigation-tasks.png) |
| Media section | [Media navigation](umbraco-18-dashboard-navigation-media.png) |

The pre-existing validation host header logo did not render. The Discussions screenshot preserves visible keyboard focus. No credentials, logs or database are included.

## Automatic task deadline reminders — local Umbraco 18.4.0 evidence (27 December 2026)

The existing Collaboration Inbox and header Messages view now display upcoming and overdue notifications for the current assignee. The live recipient-only peek distinguishes deadline reminders from ordinary messages. The task title and due date appear in the inbox.

- Actual Chromium, 1440 × 900, disposable project-reference host with a copy of the synthetic SQLite database. Final focused two-editor Playwright journey passed (31.7 seconds; 34.1 seconds total). Verified authorized recipient, both deadline stages, live notification peek, inbox and header, no premature future reminder, read/dismiss, new deadline, stale reminder suppression, and completion without reminder-induced task version changes. The test-only host scans every five seconds; normal default is 60 seconds.
- Typecheck, lint, 79 frontend tests, build and 41 targeted backend tests per channel passed. Local verify hygiene and package architecture checks (6/6) passed. Umbraco 18 broader package tests (162/173) and integration tests (15/18) were incomplete due to unavailable Redis; the overall verification timed out. SQL Server, true multi-node and the new-head Umbraco 17 browser run remain release gates.

| View | Real browser screenshot |
| --- | --- |
| Upcoming and overdue reminders | [Inbox](umbraco-18-task-reminders-inbox.png) |
| Grouped deadline conversations | [Header Messages](umbraco-18-task-reminders-header.png) |
| Live deadline notification | [Reminder peek](umbraco-18-task-reminders-peek.png) |

The pre-existing validation-host logo did not render. No credentials, logs or database are included.

## Task deadline highlighting — local Umbraco 18.4.0 evidence (27 December 2026)

Active tasks now use a shared deadline presentation: red for overdue, stronger amber for due today, and lighter amber for tomorrow or within the next three calendar days. Explicit text badges accompany the colors. Completed, cancelled, undated and later tasks retain the neutral presentation. The visual window follows the editor's local calendar and does not change the existing configurable server reminder schedule or notification permissions.

- Actual Chromium, 1440 × 900, disposable project-reference host with synthetic SQLite data. Both focused Playwright journeys passed (42.4 seconds for reminder regression, 33.3 seconds for deadline presentation; 1.3 minutes total). Verified list, board, task sidebar, header Changes and Messages, Inbox and content workspace, including neutral future, undated and completed tasks.
- Client typecheck, lint, build and all 87 Vitest tests passed. Targeted backend tests passed (41 per Umbraco 17 and 18 channel), hygiene and package architecture checks (6/6) passed. Broader local verification was incomplete (162/173 package unit and 15/18 integration tests on Umbraco 18, Redis unavailable; overall run timed out). Full new-head CI and Umbraco 17 browser acceptance remain required.

| View | Real browser screenshot |
| --- | --- |
| Task list | [Deadline list](umbraco-18-task-deadline-list.png) |
| Board | [Deadline board](umbraco-18-task-deadline-board.png) |
| Task detail | [Deadline sidebar](umbraco-18-task-deadline-sidebar.png) |
| Header Changes | [Deadline changes](umbraco-18-task-deadline-header-changes.png) |
| Header Messages | [Deadline messages](umbraco-18-task-deadline-header-messages.png) |
| Notification Inbox | [Deadline inbox](umbraco-18-task-deadline-inbox.png) |
| Content workspace | [Deadline workspace](umbraco-18-task-deadline-workspace.png) |

The existing validation-host header logo did not render. No credentials, logs or host database are included.

## Multilingual page collaboration — dual-channel CI (27 December 2026)

The previous scope slice in PR #560 was merged after CI, Starter Kit QA and both Collaboration browser jobs passed.
The following six actual 1440 × 900 Chromium screenshots were extracted from [the successful browser run 52120437137](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52120437137), head commit `64ab323062e6e71ce5486d2871be1464682bfe95`. They show one independently selected Arabic page scope, task assignment and the authorized Arabic editor's activity. These validate multilingual collaboration, not the new conflict-review feature.

| View | Umbraco 17 | Umbraco 18 |
| --- | --- | --- |
| Language-specific workspace | [Screenshot](umbraco-17-language-workspace.png) | [Screenshot](umbraco-18-language-workspace.png) |
| Task language and assignee | [Screenshot](umbraco-17-language-task-sidebar.png) | [Screenshot](umbraco-18-language-task-sidebar.png) |
| Arabic editor activity | [Screenshot](umbraco-17-language-assignee-activity.png) | [Screenshot](umbraco-18-language-assignee-activity.png) |


## Unified sidebar routing — PR #568 interim browser evidence

Actual Chromium 1440 × 900 captures from [run 52153271885](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52153271885), tested head `6f8479a2400cf4c5af577cbd83c1a7ab365c0790`. The assignee picker and task scenarios passed on both channels. The full run was **not green**: mention and conflict-review assertions failed. Only fully visible authentic captures are retained here; these precede the new workspace sidebar changes. The next run must validate and capture the new discussion create/edit/workspace and conflict review.

| State | Screenshot |
| --- | --- |
| Existing assignee picker (U17) | [Screenshot](pr568-umbraco-17-assignee-picker.png) |
| Existing assignee picker (U18) | [Screenshot](pr568-umbraco-18-assignee-picker.png) |
| Inbox task details (U18) | [Screenshot](pr568-umbraco-18-inbox-task-sidebar.png) |
| Header task details (U18) | [Screenshot](pr568-umbraco-18-header-task-sidebar.png) |

No credentials, tokens or logs are included.


## Workspace discussion and task sidebars — dual-channel browser evidence

The new screenshots below come from actual Chromium 1440 × 900 captures of [run 52156594131](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52156594131), tested commit `2617935c1b6d1b1ebfed7c033ce58f79e3d9aedf`. All eight discussion, task, header, field, dashboard, reminder, deadline and multilingual scenarios passed on **both** Umbraco channels. The separate conflict review scenario failed to receive its conflict-risk update; these screenshots establish the sidebar journeys only, not overall merge readiness. Finite UI animations were disabled during screenshots so the sidebars and footer actions are fully visible.

| State | Umbraco 17 | Umbraco 18 |
| --- | --- | --- |
| Create discussion | [Screenshot](pr568-workspace-umbraco-17-discussion-create-sidebar.png) | [Screenshot](pr568-workspace-umbraco-18-discussion-create-sidebar.png) |
| View discussion and reply | [Screenshot](pr568-workspace-umbraco-17-discussion-and-reply.png) | [Screenshot](pr568-workspace-umbraco-18-discussion-and-reply.png) |
| Edit discussion comment | [Screenshot](pr568-workspace-umbraco-17-discussion-edit-sidebar.png) | [Screenshot](pr568-workspace-umbraco-18-discussion-edit-sidebar.png) |
| View discussion from Inbox | [Screenshot](pr568-workspace-umbraco-17-inbox-discussion-sidebar.png) | [Screenshot](pr568-workspace-umbraco-18-inbox-discussion-sidebar.png) |
| Create task | [Screenshot](pr568-workspace-umbraco-17-task-create-sidebar.png) | [Screenshot](pr568-workspace-umbraco-18-task-create-sidebar.png) |
| Edit task | [Screenshot](pr568-workspace-umbraco-17-task-edit-sidebar.png) | [Screenshot](pr568-workspace-umbraco-18-task-edit-sidebar.png) |
| View overdue task in item workspace | [Screenshot](pr568-workspace-umbraco-17-task-deadline-workspace.png) | [Screenshot](pr568-workspace-umbraco-18-task-deadline-workspace.png) |
| View task from header | [Screenshot](pr568-workspace-umbraco-17-header-task-sidebar.png) | [Screenshot](pr568-workspace-umbraco-18-header-task-sidebar.png) |

## PR #570 — saved block discussions (28 December 2026)

- Tested source commit: `91bd466c74e3eecda23092ae2d59942e6779d01a`.
- Workflow: [Collaboration V2 browser validation, run 52231795514](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52231795514).
- Umbraco 17.9.0: [successful browser job](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52231795514/job/161521093375), 10 passed; captures 05:33:54–05:33:59 UTC.
- Umbraco 18.4.0: [successful browser job](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52231795514/job/161521092916), 10 passed; captures 05:33:33–05:33:38 UTC.
- Both Collaboration SQL Server host jobs passed 15/15 tests ([17](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52231795476/job/161521092450), [18](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52231795476/job/161521092877)). The Redis-dependent Collaboration job passed 24 unit and 4 integration tests.
- Original unedited Chromium screenshots, 1440 × 900; disposable CI fixture only.

| State | Umbraco 17 | Umbraco 18 |
| --- | --- | --- |
| Native Block List action | [Screenshot](pr570-umbraco-17-block-native-action.png) | [Screenshot](pr570-umbraco-18-block-native-action.png) |
| Block change request with existing assignee picker | [Screenshot](pr570-umbraco-17-block-change-request-sidebar.png) | [Screenshot](pr570-umbraco-18-block-change-request-sidebar.png) |
| Activity sidebar for assigned block request | [Screenshot](pr570-umbraco-17-block-request-activity.png) | [Screenshot](pr570-umbraco-18-block-request-activity.png) |
| Block Grid note via parent property's scope selector | [Screenshot](pr570-umbraco-17-grid-block-note-sidebar.png) | [Screenshot](pr570-umbraco-18-grid-block-note-sidebar.png) |
| Removed block retains activity, no invalid property link | [Screenshot](pr570-umbraco-17-block-orphaned-history.png) | [Screenshot](pr570-umbraco-18-block-orphaned-history.png) |

Playwright exercised the real native action and two saved-block scopes; it verified field/sibling isolation, the stored anchor, native editor assignment, reordering by the Management API, removal and orphaned history without a link to the deleted block. Existing discussion scenarios also passed. These screenshots validate the disposable project-reference hosts; they are not a clean NuGet install or production deployment, and the separate nested-editor/settings-element scope is not included. The underlying native preview's synthetic heading label is fixture-only; the sidebar uses the saved block's position and element type. No credentials or database dumps are included.


## PR #573 — personal notification preferences and inbox expiry (28 December 2026)

- Tested source commit: `0c250ff6633c70c92351bf5701686b3060f830e7`.
- [Collaboration V2 browser validation, run 52243495229](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52243495229).
- Umbraco 17: [browser job](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52243495229/job/161558150323), **11/11 passed**, captures 07:01:23–07:01:26 UTC.
- Umbraco 18: [browser job](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52243495229/job/161558149975), **11/11 passed**, captures 07:01:29–07:01:31 UTC.
- SQL Server host suites: [17](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52243495255/job/161558150800), [18](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52243495255/job/161558150877), **18/18 each** including expiry, preference, migration and receipt tests.
- Original unedited Chromium captures, 1440 × 900. Disposable validation host and synthetic editor/content only.

| State | Umbraco 17 | Umbraco 18 |
| --- | --- | --- |
| Personal Preferences sidebar, all optional notifications switched off | [Screenshot](pr573-umbraco-17-notification-preferences-sidebar.png) | [Screenshot](pr573-umbraco-18-notification-preferences-sidebar.png) |
| Required task assignment still appears in Inbox; earlier messages retained | [Screenshot](pr573-umbraco-17-preferences-required-task-assignment.png) | [Screenshot](pr573-umbraco-18-preferences-required-task-assignment.png) |

The real browser test saved preferences, reloaded and reopened the sidebar, verified a new mention was suppressed and an assigned task still arrived, then restored the editor's original preferences. Age-based expiry, unread retention and receipt semantics were verified through the database host tests, not simulated in a screenshot. No secrets, logs, credentials or database files are committed.

## Advisory edit reservations — Umbraco 17 and 18 (28 December 2026)

Original, unmodified synthetic-host Playwright captures from [successful browser run 52290929739](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52290929739), tested commit `8c0490cf6f7eb07253b390e6fa00b2630eeac886` (merged PR #580). Both channels passed the competing-editor, native save, release and variant-access scenario. The Hub settings capture from that run was scrolled past the reservation fields, so it is deliberately omitted; the next run scrolls the intended section into view.

| State | U17 | U18 |
| --- | --- | --- |
| Owner may extend or release | [Screenshot](umbraco-17-edit-reservation-owner.png) | [Screenshot](umbraco-18-edit-reservation-owner.png) |
| Other editor sees advisory status | [Screenshot](umbraco-17-edit-reservation-other-editor.png) | [Screenshot](umbraco-18-edit-reservation-other-editor.png) |

## Team Workspace Overview — first browser capture (28 December 2026)

Unmodified Playwright screenshots from [run 52294871534](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52294871534) at commit `1f3c04cc40fb7fe9584b319f7a19fea9ea9644c8`. Both channels captured the populated assignee and creator views, native task sidebar, Media overview and correctly scrolled Hub settings. Each job passed 12/13 scenarios; the task scenario failed later on the visible review-status filter (native select still showed Active instead of In review). These images document the rendered UI before that failure, not a green acceptance run. The next commit synchronizes the native select after rendering and retains the regression assertion.

| View | U17 | U18 |
| --- | --- | --- |
| Assignee Overview | [Screenshot](umbraco-17-team-workspace-assignee.png) | [Screenshot](umbraco-18-team-workspace-assignee.png) |
| Creator review queue | [Screenshot](umbraco-17-team-workspace-review.png) | [Screenshot](umbraco-18-team-workspace-review.png) |
| Native task activity sidebar | [Screenshot](umbraco-17-team-workspace-task-sidebar.png) | [Screenshot](umbraco-18-team-workspace-task-sidebar.png) |
| Media Overview | [Screenshot](umbraco-17-team-workspace-media.png) | [Screenshot](umbraco-18-team-workspace-media.png) |
| Hub reservation settings | [Screenshot](umbraco-17-hub-edit-reservation-settings.png) | [Screenshot](umbraco-18-hub-edit-reservation-settings.png) |

## Review-filter follow-up — Umbraco 18

[Actual review-filter screenshot](umbraco-18-team-workspace-review-filter.png) from the [successful Umbraco 18 browser job](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52296340035/job/161731966190) at commit `bfba02a4fae153695bacbee5d015c0c096f342a4`. All 13 tests passed, including the filtered API response and visible In review selection. The Umbraco 17 job passed 12/13; a timing-dependent overdue reminder appeared alongside the assignment notification for the same task. The follow-up changes only the browser assertion to distinguish the assignment event; no notification behavior is changed.
