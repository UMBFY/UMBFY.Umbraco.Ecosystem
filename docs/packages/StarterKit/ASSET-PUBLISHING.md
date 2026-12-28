# Asset publishing

> **Retired in 0.69.0.** The theme store (`IThemeManagementService`, revisions, site activations), the asset
> publisher, manifests, rollback/recovery and the theme activation API were removed: nothing in the package used
> them to render a page. Websites are designed with **Theme** nodes (Theme Designer), compiled to hashed
> `themes/*.css` files by `UmbfyThemeAssets`; a page without one uses the built-in theme its website picks under
> **Fallback Style** (`IBuiltInThemes`, compiled inline). The `umbfyStarterKitTheme*` tables are left in place
> (not read, not dropped). This page is kept as history.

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
