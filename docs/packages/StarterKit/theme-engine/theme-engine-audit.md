# Theme Engine Audit (THEME-R01)

**Date:** 2026-10-17  
**Base:** `feature/starter-kit` @ `f721fad` (Starter Kit **0.58.0**, schema `starter-kit-component-schema-v16`, CSS compiler **"2"**)  
**Scope:** Existing Theme Engine + Theme Designer — inventory for the Theme Engine Refinement programme (THEME-00 … THEME-14).  
**Out of scope:** Component Playground (do not build), full-page Visual Editor (do not resume), package publish / auto-merge.

Related docs (existing): [THEME-ENGINE.md](../THEME-ENGINE.md), [THEME-DESIGNER.md](../THEME-DESIGNER.md), [CSS-ASSET-PIPELINE.md](../CSS-ASSET-PIPELINE.md), [THEME-MIGRATION.md](../THEME-MIGRATION.md), [BUTTON-STYLE-PRESETS.md](../BUTTON-STYLE-PRESETS.md), [THEME-COLOR-PALETTE.md](../THEME-COLOR-PALETTE.md).

Target IA: [theme-designer-architecture.md](./theme-designer-architecture.md).

---

## Status legend

| Status | Meaning |
| --- | --- |
| **Implemented** | Meets current product needs; reuse as-is |
| **Working — refine** | Functional; needs UX/IA/API alignment with THEME-* goals |
| **Partial** | Exists in a limited form; expand or reshape |
| **Missing** | Required by THEME-* goals; not present |
| **Defective** | Incorrect, stale, or conflicting behaviour / docs |
| **Blocked** | Depends on another milestone or external decision |

---

## 1. Executive summary

The Starter Kit already has a **strong foundation**:

- Recipe-driven **Theme Designer** (Lit, left-nav IA from SK-NEXT-02 / 0.55.0) with live page iframe preview.
- Versioned **design tokens**, colour schemes, typography roles, spacing, shape, motion.
- **Capped** custom text styles and button styles in the recipe (slug IDs).
- **Button Style Picker** and **Typography Picker** property editors with theme palette consumption.
- Dual CSS story: **static** `umbfy-site.css` + **generated** theme CSS (content-hashed / content-addressed).
- Site-level **Header / Footer designers** (layout + semantic backgrounds), separate from Theme Designer.

Gaps vs the refinement programme are mainly:

1. **IA** — target 10 sections (General → Advanced) vs today’s 11 groups; Header/Footer/Section styles not first-class in Theme Designer.
2. **Style registries** — not unlimited; not sequential `umbfy-cN` / `umbfy-btn-N` IDs; dual button models (recipe catalog vs `ButtonStylePreset`).
3. **Visual pickers** — no dedicated Content Style Picker; Typography + Heading cover content partially.
4. **Header/Footer palettes** — site chrome enums, not theme-level reusable colour palettes with sticky/dropdown states.
5. **Section styles** — per-block Component Design only; no theme-level section registry.
6. **CSS architecture** — layout vs theme mostly separated, but duplicated button/component rules and dual generation pipelines remain.
7. **Docs** — some THEME-DESIGNER / BACKOFFICE-EDITOR-UX text still describes Essentials vs Advanced incorrectly.

**Reuse first.** Do not replace the recipe builder, token validator, asset publisher, or existing pickers unless a THEME milestone proves they cannot extend.

---

## 2. Feature inventory by THEME phase

### THEME-01 — Theme Designer structure

| Capability | Status | Evidence / notes |
| --- | --- | --- |
| Left-nav Theme Designer shell | **Implemented** | `Client/src/property-editors/theme-designer.element.ts` — `SECTION_GROUPS`, Essentials / All settings, search, locks |
| Live preview iframe | **Implemented** | `StarterKitThemeDesignerController` preview API + `ThemePreviewStore` |
| Target 10-section IA (General…Advanced) | **Partial** | Current: Get started + 10 groups (colours split, layout/spacing/breakpoints split; no Header/Footer groups) |
| In-designer Publish / Activate | **Missing** (by design today) | Publish = Umbraco workspace; Activate = Site Settings `siteTheme` |
| Stale “Simple/Advanced” docs | **Defective** | `BACKOFFICE-EDITOR-UX.md`, parts of `THEME-DESIGNER.md` § libraries |

### THEME-02 — Global colours

