# Asset manifest

> **Retired in 0.69.0.** The theme store (`IThemeManagementService`, revisions, site activations), the asset
> publisher, manifests, rollback/recovery and the theme activation API were removed: nothing in the package used
> them to render a page. Websites are designed with **Theme** nodes (Theme Designer), compiled to hashed
> `themes/*.css` files by `UmbfyThemeAssets`; a page without one uses the built-in theme its website picks under
> **Fallback Style** (`IBuiltInThemes`, compiled inline). The `umbfyStarterKitTheme*` tables are left in place
> (not read, not dropped). This page is kept as history.

Schema: `umbfy.starterkit.theme-asset-manifest/1` (`schemaVersion: 1`).

## Sample

```json
{
  "schemaVersion": 1,
  "siteScopeId": "site:default",
  "themeId": "umbfy.theme.neutral",
  "revisionId": "11111111-1111-1111-1111-111111111111",
  "compilerVersion": "1",
  "contentHash": "ab12…",
  "relativePath": "themes/umbfy-theme.ab12cd34ef567890.css",
  "byteLength": 12345,
  "contentType": "text/css",
  "createdUtc": "2026-10-09T00:00:00Z",
  "integrity": "sha256-…",
  "publicationState": "active",
  "assets": [
    { "type": "theme-css", "path": "themes/umbfy-theme.ab12cd34ef567890.css", "contentType": "text/css" }
  ],
  "diagnostics": ["tokens-generated", "button-presets:5"]
}
```

Public manifests never contain credentials. Active pointers are queryable without recompilation.
