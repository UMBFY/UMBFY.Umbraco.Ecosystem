# Asset publishing

Authoritative boundary: `ThemeManagementService` publish / activate / rollback.

## Atomic reader-visible activation

1. Validate + compile
2. Write immutable CSS (content-addressed)
3. Verify integrity
4. Persist prepared revision manifest
5. Commit theme activation / publish in the Theme Engine store
6. Atomically switch the active manifest pointer
7. Invalidate caches

If preparation fails, the prior active stylesheet remains. If DB activation fails after preparation, the prior active pointer remains. Retries reuse identical content hashes.

## States

`Prepared` → `Active` (public) | `Preview` (isolated) | `Superseded` | `Failed`
