# Advanced Design & Layout Engine (SK-08.4)

SK-08.4 makes the Starter Kit a website builder: global design choices reach every component, and
headers, menus, footers and components can be styled without code. It **extends** the existing systems
rather than adding new engines:

- [THEME-ENGINE.md](./THEME-ENGINE.md): tokens, the compiler, and hashed CSS.
- [THEME-DESIGNER.md](./THEME-DESIGNER.md): recipes, the visual designer, and locks.
- [NAVIGATION.md](./NAVIGATION.md) and [WEBSITE-SETTINGS.md](./WEBSITE-SETTINGS.md): headers, menus and footers.

Phase docs:

- [GLOBAL-STYLE-TOKENS.md](./GLOBAL-STYLE-TOKENS.md): the semantic token reference.
- [THEME-MIGRATION.md](./THEME-MIGRATION.md): schema 1 → 2 and the compatibility guarantees.

## Rules every phase follows

1. **One pipeline.** Recipe → `ThemeRecipeBuilder` → `DesignTokens` → `CssVariableGenerator` → one hashed CSS file per Theme. No second stylesheet, runtime styling or inline `style` attributes from settings.
2. **Old sites render the same.**
   - New settings are nullable; `null` means "inherit".
   - The stylesheet reads new tokens as `var(--umbfy-<token>, <previous value>)`.
   - A site that sets nothing compiles to byte-identical theme CSS and the same computed styles.
3. **Deterministic CSS.** The same recipe always produces the same bytes, so the same hash and cache entry.
4. **Validated on every write.**
   - Choices are enums, and token values are type-checked and range-checked.
   - Anything that could escape a declaration (`;`, `{`, `}`, `<`, `url(`, `expression(`, `@import`, comments) is refused.
5. **Locks are enforced on the server.** The designer UI only reflects them.
6. **No brand content in the package.** Brands live in recipes and starter-site kits, never in package code.

## Layers

```
Editor choice (recipe, schema 2)      "cards: rounded", "section spacing: spacious"
        │  ThemeRecipeBuilder (validated, deterministic)
Semantic tokens                        --umbfy-card-radius: 1rem; --umbfy-section-space: 5rem
        │  fall back to
Scale tokens                           --umbfy-radius-large, --umbfy-space-16, --umbfy-shadow-small …
        │  read by
umbfy-site.css components              .umbfy-card { border-radius: var(--umbfy-card-radius, var(--umbfy-radius-large, 1rem)) }
```

Semantic (role) tokens are the link between a design choice and every component that plays that role.
A card grid, testimonial, pricing plan and form card all read `card.*`. Changing the token restyles all
of them, and a component-specific rule can still win where a component needs its own value.

## Capability matrix

| Capability | Phase | Status |
| --- | --- | --- |
| Semantic tokens: spacing, section rhythm, gutters, card padding and gaps | 08.4.1 | ✅ 0.17.0 |
| Per-element corners (cards, images, inputs, dropdowns), border width, pill and leaf shapes | 08.4.1 | ✅ 0.17.0 |
| Semantic shadows (card, card hover, dropdown, header) | 08.4.1 | ✅ 0.17.0 |
| Typography rhythm: heading line height, tracking, paragraph spacing | 08.4.1 | ✅ 0.17.0 |
| Motion tokens (speed, easing, hover lift), reduced-motion safe | 08.4.1 | ✅ 0.17.0 |
| Fluid container width, responsive gutters | 08.4.1 | ✅ 0.17.0 |
| Recipe schema 2 with v1 → v2 migration | 08.4.1 | ✅ 0.17.0 |
| Theme Designer 2.0: Text, Spacing, Borders & shapes, Layout, Motion panels; Default/reset; motion intensity | 08.4.2 | ✅ 0.18.0 |
| Body text weight, default section width, section heading alignment | 08.4.2 | ✅ 0.18.0 |
| Header styles (Classic, Floating, Centered, Split, Minimal, Overlay, Landing) and Header Design options, hide-on-scroll, phone menu layouts | 08.4.3 | ✅ 0.19.0 |
| Menu Design (Compact, Spacious, Rounded, Bordered, Floating, Minimal + options) and structured mega menus (columns, full width, category headings, featured panel with lazy image) | 08.4.4 | ✅ 0.20.0 |
| Footer layouts (Corporate, Agency, Minimal, Product, Campaign) and Footer Design options; newsletter signup only when a provider works | 08.4.5 | ✅ 0.21.0 |
| Component Design & Motion: panel presets, border, corners, shadow, margin, density, column gap; entrance animations (fade, slides, grow, stagger) with speed, delay, feel and trigger; hover effects; a 2.6 KB runtime loaded only on animated pages | 08.4.6 | ✅ 0.22.0 |
| Production validation: 30-step browser acceptance, upgrade from 0.15.0, security, performance and regression checks; Global Configuration (Navigation and Designs folders, reorganised settings tabs) and Page Layout | 08.4.7 | ✅ 0.23.0 |

Every schema 2 choice can be made in the Theme Designer (0.18.0). Exact values remain available through
**Advanced › Token overrides** using the semantic ids.
