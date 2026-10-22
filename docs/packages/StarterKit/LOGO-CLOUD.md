# Logo Cloud

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.logo-cloud` |
| Content alias | `umbfyLogoCloud` (items: `umbfyLogoItem`) |
| Settings alias | `umbfyLogoCloudSettings` |
| Variants | static-grid (default), inline-row, bordered, muted, marquee, cards, split |
| Rendering | `IMarketingMarkupRenderer.RenderLogoCloud` + Razor partial (`Views/Partials/Umbfy/Components/LogoCloud/Default.cshtml`) |
| Layout rule | `LogoCloudLayout` |
| Script | None (Scrolling Row is CSS-only) |
| Theme | Active theme CSS + appearance tokens |

Client or partner logos. Only use logos you have permission to show. See
[MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md) for catalogue, validation, a11y and schema notes.

## Content

| Field | Alias | Notes |
| --- | --- | --- |
| Heading | `heading` | Heading editor. |
| Description | `description` | Short paragraph under the heading. |
| Buttons | `buttons` | Under the logos (beside them in Side by Side), e.g. "See our customers". (0.89) |
| Items | `items` | Up to 24 logos. |

### Logo

| Field | Alias | Notes |
| --- | --- | --- |
| Brand Name | `brandName` | Shown as text when there is no logo image; fallback alt text. |
| Logo | `logo` | Ideally SVG or a transparent PNG. |
| Alt Text | `altText` | Empty uses the brand name. |
| Link | `link` | Optional. Also links a brand shown as text (0.89; before, the link was dropped). |

## Styles (0.89)

The stored ids are unchanged; the display names say what each style is.

| Style (id) | Layout |
| --- | --- |
| Grid (`static-grid`, default) | Logos in even columns, centred. |
| Row (`inline-row`) | One row across the width; scrolls sideways on phones. |
| Bordered Grid (`bordered`) | Each logo in a cell of a ruled grid. |
| Faded (`muted`) | Softened logos in a centred wrap. Keeps its faded greyscale look whatever the Logo Colour. |
| Scrolling Row (`marquee`) | New. Logos glide past in a loop. |
| Tiles (`cards`) | New. Each logo on its own tile. |
| Side by Side (`split`) | New. Heading, introduction and buttons beside the logos; on phones the buttons follow the logos. |

- **Columns.** Settings › Layout › **Grid Layout** sets the columns per device for Grid, Bordered Grid and Tiles.

### Scrolling Row

- **Seamless loop.** The list is repeated once. The copy is hidden from assistive technology, and its links are
  out of the tab order.
- **Speed.** About three seconds per logo (12–90 s per loop), so the speed stays the same whatever the number of
  logos.
- **Stopping it.** It stops on hover and on keyboard focus. A **Pause** switch, a native checkbox with no script,
  stops it for as long as the visitor wants (WCAG 2.2.2).
- **Reduced motion.** It is a still, centred, wrapped row, without the copy or the switch.
- **Right-to-left.** Pages scroll the other way.

## Settings (0.89)

| Setting | Alias | Choices |
| --- | --- | --- |
| Logo Colour | `logoColour` | **Greyscale** (default): grey logos that show their colours on hover. **Full colour**: as uploaded. **One colour**: every logo in the text colour (white on dark backgrounds). |
| Logo Size | `logoSize` | Small (2rem), **Medium** (default, up to 3rem), Large (4rem). Small and Large set the height, so small files still match. |

Both are visual pickers (data types `UMBFY - Logo Colour`, `UMBFY - Logo Size`). The defaults add no classes, so
existing blocks render as before. Other choices add `umbfy-logo-cloud--{colour}` / `umbfy-logo-cloud--{size}` to
the section.

## Markup (0.89)

```html
<ul class="umbfy-logo-cloud__list umbfy-logo-cloud__list--{style}">
  <li class="umbfy-logo-cloud__item">
    <a href="…"><img src="…" alt="Northwind logo" width="240" height="80" loading="lazy" decoding="async" /></a>
  </li>
  <li class="umbfy-logo-cloud__item"><a href="…"><span class="umbfy-logo-cloud__text">Fabrikam</span></a></li>
</ul>
```

- **Image size.** Images carry the media item's own width and height, so the browser reserves the right shape.
  Before 0.89 every logo claimed 160 × 64, which could shift the layout as logos loaded.
- **Side by Side** wraps the intro and the list in `div.umbfy-logo-cloud__split` > `div.umbfy-logo-cloud__intro`.
- **Scrolling Row** wraps two lists in `div.umbfy-logo-cloud__marquee` > `div.umbfy-logo-cloud__track`, after a
  `label.umbfy-logo-cloud__pause`.

## Upgrading to 0.89

- **Schema:** additive. Buttons (content), Logo Colour, Logo Size and Grid Layout (settings) are added to
  existing installs.
- **Markup:** the list carries `umbfy-logo-cloud__list--{style}`. Images no longer have a fixed 160 × 64 size.
  A text brand with a link is now linked.
- **Overrides:** overridden `LogoCloud/Default.cshtml` views keep their markup.
