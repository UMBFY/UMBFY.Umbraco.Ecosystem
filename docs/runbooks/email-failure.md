# Runbook: email / notification failure

## How to detect

- Notification deliveries Failed; Admin notification/ops views show provider errors.
- Customers miss verification, dunning, or support-reply mail.
- Email provider outage alerts.

## Where to inspect

1. `NotificationEvents` / deliveries and dedupe keys.
2. Commercial outbox `DeliverNotification` status and retry count.
3. Email provider status and domain reputation.
4. User notification preferences (suppression is intentional for some categories).

## Safe action

1. Confirm **business operation already succeeded** — do not roll back commerce because email failed.
2. Fix provider credentials/domain; allow bounded retries.
3. Prefer replaying failed deliveries over republishing duplicate event keys.
4. For support: confirm internal notes never published; only public replies notify.

## When to escalate

- Dead-letter exhaustion with unrecovered account-security mail (verify/reset).
- Suspected PII leakage in templates/logs.
- Duplicate spam despite dedupe keys.
