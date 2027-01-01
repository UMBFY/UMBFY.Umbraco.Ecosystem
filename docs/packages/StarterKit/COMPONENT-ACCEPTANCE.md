# Component acceptance (V1 issue #265)

Generated from the component registry. Do not edit by hand:
`UMBFY_UPDATE_GENERATED=1 dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests --filter ComponentAcceptance`.

[COMPONENT-MATRIX.md](./COMPONENT-MATRIX.md) says what exists; this says what is **proven**, one
row per registered variant. A case with no evidence reads PENDING — it is never left out.

- **Renders** — the real renderer produced markup carrying that variant's own
  `data-umbfy-variant`, on both Umbraco channels. Asserted, so this is always every row.
- **Showcase** — the Component Showcase puts that variant on a page a customer can open. Derived
  from the same plan as [SHOWCASE-ACCEPTANCE.md](./SHOWCASE-ACCEPTANCE.md).
- **Accepted** — both. Anything else says which half is missing and why.

- Components: **37**
- Variants: **191**
- Accepted: **164**
- Render but are not demonstrated: **27**
- PENDING: **0**

### Why a variant is not demonstrated

| Reason | Variants |
| --- | --- |
| site chrome — demonstrated by the site's own header and footer, not as a block | 25 |
| not a Block Grid component | 2 |

## The variants that are not demonstrated

All of them render; none is an unknown. They fall into two kinds, and #265 checked each:

1. **Site chrome** — header, footer, navigation, branding, breadcrumbs, social links. One header
   is in force at a time, chosen in Site Settings, so the showcase shows the site's own chrome on
   every page rather than stacking eight headers on one. Switch the variant in Site Settings to
   see another; the Theme Designer previews them.
2. **Button Group** — the shared button editor other components use for their own button fields.
   There is no `umbfyButtonGroup` element type, so it is not a block an editor adds to a page, and
   its catalogue description now says so. Its two designs are exercised wherever buttons appear.
#265 closed two mismatches between the registry and the schema rather than reporting them again.
The Columns component advertised a one-column and a four-column design that no block could store;
it now advertises the five ratios the two-column block really accepts, written to its own Column
Widths setting, plus the three-column design, demonstrated with the Three Columns block.
On the 0.106.0 release candidate the blocks also name that design in `data-umbfy-variant`, so the
browser pass can tell the six apart (RELEASE-GATES section 25).

## What this does not prove

Rendering markup is not the same as looking right. The browser pass (`04-component-render`) finds
every Accepted variant on a page on both channels, and `21-variant-gallery` takes a picture of each
for a person to review (RELEASE-GATES section 25). No row here claims a human has signed one off.

## navigation

| Component | Variant | Renders | Showcase | Result |
| --- | --- | --- | --- | --- |
| Branding | `default` (default) | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Breadcrumbs | `default` (default) | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Footer | `simple` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Footer | `multi-column` (default) | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Footer | `centered` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Footer | `compact` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Footer | `corporate` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Footer | `agency` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Footer | `minimal` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Footer | `product` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Footer | `campaign` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Header | `standard` (default) | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Header | `floating` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Header | `centered` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Header | `split` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Header | `minimal` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Header | `overlay` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Header | `landing` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Header | `navbar` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Navigation | `horizontal` (default) | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Navigation | `dropdown` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Navigation | `vertical` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Navigation | `mobile` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Navigation | `mega` | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |
| Social Links | `default` (default) | yes | no | Renders, not demonstrated — site chrome — demonstrated by the site's own header and footer, not as a block |

## cta

| Component | Variant | Renders | Showcase | Result |
| --- | --- | --- | --- | --- |
| Button Group | `default` (default) | yes | no | Renders, not demonstrated — not a Block Grid component |
| Button Group | `stacked` | yes | no | Renders, not demonstrated — not a Block Grid component |
| Countdown | `stacked` (default) | yes | yes | Accepted |
| Countdown | `inline` | yes | yes | Accepted |
| Countdown | `cards` | yes | yes | Accepted |
| Countdown | `minimal` | yes | yes | Accepted |
| Countdown | `banner` | yes | yes | Accepted |
| Countdown | `split` | yes | yes | Accepted |
| CTA Banner | `centered` (default) | yes | yes | Accepted |
| CTA Banner | `horizontal` | yes | yes | Accepted |
| CTA Banner | `split` | yes | yes | Accepted |
| CTA Banner | `full-background` | yes | yes | Accepted |
| CTA Banner | `compact` | yes | yes | Accepted |
| Pricing Table | `three-plans` (default) | yes | yes | Accepted |
| Pricing Table | `two-plans` | yes | yes | Accepted |
| Pricing Table | `comparison` | yes | yes | Accepted |
| Pricing Table | `compact` | yes | yes | Accepted |
| Pricing Table | `single` | yes | yes | Accepted |
| Pricing Table | `minimal` | yes | yes | Accepted |

## cards

