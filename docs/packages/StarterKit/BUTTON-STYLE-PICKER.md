# Button Style Picker

Picks one of the **theme's button styles**, a size and "full width on phones". Colours, corners, hover, focus
and disabled states come from the theme, so changing the theme restyles every button.

| Field | Values | Output |
| --- | --- | --- |
| `variant` | built-in style id or a theme style id | `umbfy-btn--{id}` (theme styles also get `umbfy-btn--primary` as base) |
| `size` | `small`, `medium`, `large` | `umbfy-btn--{size}` |
| `fullWidthMobile` | `true` | `umbfy-btn--full-mobile` (100% width below 40rem) |

Built-in styles: **Primary** (brand scheme), **Secondary** (soft scheme), **Outline**, **Ghost**, **Text link**,
**Destructive** (error scheme, new in 0.34.0).

Theme styles (up to 6 per theme) are defined in the Theme Designer, see
[THEME-DESIGNER.md](./THEME-DESIGNER.md#colour-schemes-and-button-styles-0340). A style id that the page's theme
does not define renders as Primary, and the picker says so.

The picker previews each style with the page's theme colours. Link destination stays separate content
([BUTTON-GROUP.md](./BUTTON-GROUP.md)).

> 0.87: built-in **Outline** buttons show the theme's outline border on websites, as the picker preview does. The site
> stylesheet's `.umbfy-btn { border: 1px solid transparent }` hid it from 0.11 to 0.86; a
> `.umbfy-btn.umbfy-btn--outline { border-color: var(--umbfy-button-outline-border, currentColor) }` rule now restores
> it. Other variants are unchanged: their border matches their background. Theme-defined styles still win.
