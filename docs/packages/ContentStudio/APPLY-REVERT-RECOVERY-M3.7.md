# Apply / revert recovery — BookkeepingIncomplete (M3.7 / M3.7B)

> Package **0.3.9**. Investigated on 2026-12-04; reconcile path added in M3.7B. **No shared-transaction atomicity**
> between Umbraco draft writes and package apply/proposal rows. Draft content is authoritative when outcomes diverge.

## What BookkeepingIncomplete means

After `IContentEditingService.UpdateAsync` (draft) succeeds, package bookkeeping may still fail:

| Path | When | Package state | Content |
| --- | --- | --- | --- |
| Apply | `TryCompleteApplyAsync` throws or returns `false` (proposal revision race) | Apply op → `BookkeepingIncomplete`; proposal may remain non-`Applied` | Draft already holds accepted values |
| Revert | `TryCompleteRevertAsync` throws after draft restore | Revert op → `BookkeepingIncomplete`; source link may need best-effort repair | Draft already restored eligible fields |

Apply items (including `BeforeValue` / hashes) are inserted **before** the draft write (`TryInsertInProgressAsync`), so
revert data is usually available even when completion fails.

## Recovery behaviour (0.3.9 + M3.7B)

1. **Same-scope apply retry** → idempotent replay of the existing `Successful` / `BookkeepingIncomplete` apply (no second draft write).
2. **Stale guards** → a new proposal revision still cannot silently re-apply: live property hashes / content version no longer match `BeforeValueHash` / proposal version.
3. **Revert of BookkeepingIncomplete apply** → allowed while values are retained and retention window is open; restores eligible fields from stored before values.
4. **Revert BookkeepingIncomplete** (0.3.9 fix):
   - Best-effort `LinkedOperationId` on the source apply via `UpdateOutcomeAsync` (now persists `linkedOperationId`).
   - Availability treats any revert-scope claim (`Successful` / `PartialSuccess` / `BookkeepingIncomplete` / `InProgress`) as `already-reverted`, so the UI/preflight do not offer a second restore even if linkage persistence fails.
5. **Reconcile apply bookkeeping** (M3.7B / D-M37-02 **Mitigated**):
   - `POST /umbraco/management/api/v1/umbfy/content-studio/ai/apply/{applyId}/reconcile-bookkeeping`
   - Authorized under `ApplyProposals` (+ native Update).
   - **Does not write content.**
   - Inspects apply outcome + current draft hashes vs recorded `AfterValueHash` values.
   - If draft matches applied values and bookkeeping is incomplete → complete proposal/item state, clear incomplete flag, audit `proposal.apply-bookkeeping-reconciled`.
   - If mismatch → HTTP 409 conflict (no overwrite).
   - Idempotent when apply is already `Successful` without incomplete flag.

## What remains intentionally incomplete

- No distributed two-phase commit with Umbraco content. Do not claim atomicity in docs, UI, or support copy.
- If both bookkeeping **and** outcome persistence fail, the apply/revert row may remain `InProgress`; unique `(kind, scopeKey, scopeRevision)` still prevents a second insert/write.
- Reconcile requires the draft to still match applied hashes; after human edits, operators use **Revert** (eligible fields) or finish in Umbraco history.

## Fault-injection coverage

| Test | Result |
| --- | --- |
| `Apply_BookkeepingFailure_SurfacesBookkeepingIncomplete` | PASS — incomplete flag, revert available, proposal not Applied, same-scope idempotent |
| `Apply_BookkeepingIncomplete_CanBeReverted` | PASS — draft restore succeeds; availability `already-reverted` |
| `Revert_BookkeepingFailure_SurfacesBookkeepingIncomplete_AndBlocksSecondRevert` | PASS — source linked; second revert idempotent; no third draft write |
| `Reconcile_BookkeepingIncomplete_WhenDraftMatches_CompletesProposal_WithoutSecondDraftWrite` | PASS — proposal Applied; no second draft write; idempotent replay |
| `Reconcile_BookkeepingIncomplete_WhenDraftMismatches_Conflicts_WithoutOverwrite` | PASS — 409-style conflict; proposal remains non-Applied |

Harness: `InMemoryApplyStore.FailNextBookkeeping`.

## Operator playbook (disposable host)

1. If UI shows bookkeeping incomplete after Apply: **do not** re-accept and re-apply blindly. Prefer **Reconcile bookkeeping** when the draft still shows the applied values; otherwise **Revert** or continue editing in Umbraco.
2. If Reconcile returns conflict: draft no longer matches recorded applied hashes — do not force overwrite; use Revert for eligible fields or native history.
3. If Revert shows bookkeeping incomplete: treat the draft restore as done; confirm availability is `already-reverted`; inspect apply history for the incomplete revert id.
4. Include `umbfyContentStudioApply` / item tables in DB backups ([BACKUP-RECOVERY-M3.6.md](BACKUP-RECOVERY-M3.6.md)).
