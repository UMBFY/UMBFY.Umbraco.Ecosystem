# Feature Grid

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.feature-grid` |
| Content alias | `umbfyFeatureGrid` (items: `umbfyFeatureItem`, item settings: `umbfyFeatureItemSettings`) |
| Settings alias | `umbfyFeatureGridSettings` |
| Variants | icon-top, icon-left, bordered, minimal, featured-first |
| Rendering | `IMarketingMarkupRenderer.RenderFeatureGrid` + Razor partial (`Views/Partials/Umbfy/Components/FeatureGrid/Default.cshtml`) |
| Theme | Active theme CSS + appearance tokens |
| Button Group | Section buttons under the grid (SK-06) |

See [MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md) for catalogue, validation, a11y and schema notes.

## Content

| Field | Alias | Notes |
| --- | --- | --- |
| Heading | `heading` | Heading editor: text, tag, eyebrow, weight, line. |
| Description | `description` | Plain text under the heading. |
| Columns | `columns` | Features per row on desktops (1–6, default 3). Grid Layout in the settings can set tablets and phones too. |
| Features | `items` | Up to the item limit. Each feature: Title, Description, Icon, Link (on the title), Badge. |
| Buttons | `buttons` | Under the grid. |

Each feature has its own settings (Title Style, Text Style, Background, Design, Width). A feature with its own background, scheme or Design becomes a panel with its own corners, shadow and hover.

The block renders when it has a heading or at least one feature.

## Styles (0.82)

| Style | Layout |
| --- | --- |
| Icon Top | Icon, badge, title, text stacked in columns. |
| Icon Left | Icon in its own column beside the text. A feature without an icon keeps the full width. |
| Bordered Cards | Each feature in an outlined card. On a dark, brand or image section the card is translucent with a light border. |
| Minimal List | A compact list: a divider above each feature, a small icon on the title's line, the badge and text under the title. |
| Featured First | The first feature leads in a tinted panel with a larger icon and title. On desktops it is two columns wide, and two rows tall when the grid has 3+ columns. The other features pack around it (`grid-auto-flow: dense`). With one feature nothing is highlighted. |

- The Featured First panel is tinted from the text colour (`color-mix(currentColor 6%)`), so it reads on light, dark and image sections. A first feature with its own background, scheme or Design keeps it.
- "3+ columns" uses the desktop columns after Grid Layout (`FeatureGridContent.DesktopColumns`).
- The renderer marks the lead feature with `umbfy-feature-grid__item--featured`, plus `--featured-tall` when it spans two rows.
- **Alignment.** Style › Alignment moves the text, icons and badges (Icon Left keeps its icon column at the start).
- **On dark, brand and image sections** icons and badges of features without their own colours take the section's text colour. A brand-coloured icon would disappear on a brand band.
- **Title Style.** An editor's Title Style size wins in every style. Minimal and Featured First only size titles that have no Title Style.

## Style picker

Descriptions come from `FeatureGridComponent.SupportedVariants`. Bordered Cards, Minimal List and Featured First have their own thumbnails (`COMPONENT_LAYOUTS` in `Client/src/shared/variants.ts`).

## Upgrading to 0.82

- No schema or content changes.
- Pages with Featured First, Minimal List, Icon Left (features without an icon), or features on dark, brand or image sections look different (fixed).
- The markup only adds the `--featured` classes to the lead feature under Featured First.
