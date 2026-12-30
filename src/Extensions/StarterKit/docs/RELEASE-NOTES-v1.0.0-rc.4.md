# UMBFY Starter Kit 1.0.0-rc.4

V1 release candidate of the UMBFY Starter Kit for Umbraco CMS 17.x and 18.x: a complete website from the
backoffice — schema, theme, blocks, header, footer, SEO — with no templates, controllers or CSS to write.

## What's new since 1.0.0-rc.3

rc.4 fixes what a check of every backoffice option found. On rc.3, each value of each component, page and site
setting (7,861 changes) was saved, published and compared on the website at 1440, 768 and 390 px, on Umbraco 17
and 18.

**Readable on every background**
- **Design & Motion › Look › Inverted** left text unreadable on 62 of 384 components (accordion questions, card
  text, schedule times, tabs, links). An Inverted panel is now treated as a dark surface.
- **CTA Banner:** the intro line on a Card, Elevated or Tinted panel and with Float overlap; white text left on the
  page with a Transparent background (the Newsletter banner too); a Link heading colour on a Brand band.
- **Icons and star ratings** on Brand, Accent and status bands (Icon List, Map, Testimonials), and the **Map**
  placeholder on dark bands.

**Phones**
- **Grid Layout** with only a desktop value put 3 to 6 columns on a phone. A phone without its own column count now
  shows one column; a phone value still wins.
- The **Pricing Table** comparison and **Countdown › Inline** no longer push the page sideways.

**Backoffice and layout**
- **Countdown › Units** showed seven broken choices; it now offers four ("Days to seconds" … "Days only").
- **Header › Split** no longer puts the logo over a long menu on screens from 1024 px.
- **Component Showcase:** the Parallax and CTA Banner demonstrations show their images on new sites.

Full details: [CHANGELOG.md](../CHANGELOG.md).

**Visible on existing sites only where an editor chose these options.** On an Inverted panel, and on a dark band
that is not a colour scheme, accents that used the link colour (selected tab, FAQ numbers, timeline times) take the
band's text colour. A grid with Grid Layout but no phone columns shows one column on phones. A countdown that stored
one of the broken Units values shows every unit until a unit is chosen again. Showcase pages created before rc.4
keep their empty Parallax bands: choose an image in their Background setting.

## Requirements

- Umbraco CMS `[17.0.0,19.0.0)`.
- `UMBFY.Umbraco.Shared` `[1.2.0,2.0.0)` and `UMBFY.Umbraco.Hub` `[1.1.1,2.0.0)`, installed with the package
  (both already on nuget.org; unchanged since rc.3).

## Upgrade

Install `1.0.0-rc.4` over rc.3, rc.2, rc.1 or any 0.x version and start the site. The schema upgrade is additive
(fixed keys, nothing deleted) and runs once at startup: it updates the Countdown Units labels and adds nothing
else. The **Starter Kit Installation** dashboard in Settings shows its status and can run it again.

## Publish

Owner's action. Tag `StarterKit/v1.0.0-rc.4` on `main` ([RELEASING.md](../../../../docs/publishing/RELEASING.md));
Shared 1.2.0 and Hub 1.1.1 are already public, so nothing else goes first.
