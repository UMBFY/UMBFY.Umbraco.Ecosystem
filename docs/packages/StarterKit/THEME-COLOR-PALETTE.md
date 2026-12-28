# Theme Colour Palette: colour schemes (0.34.0, SK-08.12)

Blocks, cards and buttons pick a **colour scheme** instead of a raw colour. A scheme is a background with the text,
muted text, link, border and hover colours that belong to it, so whatever an editor picks stays readable.

## Built-in schemes (every theme)

`page`, `surface`, `soft`, `muted`, `light`, `brand`, `brand-secondary`, `accent`, `dark`, `success`, `warning`,
`error`. Each is derived from the theme's tokens (brand colours, surfaces, status colours), so a theme change
restyles everything that uses a scheme.

## Automatic foreground and WCAG 2.2 AA

`ColorSchemes.Derive(background, foreground?)`:

| Colour | Rule |
| --- | --- |
| Text | the given foreground, else the best of black/white; raised (same hue) until **4.5:1** against the background |
| Muted text | text mixed 30% towards the background, raised to **4.5:1** |
| Link | the theme's link colour if it reaches 4.5:1 on this background, else the text colour |
| Border | checked against **3:1** (decorative, non-blocking) |

Every scheme carries its checks (`pair`, `ratio`, `required`, `passes`, `blocking`); the Theme Designer and the
pickers show them. Built-in schemes on all kit themes pass AA (host check: ratios 5.0:1 – 18.9:1).

## Custom schemes

Up to **8** per theme, in the Theme Designer (recipe `palette.schemes`: `id`, `name`, `background`, optional
`foreground`). Ids are slugs (`^[a-z][a-z0-9-]{1,31}$`) and never collide with built-in ids.

## CSS contract

| Output | Where |
| --- | --- |
| `--umbfy-scheme-{id}-{bg,fg,muted,link,border,hover}` | per theme scope `[data-umbfy-theme="…"]` (theme CSS), plus dark-mode values when the theme has a dark palette |
| `.umbfy-scheme--{id}` | sets `--umbfy-s-*` from the scheme (site CSS for built-ins, theme CSS for custom ones) |
| `.umbfy-scheme` | applies `--umbfy-s-*`: background, text, links (not buttons), borders |

Theme stylesheets compiled with schemes get a new hash (compiler version 2); upgrade adds rules only.

## Design palette API

`GET /umbraco/management/api/v1/umbfy/starter-kit/design/palette?documentKey=&themeKey=` (content section
access) returns the schemes, button styles, text presets (with the theme's sizes) and fonts the editors offer.
Theme resolution matches the website (saved values, so a theme picked but not yet published is reflected):

1. `themeKey`, or the document itself when it is a Theme node;
2. the nearest page Theme (Layout tab) on the document or an ancestor;
3. the website's Theme node (Site Settings, or the settings the Home picks);
4. the theme the website selects with the Theme selector (a built-in brand theme such as Studio);
5. the default theme.

## Section surface colours

In Theme → Sections, the Base Content Section and named styles reuse the compact Heading colour control:
click the swatch to open the native colour picker, type a custom HEX value, or choose a theme swatch.
An eleven-step scale (50–950, with 500 representing the original colour) updates from the selected base.
Gradient start and end use the same control. Clear restores inheritance. A theme shade remains linked to its selected scheme, while a
custom shade retains its literal base. Explicit text colours still override the automatically derived foreground.

Native dropdown values retain their existing shape: a scheme id such as `brand`, a HEX value such as
`#2563EB`, or a reference such as `shade:brand:200` / `shade:#2563EB:200`. Only the derived schemes in use by
sections are emitted to the theme stylesheet; they do not take up custom scheme slots or appear in other
scheme pickers. Flat surfaces derive their readable foreground using the existing contrast engine; a gradient
can span both light and dark areas, so always check readability across the gradient.

The existing Section Style Colours data type is reconciled in place in the next schema stamp. No data type
key, document property, or previously stored scheme id is changed.
