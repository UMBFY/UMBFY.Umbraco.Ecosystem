# Theme CSS Generation

**Status:** Complete for THEME-R08 (as implemented)  
**Source:** `umbfy-site.css` header comments, `ThemeRecipeBuilder.ExtraCss`, `ThemeCssCompiler`, `ThemeAssetPublisher`, `UmbfyThemeAssets`, `AssetPathValidation`  
**See also:** [CSS-ASSET-PIPELINE.md](../CSS-ASSET-PIPELINE.md), [THEME-COMPILATION.md](../THEME-COMPILATION.md)

## Two layers (actual layout)

There is **no** multi-file `assets/css/core/` tree yet. The split is:

| Layer | Artifact | Role |
| --- | --- | --- |
| **Core / layout chrome** | Static `umbfy-site.css` (`App_Plugins/UMBFY.StarterKit/umbfy-site.css` and Client `public/` copy) | Theme-agnostic structure: base, containers, header/footer/components. Colours/fonts/space/radius/shadow via `var(--umbfy-*, fallback)`. |
| **Theme** | Content-hashed CSS under asset storage `themes/` | Design tokens + presets + **ExtraCss** (registries, chrome palettes, custom schemes, `@font-face`, overrides). |

File header (verbatim intent):

> Theme-agnostic: every colour, font, space, radius and shadow is a `var(--umbfy-*)` design token (emitted by the active theme) with a neutral fallback… Mobile-first. Breakpoints: tablet ≥ 40rem, desktop ≥ 64rem.

Sites override by loading CSS after this file or replacing Razor views — see `SITE-BUILDER.md`.

## Theme asset paths

`AssetPathValidation`:

| Helper | Relative path pattern |
| --- | --- |
| `ThemeCssRelativePath(fileName)` | `themes/{fileName}` |
| `PreviewCssRelativePath` | `previews/{previewId}/{fileName}` |
| `FontRelativePath` | `fonts/{fileName}` |
| Active pointer | `active/{siteScopeId}.json` |
| Manifests | `manifests/{themeId}/{revisionId}.json` |

Public URL (local): `/assets/umbfy/` + relative path. Optional CDN: `AssetPublicBaseUrl` + `assets/umbfy/…` (`AssetPipelineOptionsAccessor`).

File names come from content hash (`CssContentHasher.ToFileName` → typically `umbfy-theme.{hash}.css`).

Unsafe paths (`..`, wrong prefix, disallowed extensions) are rejected.

## Compile pipelines

### A. Theme Engine asset publisher (`ThemeAssetPublisher` + `ThemeCssCompiler`)

1. Resolve `EffectiveTheme` (tokens, button presets, component presets).
2. `ThemeCssCompiler.Compile` → token CSS (scoped) + optional built-in colour schemes + button preset rules + component contracts.
3. Minify (publish) or not (preview); SHA-256; write immutable `themes/{hash}.css`.
4. Persist revision manifest; activate site pointer.

Compiler version constant: `"2"`. This path does **not** itself append `ThemeRecipeBuilder` ExtraCss.

### B. Site Builder theme assets (`UmbfyThemeAssets`)

Used when compiling a Theme **recipe** for the site:

```text
ThemeRecipeBuilder.Build(recipe, themeId, …)
  → EffectiveTheme + ExtraCss
Compile = ThemeCssCompiler.Compile(Effective).MinifiedCss + "\n" + ExtraCss
→ hash → themes/{fileName} via ThemeCssRelativePath
```

Preview helper: `CompilePreviewCss` uses the same concatenation.

## ExtraCss emission (`ThemeRecipeBuilder.ExtraCss`)

Append order:

1. Custom `@font-face` rules (uploaded font files).
2. Custom colour-scheme declarations + `.umbfy-scheme--{id}` class rules (scoped `[data-umbfy-theme="{themeId}"]`).
3. `ButtonStyleCatalog.Css` → `.umbfy-btn.umbfy-btn--{id}`, `.umbfy-button--{id}`.
4. `TextStyleCatalog.Css` → `.umbfy-type-preset--{id}`, `.umbfy-content--{id}`.
5. `SectionStyleCatalog.Css` → `.umbfy-section--{id}`.
6. `ChromeAppearanceCss.Css` → `[data-umbfy-theme]{ --umbfy-header-*; --umbfy-footer-*; }`.
7. Advanced `overrides` as CSS custom properties on `[data-umbfy-theme="{themeId}"]`.

## Cascade / load order (site)

Typical front-end:

1. Theme stylesheet (`/assets/umbfy/themes/…`) — tokens + ExtraCss.
2. `umbfy-site.css` — layout chrome consuming those tokens.

Component Playground / library previews must keep token `<style>` (or theme CSS) **before** `umbfy-site.css` so site padding/layout wins over compiler component contracts (see package tests / CHANGELOG 0.56.0).

## What R08 does **not** do yet

- Split `umbfy-site.css` into `core/reset.css`, `layout.css`, …
- Per-theme folder `assets/themes/{themeId}/theme.{hash}.min.css` (flat content-addressed `themes/` is used instead).
- Folding ExtraCss into `ThemeCssCompiler` so publisher and site-builder paths are identical.
