# Statistics

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.statistics` |
| Content alias | `umbfyStatistics` (items: `umbfyStatisticItem`) |
| Settings alias | `umbfyStatisticsSettings` |
| Variants | grid (default), inline, cards, highlighted, divided, split |
| Rendering | `IMarketingMarkupRenderer.RenderStatistics` + Razor partial (`Views/Partials/Umbfy/Components/Statistics/Default.cshtml`) |
| Layout rule | `StatisticsLayout` |
| Script | `umbfy-stats.js` (Count Up only; loaded with the other page scripts) |
| Theme | Active theme CSS + appearance tokens |

See [MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md) for catalogue, validation, a11y and schema notes.

## Content

| Field | Alias | Notes |
| --- | --- | --- |
| Heading | `heading` | Heading editor. |
| Description | `description` | Short paragraph under the heading. |
| Buttons | `buttons` | Under the figures (beside them in Side by Side). They follow the section's alignment. (0.88) |
| Items | `items` | Up to 24 figures. |

### Figure

| Field | Alias | Notes |
| --- | --- | --- |
| Number | `value` | The figure, e.g. `1500` or `98.5`. |
| Before / After the Number | `prefix`, `suffix` | e.g. `$`, `+`, `%`, `M`. |
| Label | `label` | Required. What the number counts. |
| Description | `description` | Optional line under the label. |
| Display Text | `displayText` | Shown instead of the number when it is not a plain figure, e.g. `24/7`. Never counts up. |
| Icon | `iconKey` | Optional icon above the number. |

A figure needs a Label and a Number or Display Text. Each figure can also have its own Design settings (Item Settings).

## Numbers (0.88)

Figures use the **page language's number format**: digit grouping and the decimals they were written with.

| Number | en | de | fr |
| --- | --- | --- | --- |
| `1500` | 1,500 | 1.500 | 1 500 |
| `98.5` | 98.5 | 98,5 | 98,5 |

Before 0.88 numbers were written without grouping (`1500`) in every language. Display Text is shown as typed.

## Styles (0.88)

The stored ids are unchanged; the display names say what each style is.

| Style (id) | Layout |
| --- | --- |
| Grid (`grid`, default) | Figures in even columns, centred. |
| Row (`inline`) | A compact, centred row that wraps on small screens. Good under a hero. |
| Cards (`cards`) | Each figure in its own card. |
| Brand Band (`highlighted`) | The figures on a band in the brand colour. |
| Divided (`divided`) | New. Figures side by side with thin lines between; one column with lines between on phones. |
| Side by Side (`split`) | New. Heading, introduction and buttons in a column beside a two-column block of figures; on phones the buttons follow the figures. |

- **Columns.** Settings › Layout › **Grid Layout** sets the columns (and gap and alignment) per device for Grid,
  Cards, Brand Band and Side by Side. Row and Divided keep their own flow.
- **Dark, brand and image sections.** Figures and divider lines follow the section's light text.

## Count Up (0.88)

Settings › Design › **Count Up** makes numbers count up from zero when they scroll into view (`umbfy-stats.js`).

- **Final figure.** The server's text is the last frame, so the figure always ends exactly as rendered, and as
  shown without script.
- **Screen readers** hear only the final figure; the moving digits are hidden from them.
- **No movement** under reduced motion, for Display Text, or for zero.
- **Format.** Digits keep their width while counting (`tabular-nums`), and use the page language's format.

```html
<p class="umbfy-stat__value" data-umbfy-stat-value="1500" data-umbfy-count data-umbfy-decimals="0" data-umbfy-suffix="+">1,500+</p>
```

## Markup (0.88)

```html
<ul class="umbfy-statistics__list umbfy-statistics__list--{style}">
  <li class="umbfy-stat">
    <span class="umbfy-stat__icon" data-icon="layers" aria-hidden="true"></span>
    <p class="umbfy-stat__value" data-umbfy-stat-value="1500">1,500+</p>
    <p class="umbfy-stat__label">Projects delivered</p>
    <p class="umbfy-stat__desc">…</p>
  </li>
</ul>
```

Side by Side wraps the intro and the list in `div.umbfy-statistics__split` > `div.umbfy-statistics__intro`.

## Upgrading to 0.88

- **Schema:** additive. Buttons (content), Count Up and Grid Layout (settings) are added to existing installs.
- **Visible change:** numbers of 1,000 and more gain digit grouping in the page language.
- **Markup:** the list carries `umbfy-statistics__list--{style}`. Overridden `Statistics/Default.cshtml` views keep
  their markup.
