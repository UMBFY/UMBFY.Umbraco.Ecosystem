# Theme caching

> **Retired in 0.69.0.** The theme store (`IThemeManagementService`, revisions, site activations), the asset
> publisher, manifests, rollback/recovery and the theme activation API were removed: nothing in the package used
> them to render a page. Websites are designed with **Theme** nodes (Theme Designer), compiled to hashed
> `themes/*.css` files by `UmbfyThemeAssets`; a page without one uses the built-in theme its website picks under
> **Fallback Style** (`IBuiltInThemes`, compiled inline). The `umbfyStarterKitTheme*` tables are left in place
> (not read, not dropped). This page is kept as history.

## Cache identity

`siteScope | themeId | revisionId | colorScheme` under prefix `umbfy:starterkit:theme:`.

## Rules

- Cache **published** effective resolutions only
- Never cache drafts in public-theme caches
- Invalidate on publish, activation, rollback
- `IThemeCacheInvalidator` clears process-local memory and raises `Invalidated` for peer coordination
- Load-balanced hosts: `ThemeAssetCacheRefresher` + `IAssetInvalidationCoordinator` publish Umbraco distributed payloads; see [LOAD-BALANCING.md](./LOAD-BALANCING.md)

## Last known good

Activation retains the last published revision pointer. Resolution falls back to neutral when no activation exists.
