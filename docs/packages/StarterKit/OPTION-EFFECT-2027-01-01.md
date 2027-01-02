# Does every option change what a visitor sees? 2027-01-01

`OPTION-REACH-2026-12-29.md` proves that every option value reaches the page's HTML. This pass asks the next question:
does it change the picture, and can the text still be read?

## Method

Measured in Chromium on a disposable Umbraco 18 host, over the Component Showcase with `AllOptions` on
(105 pages, 30 components, about 3,100 option examples).

1. **Effect.** For each example: the size, spacing, colours, borders, shadow, layout and text of every element in the
   block. Two values of one option with the same result count as "no effect". Run at 1920 px.
2. **Hover.** A real pointer over the first item of each example; the changed pixels are counted.
3. **Readability.** Contrast of every text against the pixels behind it, at 1280 and 390 px, in the five built-in themes and
   in one with a colour on each heading level. Page errors and horizontal overflow are recorded as well.

## Found and fixed

| Finding | Extent |
| --- | --- |
| Design & Motion › Space inside had no effect | 24 components |
| Design & Motion › Space between columns had no effect | 20 components |
| Design & Motion › Hover had no rule for the component | 11 components (and Tint could not be seen on Testimonials) |
| A Background colour, scheme or light gradient on a Hero with its own photo or video had no effect | Hero, Background and Video styles |
| Hero Height: Small, Medium and Large were identical | Centered with a picture |
| Headings with a colour per level were unreadable in a Section Container or Columns on a dark band, and on a CTA Banner's own band | themes that set those colours |
| Text over a bright photo with the default dark layer measured 3.2 to 4.4:1 | every component with a photo or video |
| Testimonial stars on a dark band: 2.2:1 | Testimonials |
| Card Grid › Bento left the tall first tile half empty | Bento |

## The same by design

- Colour schemes Page, Surface and Light are equal in a theme whose page is white.
- A Hero's Tinted and Inverted panels are equal once a Background is chosen: the Background paints the panel.
- CTA Banner's own band is the brand colour, so a panel look "on brand" equals the one without a Background.
- Hero Slider: the two Thumbnails styles have no dots, so "Arrows and dots" equals "Arrows".
- Image Gallery: Automatic is 4:3. FAQ › Allow Multiple Open and the map's Zoom act only when used.
- Page Listing: Newest and Oldest need pages with a date; pages without one keep their order.
- Site Map › Depth needs a website with deeper pages (the showcase is left out of site maps).
- Instagram Feed shows its "follow" link until an account is connected, so its spacing and shape were not seen here.

## Result after the fixes

No page errors and no horizontal overflow in 12 runs (six themes, two widths). No text below 3:1, apart from
measurement artefacts checked by eye: closed FAQ answers, code and tab labels scrolled out of view at 390 px, and HTML Embed pages whose
frame resizes while being measured. What remains between 3 and 4.5:1 is small text on colours picked for the
demonstration (a light yellow, a brand-to-accent gradient) and the category line of Case Studies › Text on Image.

## Not covered

Umbraco 17 in a browser (unit tests only), SQL Server, Safari and Firefox, and the editing experience of each option.
