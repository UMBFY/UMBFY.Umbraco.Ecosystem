# Design resolution

Which level of the design system wins, for each property. ADR-0022 is the decision; this is the table a reviewer
and an implementer check against. It is the single precedence model for the Starter Kit — there is no second one.

## The levels

Later wins. A level that is *inherit* does not participate; an explicit `none`, `0` or `off` **is** a value and
does participate.

| # | Level | Set by | Mechanism |
| --- | --- | --- | --- |
| 1 | Package defaults | the package | `var(--umbfy-…, fallback)` in `umbfy-site.css` |
| 2 | Theme | an editor, on the Theme node's tabs | custom properties on `[data-umbfy-theme="umbfy.design.{key}"]` |
| 3 | Named style | a theme's section / button / Content Style | a style-class rule, scoped to the theme |
| 4 | Component variant | the component's variant | utility classes on the block |
| 5 | Block settings | an editor, in the block's Style tab | utility classes and `--umbfy-*` on the block |
| 6 | Responsive override | an editor, per breakpoint | `umbfy-md-*` / `umbfy-sm-*` inside media queries |
| 7 | Theme token overrides | `ThemeRecipe.Overrides` | custom properties re-declared on the theme root |
| 8 | Theme custom CSS | `ThemeRecipe.CustomCss` | appended last, scoped to the theme root |

Levels 7 and 8 are the escape hatch and stay last, so a site that already relies on them renders unchanged.

## Per property

`•` = settable at that level. Blank = not settable; the editor does not offer it there.

| Property | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
| --- | :-: | :-: | :-: | :-: | :-: | :-: | :-: | :-: |
| Brand and surface colours | • | • |  |  |  |  | • | • |
| Font families | • | • |  |  |  |  | • | • |
| Tag typography (size, weight, line height, tracking) | • | • | • |  |  |  | • | • |
| Visual size of one heading or text | • | • | • | • | • | • | • | • |
| Spacing scale | • | • |  |  |  |  | • | • |
| Section padding | • | • | • | • | • | • | • | • |
| Container / section width | • | • | • | • | • |  | • | • |
| Background (colour, scheme, image, gradient) | • | • | • | • | • |  | • | • |
| Background overlay | • | • | • |  | • |  | • | • |
| Border width, radius, shadow | • | • | • | • | • |  | • | • |
| Text, heading, link and marker colours | • | • | • |  | • |  | • | • |
| Alignment | • | • | • | • | • | • | • | • |
| Button appearance | • | • | • | • | • |  | • | • |
| Motion (animation, duration, easing, trigger, hover) | • | • | • | • | • |  | • | • |
| Parallax and overlap | • | • |  | • | • | • | • | • |
| Grid columns and gaps | • | • | • | • | • | • | • | • |
| Image ratio, fit and focal point | • |  |  | • | • | • |  | • |

Rows are the property families, not individual tokens: a family resolves as one unit at each level. Adding a
level to a row, or adding a row, changes ADR-0022.

## Rules that follow

- **Specificity follows the order.** A rule for a lower level must not out-specify a higher one. A shared-element
  rule that would outrank a component rule is written at zero specificity (`:where(…)`); the heading
  letter-spacing rule is the precedent and has a test.
- **Nested sections do not leak.** Block-level values are custom properties on the block, so an inner section
  inherits the outer one until it sets its own; an inner section with its own style re-declares what it owns.
- **One owner per property.** Nothing is resolved in C# *and* in CSS. Where the renderer computes a value, it
  emits one custom property and the CSS reads it.
- **A missing style id resolves down.** It falls back to the level below, is reported in the editor (ADR-0021),
  stays in storage, and never throws on the render path (ADR-0015).

## Where the code lives

| Piece | Role |
| --- | --- |
| `umbfy-site.css` | level 1, and every `var()` reference that makes the other levels possible |
| `ThemeRecipe` → `ThemeRecipeBuilder` → `ThemeCssCompiler` | level 2, and levels 7–8 |
| `ButtonStyleCatalog`, `TextStyleCatalog`, `ChromeAppearanceCss` | level 3 |
| the component registry's variants | level 4 |
| `BlockAppearanceMapper` → `BlockAppearance`, `ComponentDesign` | levels 5–6 |
| `AppearanceResolver`, `AppearanceSource` | the SK-01 merge and its provenance vocabulary, for the properties it already resolves |
