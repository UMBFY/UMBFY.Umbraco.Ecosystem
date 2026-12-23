# Browser evidence

Screenshots taken against a real Umbraco 18 host (SQLite, blank starter site + Component Showcase),
signed in to the backoffice, at the dates in the file names. Each one is a capture of the running
product, not a mock-up. Re-take them after a change to what they show.

| File | What it proves |
| --- | --- |
| `2026-12-22-site-website-tab.png` | Site Settings › Website: the **Page Title Banner Look** picker with its five looks drawn (Plain selected), and the Breadcrumb Style picker with **Buttons** and **Floating card**. Both carry their help text. |
| `2026-12-22-theme-fonts-library.png` | Theme › Fonts: the font specimen picker with the **This theme** filter and the note that a face in the theme's Font Library becomes pickable here by name. |
| `2026-12-22-brand-banner-breadcrumb-buttons.png` | The front end after choosing **Brand band** and breadcrumb **Buttons** in the backoffice and publishing: the band renders in the brand colour with inverse text, the trail as outlined steps with the current page filled. A real round trip, not a CSS preview. |
| `2026-12-22-dark-banner.png` | The same with **Dark band**. It also records where the trail sits: above the band, not on it. |
| `2026-12-22-button-style-gradient-dial.png` | Theme › Buttons › Add Button Style, on the Gradient tab: the panel titled with the style's name, both gradient ends picked from the theme's swatches, and the angle turned to 45° on the dial, with **Follow the theme** to clear it. Created and published: the theme stored `gradientAngle: 45` and the site's theme CSS served `linear-gradient(45deg,#2563eb,#18387d)` for that style. |

| `2026-12-22-ready-palettes.png` | Theme › Colours after picking **Forest**: the twelve ready palettes, the picker saying the colours are Forest's, and the Primary field filled with `#2F6B3A`. Published: the theme stored `colorPalette: forest` and the site's theme CSS served `--umbfy-color-primary:#2F6B3A` and `--umbfy-color-background:#FBFCF8`. |

| `2026-12-22-card-grid-bento.png` | Card Grid › Bento with seven cards at 1280px, from the renderer's own markup and the site CSS: lead 2×2, wide, two tiles, two wide, and the seventh card closing its row. Measured as well with 2, 3, 4, 5, 6 and 12 cards (no empty cells) and at 390px (one even column). |

| `2026-12-22-live-theme-swatches.png` | Theme › Colours › Primary after picking **Rose**, not saved: the swatches are Rose's colours and their lighter and darker variations. The same live colours appeared in the colour fields inside a Button style. |
| `2026-12-22-live-scheme-cards.png` | The Button style's colour scheme cards after picking **Rose**, not saved: Brand, Brand secondary, Accent and the surfaces are Rose's, with contrast recalculated. The saved theme stayed Forest (`colorPrimary #2F6B3A`). |

## What these runs found

- The breadcrumb picker's help line still listed only the three original looks; corrected.
- The page banner help claimed a trail placed in the banner would sit on the band and take its colour.
  The trail renders before the band in every placement, so the claim was wrong and the CSS written for
  it could never match. Both removed, and the picker's sketch no longer draws a trail on the band.

- Opening the Button Styles collection found two more. Every block in the theme's four collections
  (button styles, section styles, fonts, type roles) was labelled with the AngularJS `{{alias}}` form,
  which Umbraco 18 prints as it stands, so the panel read "Add {{buttonName}}". They now use UFM's
  `{=alias}`, and the label reconciliation already in the data type installer carries that to existing sites.
- The gradient angle, on button styles, section styles and the Sections tab's base style, was a bare
  number box. The dial existed, but only inside the Theme Designer editor, which no property shows any
  more. It is now its own property editor (`Umbfy.StarterKit.PropertyEditorUi.AngleDial`) over the same
  `Umbraco.Integer` value, so a stored angle keeps its meaning. A v23 to v25 upgrade of this host moved all
  three fields onto it, checked in the database, not only in the screenshot.
- The angle reaches the CSS only when both gradient ends are set, which is what the field's help says.

## Not covered here

The hover gradient and the hover colours on the Colours tab were seen in the panel but not set and
published in this run; their CSS is covered by unit tests (`ButtonStyleTypographyTests`). The dial's face
draws a fixed sample gradient, not the style's own two colours.