| Component | Variant | Renders | Showcase | Result |
| --- | --- | --- | --- | --- |
| Card Grid | `standard` (default) | yes | yes | Accepted |
| Card Grid | `image-top` | yes | yes | Accepted |
| Card Grid | `image-side` | yes | yes | Accepted |
| Card Grid | `horizontal` | yes | yes | Accepted |
| Card Grid | `featured` | yes | yes | Accepted |
| Card Grid | `minimal` | yes | yes | Accepted |
| Card Grid | `bento` | yes | yes | Accepted |
| Case Studies | `grid` (default) | yes | yes | Accepted |
| Case Studies | `featured` | yes | yes | Accepted |
| Case Studies | `alternating` | yes | yes | Accepted |
| Case Studies | `compact` | yes | yes | Accepted |
| Case Studies | `overlay` | yes | yes | Accepted |
| Case Studies | `carousel` | yes | yes | Accepted |
| Logo Cloud | `static-grid` (default) | yes | yes | Accepted |
| Logo Cloud | `inline-row` | yes | yes | Accepted |
| Logo Cloud | `bordered` | yes | yes | Accepted |
| Logo Cloud | `muted` | yes | yes | Accepted |
| Logo Cloud | `marquee` | yes | yes | Accepted |
| Logo Cloud | `cards` | yes | yes | Accepted |
| Logo Cloud | `split` | yes | yes | Accepted |
| Page Listing | `standard` (default) | yes | yes | Accepted |
| Page Listing | `compact` | yes | yes | Accepted |
| Page Listing | `list` | yes | yes | Accepted |
| Page Listing | `featured` | yes | yes | Accepted |
| Page Listing | `minimal` | yes | yes | Accepted |
| Site Map | `tree` (default) | yes | yes | Accepted |
| Site Map | `sections` | yes | yes | Accepted |
| Site Map | `inline` | yes | yes | Accepted |
| Team | `grid` (default) | yes | yes | Accepted |
| Team | `cards` | yes | yes | Accepted |
| Team | `featured` | yes | yes | Accepted |
| Team | `compact` | yes | yes | Accepted |
| Team | `circle` | yes | yes | Accepted |
| Team | `list` | yes | yes | Accepted |
| Team | `split` | yes | yes | Accepted |
| Testimonials | `grid` (default) | yes | yes | Accepted |
| Testimonials | `single` | yes | yes | Accepted |
| Testimonials | `highlighted` | yes | yes | Accepted |
| Testimonials | `featured-card` | yes | yes | Accepted |
| Testimonials | `carousel` | yes | yes | Accepted |
| Testimonials | `masonry` | yes | yes | Accepted |
| Testimonials | `split` | yes | yes | Accepted |
| Testimonials | `minimal` | yes | yes | Accepted |

## content

| Component | Variant | Renders | Showcase | Result |
| --- | --- | --- | --- | --- |
| Code Block | `dark` (default) | yes | yes | Accepted |
| Code Block | `light` | yes | yes | Accepted |
| Code Block | `split` | yes | yes | Accepted |
| Content + Media | `image-right` (default) | yes | yes | Accepted |
| Content + Media | `image-left` | yes | yes | Accepted |
| Content + Media | `image-top` | yes | yes | Accepted |
| Content + Media | `image-bottom` | yes | yes | Accepted |
| Content + Media | `overlapping` | yes | yes | Accepted |
| Content + Media | `contained` | yes | yes | Accepted |
| Content + Media | `split-screen-right` | yes | yes | Accepted |
| Content + Media | `split-screen-left` | yes | yes | Accepted |
| Content + Media | `background` | yes | yes | Accepted |
| Accordion / FAQ | `single-column` (default) | yes | yes | Accepted |
| Accordion / FAQ | `two-column` | yes | yes | Accepted |
| Accordion / FAQ | `bordered` | yes | yes | Accepted |
| Accordion / FAQ | `minimal` | yes | yes | Accepted |
| Accordion / FAQ | `split` | yes | yes | Accepted |
| Accordion / FAQ | `numbered` | yes | yes | Accepted |
| Schedule | `list` (default) | yes | yes | Accepted |
| Schedule | `days` | yes | yes | Accepted |
| Schedule | `cards` | yes | yes | Accepted |
| Schedule | `compact` | yes | yes | Accepted |
| Schedule | `timeline` | yes | yes | Accepted |
| Statistics | `grid` (default) | yes | yes | Accepted |
| Statistics | `inline` | yes | yes | Accepted |
| Statistics | `cards` | yes | yes | Accepted |
| Statistics | `highlighted` | yes | yes | Accepted |
| Statistics | `divided` | yes | yes | Accepted |
| Statistics | `split` | yes | yes | Accepted |
| Tabs | `horizontal` (default) | yes | yes | Accepted |
| Tabs | `vertical` | yes | yes | Accepted |
| Tabs | `pills` | yes | yes | Accepted |
| Tabs | `boxed` | yes | yes | Accepted |
| Tabs | `segmented` | yes | yes | Accepted |
| Text Section | `default` (default) | yes | yes | Accepted |
| Text Section | `centered` | yes | yes | Accepted |
| Text Section | `narrow` | yes | yes | Accepted |
| Text Section | `split` | yes | yes | Accepted |
| Text Section | `columns` | yes | yes | Accepted |
| Text Section | `highlight` | yes | yes | Accepted |

