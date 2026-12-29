# UMBFY Starter Kit 1.0.0-rc.2

V1 release candidate of the UMBFY Starter Kit for Umbraco CMS 17.x and 18.x: a complete website from the
backoffice — schema, theme, blocks, header, footer, SEO — with no templates, controllers or CSS to write.

## What's new since 1.0.0-rc.1

- **The UMBFY backoffice branding comes with the Starter Kit** (login screen banner and logo, header logo). A site
  keeps Umbraco's own with `UMBFY:Hub:Branding:Enabled = false`, or its client's logo with Umbraco's
  `Umbraco:CMS:Content` images.
- **Saving a theme no longer loses its dropdown choices** (corners, shadows, heading scale, content width, button
  shape and the rest). The first start of rc.2 rewrites the values still there in the right form; choices already
  lost are not restored, so check each theme's choices and publish it.
- **Picking another design or palette asks before it replaces your changes**: Keep, Replace or Cancel, with a list of
  what changes.
- **Reset for theme colours**: one colour, a block or all of them back to the palette's or design's own.

**Upgrade from rc.1 if you installed it.** rc.1 (a pre-release) has none of these.

## Highlights

- **Starter Sites:** Content › Starter Sites creates a complete, published website from a kit and a theme in one
  click; Getting Started lists what each website still needs.
- **Theme Designer:** colours, typography, buttons (Base Button and named styles), sections (Base Content Section and
  named styles), motion and dark mode, with a live preview. Every Theme setting reaches the website.
- **Block library:** heroes, text, content and media, cards, features, statistics, testimonials, pricing, FAQ, tabs,
  team, process, case study, countdown, schedule, maps, Safe Embed, galleries, CTA and more, each with design variants
  and per-block design, spacing, alignment and responsive settings.
- **Multilingual websites** (opt-in), versioned asset URLs, consent-aware scripts, Rich Text toolbar, site search.
- **Licensing** verified offline (RS256); unlicensed content is hidden, never deleted.

## Fixes in this RC

Everything under 1.0.0-rc.2 and 1.0.0-rc.1 in [CHANGELOG.md](../CHANGELOG.md), including:

- Theme choice fields, the Base Content Section and Theme-default buttons now apply on every page.
- Run upgrade, Create website, Clone and the showcase finish even if the browser goes away.
- A site installed from NuGet now shows the UMBFY login screen and header logo; before, only the repository's own
  validation host did.

## Requirements

- Umbraco CMS `[17.0.0,19.0.0)`.
- `UMBFY.Umbraco.Shared` `[1.2.0,2.0.0)` and `UMBFY.Umbraco.Hub` `[1.1.0,2.0.0)`, installed with the package.

## Upgrade

From 0.x: install `1.0.0-rc.2` over the previous package and start the site. The schema upgrade is additive (fixed
keys, nothing deleted) and runs once at startup; the **Starter Kit Installation** dashboard in Settings shows its status and can run it again.

## Publish

Owner's action. Publish order: `Shared/v1.2.0` → `Hub/v1.1.0` → `StarterKit/v1.0.0-rc.2`, each tagged on `main`
([RELEASING.md](../../../../docs/publishing/RELEASING.md)). The release workflow refuses the Starter Kit until both
dependencies are on nuget.org.
