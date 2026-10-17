# Theme Designer Review (SK-NEXT-02 readiness)

**Status this cycle:** Review only — no Theme Designer 2.0 implementation until SK-NEXT-01 ships.

## Current state (0.53.0)

| Piece | Path | Assessment |
| --- | --- | --- |
| Recipe | `ThemeRecipe` / `theme-designer.ts` | Solid; schema 2 optional inherits |
| Builder | `ThemeRecipeBuilder` | Full token derivation + schemes/buttons/text styles |
| UI | `theme-designer.element.ts` | Left-nav groups, Essentials/All, search, contrast |
| CSS | Asset pipeline | Versioned, minified, cached — not per-request compile |
| Heading / hover colours | 0.53 | Optional recipe fields + `color.text.heading` |

## Current UI groups vs proposed 2.0

| Proposed (SK-NEXT-02) | Current | Gap |
| --- | --- | --- |
| Global Colors & Palettes | Brand colours, Colour schemes, dark mode | Rename/regroup |
| Typography | Fonts, Text sizes, Text styles | Already split |
| Containers & Layout | Layout panel | No dedicated Containers label |
| Spacing & Sizing | Spacing | OK |
| Buttons & Links | Button styles + shape | Link hover is under Colours (0.53) |
| Borders & Shadows | Corners & shadows | No Borders-only panel |
| Backgrounds & Gradients | Page background + schemes | No dedicated panel; section BG is PE |
| Responsive Breakpoints | Tokens only | **Missing UI** |
| Animations & Transitions | Motion | OK |
| Advanced Settings | Developer + locks | OK |

## Defects

- `THEME-DESIGNER.md` still describes accordion layout; code uses left-nav (stale docs — fix in SK-NEXT-02).
- `PropertyEditorCatalog.All` omits many designer UIs registered in manifests.

## Inheritance (as designed)

`Base Tokens → Active Theme → Component Variant / Appearance → Section Override`  
Documented in `STYLING-INHERITANCE.md` / `COMPONENT-APPEARANCE.md`. Preserve during TD 2.0.

## Recommendation

Ship SK-NEXT-01 Playground first. Then regroup Theme Designer panels without changing recipe JSON shape.
