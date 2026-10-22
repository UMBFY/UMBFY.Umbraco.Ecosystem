# Starter Kit — v2 backlog

Work parked until v1 is complete. v1 focuses on making every component production-ready (one component at a time);
items here are deliberately **not** in v1. Each entry says what it is, why it was parked and what to check first.

## Hero

v1 ships nine Hero styles: Centered, Split (text left / right), Background, Minimal, Video, App Mockup,
Product Showcase (0.79) and Split with Form (0.80). Parked for v2:

| Idea | What it is | Notes before starting |
|---|---|---|
| Card over image | Copy in a raised card floating on a full-bleed photo or video | Overlaps the Component Designer's Card / Elevated look on the Background style (`HeroUsesPanelSurface`); decide whether this is a style or a documented combination first. |
| Collage / bento | Copy beside a 2–4 image mosaic | Needs a multi-image field (Media Picker, max 4) and crops per tile; responsive order on phones. |
| Offset / overlapping image | The shot breaks out of the band and overlaps the next section | Reuse the section overlap rules (SK-08.12.5); check the next block's top spacing. |
| Social proof row | Logos or a rating ("★ 4.9 from 2,000 reviews") under the buttons | Could reuse Logo Cloud items; keep it optional on every style rather than a new style. |
| Split with stats | Copy beside 2–4 key numbers | Reuse Statistics items; overlaps the Statistics block. |
| Rotating headline | One word of the heading cycles through a list | Needs JS, `prefers-reduced-motion` and screen-reader handling (announce the full list once). |
| Slider / carousel | Several hero slides | Accessibility and performance cost (LCP); most sites do better without — only if requested. |
| Countdown hero | Launch / event countdown in the Hero | The Countdown block already does this; consider a combined style only on demand. |
| Animated gradient / mesh background | Moving background without media | Theme Designer token work; reduced-motion fallback. |
| More embedded blocks | Other blocks in the Hero's Form slot (e.g. a booking widget) | The slot registry (`EmbeddedBlocks`) supports it; each block needs a card-friendly layout. |

Related follow-ups found while building v1 Hero styles:

- **Kits:** no starter kit uses Product Showcase or Split with Form yet; add them to the SaaS / Consultant kits and to
  the QA kit (every variant × property) when v2 starts.
- **Importer:** Block List items in kits cannot set their settings element (Grid blocks can), so a kit can't style a
  Hero's embedded form; extend `BuildList` if a kit needs it.
- **Upgrade time:** an element-type change (e.g. 0.80's Hero Form field) makes Umbraco refresh cached pages that use
  it; combined with a content migration in the same upgrade this was slow on a large SQLite site (see 0.80 CHANGELOG).
  Consider running content migrations before schema changes that touch widely used element types.

## Call to Action

v1 (0.81) gave each of the five existing styles its own layout. New styles parked for v2:

| Idea | What | Notes |
| --- | --- | --- |
| Card | The CTA as a raised panel on the page background instead of a full-width band | Check first whether the Component Designer's card / panel presets already give this look; add a style only if not. |
| Split — image left | Split with the image before the copy | Small: one layout flag in `CtaBannerLayout` and a picker thumbnail. |
