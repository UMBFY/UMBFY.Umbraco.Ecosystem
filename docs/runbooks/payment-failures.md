# Runbook: payment failures / dunning

## How to detect

- Customer reports Past Due / grace messaging.
- Admin organization detail shows PastDue subscription or open dunning case.
- Operational alerts for payment failure / dunning notification delivery.
- Invoice status Failed / payment failure category populated.

## Where to inspect

1. Admin → Organization → Subscriptions / Invoices / Dunning.
2. API logs with correlation ID from the webhook request.
3. Payment provider dashboard (Stripe) for the invoice/payment intent — confirm event delivery.
4. Outbox / notification events for `PaymentFailed` / grace templates.

## Safe action

1. Confirm webhook was accepted (signature valid, event processed once).
2. Do **not** manually flip entitlements to Active while invoice remains unpaid.
3. Ask customer to update payment method via Portal billing flows.
4. On provider-side success, wait for verified webhook; subscription/dunning should self-heal to Active / Recovered.
5. If webhook missing, use provider replay; prefer replay over manual DB edits.

## When to escalate

- Invoice paid in Stripe but subscription remains PastDue after replay.
- Entitlement/license state contradicts HUB-09 grace policy.
- Suspected double-charge or corrupted invoice totals.
