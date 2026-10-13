# SK-08.12 — Design editor audit and contracts

**Branch:** `feature/sk-08-12-design-property-editors`, cut from `feature/starter-kit` at `0d42b95` (0.33.0, schema `starter-kit-site-builder-v20`, component schema v4).
**Scope:** shared design property editors and component styling (typography, colours, backgrounds, buttons, cards, responsive layout, spacing/effects, section overlap).
**Rule:** extend what exists; never a second token, typography, colour or button system.

This file is the Stage 1 deliverable (SK-08.12.1). It records what the code does today (with paths), the gaps,
and the contracts every later stage implements. Paths are relative to
`src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/`.

## 1. Capability matrix

| Capability | Existing implementation | Reusable | Gap | Proposed change |
| --- | --- | --- | --- | --- |
| **Typography** | 14 roles `type.display-xl … type.button` (`DesignSystem/TypographyScale.cs`, built per recipe in `ThemeEngine/Designer/ThemeRecipeBuilder.cs:275`), each emitting `--umbfy-type-{role}-size/-weight/-line-height/-letter-spacing`. Typography Picker (`Client/src/property-editors/typography-picker.element.ts`) stores `TypographyStyleValue{mode,roleId,alignment,textTransform}`; used only on Text Section settings; mapped to `umbfy-type-{role}` (`SiteBuilder/Rendering/BlockAppearance.cs:316`). | Yes | Only 4 of 14 `umbfy-type-*` classes have CSS (and they set size only), so 10 roles do nothing. No HTML element choice: section headings are hard-coded `h2`, item titles `h3` (`Components/Marketing/MarketingMarkupRenderer.cs:561`, `:99`); only Hero has `headingLevel`. No weight/line-height/tracking/family/colour/responsive choice. | Extend `TypographyStyleValue` (element, weight, lineHeight, letterSpacing, family, colorTokenId, responsive). CSS for all 14 roles (size, weight, line height, tracking, transform). Editor-facing preset names mapped onto the existing roles (§3.1). New settings `headingStyle` / `textStyle` on components; element default = today's tag, so output is unchanged until an editor chooses. |
| **Theme colours** | Recipe colours `primary/secondary/accent/background/text/dark` (`ThemeEngine/Designer/ThemeRecipe.cs:115`) → derived `Palette` with contrast-enforced text (`ThemeRecipeBuilder.cs:204`). Colour Token Picker stores `TokenStyleValue`; `textToken` sets inline `color`. WCAG 2.x ratio in `ThemeContrastChecker` (6 fixed pairs). | Yes | No surface→foreground pairing: only a hard-coded `DarkSurfaceTokens` list adds `umbfy-on-dark` (`BlockAppearance.cs:165`). Brand-coloured or custom backgrounds don't get matching muted/link/border colours. No named custom colours. | **Colour schemes** (§3.2): every theme exposes built-in schemes (page, surface, soft, muted, brand, brand-secondary, accent, dark, light, success, warning, error) plus up to 8 custom schemes in the recipe (`palette.schemes`). Each scheme = background + foreground + muted + link + border + hover, derived with `ColorMath.EnsureContrast` and checked. Emitted as `.umbfy-scheme--{id}` classes that remap the existing text/border tokens: a generalisation of `umbfy-on-dark`, not a parallel system. |
| **Backgrounds** | Background Editor (`background-editor.element.ts`) stores `BackgroundStyleValue{kind: inherit/transparent/semantic/custom/media, colorTokenId, customColor, mediaKey, fit, focalPoint, overlayTokenId, overlayOpacity}`; mapped to inline `background-*` (`BlockAppearance.cs:176`). | Yes | No gradients, no scheme (so no automatic text colours except the dark-token list), focal point stored but not rendered, no position, no mobile image, no contrast hints. | Add kinds `scheme` and `gradient`, fields `schemeId`, `gradient{type,from,to,angle}`, `position`, `mobileMediaKey`; overlay picks a scheme (its colour) so text follows the overlay. Old kinds keep their exact output. |
| **Buttons** | `ButtonStylePreset` per theme (primary/secondary/outline/ghost/text) compiled to `.umbfy-btn--{variant}` (`AssetPipeline/Compilation/ThemeCssCompiler.cs:109`); recipe sets radius and case only. Button element `umbfyButton` (link, accessibleLabel, styleVariant, size, shape, iconKey, iconPosition, tracking). | Yes | Bug: `umbfy-site.css` `.umbfy-btn{border:1px solid transparent}` loads after the theme and wipes the preset border colour (outline buttons have no visible border). `.umbfy-btn--medium`, `--shape-rounded`, `--shape-default` have no CSS. No theme-defined custom styles, no destructive style, no full-width-on-phones. | Fix the cascade (border colour no longer reset). Add `destructive` built-in. Recipe `buttons.styles[]` (up to 6 custom styles: base solid/outline/ghost/link, scheme, shape, size, case, weight) compiled into the theme stylesheet. Picker lists the theme's styles. Button element gains `fullWidthMobile`. |
| **Cards** | Card Grid: variants standard/image-top/image-side/horizontal/featured/minimal for the whole grid; card item = title, description, eyebrow, badge, image, link (`StarterKitComponentSchemaInstaller.cs:400`). Component Design applies to the whole grid. | Partly | No per-card appearance, no icon or buttons on cards (the mapper already reads `buttons` and Card Grid `eyebrow`/`buttons`, but the schema never created them), `standard`/`image-top` have no CSS, no spans, columns only one number (auto-fit below 64rem). | Card item settings element `umbfyCardItemSettings` (card type, background, title/text style, Component Design, image ratio/position, spans). Card item content adds `iconKey`, `buttons`; Card Grid content adds `eyebrow`, `buttons`. Statistic, testimonial, profile and product cards stay in their dedicated components (§3.5). |
| **Responsive** | Responsive Editor stores `{base:{k:v}, responsive:{mobile/tablet/desktop:{k:v}}}`; renderer reads only `visibility` and `padding`. Columns: `--umbfy-cols` at ≥64rem, auto-fit below. Breakpoints: mobile ≤39.99rem, tablet 40–63.99rem, desktop ≥64rem. | Yes | No per-breakpoint columns, gap, alignment, order or button width. | Same editor and contract, new keys `columns`, `gap`, `align`, `order`, `buttons` (configured per data type). New data type **UMBFY - Grid Layout** (same UI, grid fields only) on grid components. Unset = today's auto-fit output. |
| **Spacing / border / effects** | Spacing Picker (padding presets + custom box), Component Design (`SiteBuilder/Design/ComponentDesign.cs`: preset, border, radius, shadow, margin, density, column gap, motion, hover) with reduced-motion handling. | Yes | No dashed border, no section overlap, no floating container. | Extend Component Design: `border: dashed`, `overlap: previous/next/float`, `overlapSize`, `overlapMobile`. No new editor. |

