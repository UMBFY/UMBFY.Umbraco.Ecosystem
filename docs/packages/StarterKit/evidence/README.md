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

## What these runs found

- The breadcrumb picker's help line still listed only the three original looks; corrected.
- The page banner help claimed a trail placed in the banner would sit on the band and take its colour.
  The trail renders before the band in every placement, so the claim was wrong and the CSS written for
  it could never match. Both removed, and the picker's sketch no longer draws a trail on the band.

## Not covered here

The gradient angle dial and the per-style button hover fields live inside the theme's named Button
Styles collection, which these runs did not open. They are covered by unit tests
(`ButtonStyleTypographyTests`, `theme-designer.element.test.ts`) but have no browser capture yet.
