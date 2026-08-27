# Multi-node hosting

## Recommendation

| Topology | Redis | Notes |
| --- | --- | --- |
| Single node | Off (default) | Full Collaboration features locally |
| Multiple nodes | On | Shared presence + SignalR Redis backplane |

## Setup checklist

1. Provision Redis reachable from all Umbraco nodes.
2. Set the same `ConnectionStrings:UMBFY.Collaboration` (or equivalent) on every node via secret store / environment — **not** in source control.
3. Set `UMBFY:Collaboration:Distributed:Enabled` to `true` on every node.
4. Use the same `KeyPrefix` / `InstanceName` across nodes.
5. Deploy the same Collaboration package version to every node.
6. Verify hub connectivity from each node after deploy.

Sticky sessions are optional when the SignalR Redis backplane is enabled, but still acceptable.

## Failure behavior

Redis outage degrades Collaboration awareness only. Editors can continue to save and publish content.

See [redis.md](redis.md) and [configuration.md](configuration.md).
