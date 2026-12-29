# Configuration reference

Section root: `UMBFY:Collaboration`.

Invalid presence/distributed values **fail fast** at options validation (no silently unsafe clamps). Privacy switches never bypass Umbraco permissions.

## Defaults (secure / single-node)

```json
{
  "UMBFY": {
    "Collaboration": {
      "Enabled": true,
      "Presence": {
        "HeartbeatInterval": "00:00:20",
        "AwayAfter": "00:01:00",
        "SessionExpiresAfter": "00:01:30",
        "CleanupInterval": "00:00:15"
      },
      "Distributed": {
        "Enabled": false,
        "ConnectionStringName": "UMBFY.Collaboration",
        "KeyPrefix": "umbfy:collaboration:"
      },
      "TaskReminders": {
        "Enabled": true,
        "TimeZoneId": "UTC",
        "LeadDays": 1,
        "IntervalSeconds": 60
      },
      "NotificationRetention": {
        "Enabled": true,
        "RetentionDays": 90,
        "IntervalMinutes": 5
      },
      "Privacy": {
        "ShowResourceNames": true,
        "ShowEditingState": true
      }
    }
  }
}
```

## Options

| Path | Default | Notes |
| --- | --- | --- |
| `Enabled` | `true` | Master switch for Collaboration registration behavior. |
| `Presence:HeartbeatInterval` | 20s | Must be `> 0`. |
| `Presence:AwayAfter` | 60s | Must be `> HeartbeatInterval`. |
| `Presence:SessionExpiresAfter` | 90s | Must be `> HeartbeatInterval`. Ephemeral session TTL. |
| `Presence:CleanupInterval` | 15s | Must be `> 0`. Stale session cleanup cadence. |
| `Distributed:Enabled` | `false` | When `true`, Redis presence + SignalR Redis backplane are used. |
| `Distributed:ConnectionString` | empty | Prefer `ConnectionStringName`. **Never commit secrets.** |
| `Distributed:ConnectionStringName` | `UMBFY.Collaboration` | Looks up `ConnectionStrings:{name}`. |
| `Distributed:KeyPrefix` | `umbfy:collaboration:` | Required non-empty, max 64 chars when distributed enabled. |
| `Distributed:InstanceName` | (KeyPrefix) | Optional SignalR/Redis instance label. |
| `Privacy:ShowResourceNames` | `true` | Authorized display names only; never reveals inaccessible resources. |
| `Privacy:ShowEditingState` | `true` | Viewing/Editing/Unsaved awareness. Online/Away presence remains. |
| `TaskReminders:Enabled` | `true` | Enable automatic in-app deadline notifications for assigned tasks. |
| `TaskReminders:TimeZoneId` | `UTC` | Site calendar time zone; use a time zone ID supported by the host (e.g. `Asia/Kolkata`). |
| `TaskReminders:LeadDays` | 1 | Calendar days before a task is due, 0–30 inclusive. Zero means due day only. |
| `TaskReminders:IntervalSeconds` | 60 | Scan cadence, 5–3600 seconds inclusive. |
| `NotificationRetention:Enabled` | `true` | Remove only read or dismissed notifications older than the retention period. |
| `NotificationRetention:RetentionDays` | 90 | Age since creation in UTC, 1–3650 days inclusive. |
| `NotificationRetention:IntervalMinutes` | 5 | Bounded cleanup (up to 100 entries per tick), 1–1440 minutes inclusive. |

The task reminder service runs when Umbraco is ready and Collaboration/reminders are enabled. Invalid reminder ranges
or time zones pause the service instead of preventing CMS startup. Configure the same zone and cadence on every node.
The board displays the editor's browser-local overdue filter; reminders use the configured site calendar zone.
The worker scans up to 500 candidates per interval and resumes later pages on the next interval. It emits at most
one upcoming and one overdue event for each task/assignee/due-date combination; no daily repetition or email service.
A rescheduled deadline generates a distinct reminder when eligible, and stale reminders no longer appear in the inbox.
Previously emitted dates remain deduplicated, even when a task is reopened or restored to the same date.
When a site is offline through the due date, the next sweep sends only the overdue event.
These are the site-wide settings. Each editor can independently mute future mentions, discussion replies and
deadline reminders from the Inbox Preferences sidebar; assignments and task status updates always remain on.

Notification expiry is enabled by default (90 days). It removes only read or dismissed inbox rows older than
the configured creation age in UTC, never unread notifications or discussions, tasks, replies, or editorial history.
An old notification becomes eligible when it is read or dismissed. Muted and expired mentions retain minimal
participant receipts; muted and expired reminder stages retain minimal deduplication receipts. Receipts are not
inbox entries and are removed on permanent resource deletion. Invalid retention ranges pause the cleanup worker.
Set Enabled=false to retain inbox history indefinitely (subject to permanent resource deletion). Hub → Settings → Collaboration stores the site's retention policy in the shared Umbraco database, overriding initial appsettings values on the next maintenance sweep. Appsettings still control the interval; configure the same sweep cadence on every node. Shortening retention can permanently delete eligible rows.

For optional Activity History (disabled by default) and its independently configurable retention, see [Activity History](ACTIVITY-HISTORY.md).

## Hub throttling

Hub methods are rate-limited per connection (deny-by-default spacing). Limits are server-enforced and not bypassable from the client.

## Input limits

Client-controlled strings are bounded (user key, resource id/type, event id, revision token, display name, activity). Oversized or invalid claims are rejected.

## Redis

See [redis.md](redis.md). Distributed mode without a resolvable connection string degrades Collaboration (in-memory / unavailable presence) rather than crashing Umbraco save/publish.

## Privacy

See [privacy-security.md](privacy-security.md). Display names never fall back to email.

## Edit reservations (V2 preview)

Configure via Hub → Collaboration → Edit reservations or `UMBFY:Collaboration:EditReservations`: `Enabled` (false), `DurationMinutes` (30, range 1–120), `AutoRenew` (true). Hub values are persisted in the site's database and override appsettings on every node. No Redis is required for reservation coordination. Changes apply to future acquisitions and renewals; existing leases retain their expiry. Disabling hides leases and rejects reservation writes; expired rows are cleaned in bounded batches every five minutes.
