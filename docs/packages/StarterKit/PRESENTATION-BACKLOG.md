# Presentation backlog (parked)

Parked on 2026-12-22 at the owner's decision: not V1 scope, not started. Every item here changes the
component schema, which moves the schema stamps and re-opens release gates 8-14 that are green today, so
none of it belongs in 0.104.0.

This page exists so the audit behind it is not repeated. It records what the package **already** does, so a
later session adds only what is missing.

## What the package already has

| Area | Today |
| --- | --- |
| Per-block design (`ComponentDesign`) | Preset, border, radius, shadow, margin, density, column gap, hover, overlap (+ size, mobile), responsive visibility |
| Per-block motion | Entrance animation `fade`, `slide-up`, `slide-left`, `slide-right`, `scale`, `stagger`, with duration, delay, easing and trigger; `parallax` at `subtle`, `medium`, `strong`; one engine (`UmbfyMotion`, `umbfy-motion.js`), `prefers-reduced-motion` respected |
| Theme | Colour tokens, typography by HTML tag, one spacing scale, shapes, layout, Section Style and Button Style registries, native theme tabs (ADR-0020) |
| Button styles | Base, scheme, shape, size, case, weight, text/background/border colours, hover colours, gradients and hover gradients with angle, border width, font, letter spacing, icon size and gap, mobile size |
| Content | 36 components, 185 variants, 5 starter sites (blank, agency, consultant, local-business, saas), page layouts default / narrow / wide / full |
| Extensibility | Developer-registered Razor layouts, CSS and documented design tokens (#438); section and item anchor `id`s |

## What is missing, in the order worth building

1. **Section Nav (anchor navigation).** Anchor `id`s exist; nothing renders an in-page nav. Wants: sticky or
   floating jump links, scrollspy on the current section, smooth scroll offset by the header's height, a
   mobile dropdown, and the Anchor field surfaced on every section rather than on a few.
2. **Button motion.** Colour and gradient are rich, motion is absent. Wants: hover and press motion presets
   (lift, sheen sweep, icon slide, border draw, pulse) as a Button Style field, so every button inherits one,
   with focus-visible treated like hover and reduced motion respected.
3. **Layered parallax.** Parallax is one background at one depth. Wants: 2-5 image layers at independent
   speeds and offsets, optional pointer depth, no second animation engine, off under reduced motion, and a
   sensible still image on mobile.
4. **Ready-made pages, not only ready-made sites.** The largest piece, and the one behind "install, pick a
   style, done": add a page from a ready-made layout — landing, product launch, event, pricing, webinar,
   coming-soon — assembled from components that already exist and rendered through the active theme, so it
   takes the site's colours without duplicating theme CSS. Same ownership rules as the Component Showcase:
   never overwrite a page the customer has edited.
5. **Look packs.** Theme presets switch the theme; switching a page's section styles and effects together
   (for example "Bold", "Editorial", "Soft") is not one action yet.

Items 1 and 2 are self-contained and could ship first; 3 then 4; 5 last, because it is worth designing once
1-4 exist.
