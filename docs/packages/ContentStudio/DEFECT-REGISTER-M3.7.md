# Defect register (M3.7)

> Captured 2026-12-04 against Content Studio **0.3.9** on `feature/content-studio-m3-7-integrated-validation-3f00`.
> Severities: **P0** release-blocking safety, **P1** incorrect recovery/security UX with concrete risk, **P2** gap /
> hardening, **P3** docs/polish. Statuses: Open / Fixed / Accepted risk / Deferred / Cannot verify.

| ID | Sev | Area | Summary | Status | Evidence |
| --- | --- | --- | --- | --- | --- |
| D-M37-01 | P1 | Apply/revert recovery | After revert draft restore, bookkeeping failure left source apply looking revertible (`LinkedOperationId` not set; availability ignored existing revert-scope claim) | **Fixed** in 0.3.9 | [APPLY-REVERT-RECOVERY-M3.7.md](APPLY-REVERT-RECOVERY-M3.7.md); `Revert_BookkeepingFailure_*` |
| D-M37-02 | P2 | Apply recovery | Apply BookkeepingIncomplete left proposal non-`Applied` with no safe reconcile | **Mitigated** in 0.3.9 (M3.7B): `ReconcileApplyBookkeeping` completes state when draft hashes match; mismatch → conflict; still no shared txn | [APPLY-REVERT-RECOVERY-M3.7.md](APPLY-REVERT-RECOVERY-M3.7.md); reconcile unit tests |
| D-M37-03 | P2 | Environment | Live SQL Server schema suite | **Fixed** (M3.7B): 5/5 `ContentStudioSqlServerSchemaTests` PASS on disposable SQL :14333 | [VALIDATION-EVIDENCE-M3.7B.md](VALIDATION-EVIDENCE-M3.7B.md) |
| D-M37-04 | P2 | Environment | Disposable validation host / Playwright | **Open** — host boots HTTP 200; Playwright **BLOCKED** by OpenIddict HTTPS-only (**ID2083**) | Same; failure screenshots are real blocker evidence |
| D-M37-05 | P2 | Multi-node | Two-node shared DB + key ring concurrency | **Open** — harness/docs added; hosts NOT RUN unless started | `scripts/content-studio-validation/Run-ContentStudio-MultiNode.ps1` |
| D-M37-06 | P3 | Docs hub | Package planning README still describes pre-M3.3 state in places | **Open** (partially updated for M3.7 links) | docs hub |
| D-M37-07 | P3 | Formal release | OD-02 / OD-11 still Proposed — formal M3 release NOT READY | **Deferred** to owner decisions | [RELEASE-READINESS-M3.7.md](RELEASE-READINESS-M3.7.md) |

No P0 defects found in automated suites run for M3.7.
