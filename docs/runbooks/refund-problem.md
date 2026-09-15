# Runbook: refund problem

## How to detect

- Finance reports refund mismatch vs provider.
- Customer disputes remaining balance.
- Admin refund action rejected (over-refund) or appears duplicated.

## Where to inspect

1. Admin → Organization → Invoices / Payments / Refunds / Audit.
2. Provider refund objects for the payment reference.
3. Outbox messages for refund side-effects.

## Safe action

1. Never force a refund that exceeds remaining refundable amount.
2. Retry only through Admin Finance APIs (idempotent); do not double-submit in provider UI + Admin.
3. Confirm entitlement/license policy after refund matches HUB-09/commerce rules — do not invent ad-hoc suspensions.
4. Preserve audit trail; do not delete refund rows.

## When to escalate

- Provider refund succeeded but local invoice/payment not updated after replay.
- Suspected over-refund despite guards.
- Need commercial goodwill credit outside refundable amount (finance policy decision).