## layout

| Component | Variant | Renders | Showcase | Result |
| --- | --- | --- | --- | --- |
| Columns | `two-equal` (default) | yes | yes | Accepted |
| Columns | `thirty-seventy` | yes | yes | Accepted |
| Columns | `seventy-thirty` | yes | yes | Accepted |
| Columns | `twenty-five-seventy-five` | yes | yes | Accepted |
| Columns | `seventy-five-twenty-five` | yes | yes | Accepted |
| Columns | `three-equal` | yes | yes | Accepted |
| Section Container | `default` (default) | yes | yes | Accepted |

## media

| Component | Variant | Renders | Showcase | Result |
| --- | --- | --- | --- | --- |
| Safe Embed | `contained` (default) | yes | yes | Accepted |
| Safe Embed | `wide` | yes | yes | Accepted |
| Safe Embed | `split` | yes | yes | Accepted |
| HTML Embed | `contained` (default) | yes | yes | Accepted |
| HTML Embed | `wide` | yes | yes | Accepted |
| HTML Embed | `split` | yes | yes | Accepted |
| Image Gallery | `grid` (default) | yes | yes | Accepted |
| Image Gallery | `masonry` | yes | yes | Accepted |
| Image Gallery | `featured` | yes | yes | Accepted |
| Image Gallery | `carousel` | yes | yes | Accepted |
| Image Gallery | `mosaic` | yes | yes | Accepted |
| Instagram Feed | `grid` (default) | yes | yes | Accepted |
| Instagram Feed | `carousel` | yes | yes | Accepted |
| Instagram Feed | `masonry` | yes | yes | Accepted |
| Map & Location | `split` (default) | yes | yes | Accepted |
| Map & Location | `split-reverse` | yes | yes | Accepted |
| Map & Location | `banner` | yes | yes | Accepted |
| Map & Location | `overlay` | yes | yes | Accepted |
| Map & Location | `stacked` | yes | yes | Accepted |
| Map & Location | `map-only` | yes | yes | Accepted |
| Video Embed | `responsive` (default) | yes | yes | Accepted |
| Video Embed | `contained` | yes | yes | Accepted |
| Video Embed | `split` | yes | yes | Accepted |
| Video Embed | `split-reverse` | yes | yes | Accepted |

## features

| Component | Variant | Renders | Showcase | Result |
| --- | --- | --- | --- | --- |
| Feature Grid | `icon-top` (default) | yes | yes | Accepted |
| Feature Grid | `icon-left` | yes | yes | Accepted |
| Feature Grid | `bordered` | yes | yes | Accepted |
| Feature Grid | `minimal` | yes | yes | Accepted |
| Feature Grid | `featured-first` | yes | yes | Accepted |
| Icon List | `vertical` (default) | yes | yes | Accepted |
| Icon List | `two-column` | yes | yes | Accepted |
| Icon List | `inline` | yes | yes | Accepted |
| Icon List | `checklist` | yes | yes | Accepted |
| Icon List | `grid` | yes | yes | Accepted |
| Icon List | `divided` | yes | yes | Accepted |
| Icon List | `split` | yes | yes | Accepted |
| Process | `numbered` (default) | yes | yes | Accepted |
| Process | `horizontal` | yes | yes | Accepted |
| Process | `vertical` | yes | yes | Accepted |
| Process | `cards` | yes | yes | Accepted |
| Process | `icons` | yes | yes | Accepted |
| Process | `alternating` | yes | yes | Accepted |
| Process | `split` | yes | yes | Accepted |

## heroes

| Component | Variant | Renders | Showcase | Result |
| --- | --- | --- | --- | --- |
| Hero | `centered` (default) | yes | yes | Accepted |
| Hero | `split-left` | yes | yes | Accepted |
| Hero | `split-right` | yes | yes | Accepted |
| Hero | `background` | yes | yes | Accepted |
| Hero | `minimal` | yes | yes | Accepted |
| Hero | `video` | yes | yes | Accepted |
| Hero | `app-mock` | yes | yes | Accepted |
| Hero | `showcase` | yes | yes | Accepted |
| Hero | `split-form` | yes | yes | Accepted |
| Hero Slider | `slide` (default) | yes | yes | Accepted |
| Hero Slider | `fade` | yes | yes | Accepted |
| Hero Slider | `thumbnails` | yes | yes | Accepted |
| Hero Slider | `thumbnails-side` | yes | yes | Accepted |
| Hero Slider | `preview` | yes | yes | Accepted |