| Capability | Status | Evidence / notes |
| --- | --- | --- |
| Brand colours (primary, secondary, accent, text, heading, dark…) | **Implemented** | `ThemeRecipe.RecipeColors` → `ThemeRecipeBuilder` → `ColorPalette` / `DesignTokenIds` |
| Semantic status colours | **Implemented** | `color.status.*` tokens; derived in builder |
| Colour schemes (built-in + custom) | **Implemented** | `ColorSchemes`, max **8** custom (`MaxCustom`) |
| HEX / swatch / reset / WCAG contrast UI | **Working — refine** | Brand panel + contrast list; Fix-before-publish gate in `ThemeNotificationHandler` |
| Simplified “Main / Semantic / Custom tokens” grouping | **Partial** | Split across Brand colours, Colour schemes, Page & surfaces |
| Unlimited named custom palette colours (beyond schemes) | **Partial** | Custom schemes + token overrides in Advanced; not a free-form named palette registry |

### THEME-03 — Typography

| Capability | Status | Evidence / notes |
| --- | --- | --- |
| Body / heading font families | **Implemented** | `RecipeFonts`, `ThemeFontCatalog` (system / Google / custom) |
| Type scale & roles (H1–H6, display, body) | **Implemented** | `TypographyScale`, `umbfy-type-*` in `umbfy-site.css` |
| Independent H1–H6 size/weight/line-height/letter-spacing | **Partial** | Global scale + role tokens; not full per-heading override UI in Theme Designer |
| Responsive typography overrides | **Partial** | Recipe type fields + typography picker responsive roles; not full H1–H6 device matrix in TD |
| Accent font (optional third family) | **Missing** | Body + heading (+ mono token) only |

### THEME-04 — Content Style registry

| Capability | Status | Evidence / notes |
| --- | --- | --- |
| Named text styles in Theme Designer | **Partial** | `TextStyleCatalog`, max **8**, slug ids → `text-style.{id}` / `umbfy-type-preset--{id}` |
| Default Content style (mandatory, non-deletable) | **Missing** | No `umbfy-content-default` / default designation |
| Sequential IDs `umbfy-c1`, `umbfy-c2`, … | **Missing** | Slug-from-name only (`ColorSchemes.IsValidId`) |
| Monotonic counter / no ID reuse | **Missing** | — |
| Background / gradient / heading colours / links / lists per style | **Partial** | Text styles today: scheme/gradient badge overlays — not full content surface registry |
| Duplicate / reorder / usage-validated delete | **Partial** | Add/remove in TD; no usage scan before delete |

### THEME-05 — Button Style registry

| Capability | Status | Evidence / notes |
| --- | --- | --- |
| Built-in + custom button styles | **Working — refine** | `ButtonStyleCatalog` (6 built-in + max **6** custom); CSS via `ExtraCss` |
| Sequential IDs `umbfy-btn-1`, … | **Missing** | Slug ids |
| Default button non-deletable | **Partial** | Built-ins protected; no explicit “default designation” for customs |
| Full state matrix (hover/focus/active/disabled) + size/spacing | **Partial** | Recipe button fields cover common states; not full THEME-05 matrix |
| Dual model: recipe catalog vs `ButtonStylePreset` | **Defective** (architecture debt) | `ThemeConfiguration.ButtonPresets` + compiler path vs recipe `buttons.styles[]` |

### THEME-06 — Visual style pickers

| Capability | Status | Evidence / notes |
| --- | --- | --- |
| Button Style Picker | **Implemented** | `button-style-picker.element.ts` + design palette API |
| Typography / Heading pickers | **Implemented** | Content look today; not named “Content Style Picker” |
| Content Style Picker (`UMBFY.ContentStylePicker`) | **Missing** | — |
| Shared visual card framework | **Partial** | Chip/card patterns in pickers; no shared Content/Button card framework |
| Store stable style ID (not CSS) | **Implemented** | Property editor JSON values with `schemaVersion` |
| Per-button style on CTA / Multi URL | **Partial** | Button Group items carry `styleVariant`; verify Multi URL integration in R05 |

### THEME-07 — Header colour palette

