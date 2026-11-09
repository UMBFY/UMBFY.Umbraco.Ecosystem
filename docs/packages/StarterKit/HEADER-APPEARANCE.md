# Header appearance, Floating, sticky and glass (0.74.0)

Audit and behaviour notes for the Header Design refinement. Layout (Header Style) stays separate from
appearance, sticky and scroll behaviour.

## Root cause (scroll background regressions)

PR #235 (Theme Designer chrome) and earlier transparent/floating fixes left this cascade:

1. `.umbfy-header--transparent.umbfy-header--scrolled` painted
   `background: var(--umbfy-header-sticky-bg, …) !important` on the **outer** `<header>`.
2. Floating headers are a clear outer band with paint on `.umbfy-header__inner` (or a custom floating row).
3. On scroll, the `!important` outer solid showed as a **full-width bar behind the floating pill**.
4. `.umbfy-header--scroll-none` tried to keep transparency but lost to `!important`, so “No change”
   still solidified.

## Fix (0.74)

- Paint goes through `--umbfy-header-surface` (from `--umbfy-header-bg` / appearance classes).
- Transparent overlay sets `--umbfy-header-surface: transparent` and does **not** force a solid scrolled
  background with `!important`.
- Floating / custom floating **outer** stays `background: transparent` while scrolled or stuck; only the
  inner panel receives the scrolled surface.
- Appearance changes only when configured:
  - `scroll-none` → keep initial surface
  - `scroll-solid` / `scroll-change` (+ optional `scrolled-bg-*`) → change surface
  - `scroll-elevate` → shadow only
  - no `scroll-*` on a transparent overlay → legacy Overlay default (solidify after scroll)
- Frosted Glass (`glass` / legacy `translucent`) and Dark Glass use `color-mix` fill + `::before`
  `backdrop-filter` (never on the header root, so the fixed phone menu is not trapped). Without blur
  support, a stronger tint keeps the bar readable.

## Model

| Field | Role |
| --- | --- |
| Header Style (`headerVariant`) | Layout: standard, floating, minimal, overlay, … |
| `background` | Initial appearance: transparent, solid, gradient, glass, dark-glass, brand, dark (+ legacy `translucent`) |
| `scrollBackground` | none / change / solid / elevate |
| `scrolledAppearance` | Appearance after scroll when behaviour is change (or legacy solid) |
| `hideOnScroll` | Hide sticky header while scrolling down (independent) |
| `glassOpacity` / `glassBlur` / `glassSaturation` / `glassBorderOpacity` | Glass fine-tuning (clamped numbers → CSS variables) |
| Sticky (Header node) | Independent of appearance |

Transparent is never migrated to Glass or Solid.

## Theme tokens

Theme › Header still drives `--umbfy-header-bg`, nav colours, sticky colours, logo filter, CTA look,
dropdown surfaces. Header Design appearance classes and instance glass variables take precedence closer
to the element. Glass fill reads `--umbfy-header-glass-bg` when set, else the theme surface / inverse.

## Validation checklist

- Standard and Floating × Transparent / Solid / Gradient / Glass / Dark Glass
- Sticky on/off; scroll none / change / elevate / hide
- Header over full-width Hero (image/video) and ordinary content
- Custom Header Builder floating rows
- Dropdown / Mega Menu; desktop / tablet / mobile; light / dark
- `prefers-reduced-motion`; keyboard focus restores a hide-on-scroll header
- Browser without `backdrop-filter` keeps a readable tinted bar

Chrome headless captures at 0 / 100 / 500 px: [header-appearance-validation/REPORT.md](./header-appearance-validation/REPORT.md).