## 2. What stays untouched

- Aliases, keys, GUIDs and stored values of every existing property. New properties only; no value rewrites.
- `colorTokenId` backgrounds and the `umbfy-on-dark` list render byte-identically (schemes are opt-in via `schemeId`).
- Legacy adapters (`buttonsJson`, `itemsJson`, `backgroundToken`, plain-string variants) stay.
- Retired aliases stay listed in `ComponentSchemaAliases` / `RetiredSchema` (keys are never reused).

## 3. Contracts

All editor values keep `schemaVersion: "umbfy.starterkit.property-editor-value/1"` (new fields are optional, so v1
readers ignore them and v1 values read as before). JSON is camelCase, nulls omitted, validated server-side by
`PropertyEditorValueValidator` and on render; anything unknown is dropped, never emitted.

### 3.1 Typography (`TypographyStyleValue`, extended)

```json
{ "schemaVersion": "umbfy.starterkit.property-editor-value/1", "mode": "preset",
  "element": "h2", "roleId": "type.display-l", "weight": "semibold", "lineHeight": "tight",
  "letterSpacing": "normal", "family": "heading", "colorTokenId": "color.text.primary",
  "alignment": "center", "textTransform": "none",
  "responsive": { "tablet": "type.h1", "mobile": "type.h2" } }
```

