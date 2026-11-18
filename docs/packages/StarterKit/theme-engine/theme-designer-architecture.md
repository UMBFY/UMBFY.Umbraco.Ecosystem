# Theme Designer Architecture (THEME-R01)

**Status:** Target architecture for Theme Engine Refinement  
**Companion:** [theme-engine-audit.md](./theme-engine-audit.md)  
**Base package:** Starter Kit 0.58.0 on `feature/starter-kit`

This document defines the **target** Theme Designer information architecture and how it maps onto the **existing** implementation. **THEME-R02** remaps left-nav groups to the numbered sections below (panels reused; Header/Footer groups deferred to R06).

---

## 1. Goals

1. One Theme Designer owns **visual identity** (colours, type, reusable styles, chrome palettes, section styles, layout tokens, advanced CSS ops).
2. **Header / Footer layout** stay in existing Header/Footer designers — Theme Designer owns **appearance palettes** only.
3. **Unlimited** Content / Button / Section styles with **stable sequential IDs**.
4. Components pick styles by **ID**, never by stored CSS.
5. **Layout CSS** is theme-agnostic; **generated theme CSS** is scoped, hashed, and cacheable.
6. Backward compatible with existing Theme recipes and property values.

Non-goals: Component Playground, full-page Visual Editor, auto-merge, package publish.

---

## 2. Target navigation

```
UMBFY Theme Designer
│
├── 01. General
│   ├── Theme Name / Description          (workspace metadata — Umbraco node)
│   ├── Theme Identity                    (immutable Theme ID for assets)
│   ├── Active Theme                      (read-only hint → Site Settings siteTheme)
│   └── Theme Preview                     (existing iframe column)
│
├── 02. Colors
│   ├── Main Color Palette
│   ├── Semantic Colors
│   └── Custom Color Tokens / Schemes
│
├── 03. Typography
│   ├── Font Families
│   ├── Body Typography
│   ├── Headings H1–H6
│   └── Responsive Typography
│
├── 04. Content Styles
│   ├── Default Content (umbfy-content-default)
│   ├── umbfy-c1 … umbfy-cN
│   └── Registry actions (add / duplicate / reorder / delete)
│
├── 05. Button Styles
│   ├── Default Button (umbfy-button-default)
│   ├── umbfy-btn-1 … umbfy-btn-N
│   └── Registry actions
│
├── 06. Header Styles
│   ├── Header Color Palette
│   ├── Navigation Colors
│   ├── Dropdown / Mega Menu Colors
│   └── Sticky Header Appearance
│
├── 07. Footer Styles
│   ├── Footer Color Palette
│   ├── Footer Typography Colors
│   ├── Footer Link Colors
│   └── Footer Bottom Bar / Newsletter
│
├── 08. Section Styles
│   ├── Default Section (umbfy-section-default)
│   ├── umbfy-s1 … umbfy-sN
│   ├── Background presets (shared Background system)
│   └── Spacing / borders / shadows / motion refs
│
├── 09. Layout & Responsive
│   ├── Container Widths
│   ├── Grid Gutters
│   ├── Section Spacing
│   └── Responsive Breakpoints
│
└── 10. Advanced
    ├── CSS Generation status
    ├── Draft / Published CSS
    ├── Version & Cache
    ├── Theme Diagnostics
    └── Import / Export
```

**Shell to keep:** three-column Lit layout (nav | settings | preview), search, Essentials / progressive disclosure, locks, compare-with-saved.

---

## 3. Map: current IA → target

| Target section | Current panels / owners | R0x move |
| --- | --- | --- |
| **01 General** | Get started + node name | R02: rename/group; Theme ID surfaced read-only |
| **02 Colors** | Brand colours, Colour schemes, Page & surfaces (page bg) | R02: merge into one Colors group with Main / Semantic / Custom |
| **03 Typography** | Fonts, Text sizes & spacing, Text styles *(styles leave)* | R02: Fonts + Body + H1–H6; text styles → Content Styles |
| **04 Content Styles** | Text styles library (max 8, slug ids) | R03: registry + sequential IDs + default |
| **05 Button Styles** | Button styles panel | R04: registry + sequential IDs + unify dual models |
| **06 Header Styles** | Header designer (site) + few TD shadow tokens | R06: appearance palette in TD; layout stays Header PE |
| **07 Footer Styles** | Footer designer + `colors.dark` | R06: appearance palette in TD |
| **08 Section Styles** | Component Design on blocks | R07: theme registry + picker; share Background/Motion |
| **09 Layout & Responsive** | Containers, Spacing, Breakpoints | R02: single nav group, three panels inside |
| **10 Advanced** | Developer settings, Editor permissions | R02: keep; add CSS/diagnostics links as pipeline exposes them |

---

