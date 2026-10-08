# Load balancing & multi-node

## Model

1. One logical environment → many application nodes
2. `LocalIdentity` ≠ node identity
3. Promotion targets the logical environment once
4. Mutations require shared-DB locks with **fencing tokens**
5. Unknown topology / unknown node health → fail closed

## Coordination

| Concern | Mechanism |
| --- | --- |
| Heartbeats | `umbfyEnvironmentManagerClusterNodes` |
| Locks | `umbfyEnvironmentManagerDeploymentLocks` + fencing token |
| Redis | Not required |

## Topology confidence

| Level | Meaning |
| --- | --- |
| TopologyUnknown | No reliable membership |
| Partial | Multiple heartbeats; LB membership not assumed complete |
| Confirmed | Single-node or verified configured membership |

When `RequireConfirmedClusterTopologyForMutation` is true (default), Partial multi-node topologies block promotion.

## Hosting notes

See [hosting](../hosting/) for Azure, AWS, GCP, IIS/ARR, NGINX, Docker/Kubernetes, and shared hosting guidance. Architecture compatibility ≠ live cloud certification.
