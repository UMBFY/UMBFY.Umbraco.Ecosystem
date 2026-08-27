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

## Hub throttling

Hub methods are rate-limited per connection (deny-by-default spacing). Limits are server-enforced and not bypassable from the client.

## Input limits

Client-controlled strings are bounded (user key, resource id/type, event id, revision token, display name, activity). Oversized or invalid claims are rejected.

## Redis

See [redis.md](redis.md). Distributed mode without a resolvable connection string degrades Collaboration (in-memory / unavailable presence) rather than crashing Umbraco save/publish.

## Privacy

See [privacy-security.md](privacy-security.md). Display names never fall back to email.
