# Apply / revert recovery — BookkeepingIncomplete (M3.7)

> Package **0.3.9**. Investigated on 2026-12-04. **No shared-transaction atomicity** between Umbraco draft writes and
> package apply/proposal rows. Draft content is authoritative when outcomes diverge.

## What BookkeepingIncomplete means

After `IContentEditingService.UpdateAsync` (draft) succeeds, package bookkeeping may still fail:

| Path | When | Package state | Content |
| --- | --- | --- | --- |
| Apply | `TryCompleteApplyAsync` throws or returns `false` (proposal revision race) | Apply op → `BookkeepingIncomplete`; proposal may remain non-`Applied` | Draft already holds accepted values |
| Revert | `TryCompleteRevertAsync` throws after draft restore | Revert op → `BookkeepingIncomplete`; source link may need best-effort repair | Draft already restored eligible fields |

Apply items (including `BeforeValue` / hashes) are inserted **before** the draft write (`TryInsertInProgressAsync`), so
revert data is usually available even when completion fails.

## Recovery behaviour (0.3.9)

1. **Same-scope apply retry** → idempotent replay of the existing `Successful` / `BookkeepingIncomplete` apply (no second draft write).
2. **Stale guards** → a new proposal revision still cannot silently re-apply: live property hashes / content version no longer match `BeforeValueHash` / proposal version.
3. **Revert of BookkeepingIncomplete apply** → allowed while values are retained and retention window is open; restores eligible fields from stored before values.
4. **Revert BookkeepingIncomplete** (0.3.9 fix):
   - Best-effort `LinkedOperationId` on the source apply via `UpdateOutcomeAsync` (now persists `linkedOperationId`).
   - Availability treats any revert-scope claim (`Successful` / `PartialSuccess` / `BookkeepingIncomplete` / `InProgress`) as `already-reverted`, so the UI/preflight do not offer a second restore even if linkage persistence fails.

## What is intentionally incomplete

- No automatic proposal → `Applied` reconcile after apply bookkeeping failure (audit/proposal conditional update may be missing). Operators use **Revert** or treat the draft as authoritative and finish review in Umbraco history.
- No distributed two-phase commit with Umbraco content. Do not claim atomicity in docs, UI, or support copy.
- If both bookkeeping **and** outcome persistence fail, the apply/revert row may remain `InProgress`; unique `(kind, scopeKey, scopeRevision)` still prevents a second insert/write.

## Fault-injection coverage

| Test | Result |
| --- | --- |
| `Apply_BookkeepingFailure_SurfacesBookkeepingIncomplete` | PASS — incomplete flag, revert available, proposal not Applied, same-scope idempotent |
| `Apply_BookkeepingIncomplete_CanBeReverted` | PASS — draft restore succeeds; availability `already-reverted` |
| `Revert_BookkeepingFailure_SurfacesBookkeepingIncomplete_AndBlocksSecondRevert` | PASS — source linked; second revert idempotent; no third draft write |

Harness: `InMemoryApplyStore.FailNextBookkeeping`.

## Operator playbook (disposable host)

1. If UI shows bookkeeping incomplete after Apply: **do not** re-accept and re-apply blindly. Open apply history; use **Revert** if the draft should be undone, or continue editing in Umbraco if the draft is desired.
2. If Revert shows bookkeeping incomplete: treat the draft restore as done; confirm availability is `already-reverted`; inspect apply history for the incomplete revert id.
3. Include `umbfyContentStudioApply` / item tables in DB backups ([BACKUP-RECOVERY-M3.6.md](BACKUP-RECOVERY-M3.6.md)).
