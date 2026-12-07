# Design System (SK-01)

Production foundation for reusable styling across UMBFY starter kits, themes, and components.

## Scope

Implemented in SK-01:

- Semantic color system (brand, surface, text, border, status, button) with light/dark sets
- Typography roles and system font stacks (fluid `clamp()` sizes)
- Spacing scale + named presets
- Containers / layout tokens
- Responsive breakpoints and token overrides
- Radius, shadow, motion, focus tokens
- Component appearance contracts + resolution precedence
- Deterministic CSS custom-property generation
- Neutral light/dark + spacing presets
- Validation, contrast diagnostics, serialization (SK-00 compatible)

Not in SK-01: theme inheritance persistence (SK-02), visual section editors (SK-03), asset CDN publishing (SK-04), Corporate themes (SK-09).

## Namespaces

Public types live in `UMBFY.Umbraco.StarterKit.DesignSystem` (and `AssetPipeline` for CSS generation). Existing SK-00 types were **extended in place** — no breaking renames.

## Entry points

| API | Role |
| --- | --- |
| `DesignTokens.CreateNeutralDefaults()` | Full light defaults (+ dark companion) |
| `DesignPresets.*` | Neutral light/dark, compact/comfortable/spacious spacing |
| `DesignTokenValidator` | Structured validation errors |
| `AppearanceResolver` | Merge core → component → section → responsive |
| `ICssGenerator.GenerateFromDesignTokens` | Namespaced CSS variables |

## Schema

- Schema id: `umbfy.starterkit.design-tokens/1` (unchanged)
- SK-01 fields are **optional**; omitted sections resolve to neutral defaults
- SK-00 JSON documents continue to deserialize and validate

## Related docs

- [TOKENS.md](./TOKENS.md)
- [TYPOGRAPHY.md](./TYPOGRAPHY.md)
- [RESPONSIVE.md](./RESPONSIVE.md)
- [STYLING-INHERITANCE.md](./STYLING-INHERITANCE.md)
- [CSS-GENERATION.md](./CSS-GENERATION.md)
