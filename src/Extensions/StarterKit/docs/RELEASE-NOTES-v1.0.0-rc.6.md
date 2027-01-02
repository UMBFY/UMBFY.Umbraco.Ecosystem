# UMBFY Starter Kit 1.0.0-rc.6

The last V1 release candidate of the UMBFY Starter Kit for Umbraco CMS 17.x and 18.x: a complete website from the
backoffice, with schema, theme, blocks, header, footer and SEO, and no templates, controllers or CSS to write. If
nothing blocking is found in it, the next release is 1.0.0.

## What's new since 1.0.0-rc.5

**New blocks and options**
- **Hero Slider:** up to six heroes, shown one at a time, in five styles (Slide, Fade, Thumbnails, Thumbnails at
  the Side, Preview).
  - Every slide is a full Hero with its own design, background, Section style, buttons and form.
  - Arrows, dots and swipe, plus an optional automatic change with a pause button.
  - Videos play only on the slide that is showing.
  - Docs: `docs/packages/StarterKit/HERO-SLIDER.md`.
- **Card Background:** every block with Design & Motion except the Hero can put its content on a card with its own
  colour scheme, custom colour, gradient, image or video. Text, links and buttons follow the card. Empty keeps
  today's look.
- **Component Showcase, a page for every option:** `UMBFY:StarterKit:Showcase:AllOptions` (off by default) adds a
  page under each component for every background, panel look, setting and motion choice.

**Options that now do what they say**
- **Space inside** now works on 24 components, **Space between columns** on 20 and **Hover** on 11; before, these
  options did nothing there. The editor hides a choice that has nothing to act on.
- **A picked Section style's colours and buttons win** over the older "Theme colour" Background that the starter
  sites saved on most bands. A current Background choice still wins over the style (ADR-0034).
  - The style's button style reaches only the buttons left on Theme default, plus the components' own submit and
    Show buttons.
- **Hero backgrounds:**
  - A Background colour, scheme or gradient now tints the Hero's own photo or video instead of hiding it.
  - A Section style's gradient shows on the Hero.
  - Transparent keeps the photo.
  - Height Small, Medium and Large differ.
  - The Hero no longer moves when its image loads.

**Readability**
- **Headings and text are readable again** where they were dark on dark or light on light: panel looks on dark
  sections, CTA Banner panels, headings with a colour per level on coloured bands, testimonial stars and small
  text over bright photos.
- **The default dark layer over photos and videos** is 55%, the least that keeps white text at 4.5:1 contrast.
  Measurements: `docs/packages/StarterKit/OPTION-EFFECT-2027-01-01.md`.

**Showcase and package**
- **The showcase index and category pages** list the showcase's own pages, not the website's.
- **The showcase can be removed while Content Guard is installed.** The dashboard counts the links to it, asks
  you to confirm them, and respects a policy that blocks the delete.
- **The package icon** is the UMBFY brand icon.

Full details: [CHANGELOG.md](../CHANGELOG.md).

**Visible on existing sites.**
- A block whose starter content saved the older Theme colour, and which has a coloured Section style picked, now
  shows the style's colours.
- A block with Space inside, Space between columns or Hover already set changes look where it did nothing before.
- Heroes with their own photo or video and a Background colour show the photo tinted instead of covered.
- An installed Component Showcase keeps its pages. To get the new index lists, remove it and install it again.

## Requirements

- Umbraco CMS `[17.0.0,19.0.0)`.
- `UMBFY.Umbraco.Shared` `[1.2.0,2.0.0)` and `UMBFY.Umbraco.Hub` `[1.1.1,2.0.0)`, installed with the package.
  Both have been on nuget.org, unchanged, since rc.3.

## Upgrade

Install `1.0.0-rc.6` over rc.5 or any earlier version and start the site. The schema upgrade is additive (fixed
keys, nothing deleted) and runs once at startup: site builder stamp v63 to v66. It adds the Hero Slider element
and data types and the Card Background property and data type, and changes nothing else. The **Starter Kit
Installation** dashboard in Settings shows its status and can run it again.

## Publish

Owner's action. Tag `StarterKit/v1.0.0-rc.6` on `main` ([RELEASING.md](../../../../docs/publishing/RELEASING.md)).
Shared 1.2.0 and Hub 1.1.1 are already public, so nothing else has to be published first.
