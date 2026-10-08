# Verification

Independent post-promotion proof that observed destination state matches plan intent.

## Critical distinction

**Deployment.Succeeded ≠ verified.** Verification captures a **fresh** snapshot and compares it to expected state derived only from persisted plan/deployment artifacts.

## Steps

1. Open a terminal deployment.
2. Verify.
3. Inspect status: `Verified`, `VerifiedWithWarnings`, `Mismatch`, `Incomplete`, or `Failed`.

## Non-goals

Verification never repairs or rolls back. Repair is [recovery](recovery.md).

Requires **Professional+** (`Verification.Execute`).
