# Hero

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.hero` |
| Content alias | `umbfyHero` |
| Settings alias | `umbfyHeroSettings` |
| Category | Heroes and introductions |
| Purpose | Introductory section with heading chrome, typed media, and button group |

One Hero block has one heading and one media item. To show several heroes one at a time, use the [Hero Slider](HERO-SLIDER.md), whose slides are Hero blocks.

## Content fields (0.47 / schema v11)

| Property | Type | Notes |
| --- | --- | --- |
| Heading | Heading Editor | Compact preview + one **Heading Settings** accordion (tag chips, typography, eyebrow, line, width, align) |
| Description | Rich Text | Optional supporting copy |
| Supporting text | text | Optional |
| Media | Media Source | Image / video file / YouTube / Vimeo — one item |
| Buttons | Button Group | 0–3 via `ButtonGroupAppearance.HeroDefaults` |

Legacy fields (eyebrow textbox, media picker, mediaAlt, videoUrl, headingLevel, mediaUrl) remain on **Advanced** so existing content keeps rendering.

### Heading chrome

Stored on the Heading JSON value (PE alias unchanged):

| Key | Values | Front-end |
| --- | --- | --- |
| `text` | string | Heading copy |
| `element` | `h1`–`h6` \| `p` | Semantic tag (independent of size). A page keeps one `h1`: a Hero that is not the page's first block renders `h2` instead (same size) |
| `eyebrow` | string | `.umbfy-hero__eyebrow` (hidden when position is `none`) |
| `eyebrowPosition` | `top` \| `bottom` \| `none` | Order relative to title |
| `eyebrowAlign` | `start` \| `center` \| `end` | Aligns heading, eyebrow and line |
| `weight` | `s` \| `m` \| `l` \| `d` | Small / Medium / Large / Display |
| `line` | `none` \| `top` \| `bottom` \| `eyebrow-top` \| `eyebrow-bottom` | Short decorative rule |
| `lineWidth` | `s` \| `m` \| `l` | 40 / 80 / 120px (`--umbfy-heading-line-*`) |

Block Grid labels use UFM `Hero: ${heading.text || 'Untitled'}` so the sidebar title shows heading text, not `[object Object]` (Heximal/UFM does not support `?.` or `typeof`).

### Media Source kinds

| Kind | Required | Optional |
| --- | --- | --- |
| Image | Media picker (`mediaKey`) | Alt |
| Video file | Media picker (`.mp4` / `.webm`) | Alt, poster media picker |
| YouTube | Share / watch URL | Poster media picker (else YouTube cover) |
| Vimeo | Page / player URL | Poster media picker (recommended — no public cover fallback) |

Image / video / poster use Umbraco’s media picker. Share links stay as text for YouTube / Vimeo. Embeds resolve through `VideoEmbedValidator` (https YouTube/Vimeo only).

## Settings

Variant, layout, text alignment, content width, background, overlay, media position, section spacing, container width, responsive overrides (SK-03 appearance contracts).

## Variants

| Id | Description |
| --- | --- |
| `centered` | Centered text and actions (default) |
| `split-left` | Text left, media right |
| `split-right` | Media left, text right |
| `background` | Text over media background |
| `minimal` | Compact text-only |

One canonical `HeroContent` / `HeroSettings` pair; variants are settings, not duplicated models.

## SEO & media

- Configurable heading tag via Heading Editor (avoid duplicate page H1 when inappropriate)
- Does not duplicate page SEO metadata
- Image alt handling; LCP-friendly priority for above-the-fold media (`PrioritizeImage`)
- Avoid indiscriminate lazy-loading of the main hero image

## Design tab (settings)

| Field | Notes |
| --- | --- |
| Height | Layout › Height: Small / Medium / Large / Fit to viewport — sizes the floating panel (panel look) or the full section band |
| Design & Motion | Panel look (Card / Elevated / Inverted), spacing, animation, effects |
| Section style | A band style from the theme. Its colours or gradient paint the band (the panel with Card / Elevated / Inverted). Over the hero's own Content media, a dark style tints the photo or video |
| Background | Style › Background (image/colour/overlay) — contrast for text on media. Wins over the Section style's colours; on the Background variant its image also replaces the Content image. A colour, scheme or gradient tints that media instead: a dark one under light text, a light one with dark text. A light colour scheme on an image gives a light layer with dark text |

**Not on Hero (0.59+):** Text Colour, Heading Style, and Intro Text Style were removed from Hero Settings. Use **Content › Heading Editor** for heading look; Background/overlay handles readable contrast on photo/video. Other blocks still have those Design fields.

**Panel + media (0.57+ / 0.58+):** with Card / Elevated / Inverted and Width not Full, background colour / image / video paint `.umbfy-hero__inner` (`umbfy-hero--panel-surface`). Outside the card is the page background. Full width keeps the full-section band. With video/image, the panel fill stays transparent/dark so media is visible; unmute is top-right of the panel.

## Theme / CSS

Assets: `theme-css`, `component:hero`, `component:button-group`. Classes such as `umbfy-btn--primary` / `umbfy-btn--outline`. Heading chrome and `.umbfy-hero__embed` live in `umbfy-site.css`.

## Accessibility

Semantic section, heading hierarchy, button group as links for navigation actions, focus styles; iframe title from media alt when embedding.

## Example

Block Grid on `umbfySk06DemoPage`; smoke via `/__umbfy/validation/foundation-components/smoke`.
