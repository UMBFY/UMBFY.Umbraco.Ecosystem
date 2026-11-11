# UMBFY Collaboration — quick start

Shows who else is in the backoffice, what they are editing, and warns before two people overwrite each other.

| | |
| --- | --- |
| NuGet | `UMBFY.Umbraco.Collaboration` |
| Umbraco | 17.x and 18.x (`[17.0.0,19.0.0)`) |
| Backoffice | **Team Pulse** — the presence button in the backoffice header |
| SignalR hub | `/umbraco/collaborationHub` |

## 1. Install

```bash
dotnet add package UMBFY.Umbraco.Collaboration
```

Restart the site. Nothing else is required for a single-server site — presence is in memory and SignalR is local.

## 2. What your editors will see

**Team Pulse** appears in the backoffice header with a count of who is online. Opening it shows who is here, what
they are on, and whether they are viewing, editing or have unsaved changes.

On a content or media item, other people's presence is shown while you work. If someone else saves or publishes
something you have open, you are told, and offered **Review latest** rather than having your work silently
overwritten.

If Collaboration is unavailable the badge says so and **editing and publishing carry on working** — it degrades to
"no awareness", never to a blocked backoffice.

## 3. Multi-server sites need Redis

In-memory presence only knows about its own server. Behind a load balancer, each node would show a different list, so
enable the distributed mode:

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

Keep the connection string out of source control — use user secrets, environment variables or your host's
configuration. Single-server and local development need none of this; leave `Distributed.Enabled` at `false`.

## 4. Privacy switches

Some teams do not want names and document titles visible across departments:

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

- `ShowResourceNames: false` — you see *that* someone is editing, not *what*.
- `ShowEditingState: false` — presence only, no viewing/editing/unsaved detail.

Neither switch can reveal more than Umbraco's own permissions already allow, and display names never fall back to an
e-mail address.

## Common problems

| Symptom | Cause |
| --- | --- |
| Badge stuck on "Connecting…" | The SignalR hub is not reachable. Check that WebSockets are allowed by your proxy and that `/umbraco/collaborationHub` is not blocked. |
| Each server shows a different list of people | Multi-node without Redis — see step 3. |
| "Unavailable" | The transport is disconnected. Editing and publishing still work. |
| You see a conflict warning for your own save | Fixed in 1.0.1/1.0.2. Update the package. |

## Next

- Package reference: [`src/Extensions/Collaboration/README.md`](../../../src/Extensions/Collaboration/README.md)
- Load-balanced setup and troubleshooting: [`src/Extensions/Collaboration/docs/`](../../../src/Extensions/Collaboration/docs)
- What changed: [`src/Extensions/Collaboration/CHANGELOG.md`](../../../src/Extensions/Collaboration/CHANGELOG.md)