| Field | Allowed | Rendered as |
| --- | --- | --- |
| `element` | `h1`–`h6`, `p`; `span`/`div` only where the data type config allows (`elements`) | the tag (default per component = today's tag) |
| `roleId` | the 14 theme roles | `umbfy-type-{role}` |
| `weight` | regular, medium, semibold, bold | `umbfy-fw-*` |
| `lineHeight` | tight, normal, relaxed | `umbfy-lh-*` |
| `letterSpacing` | tight, normal, wide | `umbfy-ls-*` |
| `family` | heading, body, mono | `umbfy-ff-*` |
| `colorTokenId` | `color.text.*`, `color.primary`, `color.accent` | inline `color: var(--umbfy-…)` |
| `alignment` | start, center, end, justify | `umbfy-text-*` |
| `textTransform` | none, uppercase, capitalize | `umbfy-tt-*` |
| `responsive.tablet/mobile` | a role id | `umbfy-md-type-*` / `umbfy-sm-type-*` |

Editor-facing presets (labels only; the stored value is the existing role id, so the Theme Designer's type scale drives them):

| Preset | Role |
| --- | --- |
| Display XL / Display L | `type.display-xl` / `type.display-l` |
| Display M | `type.h1` |
| Heading XL / L / M / S | `type.h2` / `type.h3` / `type.h4` / `type.h5` |
| Body L / M / S | `type.body-large` / `type.body` / `type.body-small` |
| Caption | `type.caption` |
| Eyebrow | `type.label` |

Semantics: the element never follows the size. The editor warns (does not block) on `h1` outside Hero; the server
rejects any element outside the allow-list. Text is always HTML-encoded by the renderers.

### 3.2 Colour schemes (theme)

Recipe (optional, schema stays 2: missing = today's theme):

```json
"palette": { "schemes": [ { "id": "forest", "name": "Forest", "background": "#14532D", "foreground": null } ] }
```

Built-in schemes (derived from the palette for every theme, including the non-designed ones):

| Id | Background | Foreground |
| --- | --- | --- |
| `page` | surface.page | text.primary |
| `surface` | surface.primary | text.primary |
| `soft` | surface.secondary | text.primary |
| `muted` | surface.muted | text.primary |
| `brand` | primary | button primary fg |
| `brand-secondary` | secondary | best on secondary |
| `accent` | accent | accent fg |
| `dark` | surface.inverse | text.inverse |
| `light` | #FFFFFF | text.primary (light palette) |
| `success` / `warning` / `error` | status colour | best on it |

Each resolved scheme: `background`, `foreground` (≥ 4.5:1, raised if needed), `muted` (≥ 4.5:1), `link` (≥ 4.5:1),
`border` (decorative; warning below 3:1 only when used as the only boundary), `hover` (background shade).
CSS, per theme scope: `.umbfy-scheme--{id}{background-color; color; --umbfy-color-text-primary/secondary/muted/link/link-hover; --umbfy-color-border-default; --umbfy-scheme-hover}` and root variables `--umbfy-scheme-{id}-bg/-fg` (used by gradients and buttons). Dark schemes also get the `umbfy-on-dark` behaviour (accents follow the text).
Contrast results are returned by the palette API and shown in the pickers; custom schemes whose foreground cannot reach 4.5:1 are reported as errors and the Theme Designer refuses to publish them.

### 3.3 Background (`BackgroundStyleValue`, extended)

New kinds `scheme` and `gradient`; new fields:

```json
{ "kind": "scheme", "schemeId": "brand" }
{ "kind": "gradient", "gradient": { "type": "linear", "from": "brand", "to": "dark", "angle": 135 }, "schemeId": "dark" }
{ "kind": "media", "mediaKey": "…", "position": "center", "mobileMediaKey": "…", "schemeId": "dark", "overlayOpacity": 0.6 }
```

- `scheme` → classes `umbfy-scheme umbfy-scheme--{id} umbfy-has-bg`.
- `gradient` → inline `background-image: linear-gradient({angle}deg, var(--umbfy-scheme-{from}-bg), var(--umbfy-scheme-{to}-bg))` (radial: `radial-gradient(circle at center, …)`), text from `schemeId` (default `from`).
- `media` + `schemeId` → overlay colour = scheme background, text = scheme foreground. A single colour sample cannot prove contrast on a photo: the editor shows a warning below 0.6 overlay opacity and asks for a visual check.
- An explicit Text Colour (`textToken`) still wins (inline style) and is checked against the scheme.

### 3.4 Buttons

Theme recipe: `buttons.styles[]` — `{ id, name, base: solid|outline|ghost|link, scheme, shape?: square|rounded|pill, size?: compact|normal|roomy, case?: normal|uppercase, weight?: regular|semibold|bold }`, up to 6.
Compiled per theme into `.umbfy-btn--{id}` (states: hover = scheme hover, focus-visible = theme focus ring, active, disabled via `[aria-disabled]`).
Button element value: `styleVariant` accepts built-ins (primary, secondary, outline, ghost, text, destructive) or a theme style id (`^[a-z][a-z0-9-]{0,31}$`). A custom id renders `umbfy-btn--primary umbfy-btn--{id}`, so a theme without that style still shows a primary button. New `fullWidthMobile` (true/false).

### 3.5 Cards

Card item content: `title, description, eyebrow, badge, image, link` + new `iconKey`, `buttons`.
Card item settings (`umbfyCardItemSettings`, new):

| Alias | Editor | Values |
| --- | --- | --- |
| `cardType` | dropdown | standard, icon, image, background-image, featured, horizontal, minimal |
| `background` | Background | scheme / gradient / image + overlay (per card) |
| `titleStyle`, `textStyle` | Typography | element h2–h6/p for titles (default h3), p for text |
| `componentDesign` | Component Design | border, radius, shadow, density, hover (motion off for items) |
| `imageRatio` | dropdown | auto, 1:1, 4:3, 3:2, 16:9, 3:4 |
| `imagePosition` | dropdown | top, start, end, background |
| `columnSpan` / `rowSpan` | dropdown | 1–3 / 1–2, clamped to the grid's columns on render; reset to 1 below 64rem |

Card types vs dedicated components: statistic → Statistics, testimonial → Testimonials, profile → Card (image + eyebrow role) or Testimonials, product/price → Pricing. They keep their content models; the card type list covers visual variants only.

### 3.6 Responsive grid (Grid Layout data type)

Responsive Editor value with keys: `base.columns`, `base.gap`, `base.align`; `responsive.tablet/mobile.{columns,gap,align}`; inheritance mobile ← tablet ← desktop.
Rendered: `--umbfy-cols`, `--umbfy-cols-md`, `--umbfy-cols-sm` + class `umbfy-grid--fixed` (explicit columns at every breakpoint). Unset → today's behaviour (auto-fit below desktop).

### 3.7 Component Design additions (overlap, dashed borders)

`border: dashed`; `overlap: previous | next | float`; `overlapSize: small | medium | large` (2/4/6rem, theme space steps 8/16/24 scaled by density); `overlapMobile: off` (default keeps it).
- previous: `margin-top: -size; position: relative; z-index: 2`; the previous block is padded by the same amount with a transparent border so its background extends under the overlap (`:has()`; without `:has()` the overlap simply covers part of the previous section's padding).
- next: mirror image on the following sibling.
- float: inner container becomes an elevated panel (theme surface, radius, shadow), section background behind it.
DOM order is unchanged, so reading and focus order are unchanged; no horizontal movement, so no horizontal overflow.

### 3.8 Settings layout (unified editor)

Settings tabs on every component: **Design** (style, background, text colour, heading/text style, Design & Motion), **Layout** (width & alignment, spacing, gap, grid layout), **Responsive** (visibility), **Advanced** (anchor id, CSS class, hide block). Content stays on the content element. Moving a property between tabs changes presentation only.
`cssClass` (Advanced): up to 3 class names `^[a-z][a-z0-9-]{1,40}$`, never starting with `umbfy-`.

## 4. Theme resolution order (actual)

1. Theme preview token (`?umbfyThemePreview=`, backoffice preview only).
2. The page's **Theme** (Layout tab), else the nearest ancestor page's.
3. The website's **Theme** (Site Settings › Design › `siteTheme`).
4. The website's Fallback Style (`theme`, a built-in preset).
5. The installation's active theme.

Within a theme, for any styled element:
design-system defaults → theme recipe (palette, schemes, type scale, button styles) → component settings (scheme, typography, Component Design) → item (card) settings → responsive classes → explicit inline overrides (Text Colour). Deterministic: classes in a fixed order, inline style only for values that cannot be classes.

## 5. Migration plan

- Schema `starter-kit-site-builder-v21`. Additive only:
  - new data types: Grid Layout, Heading Style, Text Style (Typography UI with config), Card Type, Image Ratio, Image Position, Card Span, Row Span;
  - new element type `umbfyCardItemSettings`, set as the Card Items block's settings element;
  - new properties on settings elements (headingStyle, textStyle, gridLayout, cssClass), on `umbfyCardItem` (iconKey, buttons), `umbfyCardGrid` (eyebrow, buttons), `umbfyButton` (fullWidthMobile);
  - tab presentation: properties moved to Design / Layout / Responsive / Advanced (presentation only).
- No content rewrites. Published and draft values are untouched; new properties are empty → today's output.
- Idempotent: every step is "ensure"; a retry after a failure redoes only what is missing.
- Theme recipes without `palette`/`buttons` compile to the same token CSS plus the built-in scheme and button rules (new selectors only; existing selectors unchanged except the button border fix).

## 6. Test strategy

- Unit: typography contract + class mapping, scheme derivation and contrast (built-ins pass 4.5:1 on all 7 presets × light/dark), background kinds incl. gradient/scheme/media overlay, button style compile + fallback class, card mapping + span clamping, grid layout inheritance, Component Design overlap classes, serializer determinism, validator rejections (unsafe elements, colours, class names), schema install idempotency.
- Host: upgrade 0.33 → 0.34 crawl must stay identical (243 pages) except the documented button border fix; DB checks for new types and settings; fresh install + all kits; clone.
- Browser (Playwright, real host): Theme Designer palette + button styles; a Section + Card Grid with three cards on different backgrounds incl. image + overlay; theme change propagates; override + reset; desktop/tablet/mobile; publish; restart persistence; screenshots under `artifacts/starter-kit/sk-08-12/`.
- Accessibility: axe WCAG 2.2 AA on the demo page and kit homes; keyboard focus on buttons/cards; reduced motion; 200 % zoom no horizontal scroll.
- Umbraco 17 + 18: `Validate-StarterKit-CleanInstall -UmbracoMajor Both` from the packed nupkg; compat guard test.
