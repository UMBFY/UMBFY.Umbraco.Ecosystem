# UMBFY Collaboration for Umbraco

Free editorial collaboration for Umbraco CMS 17.x and 18.x: real-time presence, conflict awareness, discussions, assigned tasks, field and block change requests, personal inbox, and optional activity history and edit reservations. Redis is optional for multi-node hosts.

Publisher: **UMBFY** · NuGet: `UMBFY.Umbraco.Collaboration` · License: MIT

**Documentation:** https://docs.umbfy.com/collaboration/  
**Issues / feedback:** https://github.com/UMBFY/UMBFY-Packages/issues

## Supported Umbraco versions

- Umbraco CMS **17.x**
- Umbraco CMS **18.x**

NuGet dependency range: `[17.0.0,19.0.0)`.

## Install

```bash
dotnet add package UMBFY.Umbraco.Collaboration --version 1.0.2
```

This example pins the prior stable release. The V2 features below are part of the development preview, not the published 1.0.2 package. Consumers do not need Node.js.

Full install guide: https://docs.umbfy.com/collaboration/installation/

## Features

- Online presence for Backoffice editors
- Editing awareness on shared content
- Change notifications while collaborating
- Conflict prevention for concurrent edits
- Optional Redis-backed distribution for multi-node / load-balanced hosts

## V2 development preview

See [draft V2 release notes](docs/RELEASE-NOTES-v2.0.0.md), [real browser screenshots](docs/screenshots/v2/README.md) and the [owner release checklist](docs/HUMAN-RELEASE-CHECKLIST.md).

[Optional Activity History](docs/ACTIVITY-HISTORY.md) is disabled by default and records only permission-scoped editorial event metadata. Configure it and its retention period through Hub.

The first V2 slice adds a workspace tab now named **Collaboration** for persisted content and media, with native resource-scoped access. Editors can start discussions, reply and manage their own comments; discussion text is stored in the site's database, separately from ephemeral presence. Removing a comment clears its text while preserving the thread/reply context. No automatic content edits or publishing. The feature is in development and is not release-certified; see [V2 delivery plan](docs/V2-DELIVERY-PLAN.md) for remaining scope and validation gates.

The **Collaboration** dashboard in both Content and Media contains **Overview**, **Inbox**, **Discussions**, **Tasks** and **Activity** as native navigation tabs above the content. Selecting a view updates its deep link and preserves it on refresh. The former separate Inbox dashboard links redirect to the grouped Inbox. Select up to ten accessible editors with the mention picker when posting a new discussion or reply. A thread owner receives a reply notification unless they replied themselves; a mention and reply for the same recipient produce a single notification. The recipient can filter unread events, mark them read or unread, dismiss them, and open the linked discussion. The database persists event metadata (not copied comment text or email addresses); every inbox read and action rechecks native resource access. No Redis dependency or external notification service is required. One native Collaboration header icon opens a native button group for Messages, Changes and Team. Its red badge counts unread messages only; the Team tab shows online presence and current resource collaborators. Messages retain native notification peeks and inline replies, and conflict alerts remain visible across tabs. The Discussions view lists accessible content/media discussions; opening a row displays the activity timeline in a native sidebar. Recipient-only SignalR invalidation refreshes the authorized HTTP API, with a visible-tab refresh fallback. Select **Field discussions / request change** in the native property action menu of a saved top-level document or media field. A sidebar lists field-specific discussions and lets editors create a note (optional mentions) or assign a change request. Requests track Open, In progress, Awaiting review and Resolved, with the recipient and creator notified on committed status changes. Request state is independent of saving/publishing content; no automatic changes or publishing lock. The header Changes tab shows your active field requests even after the notification is read. Open property links use the current server-resolved property alias and saved language variant; renamed properties retain their GUID and removed/incompatible properties are shown as orphaned, never silently retargeted. Permissions are rechecked on list, unread count, thread, reply, assignment and status operations. New unsaved items/variants and segmented properties are intentionally unsupported; revision-bound review/approval remains later work. The Inbox Preferences sidebar lets editors mute future mentions, replies and deadline reminders without changing their assignments or task updates. In **UMBFY → Settings → Collaboration**, open the same personal Notification preferences sidebar or configure the site-wide automatic cleanup (enabled by default, 90 days; 1–3650 days). Hub saves the cleanup policy to Umbraco's database and each running server reads it on its next maintenance sweep. Appsettings at `UMBFY:Collaboration:NotificationRetention` supply the initial policy and continue to control the sweep interval. Only read or dismissed inbox notifications older than the period from creation are permanently removed; unread notifications and all discussion/task history remain available. Shortening the period may permanently remove more history. Editors without Hub access can continue to use Inbox Preferences.

