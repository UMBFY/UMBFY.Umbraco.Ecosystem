# Responsive tokens

## Breakpoint semantics (mobile-first)

| Semantic id | Default min-width | Meaning |
| --- | --- | --- |
| `breakpoint.mobile` | `0` | Base styles (no media query) |
| `breakpoint.tablet` / `breakpoint.sm` | `40rem` | Tablet and up |
| `breakpoint.md` | `48rem` | Large tablet |
| `breakpoint.desktop` / `breakpoint.lg` | `64rem` | Desktop |
| `breakpoint.wide-desktop` / `breakpoint.xl` | `80rem` | Wide desktop |

Validation requires ascending tablet ≤ desktop ≤ wide-desktop. Overlapping contradictory definitions are rejected.

## Overrides

`DesignTokens.ResponsiveOverrides` maps breakpoint id → token id → value.

CSS generation emits:

```css
@media (min-width: 64rem) {
  :root {
    --umbfy-container-gutter: 1.5rem;
    ...
  }
}
```

Prefer fluid typography (`clamp`) where suitable to reduce media-query volume.

## Component appearance

`ComponentAppearanceSettings.ResponsiveOverrides` applies partial appearance changes per breakpoint via `AppearanceResolver` (unspecified fields inherit).
