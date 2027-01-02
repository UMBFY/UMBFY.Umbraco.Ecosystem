# ADR-0034: Starter Kit: a coloured Section style replaces the older "Theme colour" background

- **Status:** Accepted (2027-01-02)
- **Date:** 2026-12-30
- **Scope:** Starter Kit
- **Amends:** [ADR-0022](0022-starterkit-design-resolution.md) (one exception to the level order)

## Context

ADR-0022 puts a block's own settings (level 5) above a named style such as a Section style (level 3): a block
that paints its own Background keeps the style's padding, frame and alignment and drops the style's colours.

The Background picker used to offer a "Theme colour" (`kind: semantic`). It is now marked "Older setting": colours
come from Section styles, and the picker only offers it again on a block that still holds it. The starter sites
were saved with it: on a Northwind site 75 of the 78 blocks that store a Background hold a Theme colour (15 CTA
Banners, 15 Sections, 11 Statistics, 9 Testimonials, 8 Process and more).

So on every starter block, picking a Section style with colours did nothing visible: the style's spacing applied,
its colours were dropped for the older value, and the editor was told to pick colours from Section style. Owners
reported it as "a custom section style selected on the CTA does not work".

Two more gaps showed when every block of a site was given a coloured style with a button style:

- a band's button style skipped every button left on Theme default, because the guard meant to leave a button's
  own named style alone (`:not([class*="umbfy-btn--umbfy-b"])`) also matched the Base Button class those buttons
  carry, while it restyled buttons the editor had set to Outline or Secondary;
- the CTA Banner and the Newsletter banner paint a brand band of their own (package CSS, level 1) that a Section
  style without the generic scheme class, or one with text colours only, did not replace.

## Decision

1. **One exception to the level order.** The older Theme colour Background (and the pre-0.67 free-text
   `backgroundToken` that stands in for it) gives way to a Section style picked on the block when that style
   paints colours of its own: a background scheme or hex, a gradient, or any text colour
   (`SectionStyleCatalog.PaintsColours`). Every current Background choice (colour scheme, gradient, custom colour,
   image, video, Transparent) still wins, as ADR-0022 says. "Theme default" (the Base Content Section) and a style
   that sets only spacing, frame or alignment leave the older colour in place.
2. **Built-in bands step aside for a coloured style.** The renderer adds `umbfy-section-colours` to a block whose
   picked style paints its colours (and is not overruled by the block's own Background). The CTA Banner's and
   Newsletter banner's brand band and button inversion exclude it, as they already exclude `umbfy-has-bg`.
3. **A band's Buttons reach Theme default buttons only.** The style's button style is compiled for
   `.umbfy-btn.umbfy-btn--umbfy-button-default` under the band. A style picked on the button (built-in or the
   theme's) is a level-5 choice and keeps its look. A component's own action button (form submit, Search, an
   embed's Show button) uses the Theme default classes (`StyleRegistry.ThemeDefaultButtonClasses`), so it follows
   the theme's Base Button and a band's button style too. On a brand band a Theme default button is inverted like
   Primary.
4. **A dark hex band is a dark surface.** The scheme generated for a hex Section style background carries the
   colour in its id; a dark one adds `umbfy-on-dark` like the built-in dark schemes.

## Consequences

- No stored value changes and no schema step runs. The change is in rendering only, so it reaches published pages
  on upgrade without re-editing; it can be undone by choosing Theme default for the Section style.
- A site that combines an older Theme colour with a coloured Section style on the same block changes appearance:
  the style's colours show where the older colour showed before. That is what the editor asked for when picking
  the style, and the Background editor now says so on blocks that still hold the older value.
- A band's button style no longer restyles a button an editor set to Outline, Secondary, Ghost or Text link; it now
  restyles the Theme default buttons it previously missed.
- Form, Search and embed buttons now carry the Base Button class: a theme that edited its Base Button sees those
  buttons follow it, as the other Theme default buttons already did.
- The Background editor's "Theme" tile says "Brand colour, or the Section style's" on the CTA Banner and notes the
  Banner style on the Newsletter, where "Page background" was not true.
