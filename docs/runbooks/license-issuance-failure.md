# Runbook: license issuance failure

## How to detect

- Assignment succeeds commercially but license missing / non-Active.
- Hub shows unavailable/degraded license instead of Active.
- Outbox messages stuck for license issuance side-effects.

## Where to inspect

1. Admin → Organization → Entitlements / Licenses / Installations.
2. Outbox dead-letter / retry UI (Admin operations).
3. License signing configuration health (startup readiness / alerts).
4. Hub check-in logs on the customer site (never claim Active without verification).

## Safe action

1. Confirm entitlement Active/Grace and assignment still present.
2. Retry dead-lettered license outbox work once; watch for duplicate licenses.
3. If signing key unavailable, restore signing material; Hub should stay truthful (not falsely Active).
4. Re-assign only if assignment was removed; avoid manual license row inserts.

## When to escalate

- Signing key compromise suspected.
- License references missing installation/entitlement after restore.
- Customer Hub shows Active while API cannot verify (policy violation).