| Capability | Status | Evidence / notes |
| --- | --- | --- |
| Header layout / variants | **Implemented** | `header-designer.element.ts`, `HeaderDesign` |
| Semantic header backgrounds | **Partial** | Enums: solid / translucent / transparent / brand / dark — not full palette |
| Nav / dropdown / mega / sticky colour sets | **Partial** | Some tokens (`headerShadow`, menu colours in shape panel); not a Header Styles section in TD |
| Theme-level Header Appearance registry | **Missing** | Chrome remains site/header node designers |

### THEME-08 — Footer colour palette

| Capability | Status | Evidence / notes |
| --- | --- | --- |
| Footer layout / design | **Implemented** | `footer-designer.element.ts`, `FooterDesign` |
| Theme `colors.dark` as footer hint | **Partial** | Page & surfaces panel |
| Newsletter / bottom bar / social colour sets | **Partial** | Site footer design enums + row tokens; not TD Footer Styles section |
| Theme-level Footer Appearance registry | **Missing** | — |

### THEME-09 — Section styles

| Capability | Status | Evidence / notes |
| --- | --- | --- |
| Per-block Component Design | **Implemented** | `ComponentDesign`, Component Designer PE |
| Fixed theme component presets | **Partial** | `ThemeConfiguration` `umbfy.preset.section.*` defaults — not editor-managed |
| Section Style registry (`umbfy-s1`, …) + picker | **Missing** | Documented as SK-NEXT-05 gap in sk-next audits |
| Background / motion integration | **Working — refine** | Background Editor + Component Design motion; share, don’t duplicate |

### THEME-10 — Layout CSS vs theme CSS

| Capability | Status | Evidence / notes |
| --- | --- | --- |
| Static site CSS (`umbfy-site.css`) | **Implemented** | Layout, components, token fallbacks |
| Generated theme CSS (hashed / addressed) | **Implemented** | `ThemeCssCompiler`, `UmbfyThemeAssets`, asset publisher |
| Minify, hash, immmutable URLs, invalidation | **Implemented** | Asset pipeline tests |
| Dual pipelines (registry publish vs Theme node) | **Working — refine** | Document and eventually unify entry points |
| `assets/css/core/*.css` split as specified | **Partial** | Single `umbfy-site.css` (+ icons); not multi-file core tree |
| `assets/themes/{theme-id}/theme.{hash}.min.css` layout | **Partial** | Naming/path differ; behaviour equivalent |
| Cascade layers / no brand colours in layout CSS | **Working — refine** | Mostly token-driven; some duplicated `.umbfy-btn` rules |
| Multi-site scope attribute | **Implemented** | `data-umbfy-theme` |
| Published CSS resolve always `ThemeSiteScope.Default` | **Partial** | `UmbfySiteContext` — may ignore per-root activation pointers |
| SRI on `<link>` | **Partial** | Integrity computed; not emitted on head link |
| Docs say compiler version 1 | **Defective** | Code/tests use `"2"` |

### THEME-11 — Visual editing UX

| Capability | Status | Evidence / notes |
| --- | --- | --- |
| Swatches, contrast, presets, device preview | **Implemented** | Theme Designer panels + iframe |
| Content / Button / Header / Footer / Section preview cards | **Partial** | Buttons & text styles have inline previews; Header/Footer/Section cards missing in TD |
| Progressive disclosure (Essentials / All settings) | **Implemented** | — |

### THEME-12 — Data integrity & migration

| Capability | Status | Evidence / notes |
| --- | --- | --- |
| Recipe schema 1 → 2 normalize | **Implemented** | `ThemeRecipe.Normalize()` |
| Token / theme package schemas | **Implemented** | `StarterKitSchemaVersions` |
| Map legacy button appearances → new presets | **Partial** | Built-ins map; customs need THEME-R04 migration plan |
| Usage detection before preset delete | **Missing** | — |
| Transactional style ID counter | **Missing** | — |

### THEME-13 / THEME-14 — Validation & workflow

| Capability | Status | Evidence / notes |
| --- | --- | --- |
| Unit / Vitest coverage for designer & tokens | **Implemented** | `ThemeDesigner*Tests`, `DesignTokenFoundationTests`, client element tests |
| CleanHost Umbraco 17/18 visual validation of new IA | **Missing** | Deferred to THEME-R09 |
| Focused PRs to `feature/starter-kit` | **Working — refine** | This programme’s delivery model |

---

## 3. Duplicate / conflicting configuration

