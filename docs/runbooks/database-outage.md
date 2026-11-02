# Runbook: database outage

## How to detect

- API `/health/live` = 200, `/health/ready` = 503 (`db`).
- Portal/Admin ready degrade; authenticated calls fail.
- Provider/platform DB alarms.

## Where to inspect

1. API ready payload (sanitized) and host metrics.
2. Database engine status / connection limits.
3. Backup freshness and last successful verify.

## Safe action

1. Keep API process up for diagnosis; do not disable readiness gates.
2. Restore connectivity or fail over to replica per hosting runbook.
3. After DB returns, confirm `/health/ready`, outbox drain, and sample Admin org read.
4. If data loss, follow [restore.md](./restore.md) with isolated verification first.

## When to escalate

- Corruption / restore required.
- Ready returns 200 while writes fail.
- Suspected split-brain after failover.
