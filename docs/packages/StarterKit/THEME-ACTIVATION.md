# Site theme activation

## Site scope

`ThemeSiteScope` uses stable identifiers:

- `site:default` — installation fallback
- `site:root:{guid:N}` — content root key

Never bind activation to ephemeral URLs.

## Behavior

1. Resolve activation for scope
2. If none → fall back to `umbfy.theme.neutral`
3. Reject unknown / unpublished themes on activate
4. One site’s activation does not mutate another

Activation always points at the theme’s **current published** revision id at activation time; publish/rollback then invalidates caches so effective resolution stays consistent.
