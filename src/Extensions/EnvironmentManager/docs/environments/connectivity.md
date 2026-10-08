# Connectivity & health

## Test connection

Runs outbound auth, identity verification, capability discovery, and health evaluation.

## Diagnostics matrix

Per-environment readiness covers connection, identity, protocol compatibility, and operational signals used by the Setup wizard and Overview.

## Health vs readiness

| Signal | Meaning |
| --- | --- |
| Connection health | Peer reachable and authenticated |
| Schema verification (post-deploy) | Observed schema matches plan intent |
| Cluster convergence | Node heartbeats indicate runtime refresh progress |

Database schema match never implies every node refreshed its runtime cache.

## Troubleshooting quick links

- Unauthorized → check API key on both sides
- IdentityMismatch → align `LocalIdentity` / expected identity
- Timeout → firewall, TLS, or `ConnectionTimeoutSeconds`
- Private IP blocked → enable `AllowPrivateNetworkEndpoints` only when required
