# ADR-0023: Starter Kit culture variation is opt-in and one-way

- **Status:** Proposed
- **Date:** 2026-12-24
- **Scope:** Starter Kit

## Context

Up to 0.105, no Starter Kit document or element type varied by culture. Rendering already followed cultures: the header's language switcher, `lang` on `<html>` and the Getting Started checklist read a page's cultures. But the only way to build a multilingual website was one website per language, with separate Homes and domains.

The V1 audit called this out: multilingual sites are ordinary agency work, and changing variation after customer sites exist costs more than before. The owner decided on an **opt-in setting, shipped before V1**.

ADR-0011 makes schema changes additive: nothing deleted, keys fixed. Changing a type's variation deletes nothing, but it does change the shape of stored data. Umbraco moves invariant values to the default language when a type starts to vary, and merges them back if it stops.

## Decision

1. **`UMBFY:StarterKit:Multilingual:Enabled`, off by default.**
   - When it is on, the next start makes five types vary by culture: Home, Page and Article, and the SEO and Navigation compositions.
   - The option is part of the schema stamp, so turning it on re-runs the schema steps once.
2. **What varies is what a translator changes:**
   - the name;
   - the page content (the whole Block Grid, so each language has its own blocks);
   - Page Title, Description and Extra Structured Data;
   - Menu Title;
   - an article's Summary, Article Text and Extra Blocks.

   Pictures, dates, switches, layouts, the page type for search engines and the Site Settings link stay shared. Element types stay invariant, because a block belongs to one language's grid.
3. **One-way.**
   - The step only turns variation on. A type that already varies is left alone, as the site's own choice.
   - Turning the option off changes nothing, because going back would merge every translation into one value.
   - A site's own document type that composes SEO or Navigation is made to vary too, since Umbraco requires it. Its own properties are untouched, and the change is logged.
4. **The package writes in the default language.**
   - The starter-site import, the Component Showcase and website copies write names and values through `CultureContent`.
   - On a type that varies, they go to the default language. On an invariant type, nothing changes.
5. **Search engines see the languages:**
   - a page published in two or more languages carries `<link rel="alternate" hreflang>` for each of them;
   - `/sitemap.xml` lists each language's pages, each with its own URL.

Settings, menus, headers, footers and themes stay invariant in this step. A per-language header or footer is either a separate menu node per language, which already works, or a later step.

## Consequences

- An existing single-language website keeps its content: its values become the default language's, and it renders the same.
- **Measured:** 52 pages, identical text and blocks, on 0.105.0 with the option turned on.
- A website that turns the option on cannot turn it off again through the package. Undoing it is a manual change in Umbraco, which merges each property's translations into one value.
- New code that writes Home, Page or Article values has to go through `CultureContent`. A plain `SetValue(alias, value)` throws on a type that varies.
