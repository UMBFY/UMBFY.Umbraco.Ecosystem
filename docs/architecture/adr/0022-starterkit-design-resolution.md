# ADR-0022: Starter Kit design resolution: one ordered model, per property

- **Status:** Proposed
- **Date:** 2026-12-13
- **Scope:** Starter Kit

## Context

A rendered block's appearance comes from several places at once: the package's own CSS, the theme, the
component's variant, the block's own settings, a section style, a responsive override and — last — the theme's
raw token overrides and custom CSS. Three mechanisms express that today:

- `AppearanceResolver` (`DesignSystem/AppearanceResolution.cs`) merges core defaults → component → section →
  responsive and records provenance in `AppearanceSource` (`CoreDefaults`, `ThemeTokens`, `ComponentVariant`,
  `SectionSettings`, `ResponsiveOverride`). It is the SK-01 model and is not what the live render path uses for
  every property.
- `BlockAppearanceMapper` maps a block's settings element to `BlockAppearance`: UMBFY utility classes and
  `var(--umbfy-*)` references, plus block-level custom-property assignments.
- The theme's compiled CSS sets custom properties on `[data-umbfy-theme="umbfy.design.{key}"]`, then style-class
  rules (`ButtonStyleCatalog`, `TextStyleCatalog`, `ChromeAppearanceCss`), then the theme's `Overrides`, then
  `CustomCss`.

The audit (SK-R01, §3) recorded the gap: the order is real and consistent in practice but **nowhere stated**, and
it differs per property — a background can be set at five levels, a container width at three, a font family at
two. #433 (section and button styles), #436 (component redesign) and #437 (pages, header, footer) each add
settings at one of those levels, and without a stated order each one re-decides what wins.

A second force: the three-state rule. `StyleValueMode = inherit | preset | custom` already distinguishes
*inherit* (take the level above) from an explicit value — including an explicit `none` or `0`. Any resolution
model that collapses those two loses the ability to say "no padding here" as opposed to "whatever the section
says".

## Decision

### 1. One order, stated once

For every design property, the value that renders comes from the **last** of these levels that has an explicit
value:

| # | Level | Where it lives | Mechanism |
| --- | --- | --- | --- |
| 1 | Package defaults | `umbfy-site.css` | The `var(--umbfy-…, fallback)` fallback |
| 2 | Theme | native theme properties → `ThemeRecipe` → compiled tokens | Custom properties on `[data-umbfy-theme="…"]` |
| 3 | Named style | section style, button style, Content Style | A style class rule, scoped to the theme |
| 4 | Component variant | the variant's own classes | Utility classes on the block |
| 5 | Block settings | the block's settings element | Utility classes and block-level `--umbfy-*` assignments |
| 6 | Responsive override | the block's responsive values | `umbfy-md-*` / `umbfy-sm-*` classes inside media queries |
| 7 | Theme token overrides | `ThemeRecipe.Overrides` | Custom properties re-declared on the theme root |
| 8 | Theme custom CSS | `ThemeRecipe.CustomCss` | Appended last, scoped to the theme root |

Levels 7 and 8 are deliberately last: they are the escape hatch, and an existing site that relies on them must
keep rendering as it does (SK-R01 §5.3).

### 2. The order is property-specific, and that is declared

Not every property is settable at every level. Each design property declares the levels it supports — the levels
above it simply do not apply. A level that does not apply to a property is not a silent no-op to be discovered
by experiment: it is absent from that property's declared set, and the editor does not offer it.

### 3. Inherit is not a value

At every level, *inherit* means "do not participate; take the level below". An explicit `none`, `0` or `off` **is**
a value and wins over the level below. This is `StyleValueMode`, and it is why resolution cannot be implemented
by coalescing empty strings.

### 4. The cascade is the implementation, not a parallel engine

Resolution is expressed through the CSS cascade and custom-property inheritance, not by a second runtime that
computes final values. Consequences that follow and are binding:

- A rule for a lower level must not out-specify a higher one. Where a shared-element rule would outrank a
  component rule, it is written at zero specificity (`:where(…)`) — the existing heading letter-spacing rule is
  the precedent and has a test.
- Block-level values are set as custom properties on the block, so nested blocks inherit them unless they set
  their own. A section style must not leak into a nested section: a nested section that sets its own style
  re-declares the properties it owns.
- No property is resolved in C# and also in CSS. Where the renderer computes a value (a focal point, a contrast
  decision), it emits one custom property and the CSS reads it.

### 5. Missing references resolve, they do not fail

A style id that no longer exists resolves to the level below and is reported in the editor (ADR-0021), never
dropped from storage and never an exception on the render path (ADR-0015).

## Consequences

- #433, #436 and #437 each place their settings at a declared level instead of re-deciding precedence, and a
  reviewer can check a change against the table above.
- The bug class this closes: a setting that is stored, offered in the backoffice, and silently loses to a level
  the editor cannot see.
- Cost: the table is a contract. Adding a level, or making a property settable at a new one, is an ADR change,
  not an implementation detail.
- `AppearanceResolver` keeps its role for the properties it already resolves; it is not extended into a general
  runtime resolver, and `AppearanceSource` stays the provenance vocabulary.

## Enforced by

- A test per level that a value set at that level wins over the level below and loses to the level above.
- The existing specificity test (shared-element rules at `:where(…)` zero specificity) extended as levels are
  added.
- A nested-section test: an inner section with its own style does not inherit the outer one's, and an inner
  section without one does.
- A missing-id test: resolution falls back and the id survives a save/reload round trip.

Extends ADR-0013 (theme engine), ADR-0020 (native theme persistence) and ADR-0021 (editor contract).
ADR-0011 (additive schema) and ADR-0015 (no third-party calls on the render path) apply unchanged.
