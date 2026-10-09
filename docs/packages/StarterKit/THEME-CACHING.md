# Theme caching

## Cache identity

`siteScope | themeId | revisionId | colorScheme` under prefix `umbfy:starterkit:theme:`.

## Rules

- Cache **published** effective resolutions only
- Never cache drafts in public-theme caches
- Invalidate on publish, activation, rollback
- `IThemeCacheInvalidator` clears process-local memory and raises `Invalidated` for peer coordination
- Load-balanced hosts should subscribe to invalidation events / Umbraco distributed notifications (full CDN CSS pipeline remains SK-04)

## Last known good

Activation retains the last published revision pointer. Resolution falls back to neutral when no activation exists.
