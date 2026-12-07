# Image Gallery and Video (0.92)

| Component | Content alias | Settings alias | Layout rule | Styles (ids unchanged) |
| --- | --- | --- | --- | --- |
| Image Gallery | `umbfyImageGallery` (items `umbfyGalleryItem`) | `umbfyImageGallerySettings` | `GalleryLayout` | grid, masonry, featured, carousel, mosaic |
| Video | `umbfyVideoEmbed` | `umbfyVideoEmbedSettings` | `VideoLayout` | responsive, contained, split, split-reverse |

Both render through `IMarketingMarkupRenderer`. Schema changes are additive and aliases are unchanged. Content saved
before 0.92 renders in the same style, and video links typed before 0.92 keep playing.

## Image Gallery

| Style | Name | What it does |
| --- | --- | --- |
| `grid` | Grid (default) | Images of one shape in even columns: two on phones, as many as fit from tablets. |
| `masonry` | Masonry | Each image keeps its own shape, in columns like a pinboard. |
| `featured` | Featured First | First image across the row on phones; two columns × two rows from tablets. |
| `carousel` | Carousel | One row that scrolls sideways, with previous / next buttons (shared `umbfy-carousel.js`). |
| `mosaic` | Mosaic *(new)* | Groups of five: one large tile, four small ones; the large tile switches sides each group. Captions sit on the image. |

### New fields

- **Open in Lightbox** (`enableLightbox`; renamed from "Open Images Full Size").
  - A click shows the image large over the page, in a native modal `<dialog>`.
  - It has previous / next buttons, arrow keys, Home / End, swipe, the caption and an "n / total" counter.
  - **Keyboard:** focus starts on Close, stays in the dialog, and returns to the image clicked. Esc or a click on the
    backdrop closes it.
  - **Links:** each image links to a version resized to 1920px (never the camera original), so it still works without
    JavaScript. Ctrl / Cmd / middle click keep the browser's own behaviour.
  - **Script:** `umbfy-lightbox.js` is loaded by `@Html.UmbfyScripts()` and does nothing on pages without a gallery.
- **Image Shape** (settings, `imageShape`): the shared visual picker used by the Image block.
  - Choices: Auto (landscape 4:3), Wide 16:9, Cinema 21:9, Photo 3:2, Classic 4:3, Square, Portrait 3:4.
  - Masonry ignores it (each image keeps its own shape), and so does Mosaic (it fills its tiles).
- **Buttons** (content), e.g. "See more on Instagram".
- **Grid Layout** (settings): columns, gap and alignment per device for Grid, Featured First and Masonry.
  - Mosaic keeps four columns (two on phones) so its groups tile exactly.
  - Featured First needs two or more columns.

### Images

Images use their real width and height, plus a responsive `srcset` (the large tile gets a larger `sizes`). An image
without alt text is decorative (`alt=""`), never named after its file.

## Video

| Style | Name | What it does |
| --- | --- | --- |
| `responsive` | Full Width (default) | Player across the container, under the heading and description. |
| `contained` | Centred | A narrower player (48rem) in the middle. |
| `split` | Text Beside *(new)* | Heading, description and buttons on the left, the video on the right (above it on phones). |
| `split-reverse` | Video First *(new)* | The video on the left, the text on the right. The text still comes first in the markup and on phones. |

### The Video field

**Video** (`sourceUrl`) now uses the **UMBFY - Video Source** data type. This is the Media Source editor, limited to a
video file, YouTube or Vimeo.

- **Video file:** pick an `.mp4` or `.webm` from Media. It plays in the native player
  (`<video controls playsinline>`).
  - With a poster, `preload="none"`: nothing downloads until play.
  - Without a poster, `preload="metadata"`.
- **YouTube / Vimeo:** an allow-listed, sandboxed iframe (YouTube via `youtube-nocookie.com`).
  - With a poster, a click-to-play poster page loads the player only when the visitor presses play.
  - With no poster set, the provider's cover image is used.
- **Poster:** the block's own **Poster** field. The editor's poster picker is hidden on this data type
  (`"poster": false`).
- **Old links:** a plain link stored before 0.92 is read by both the editor (it pre-selects YouTube / Vimeo / Video file)
  and the renderer.
  - No content migration is needed; values are rewritten as JSON the next time an editor saves the block.
  - A plain link to a file must be `https://` or start with `/` (on this site), and end in `.mp4` or `.webm`.
- **Upgrades:** the field moves only while it is still on the package's text box; a site's own data type is kept.

### New fields and fixes

- **Description** and **Buttons** (content). Intro Text Style is back in the Design tab: it was retired in 0.70 when
  Video had no introduction.
- **Fix:** the player's accessible name is the video's alt text, else the heading, else "Video". Before 0.92 a video
  without a heading had an empty iframe `title`. Content + Media gets the same fallback.

## Data type settings (Media Source editor)

| Setting | Values | Effect |
| --- | --- | --- |
| `kinds` | comma list of `image`, `video`, `youtube`, `vimeo` | Types offered; all when empty. |
| `poster` | `false` | Hides the poster picker (the block has its own). |
