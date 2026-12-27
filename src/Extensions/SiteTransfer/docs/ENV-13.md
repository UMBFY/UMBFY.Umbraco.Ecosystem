# ENV-13 — Production Hardening, Multi-Cloud & Load-Balancer Support

ENV-13 strengthens Environment Manager for multi-instance Umbraco environments without introducing cloud-provider dependencies into the core promotion engine.

## Architecture invariants

1. One logical environment may have many application nodes.
2. Logical environment identity (`LocalIdentity`) is distinct from node identity.
3. Approved plans target the logical environment once — not each node.
4. Mutations require durable shared-DB locks with fencing tokens.
5. Stale coordinators that lose their lease cannot continue mutating.
6. Unknown topology / unknown node health fail closed.
7. Cache convergence is reported separately from schema verification.
8. Hosting provider metadata is descriptive only — never authorization.

## Cluster model

| Concept | Source |
| --- | --- |
| Logical identity | `UMBFY:EnvironmentManager:LocalIdentity` |
| Node identity | SHA-256 material of logical identity + machine + instance |
| Heartbeats | `umbfyEnvironmentManagerClusterNodes` (shared DB) |
| Discovery | `IEnvironmentClusterProvider` / `LocalUmbracoClusterProvider` |
| Roles | Optional Umbraco server-role accessor (Publisher / Subscriber / Single) |

Topology confidence:

- `TopologyUnknown` — no reliable membership
- `Partial` — multiple heartbeats observed; load-balancer membership not assumed complete
- `Confirmed` — single-node or verified configured membership

## Distributed locking & fencing

Deployment locks remain in `umbfyEnvironmentManagerDeploymentLocks` with ENV-13 columns:

- `fencingToken` — monotonically increasing ownership generation
- `coordinatorNodeIdentity` — node that owns the lock
- `lastRenewedUtc` — lease heartbeat

Acquire / renew / release / validate are conditional on deployment id + fencing token. After lease expiry, a new owner receives `fencingToken + 1`. The previous coordinator fails `ValidateFenceAsync` and must not mutate.

Redis is **not** required. Shared Umbraco database persistence is the coordination medium.

## Cache convergence

Post-mutation readiness separates:

- **SchemaVerification** — ENV-10 independent observation
- **ClusterConvergence** — node heartbeat / health signals (`Converged`, `Incomplete`, `Unknown`, …)
- **OverallDeploymentReadiness** — both required for operational “ready”

Database schema match never implies every node refreshed its runtime cache.

## Multi-cloud / hosting

`HostingProvider` enum values (Azure, AWS, GoogleCloud, Docker, Kubernetes, IIS, NGINX, Dedicated, VPS, OnPremises, SharedHosting, Unknown) are metadata only.

Core promotion uses the authenticated Environment Manager protocol. No Azure/AWS/GCP SDK is required for schema promotion.

### Compatibility matrix

| Platform | Connection | Snapshot | Promotion | Recovery | Multi-node | Live Proof |
| --- | --- | --- | --- | --- | --- | --- |
| Azure App Service | PASS (protocol) | PASS | PASS | PASS | PARTIAL (architecture) | NOT TESTED |
| AWS EC2 | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| AWS ECS | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| Google Cloud | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| IIS / ARR | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| NGINX | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| Docker | PASS | PASS | PASS | PASS | PASS (heartbeat + fencing) | PASS (disposable) |
| Kubernetes | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| Dedicated / VPS | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| Shared Hosting | PARTIAL | PARTIAL | PARTIAL | PARTIAL | BLOCKED (typical) | NOT TESTED |

Architecture compatibility ≠ certified production support.

## Network security

`RemoteEndpointValidator` blocks:

- URL-embedded credentials
- Non-localhost HTTP (unless explicitly allowed)
- Link-local / metadata hosts and addresses
- Private ranges unless `AllowPrivateNetworkEndpoints=true`
- DNS-resolved private/metadata addresses via `ValidateResolvedAddress`

TLS certificate validation remains enabled globally.

## Management / remote APIs

| Method | Path | Purpose |
| --- | --- | --- |
| GET | `/cluster` | Local cluster health for backoffice |
| GET | remote `/node` | Node metadata (auth required) |
| POST | live-validation `/proof/cluster` | Disposable fencing/topology proof |

Dashboard `GET /dashboard` includes optional `cluster` summary from live observations.

## Configuration

```json
{
  "UMBFY": {
    "EnvironmentManager": {
      "LocalIdentity": "PROD",
      "NodeInstanceIdentity": "optional-stable-instance-id",
      "HostingProvider": "Azure",
      "AllowPrivateNetworkEndpoints": false,
      "RequireConfirmedClusterTopologyForMutation": true
    }
  }
}
```

## Known limitations

- Load-balancer backend membership is never assumed complete from heartbeats alone.
- Full cloud platform certification requires dedicated live infrastructure (marked NOT TESTED above).
- Shared hosting often lacks multi-instance shared DB + background coordination.
- Cache convergence evidence is heartbeat-based; Umbraco internal cache APIs are not invalidated undocumentedly.
- Disposable live proof uses shared-DB heartbeats + fenced locks; a second physical Umbraco process on the same DB is recommended for deeper ops drills but not required for the automated fencing gate.

## Recommended hosting notes

- **Azure App Service multi-instance:** sticky sessions optional; ensure shared SQL + Data Protection key ring; set distinct `NodeInstanceIdentity` per instance when available (`WEBSITE_INSTANCE_ID` is auto-detected).
- **AWS / GCP load-balanced:** same protocol; configure private-network allow only when required.
- **IIS ARR / NGINX:** terminate TLS at the edge; Environment Manager still requires HTTPS peer URLs except localhost.
- **Docker / Kubernetes:** prefer shared SQL Server; avoid SQLite for multi-replica writes in production.
