# Promotion execution

ENV-09 controlled mutation — the only path that changes target schema.

## Steps

1. Confirm plan is approved and eligible.
2. Execute plan (plan id only + production acknowledgement when required).
3. Monitor deployment steps (fail-fast, sequential).
4. On terminal state, run [verification](verification.md).

## Guarantees

- Mandatory revalidation immediately before first mutation (TOCTOU)
- Durable target lock with fencing (multi-node safe)
- No automatic resume of partially applied deployments
- Partial failure → `PartiallyApplied` / `RecoveryRequired` — never blind retry

## Supported kinds

DocumentType, ElementType, DataType, Template, DictionaryItem, Language (Create/Update/Delete).

Requires **Professional+** entitlement (`Promotion.Execute`).
