# Theme caching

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
