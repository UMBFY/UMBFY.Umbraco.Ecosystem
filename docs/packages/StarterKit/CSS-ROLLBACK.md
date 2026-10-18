# CSS rollback

> **Retired in 0.69.0.** The theme store (`IThemeManagementService`, revisions, site activations), the asset
> publisher, manifests, rollback/recovery and the theme activation API were removed: nothing in the package used
> them to render a page. Websites are designed with **Theme** nodes (Theme Designer), compiled to hashed
> `themes/*.css` files by `UmbfyThemeAssets`; a page without one uses the built-in theme its website picks under
> **Fallback Style** (`IBuiltInThemes`, compiled inline). The `umbfyStarterKitTheme*` tables are left in place
> (not read, not dropped). This page is kept as history.

`ThemeAssetRecoveryService.RollbackAssetsAsync`:

1. Prefer existing revision manifest + immutable asset
2. Otherwise rebuild safely before activation
3. Switch active pointer
4. Notify invalidation
5. Never delete the previously active asset during rollback

If rebuild fails, the last-known-good active pointer is preserved.
