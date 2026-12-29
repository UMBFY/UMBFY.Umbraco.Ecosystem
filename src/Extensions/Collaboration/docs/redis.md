# Redis (optional)

Redis is **optional**. Single-node Umbraco hosts should leave distributed mode disabled.

## When Redis is required

Enable Redis only when:

- You run **multiple Umbraco nodes** behind a load balancer, and
- You need presence / SignalR events to be consistent across nodes.

Sticky sessions alone are not enough for consistent multi-node presence without a shared store + SignalR backplane.

## When Redis is optional

- Local development
- Single-node production
- Preview / staging with one node

With `Distributed:Enabled = false` (default):

- In-memory presence store
- Local SignalR (no backplane)
- Site boots normally
- No Redis connection attempts
- No credential requirements

## Configuration

Prefer ConnectionStrings indirection (do **not** commit secrets):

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

`Distributed:ConnectionString` is supported but discouraged in committed files.

## Security

- Never ship Redis passwords in the NuGet package, README samples with real secrets, or CI logs.
- Restrict Redis network access to the Umbraco nodes.
- Use TLS and AUTH as required by your Redis provider.
- Collaboration never logs connection strings.

## Timeout / backoff

If Redis is enabled but unavailable:

- Collaboration **degrades** (presence empty/unavailable)
- Connect uses **bounded exponential backoff** (no hot retry loop)
- Unavailable warning is logged in a bounded way
- Umbraco save/publish continues; Collaboration failures are isolated
- Collaboration registers its Redis backplane only for its own SignalR hub; native Umbraco and unrelated hubs retain their host-configured lifetime managers. If the host independently configures its own global Redis backplane, its availability is a separate hosting concern.

## Keys & TTL

Presence keys are namespaced (`KeyPrefix`, default `umbfy:collaboration:`) and TTL-bound to session expiry settings. Awareness data remains ephemeral.
