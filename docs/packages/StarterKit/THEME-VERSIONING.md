# Theme versioning & rollback

## Revisions

Each save creates a new revision with:

- Sequential `revisionNumber` per theme
- Configuration JSON snapshot + SHA-256 hash
- State: Draft → Published → Archived
- Audit: `createdBy`, `changeDescription`, `createdUtc`

Published revisions are never overwritten.

## Publish workflow

1. Load published (optional)
2. Save draft (validated)
3. Preview via isolated resolution (`PreviewDraftAsync`)
4. Publish with expected `rowVersion`
5. Archive previous published revision
6. Invalidate caches

## Rollback

Rollback creates a **new** published revision copied from a historical snapshot after schema/parent/token validation. Prior published revision remains in history as archived.
