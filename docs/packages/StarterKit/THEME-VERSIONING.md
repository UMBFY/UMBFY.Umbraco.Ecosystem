# Theme versioning & rollback

> **Retired in 0.69.0.** The theme store (`IThemeManagementService`, revisions, site activations), the asset
> publisher, manifests, rollback/recovery and the theme activation API were removed: nothing in the package used
> them to render a page. Websites are designed with **Theme** nodes (Theme Designer), compiled to hashed
> `themes/*.css` files by `UmbfyThemeAssets`; a page without one uses the built-in theme its website picks under
> **Fallback Style** (`IBuiltInThemes`, compiled inline). The `umbfyStarterKitTheme*` tables are left in place
> (not read, not dropped). This page is kept as history.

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
