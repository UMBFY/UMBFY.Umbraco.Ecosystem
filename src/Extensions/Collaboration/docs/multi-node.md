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

## Automated network recovery gate (V2)

The integration suite runs two independent SignalR test hosts, each with its own production
Collaboration Redis connection and Redis backplane, against a live Redis service. A test-only
loopback TCP proxy severs both hosts' Redis network connections without stopping the shared service.
The test requires cross-node presence before the fault, unreachable Redis and empty presence during
the fault, restoration of both connections without recreating the hosts, and cross-node editing events
after the editors reconnect. The proxy closes its sockets and the test deletes only its own random
Redis key prefix. The CI Redis job runs the suite on Umbraco 17 and 18 and uploads TRX evidence.

Run with Redis available on loopback port 6379:

```bash
dotnet test src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.IntegrationTests -c Release --filter FullyQualifiedName~DistributedPresenceIntegrationTests
dotnet test src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.IntegrationTests -c Release -p:UmbracoChannel=17 --filter FullyQualifiedName~DistributedPresenceIntegrationTests
```

This tests network recovery of presence and SignalR using test authentication and separate in-process
hosts. It does not certify a two-process packaged Umbraco upgrade, shared SQL Server migrations,
native save/publish during a Redis outage, or load-balancer/browser reconnection. Those remain
explicit production acceptance checks. The new recovery test is pending CI evidence.
