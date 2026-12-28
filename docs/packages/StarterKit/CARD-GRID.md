# Card Grid

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.card-grid` |
| Content alias | `umbfyCardGrid` |
| Settings alias | `umbfyCardGridSettings` |
| Variants | standard,image-top,image-side,horizontal,featured,minimal,bento |
| Rendering | `IMarketingMarkupRenderer` + Razor partial |
| Markup | `<div class="umbfy-card-grid__items">` with `<article class="umbfy-card">` per item (not `ul`/`li`) |
| Theme | Active theme CSS + appearance tokens |
| Button Group | Reused where applicable (SK-06) |

See [MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md) for catalogue, validation, a11y and schema notes.

## Bento (0.105)

A tiled layout set by position, so editors never size cards by hand. On desktops (64rem and up) the grid has four
columns and repeats a pattern of six cards that fills exactly three rows: a large lead card (two columns, two
rows), a wide card, two tiles, then two wide cards. A grid that stops mid-pattern closes its last row (2, 3, 5 or
7 cards never leave a hole). A card given its own **Width** or **Height** keeps it and the pattern skips it.
Phones and tablets stack the cards in one even column. Measured on the QA host with 2 to 12 cards:
[evidence](evidence/2026-12-22-card-grid-bento.png).

## Card Settings (0.34.0, SK-08.12)

Each card in **Card Items** has its own settings element, `umbfyCardItemSettings`
(`a1000001-0008-4000-8000-0000000000b8`). Empty settings keep the grid's look.

| Tab | Field | Effect |
| --- | --- | --- |
| Design | Card Type | standard, icon, image, background-image, featured, horizontal, minimal (`umbfy-card--type-*`) |
| Design | Background | colour scheme, gradient or image of this card only ([BACKGROUND-PICKER.md](./BACKGROUND-PICKER.md)) |
| Design | Title Style / Text Style | element and look of title and description ([TYPOGRAPHY-PICKER.md](./TYPOGRAPHY-PICKER.md)) |
| Design | Border, Shadow & Hover | the Component Design editor applied to the card itself (panel style, border incl. dashed, corners, shadow, hover) |
| Layout | Image Position | top, start, end, background |
| Layout | Image Shape | auto, 16:9, 4:3, 3:2, 1:1, 3:4, 21:9 |
| Layout | Width / Height | columns / rows spanned on desktops; clamped to the grid's columns and 2 rows; phones always one card per row |

A background-image card without a chosen background gets the **Dark** scheme (white text on a dark overlay) so
its text stays readable. Card content also gained **Icon** and **Buttons** (with buttons the title is no longer a
stretched link); the Card Grid gained **Eyebrow** and **Buttons**.
