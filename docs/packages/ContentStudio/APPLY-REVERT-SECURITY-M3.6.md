# Apply / revert security notes (M3.6)

- Policies: `ApplyProposals`, `RevertProposals` (Content section) plus class-level `ViewProposals`. No `AllowAnonymous`.
- Service layer re-checks native Browse + Update, start-node scope, optional `RequireFourEyes`.
- Apply uses **persisted** accepted items only — browser-supplied property values are ignored.
- Optimistic concurrency: unique apply scope/idempotency + conditional proposal state update
  (`ReadyForReview|PartiallyAccepted` → `Applied`).
- Draft-only via `IContentService.Save`, for the accepted properties alone. Static tests forbid publish/schedule/unpublish and raw SQL
  against Umbraco content tables.
- Revert restores only fields whose current value hash still equals the recorded applied hash; conflicts left
  untouched. Retention default 180 days for values (OD-07); UI must not offer revert without retained values (410).
- Audit: actor, time, outcome, ids, hashes — no credentials or property values in audit detail beyond capped
  non-content identifiers.
