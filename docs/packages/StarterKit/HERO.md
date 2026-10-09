# Hero

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.hero` |
| Content alias | `umbfyHero` |
| Settings alias | `umbfyHeroSettings` |
| Category | Heroes and introductions |
| Purpose | Introductory section with text, media, and button group |

## Content fields

| Property | Type | Notes |
| --- | --- | --- |
| Eyebrow | text | Optional |
| Heading | text | Required |
| Description | text | Optional |
| Supporting text | text | Optional |
| Media | media / URL | Alt required when present |
| Buttons | Button Group | 0–3 via `ButtonGroupAppearance.HeroDefaults` |
| Heading level | int | Contextual; not forced to H1 |

## Settings

Variant, layout, text alignment, content width, background, overlay, media position, section spacing, container width, responsive overrides (SK-03 appearance contracts).

## Variants

| Id | Description |
| --- | --- |
| `centered` | Centered text and actions (default) |
| `split-left` | Text left, media right |
| `split-right` | Media left, text right |
| `background` | Text over media background |
| `minimal` | Compact text-only |

One canonical `HeroContent` / `HeroSettings` pair; variants are settings, not duplicated models.

## SEO & media

- Configurable heading level (avoid duplicate page H1 when inappropriate)
- Does not duplicate page SEO metadata
- Image alt handling; LCP-friendly priority for above-the-fold media (`PrioritizeImage`)
- Avoid indiscriminate lazy-loading of the main hero image

## Theme / CSS

Assets: `theme-css`, `component:hero`, `component:button-group`. Classes such as `umbfy-btn--primary` / `umbfy-btn--outline`.

## Accessibility

Semantic section, heading hierarchy, button group as links for navigation actions, focus styles.

## Example

Block Grid on `umbfySk06DemoPage`; smoke via `/__umbfy/validation/foundation-components/smoke`.
