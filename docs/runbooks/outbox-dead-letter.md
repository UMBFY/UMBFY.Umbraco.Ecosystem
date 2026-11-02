# Runbook: outbox dead-letter

## How to detect

- Admin operations outbox shows dead-letter / exhausted retries.
- Alerts for background job failures (license, notification, billing reconciliation, refund, updates).

## Where to inspect

1. Admin → Operations → Outbox (list, detail, retry, ack).
2. Structured logs with correlation / outbox message id.
3. Related domain entity (subscription, license, notification event).

## Safe action

1. Identify message type and whether the side-effect already applied (idempotency).
2. Retry once after fixing the underlying dependency.
3. Ack only when the work is confirmed obsolete or completed out-of-band.
4. After process restart mid-job, allow processor resume — do not enqueue duplicates manually.

## When to escalate

- Retry causes double side-effects (refund, entitlement, email spam).
- Poison messages recur without dependency failure.
- Dead-letter backlog blocks commercial recovery.
