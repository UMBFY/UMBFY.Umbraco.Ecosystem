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