## 4. Style registry principles (Content / Button / Section)

Shared rules for all three registries:

| Rule | Detail |
| --- | --- |
| Default style | Always present; **cannot delete**; ID fixed (`umbfy-content-default`, `umbfy-button-default`, `umbfy-section-default`) |
| Custom styles | Display name editable; **ID immutable** after create |
| ID format | `umbfy-c{n}`, `umbfy-btn{n}`, `umbfy-s{n}` with monotonic `n` per theme |
| Counter | Stored on theme recipe; increment transactionally; **never reuse** deleted numbers |
| Add | Assign next ID → default display name → clone Default → open editor → show preview |
| Delete | Block if Default; optional usage scan (R03+); soft guidance if referenced |
| Storage | Recipe JSON on Theme `design`; CSS generated at publish/compile — **not** in component properties |
| Limits | No hard “max 6/8”; practical payload / CSS size validation |

Migration from slug customs: keep old slug as alias → map to new sequential ID on first open/save (THEME-R03/R04).

---

## 5. Property editors (target)

| Editor | Alias (proposed) | Stores | UI |
| --- | --- | --- | --- |
| Content Style Picker | `Umbfy.StarterKit.PropertyEditorUi.ContentStylePicker` | Style ID or inherit | Visual cards (bg, heading, paragraph, link) |
| Button Style Picker | Existing (extend) | Style ID or inherit | Rendered button preview cards |
| Section Style Picker | Later (R07) | Style ID or inherit | Section preview cards |

Shared framework: search, selected state, inherit indicator, missing-style fallback to Default.

**Inheritance**

- Content: Theme Default → Selected Content Style → optional component override  
- Buttons: Theme Default → Component Button Style → Individual Button Style  
- Sections: Theme Default → Selected Section Style → block Background / Component Design overlays  

---

## 6. CSS architecture (target)

```
assets/css/core/          # static, theme-agnostic (R08)
  reset.css
  layout.css
  grid.css
  component-layouts.css

assets/themes/{themeId}/  # generated (extend existing pipeline)
  theme.{hash}.min.css
  manifest.json
```

| Layer | Contains |
| --- | --- |
| Core | Structure, grid, hero variants layout, responsive breakpoints structure |
| Theme | Color tokens, fonts, typography roles, Content/Button/Section presets, Header/Footer palettes |

Example generated selectors:

```css
.umbfy-content--umbfy-c1 {
  --umbfy-content-heading: #17324d;
  --umbfy-content-text: #475569;
  --umbfy-content-link: #176b9a;
}
.umbfy-button--umbfy-btn-1 {
  --umbfy-button-bg: #176b9a;
  --umbfy-button-text: #ffffff;
}
```

Rules: compile on validated publish (not every request); minify; content-hash; atomic publish; retain prior assets; invalidate caches; scope with `data-umbfy-theme`.

---

## 7. Data model sketch (recipe extensions)

Additive fields on `ThemeRecipe` (exact schema in later `theme-configuration-schema.md`):

```text
colors          → Main / Semantic / Custom (existing RecipeColors + schemes)
typography      → families + body + headings[] + responsive
contentStyles   → { default, items[], nextId }
buttonStyles    → { default, items[], nextId }
headerAppearance→ palette + nav + dropdown + sticky
footerAppearance→ palette + links + newsletter + bottomBar
sectionStyles   → { default, items[], nextId }
layout          → containers, gutters, spacing, breakpoints
```

`schemaVersion` bumps with migrations in `ThemeRecipe.Normalize()` (same pattern as 1 → 2).

---

## 8. UX principles

- Visual first: swatches, gradient previews, type samples, style cards, chrome previews.
- Progressive disclosure: Essentials shows Main colours, fonts, default styles; All settings unlocks registries and Advanced.
- Clear labels; hide raw CSS except Advanced / Import-Export.
- Reset-to-default and inheritance badges on every picker.
- Accessible UUI / existing Lit patterns only.

---

## 9. Deliverable docs (programme)

| Doc | Owner milestone |
| --- | --- |
| [theme-engine-audit.md](./theme-engine-audit.md) | R01 |
| [theme-designer-architecture.md](./theme-designer-architecture.md) | R01 |
| `theme-configuration-schema.md` | R02–R03 |
| `theme-style-registry.md` | R03–R04 |
| `theme-visual-property-editors.md` | R05 |
| `theme-header-footer-palettes.md` | R06 |
| `theme-css-generation.md` | R08 |
| `theme-migration-plan.md` | R03 / R12 |
| `theme-validation-report.md` | R09 |

---

## 10. Definition of done (programme — tracked)

See user Definition of Done (16 items). R01 completes when audit + architecture are reviewed and the next milestone (R02) has a clear nav remap checklist against §3.
