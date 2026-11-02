# Runbook: webhook failures

## How to detect

- Provider delivery retries / 4xx–5xx on `/api/ecosystem/v1/payments/webhook`.
- `ProcessedPaymentEvents` missing expected event IDs while commerce state lags.
- Alerts for webhook signature or processing failures.

## Where to inspect

1. API logs for signature validation failures (`401`) vs handler errors.
2. `Ecosystem:Commerce` provider + webhook secret configuration (env names only).
3. Admin ops / outbox if downstream side-effects queued.
4. Provider webhook attempt history.

## Safe action

1. Invalid signature: rotate/sync webhook secret carefully; never log the secret.
2. Transient 5xx: allow provider retry; ensure idempotency on `eventId`.
3. Delayed/out-of-order events: rely on convergence logic; do not delete processed events.
4. Replay duplicate events — expect `200` with no second side-effect.

## When to escalate

- Repeated signature failures after secret rotation.
- Non-idempotent double entitlement/license issuance suspected.
- Provider timeout storms correlated with DB pressure.