| Conflict | Recommendation |
| --- | --- |
| Recipe `buttons.styles[]` vs `ThemeConfiguration.ButtonPresets` | Unify on one registry in R04; keep compiler emission from a single source |
| Text styles vs Typography Picker roles vs Heading Editor | R03 Content Styles become the named surface; Typography PE becomes Content Style Picker or thin alias |
| Theme Designer Page & surfaces dark colour vs Footer Design bg enums | R06: Footer palette in TD; site Footer Design references theme tokens |
| Header Design bg enums vs theme brand/dark | R07: Header palette in TD; Header Design keeps layout-only |
| Compiler `.umbfy-btn` block vs `umbfy-site.css` `.umbfy-btn` | R08: structure in site CSS; colours/variants only in generated CSS |
| Two preview surfaces (Theme Designer iframe vs Playground) | Keep Theme Designer; **do not** build Playground for this programme |

---

## 4. Component consumption map (today)

| Consumer | Storage | Resolution |
| --- | --- | --- |
| Block buttons | `styleVariant` → `ButtonStyleValue` | Built-in `umbfy-btn--{id}` or custom `umbfy-btn--{slug}` (+ ExtraCss) |
| Heading / intro look | `headingStyle` / `textStyle` → `TypographyStyleValue` | `UmbfyTextStyle` → `umbfy-type-*` / presets |
| Section surface | `componentDesign`, `background`, `textToken` | Classes + inline vars |
| Header / Footer chrome | `headerDesign` / `footerDesign` JSON | Site CSS utility modifiers |

Inheritance today: **theme tokens → component settings → inline overrides**. Target: Theme Default → Content/Button/Section style ID → optional component override (THEME-06).

---

## 5. Multi-site & assets

| Topic | Status |
| --- | --- |
| Theme nodes under each site’s Designs folder | **Implemented** |
| `siteTheme` / `pageTheme` pickers | **Implemented** |
| Scoped CSS via `data-umbfy-theme` | **Implemented** |
| Per-root published asset pointer on render | **Partial** — verify/fix in R08 |
| Shared blob storage provider | **Partial** — local provider only |

---

## 6. Recommended reuse vs build

| Reuse | Extend | Replace / retire later |
| --- | --- | --- |
| `ThemeRecipe` + `ThemeRecipeBuilder` | Schema fields for Content/Button/Section registries + Header/Footer palettes | Dual `ButtonStylePreset` path after migration |
| `ThemeCssCompiler` + asset publisher | Emit registry CSS; deepen layout/theme split | Ad-hoc ExtraCss-only customs once registries own CSS |
| Button Style Picker | Shared card framework; Content Style Picker sibling | — |
| Typography / Heading editors | Content Style selection mode | Overlapping Colour Token on Hero already retired path of cleanup |
| Header/Footer designers | Layout-only; appearance from theme | Semantic colour enums once palettes ship |
| `umbfy-site.css` | Split into `core/` files when R08 lands | Brand-hardcoded rules if any remain |

---

## 7. Milestone mapping (THEME-R01 → R09)

| Milestone | Primary gap closed |
| --- | --- |
| **R01** (this doc) | Inventory + target architecture |
| **R02** | Global colour IA + H1–H6 typography clarity |
| **R03** | Content Style registry (`umbfy-content-default`, `umbfy-cN`) |
| **R04** | Button Style registry (`umbfy-button-default`, `umbfy-btn-N`) |
| **R05** | Content Style Picker + shared picker framework |
| **R06** | Header & Footer palettes in Theme Designer |
| **R07** | Section Style registry + Background/motion share |
| **R08** | Core layout CSS tree + generated theme path cleanup |
| **R09** | Umbraco 17/18 validation evidence |

---

## 8. Risks

1. **Breaking editor content** if style IDs change — migrate slug customs to sequential IDs with alias map.
2. **CSS size** if unlimited styles grow without pruning — enforce practical payload/CSS size limits (THEME-04).
3. **Dual theme pipelines** confusing operators — document then consolidate.
4. **Scope creep into Visual Editor / Playground** — explicitly out of programme.

---

## 9. Immediate next steps

1. Land [theme-designer-architecture.md](./theme-designer-architecture.md) as the IA contract.
2. Start **THEME-R02**: regroup Theme Designer nav toward target sections; refine global colour + typography panels without removing working controls.
3. Design Content/Button registry schema (counters, default protection) before UI polish — feeds R03/R04.
