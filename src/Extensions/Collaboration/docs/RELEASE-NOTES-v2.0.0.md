# Collaboration V2 — draft release notes

**Status: development preview `2.0.0-preview.2`.** Proposed stable version `2.0.0` is not approved or published by this document. The release remains free, MIT-licensed, and uses the existing NuGet identity `UMBFY.Umbraco.Collaboration`.

## What's new

- A unified native Collaboration dashboard with Overview, Inbox, Discussions, Tasks and Activity in Content and Media.
- Resource- and language-scoped discussions and replies, mentions, a personal inbox and a native assignee picker.
- Assigned editorial tasks with priority, due dates, list/board views, status transitions and activity sidebars.
- Field and saved Block Grid/List change requests retaining property, block and culture identity, even when blocks are reordered. Removed targets are marked unavailable.
- A unified header with Messages, Changes and Team, presence and conflict awareness, plus a saved-change review sidebar for supported simple field values.
- Automatic in-app deadline reminders; personal notification preferences; configurable read/dismissed notification expiry (90 days by default).
- Optional culture-scoped advisory edit reservations and permission-scoped activity history, both disabled by default.

## Compatibility and upgrade

Supports Umbraco 17.x and 18.x (dependency range below 19); consumers do not need Node.js. The package installs compatible UMBFY Shared and Hub dependencies; its Collaboration features remain free. Redis is optional for a single node; configure distributed mode for a farm.

V2 adds durable database tables and additive migrations. Back up the database, configuration and deployed build, and rehearse the upgrade from 1.0.2 in staging. See [installation](installation.md), [upgrade](upgrade.md), [configuration](configuration.md) and [rollback](rollback.md).

## Privacy and limitations

The native resource/language permissions still apply to assignments, history, direct access and inbox events. Presence is ephemeral; discussions, assignments and inbox history are durable. Only read or dismissed notifications are eligible for automatic expiry. Activity history is optional and does not record content values or productivity metrics. Reservations and tasks are advisory: no native publish approval, automatic content edits, publish lock or automatic merge. Unsaved and segmented anchors are not supported.

## Preview evidence

[Real browser screenshots](screenshots/v2/README.md) show earlier preview builds on disposable hosts. The [release artifact record](RELEASE-ARTIFACT.md) lists successful development checks; final candidate artifacts and exact-commit CI must be accepted using the [owner checklist](HUMAN-RELEASE-CHECKLIST.md) before release.
