# Global style tokens (0.17.0)

Semantic, role-based tokens added by SK-08.4.1. They are generated as CSS custom properties
(`--umbfy-` + id, with dots replaced by dashes), in the Theme's hashed CSS file.

**Only choices an editor made are emitted.** When a token is absent, `umbfy-site.css` falls back to the
value it used before 0.17.0 (the **Fallback** column), so existing sites render unchanged.

Registry: `UMBFY.Umbraco.StarterKit.DesignSystem.SemanticTokens`.

## Reference

### Spacing

| Token | Kind | Fallback | Used by |
| --- | --- | --- | --- |
| `section.space` | length | `var(--umbfy-space-16, 4rem)` | Vertical padding of every block section |
| `section.mobile-factor` | factor 0–2 | `.7` | Section padding on phones (× `section.space`) |
| `stack.gap` | length | `var(--umbfy-space-8, 2rem)` | Space between stacked blocks |
| `card.padding` | length | `var(--umbfy-space-6, 1.5rem)` | Cards, testimonials, framed media; card media bleed |
| `card.padding-large` | length | `var(--umbfy-space-8, 2rem)` | Pricing plans, form and newsletter cards |
| `card.gap` | length | `var(--umbfy-space-6, 1.5rem)` | Gaps in card, feature, testimonial and pricing grids |
| `columns.gap` | length | `var(--umbfy-space-8, 2rem)` | Layout columns |

### Borders and shapes

| Token | Kind | Fallback | Used by |
| --- | --- | --- | --- |
| `border.width` | length | `1px` | Inputs, dropdowns, header border |
| `card.radius` | 1–4 lengths | `var(--umbfy-radius-large, 1rem)` | Cards and framed panels |
| `card.border-width` | length | `var(--umbfy-border-width, 1px)` | Card borders (0 = borderless) |
| `image.radius` | 1–4 lengths | `var(--umbfy-radius-large, 1rem)` | Images, videos, galleries |
| `input.radius` | length | `var(--umbfy-radius-medium, .5rem)` | Form fields |
| `dropdown.radius` | length | `var(--umbfy-radius-medium, .5rem)` | Dropdown and mega menu panels |
| `header.radius` | length | `0` | Header bar (floating headers, 08.4.3) |

### Shadows

| Token | Kind | Fallback | Used by |
| --- | --- | --- | --- |
| `card.shadow` | shadow | `var(--umbfy-shadow-small, …)` | Cards at rest |
| `card.shadow-hover` | shadow | `var(--umbfy-shadow-medium, …)` | Linked cards on hover |
| `dropdown.shadow` | shadow | `var(--umbfy-shadow-medium, …)` | Dropdown and mega menu panels |
| `header.shadow` | shadow | `none` | Header |

### Typography

| Token | Kind | Fallback | Used by |
| --- | --- | --- | --- |
| `heading.line-height` | 0.9–2.4 | `1.2` | h1–h6 |
| `heading.letter-spacing` | `normal` or −0.1–0.3em | `normal` | h1–h6 (zero-specificity, so component tracking wins) |
| `heading.space` | length | `var(--umbfy-space-4, 1rem)` | Space below headings |
| `body.letter-spacing` | `normal` or em | `normal` | Body text |
| `paragraph.space` | length | `var(--umbfy-space-4, 1rem)` | Space between paragraphs |

### Motion

| Token | Kind | Fallback | Used by |
| --- | --- | --- | --- |
| `motion.hover` | duration ≤ 2000ms | `var(--umbfy-motion-duration-normal, 200ms)` | Card and logo hover |
| `motion.menu` | duration | `var(--umbfy-motion-duration-fast, 150ms)` | Dropdown and mega menu open/close |
| `motion.reveal` | duration | `var(--umbfy-motion-duration-slow, 400ms)` | Reserved for entrance animations (08.4.6) |
| `motion.easing` | named or bounded `cubic-bezier()` | `ease` | Transitions above |
| `hover.lift` | length | `-2px` | How far linked cards rise on hover |

Under `prefers-reduced-motion: reduce`, `motion.hover`, `motion.menu` and `motion.reveal` collapse to the
reduced-motion duration, like the scale durations.

## Recipe choices → tokens

| Recipe (schema 2) | Values | Tokens set |
| --- | --- | --- |
| `spacing.unit` | `compact`, `standard`, `roomy` | Scales small spacing steps (< 8); density still scales the large ones |
| `spacing.section` | `compact`, `comfortable`, `spacious`, `extra` | `section.space` (steps 12 / 16 / 20 / 24) |
| `spacing.mobile` | `same`, `reduced`, `compact` | `section.mobile-factor` (1 / .7 / .55) |
| `spacing.gutter` | `tight`, `standard`, `roomy` | Container padding at phone / tablet / desktop |
| `spacing.cardPadding` | `compact`, `comfortable`, `spacious` | `card.padding`, `card.padding-large` |
| `spacing.gap` | `tight`, `standard`, `loose` | `card.gap`, `columns.gap` |
| `spacing.rhythm` | `tight`, `normal`, `relaxed` | `stack.gap` |
| `shape.cards`, `shape.images` | `sharp`, `subtle`, `soft`, `rounded`, `extra`, `pill`, `leaf` | `card.radius`, `image.radius` |
| `shape.inputs` | `sharp`, `subtle`, `soft`, `rounded`, `pill` | `input.radius` |
| `shape.dropdowns` | `sharp` … `extra` | `dropdown.radius` |
| `shape.borderWidth` | `none`, `thin`, `medium`, `thick` | `border.width` |
| `shape.cardShadow` | `none`, `subtle`, `soft`, `elevated`, `floating`, `strong` | `card.shadow` + the next level up for `card.shadow-hover` |
| `shape.dropdownShadow`, `shape.headerShadow` | same | `dropdown.shadow`, `header.shadow` |
| `type.headingLineHeight` | `tight`, `normal`, `relaxed` | `heading.line-height` |
| `type.headingTracking` | `tight`, `normal`, `wide` | `heading.letter-spacing` |
| `type.bodyTracking` | `normal`, `wide` | `body.letter-spacing` |
| `type.paragraphSpacing` | `compact`, `normal`, `relaxed` | `paragraph.space`, `heading.space` |
| `motion.speed` | `instant`, `fast`, `normal`, `slow` | Scale durations + `motion.hover/menu/reveal` |
| `motion.easing` | `standard`, `smooth`, `snappy`, `gentle` | Scale easing + `motion.easing` |
| `motion.hoverLift` | `none`, `subtle`, `normal`, `strong` | `hover.lift` |
| `layout.width` | adds `fluid` | Containers at 100% |
| `shape.corners` | adds `subtle`, `pill` | Radius scale |

## Overriding tokens directly

Semantic ids are accepted in the recipe's `overrides` (**Advanced › Token overrides**) and validated by
kind. For example, `"card.radius": "2rem 0"` is accepted. `"card.radius": "red"` and
`"motion.hover": "5s"` are refused.

## Using tokens in custom CSS

Read semantic tokens with the scale token as fallback, so your CSS works with every Theme:

```css
.my-panel {
  padding: var(--umbfy-card-padding, var(--umbfy-space-6, 1.5rem));
  border-radius: var(--umbfy-card-radius, var(--umbfy-radius-large, 1rem));
  transition: box-shadow var(--umbfy-motion-hover, 200ms) var(--umbfy-motion-easing, ease);
}
```
