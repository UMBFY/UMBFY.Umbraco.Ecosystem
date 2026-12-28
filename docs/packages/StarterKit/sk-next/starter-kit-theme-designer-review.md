# Theme Designer Review (SK-NEXT-02)

**Status:** Implemented in **0.55.0** (SK-NEXT-02). This file keeps the pre-ship gap matrix for history.

## Shipped (0.55.0)

| Piece | Path | Assessment |
| --- | --- | --- |
| Recipe | `ThemeRecipe` / `theme-designer.ts` | Optional `breakpoints.preset` (compact / standard / wide); existing recipes unchanged |
| Builder | `ThemeRecipeBuilder` | Applies breakpoint presets to `BreakpointSettings` |
| UI | `theme-designer.element.ts` | Ten-group left-nav + Backgrounds + Breakpoints panels |
| Docs | `THEME-DESIGNER.md` | Left-nav IA documented (accordion description removed) |

## Pre-ship gap matrix (closed)

| Proposed (SK-NEXT-02) | Pre-0.55 | 0.55 resolution |
| --- | --- | --- |
| Global Colors & Palettes | Brand colours, Colour schemes | Group rename; colours keep brand/text/dark mode |
| Typography | Fonts, Text sizes, Text styles | Group unchanged |
| Containers & Layout | Layout panel | Renamed panel + group |
| Spacing & Sizing | Spacing | Renamed |
| Buttons & Links | Button styles | Group + link-hover cross-link |
| Borders & Shadows | Corners & shadows | Renamed |
| Backgrounds & Gradients | Under colours | **Page & surfaces** panel |
| Responsive Breakpoints | Tokens only | **Breakpoints** panel + recipe presets |
| Animations & Transitions | Motion | Renamed |
| Advanced Settings | Developer + locks | Group rename |

## Remaining notes

- Shared `umbfy-site.css` still hard-codes many 40 / 64 rem layout queries; theme breakpoints drive token CSS vars and theme-generated responsive spacing media queries.
- `PropertyEditorCatalog.All` completeness is out of scope for SK-NEXT-02.

## Inheritance (as designed)

`Base Tokens → Active Theme → Component Variant / Appearance → Section Override`  
Documented in `STYLING-INHERITANCE.md` / `COMPONENT-APPEARANCE.md`. Preserved.
