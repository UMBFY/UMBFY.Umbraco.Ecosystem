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

> Known gap (pre-existing since 0.11): the site stylesheet's `.umbfy-btn { border: 1px solid transparent }` hides
> the theme's outline border, so built-in **Outline** buttons render without a visible border on websites while
> the picker preview shows one. Kept as is in 0.34.0 because changing it would restyle every existing website;
> theme-defined outline styles are not affected.
