# Content + Media

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.content-media` |
| Content alias | `umbfyContentMedia` (kit block type `textImage`) |
| Settings alias | `umbfyContentMediaSettings` |
| Variants | image-right (default), image-left, image-top, image-bottom, overlapping, contained, split-screen-right, split-screen-left, background |
| Rendering | `IMarketingMarkupRenderer.RenderContentMedia` + Razor partial (`Views/Partials/Umbfy/Components/ContentMedia/Default.cshtml`) |
| Layout rule | `ContentMediaLayout.For(variant, hasMedia)` |
| Theme | Active theme CSS + appearance tokens |
| Button Group | Under the body, in the copy (SK-06) |

See [MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md) for catalogue, validation, a11y and schema notes.

## Content

| Field | Alias | Notes |
| --- | --- | --- |
| Heading | `heading` | Heading editor: text, tag, eyebrow, weight, line. Always in the copy, beside or above its text. |
| Body | `body` | TipTap rich text (sanitised). |
| Image | `media` | Beside, above, below or behind the text depending on the style. |
| Image Alt Text | `mediaAlt` | Overrides the media item's alt text. Empty with no media alt = decorative. |
| Video | `video` | Since 0.83, optional. Uses the Media Source editor (video file, YouTube or Vimeo) and is shown instead of the image. |
| Buttons | `buttons` | Under the body. |

Settings: Style, Media Width (narrow / default / wide / full), and the shared Background, Spacing, Design, Visibility, Width & Alignment, Heading Style and Text Style.

The block renders when it has a heading, body text or media.

## Styles (0.83)

| Style | Layout | Phones |
| --- | --- | --- |
| Image Right | Copy left, media right (Media Width sets the media's share) | Copy, then media |
| Image Left | Media left, copy right | Media, then copy |
| Image Top | Media across the container, copy below at a readable width (follows Alignment) | Same |
| Image Bottom | Copy, then media across the container | Same |
| Overlapping | Media spans ⅔ of the row; a raised copy card overlaps its edge | Card rises over the bottom of the media |
| Contained Media | Like Image Right, with the media in a frame tinted from the text colour | Copy, then framed media |
| Split Screen — Image Right / Left | Media fills that half of the section up to the screen edge, full section height (`object-fit: cover`); copy in the other half | Media leads, edge to edge, then the copy |
| Image Background | Image covers the section; copy in a card that follows Alignment | Same |

- **Media Width:** narrow `.6fr`, wide `1.5fr` against the copy's `1fr` on whichever side the media is; Full stacks. Before 0.83, Narrow made the media wider under Image Left.
- **Cards** (Overlapping, Image Background) use the theme's surface colour scheme, so the copy reads over any image and on dark sections.
- **No media:** every style renders as a text section at a readable width.
- **Reading order** follows the style: media-first styles put the media first in the HTML. Split Screen media always comes first, since it opens the section on phones.

### Video

- **Video file:** `<video controls playsinline preload="metadata">`. It never autoplays.
- **YouTube / Vimeo:** an iframe with a click-to-play poster (`srcdoc`). The player loads only when the visitor presses play, also without JavaScript. The title is the Image Alt Text, or the heading.
- **Poster:** the video's own poster, else the Image, else the YouTube / Vimeo cover.
- **An Image picked in the Video field** stands in for an empty Image field.
- **Image Background** never plays a video behind text. It shows the Image, or the video's poster; with neither, it's a text section. Use the Hero's Video style for a moving background.

### Markup

```html
<section class="… umbfy-content-media--{style} umbfy-content-media--{columns|stacked|overlap|split-screen|background} [umbfy-content-media--media-first] umbfy-content-media--has-media|--no-media">
  <div class="umbfy-content-media__backdrop" aria-hidden="true"><img alt="" …></div>      <!-- Image Background -->
  <div class="umbfy-content-media__media">…</div>                                           <!-- Split Screen (outside the container) -->
  <div class="umbfy-container"><div class="umbfy-content-media__grid">
    <div class="umbfy-content-media__media">img | video | .umbfy-video iframe</div>        <!-- media-first styles -->
    <div class="umbfy-content-media__copy [umbfy-content-media__card umbfy-scheme umbfy-scheme--surface]">
      <header class="umbfy-section-header">…</header><div class="umbfy-richtext">…</div><div class="umbfy-btn-group">…</div>
    </div>
    <div class="umbfy-content-media__media">…</div>                                         <!-- copy-first styles -->
  </div></div>
</section>
```

## Style picker

Every style has its own description and thumbnail (`COMPONENT_LAYOUTS` in `Client/src/shared/variants.ts`). Image Right is now first in the list, matching the default.

## Upgrading to 0.83

- The Video field is added on upgrade. No content changes.
- Existing blocks keep their style. Visible changes:
  - the heading moves into the copy column on Image Left and Image Right;
  - Overlapping becomes a real overlap;
  - Image Top keeps the heading with its text;
  - Media Width Narrow under Image Left is now narrow.
- Sites that override `ContentMedia/Default.cshtml` keep their markup. Custom CSS that targeted `.umbfy-component--variant-*` on this block should be checked.
