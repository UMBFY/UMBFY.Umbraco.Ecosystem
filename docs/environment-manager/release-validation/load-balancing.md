# Load balancing / cluster

## Automated gate (ENV-13 / ENV-15)

Single disposable process with:

- Self heartbeat (single-node)
- Injected peer heartbeat rows (multi-node topology / Partial confidence)
- Mixed package version → BlockedVersionMismatch
- Stale/unknown health never reported Healthy
- Concurrent deployment lock rejection
- Lease expiry + fencing token transfer + stale fence deny

## Dual physical processes (same DB)

**Status:** recommended manual / future automation — not required for the current automated gate.

SQLite shared-writer multi-process Umbraco is fragile; production-like proof should use SQL Server + two app processes + shared DB when available.

## Certified claim

Cluster **fencing and readiness semantics** are validated. Cloud load-balancer products (Azure ARR, AWS ALB, etc.) are **architecture-compatible, not live-certified** in ENV-15.
