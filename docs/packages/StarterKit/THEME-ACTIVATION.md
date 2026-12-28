# Site theme activation

> **Retired in 0.69.0.** The theme store (`IThemeManagementService`, revisions, site activations), the asset
> publisher, manifests, rollback/recovery and the theme activation API were removed: nothing in the package used
> them to render a page. Websites are designed with **Theme** nodes (Theme Designer), compiled to hashed
> `themes/*.css` files by `UmbfyThemeAssets`; a page without one uses the built-in theme its website picks under
> **Fallback Style** (`IBuiltInThemes`, compiled inline). The `umbfyStarterKitTheme*` tables are left in place
> (not read, not dropped). This page is kept as history.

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