**Block discussions:** on a saved Block Grid or Block List entry, use the native **Block discussions / request change** action. Alternatively, open the parent property's Field discussions sidebar and choose a saved block (or Entire field). This includes saved Block Grid area entries. Create a note with optional mentions, or a change request with the existing assignee picker and task lifecycle. The workspace, catalog, inbox, tasks and header identify the parent property and block position/type. The stored GUID and element type, parent property GUID and culture identify the anchor; reordering changes the displayed position, not the discussion. A removed/retyped or no-longer-exposed block leaves its history accessible to the original authorized resource/language scope, marked Original block unavailable. Open block field focuses the native parent property and preselects the matching block when opening its discussion action. The addon never modifies blocks or publishes content. Only saved native JSON graphs are supported; unsaved blocks, settings elements, separate nested block-editor properties and segmented anchors are excluded. The migration adds nullable block GUID, element type GUID and display-name columns without rewriting existing discussion/task rows.

Tasks with dates automatically send in-app **Task due soon** and **Task overdue** notifications to the current assignee. Site-wide settings under `UMBFY:Collaboration:TaskReminders` control enablement, calendar time zone (UTC by default), lead days (one by default) and scan interval. Each task/assignee/deadline/stage is emitted once, even after dismissal or restart; completed, cancelled, rescheduled and reassigned reminders no longer appear. No new tables, SMTP setup or native content writes are required. Active tasks also display red overdue and amber due-today/upcoming (next three days) highlights in the task list, board, inbox, header, workspace and activity sidebar. Explicit relative-date labels use the editor’s calendar and remain independent of the configured reminder schedule.

**Editorial tasks (V2 preview):** Create a task in a saved content or media item’s Collaboration view or directly from the Collaboration dashboard using the native resource picker. The create/edit form opens in a native sidebar. Existing assigned property requests also appear in the Tasks view of the Collaboration dashboard, without creating a second record. Filter My tasks, Assigned by me, status, search or overdue; switch between a paginated list and board. Click a task to see the same discussion timeline and permitted status actions. The creator, or an administrator with access to the item, may update title, priority, due date and assignee; reassignment returns the task to To do. Dates are calendar dates in the editor’s local day, not UTC instants. This is editorial feedback and not a revision-bound approval or publication control.

## Configuration

### Single-node / local development (default)

```json
{
  "UMBFY": {
    "Collaboration": {
      "Distributed": {
        "Enabled": false
      }
    }
  }
}
```

Uses in-memory presence and local SignalR (no Redis).

### Multi-node / load-balanced

```json
{
  "ConnectionStrings": {
    "UMBFY.Collaboration": "YOUR_REDIS_CONNECTION"
  },
  "UMBFY": {
    "Collaboration": {
      "Distributed": {
        "Enabled": true,
        "ConnectionStringName": "UMBFY.Collaboration",
        "KeyPrefix": "umbfy:collaboration:"
      }
    }
  }
}
```

Do not commit secrets. Details: https://docs.umbfy.com/collaboration/load-balanced-setup/

### Privacy

```json
{
  "UMBFY": {
    "Collaboration": {
      "Privacy": {
        "ShowResourceNames": true,
        "ShowEditingState": true
      }
    }
  }
}
```

These switches never bypass Umbraco permissions. Display names never fall back to email.

## Documentation

| Topic | URL |
| --- | --- |
| Quick start | https://docs.umbfy.com/collaboration/quick-start/ |
| Configuration | https://docs.umbfy.com/collaboration/configuration/ |
| Presence | https://docs.umbfy.com/collaboration/presence/ |
| Editing awareness | https://docs.umbfy.com/collaboration/editing-awareness/ |
| Load-balanced setup | https://docs.umbfy.com/collaboration/load-balanced-setup/ |
| Troubleshooting | https://docs.umbfy.com/collaboration/troubleshooting/ |
| FAQ | https://docs.umbfy.com/collaboration/faq/ |

## Support / Feedback

This package’s public docs and issue tracker live in **UMBFY-Packages** (public):

- Documentation: https://docs.umbfy.com/collaboration/
- Issues / bugs / suggestions: https://github.com/UMBFY/UMBFY-Packages/issues
- Reporting guide: https://docs.umbfy.com/shared/reporting-issues/

Do not post passwords, connection strings, API keys, license keys, or other secrets in public issues.

## Identity

| | |
| --- | --- |
| NuGet | `UMBFY.Umbraco.Collaboration` |
| Publisher | UMBFY |
| Alias prefix | `UMBFY.Collaboration.` |
| Static assets | `/App_Plugins/UMBFY.Collaboration/` |
| Hub | `/umbraco/collaborationHub` |
