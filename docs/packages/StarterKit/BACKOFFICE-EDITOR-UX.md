# Backoffice Editor UX

Element Types use Umbraco **tabs** (`PropertyGroupType.Tab`):

| Tab | Typical fields |
|---|---|
| Content | **Heading** (Heading Editor — includes eyebrow chrome), description/body, media / Media Source, **Buttons** |
| Items | Block List collections (features, cards, FAQ, team, …) — not section CTAs |
| Design | Variant, background, typography styles, Component Design |
| Layout | Alignment, spacing, grid layout |
| Responsive | UMBFY Responsive Settings |
| Tracking | UMBFY Tracking Settings (buttons) |
| Advanced | Legacy JSON/URL fields, interaction ids |

## Constant Content tab (SK-08.15)

Every marketing section shares the same Content order where those fields exist:

1. **Heading** — UMBFY Heading Editor (compact live preview + one Heading Settings accordion). Eyebrow is inside Heading (legacy Content eyebrow moved to Advanced).
2. Description / introduction / body
3. Other content fields (media / Media Source, columns, …)
4. **Buttons** — Button Group under the heading and description (Appearance Size/Shape/Icon Position use visual chips)

List collections stay on **Items**. Settings (variant, background, Design & Motion) stay on Design / Layout / Responsive.

Editors should not need to author raw JSON for new content. Legacy fields remain visible under Advanced for migration/rollback.

## Theme Designer & Component Designer (0.39–0.40)

- **Theme Designer** defaults to **Simple**: brand colours, fonts, type size/weight, spacing, corners /
  buttons / shadows, layout and motion intensity. Switch to **Advanced** for colour schemes, button /
  text style libraries, per-element shape overrides, motion fine-tune, font hosting and token import.
  Simple/Advanced is remembered in the browser. Readability checks sit in a collapsed details block
  (opens when something fails); the green AA banner stays in the header. Advanced Colours uses
  Brand · Schemes · Buttons · Text styles sub-tabs.
- **Component Designer** (Design & Motion): Style opens first with **Look** presets (Plain / Card /
  Elevated / Inverted) and optional Customise; animation timing shows only after an entrance is chosen;
  overlap extras show only with a position; Hover / Parallax / Position live under **Effects** and stay
  collapsed until used. Catalog tiles that only duplicate Default are hidden.

## Visual dropdown replacements (0.41)

Plain DropDown.Flexible fields that editors pick often now use **card pickers** (same storage — switching
back to the standard dropdown never loses values). Schema `starter-kit-site-builder-v29` reconciles the
data-type UI aliases (including Breadcrumb Placement) on upgrade.

| Field | Where | Editor |
| --- | --- | --- |
| **Analytics** | Site Settings › Privacy & Analytics | **Analytics Provider Picker** — toggleable monogram cards (no None); click again to clear |
| **Breadcrumb Style** | Site Settings › Website | **Breadcrumb Style Picker** — toggleable Simple / Pills / Underline; empty → Simple |
| **Breadcrumb Placement** | Site Settings › Website | **Breadcrumb Placement Picker** — toggleable placement sketches; empty → After header |
| **Page Layout** | Page › Layout (earlier) | **Page Layout Picker** — width sketches |

Long option lists that do not benefit from a sketch stay plain (e.g. currency codes — keep Choice / dropdown).

## Block settings: pictures, one tab layout, one order (0.76–0.77)

Every choice a block, card, header/footer row or item makes from a short list is a **Visual Choice** picture
(`Umbfy.StarterKit.PropertyEditorUi.VisualChoice`, same `DropDown.Flexible` storage). The data type's `visual`
setting names the picture set in `Client/src/shared/visual-choices.ts`; the value the renderer falls back to
is the **Default** tile.

