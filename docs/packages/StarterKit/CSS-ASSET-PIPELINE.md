# CSS asset pipeline (SK-04)

> **Retired in 0.69.0.** The theme store (`IThemeManagementService`, revisions, site activations), the asset
> publisher, manifests, rollback/recovery and the theme activation API were removed: nothing in the package used
> them to render a page. Websites are designed with **Theme** nodes (Theme Designer), compiled to hashed
> `themes/*.css` files by `UmbfyThemeAssets`; a page without one uses the built-in theme its website picks under
> **Fallback Style** (`IBuiltInThemes`, compiled inline). The `umbfyStarterKitTheme*` tables are left in place
> (not read, not dropped). This page is kept as history.

Production lifecycle for generated theme CSS: compile → optimize → content-hash → immutable store → versioned manifest → atomic activate → HTTP/CDN delivery → distributed invalidation → rollback/recovery.

## Boundaries

| Concern | Owner |
| --- | --- |
| Token CSS generation | `ICssGenerator` / `CssVariableGenerator` (SK-01) |
| Theme CSS compilation | `IThemeCssCompiler` / `ThemeCssCompiler` |
| Optimization | `ICssOptimizer` / `CssOptimizer` |
| Storage | `IAssetStorageProvider` / `LocalFileAssetStorageProvider` (+ `ISharedAssetStorageProvider`) |
| Manifests | `IThemeAssetManifestStore` / `ThemeAssetManifestService` |
| Publishing | `IThemeAssetPublisher` / `AssetPublicationCoordinator` |
| Resolution | `IThemeAssetResolver` |
| Preview | `IThemePreviewCssService` |
| Invalidation | `IAssetInvalidationCoordinator` + `ThemeAssetCacheRefresher` |
| Theme lifecycle | `ThemeManagementService` (authoritative publish/activate/rollback) |

Do not create a parallel publication workflow. Theme Engine remains the source of truth for revision state; the asset pipeline stages immutable CSS and switches an active pointer.

## Sequence

```text
Publish / Activate / Rollback (Theme Engine)
        ↓
Resolve EffectiveTheme
        ↓
Compile + minify + SHA-256
        ↓
Write immutable umbfy-theme.{hash}.css (idempotent)
        ↓
Persist revision manifest
        ↓
(After DB commit) Activate site pointer
        ↓
Local + distributed cache invalidation
```

## Configuration

```json
{
  "UMBFY": {
    "StarterKit": {
      "AssetStorageRoot": "/var/umbfy/starterkit-assets",
      "AssetPublicBaseUrl": "https://cdn.example.com/"
    }
  }
}
```

Local development may omit both; assets land under a temp root and are served from `/assets/umbfy/…`.

## Related docs

- [THEME-COMPILATION.md](./THEME-COMPILATION.md)
- [ASSET-MANIFEST.md](./ASSET-MANIFEST.md)
- [ASSET-STORAGE.md](./ASSET-STORAGE.md)
- [ASSET-PUBLISHING.md](./ASSET-PUBLISHING.md)
- [CDN-AND-CACHING.md](./CDN-AND-CACHING.md)
- [LOAD-BALANCING.md](./LOAD-BALANCING.md)
- [CSS-ROLLBACK.md](./CSS-ROLLBACK.md)
- [PREVIEW-STYLES.md](./PREVIEW-STYLES.md)
- [ASSET-DIAGNOSTICS.md](./ASSET-DIAGNOSTICS.md)