| Field | Where | Pictures |
| --- | --- | --- |
| Card type, Image position, Image shape, Width, Height | Card / item settings | `card-type`, `image-position`, `aspect-ratio`, `card-width`, `card-height` |
| Columns | Card Grid, Feature Grid content | Columns Picker (1–6) |
| Column Widths | Two Columns › Layout | `column-ratio` (Default 50 / 50) |
| Media Width | Text + Image › Layout | `media-width` (Default half and half) |
| Style | Contact Form, Newsletter › Design | `contact-form`, `newsletter` (Default Stacked) |
| Shape, Height, Bottom Edge | Header row › Layout | `header-shape`, `header-height`, `header-edge` |
| Column Widths, On Phones | Footer row › Layout | `footer-columns`, `footer-phone` |
| Alignment | Footer item › Layout | `item-align` |

Every settings element uses the same tabs — **Design** (Style, Background, Body / Heading / Intro Text Style,
Design & Motion, in that order), **Layout** (the block's own layout choices, then Gap, Spacing, Width &
Alignment), **Responsive** (Visibility) and **Advanced** — including blocks whose Background, Spacing and
Visibility come from the Block Chrome composition, header/footer rows and items, and the Image block. Labels
sit above the visual editors. Upgrades move package properties only; a site's own tabs and properties stay.

**Background** (Background Editor): kind tiles (Theme / Colour / Gradient / Image / None / Custom), colour
schemes as swatches, gradient shape + direction arrows + colour dots, image fit / focus pad and an overlay
swatch + strength slider. The overlay for a Hero's own photo or video is offered on the Hero only (the editor
reads the block's content type from the block workspace), or where a stored value uses it.

**Heading vs Heading Style.** Content › Heading (Heading editor) owns the tag, size / weight, eyebrow, line and
alignment. Settings › Heading Style (data type setting `headingEditor: true`) offers the theme look as tiles,
colour, font, capitals, spacing and per-device looks only; an older value that sets the tag, alignment or
weight there is shown with a one-click "Use the heading's own". Intro / Body Text Style and Card Title Style
keep the full picker (their text has no editor of its own).

## Newsletter credentials in backoffice (0.42+)

**Marketing › Newsletter** shows every shipped provider as toggleable cards. Selecting one reveals API key
(and provider-specific) fields, then **Load lists**. Credentials are stored on the content value; named
`UMBFY:StarterKit:Marketing:Connections` entries remain optional for secrets outside content.

## Block intro and outro switches (0.104, #435)

A section block's **Show intro** switch hides the heading, eyebrow and description the Heading composition owns;
**Show outro** adds a closing block under the section. The two are independent and neither clears what it hides.

**Show intro reads an empty value as on.** Every block saved before the switch existed shows its intro, so the
renderer treats a missing value as "show". Umbraco's own toggle draws a missing value as off, which made the
editor disagree with the page: the switch read off while the intro was visible, and the first click appeared to
do nothing (it stored `true`, which was already the behaviour). The switch therefore uses the package's
**Default-On Toggle** editor UI (`Umbfy.StarterKit.PropertyEditorUi.DefaultOnToggle`) on the data type
*UMBFY - Show (on unless turned off)*: the same `Umbraco.TrueFalse` schema and integer storage, so existing
values are kept, drawn as on when nothing is stored, and written as an explicit `true` or `false` on every
change. A data type's `default` configuration cannot do this on its own: it is a preset for new content, not a
fallback for an empty value.

**Show outro stays on the plain True/False**, because the outro is new: nothing shows it until an editor turns
it on, so an empty value must read as off.

### Conditional visibility: what Umbraco offers and what we do instead

Umbraco 17 and 18 have no native per-property conditional visibility on a document or element type: a property
type's `visibility` is only `memberCanEdit` / `memberCanView`. The fields the switch governs therefore stay on
the tab when it is off, by design:

- the field descriptions say what the switch does ("Off hides the heading, eyebrow and description without
  clearing them"), so nothing silently disappears;
- values are kept, so turning the switch back on restores the block exactly as it was;
- the rendering decision is taken in the renderer, which is the same on both channels, so there is no
  channel-specific backoffice behaviour to maintain.
