# Visual property editor contract (SK-R03)

How a Starter Kit backoffice choice is built, stored and validated. ADR-0021 is the decision; this is the
working contract that #433 (section/button styles, spaces, effects), #436 (components) and #437 (pages, header,
footer, navigation) build against.

## What already exists

| Piece | Where | Role |
| --- | --- | --- |
| `UmbfyVisualChoiceBase` | `Client/src/property-editors/visual-choice.element.ts` | Tile grid, inherit choice, keyboard behaviour, focus styling |
| `optionGrid`, `swatchPicker`, `specimenPicker`, `stopSlider`, `segmented`, `onRadioKeys`, `controlStyles` | `Client/src/shared/visual-controls.ts` | The non-tile control shapes |
| `VisualChoiceSet` catalogue (`CARD_TYPES`, `ASPECT_RATIOS`, `ITEM_ALIGNMENTS`, `COLUMN_RATIOS`, …) | `Client/src/shared/visual-choices.ts` | The drawings, labels, default/inherit entries |
| Value shapes under `SCHEMA_VERSION` (`umbfy.starterkit.property-editor-value/1`) | `Client/src/shared/contracts.ts` | `StyleValueMode`, `TokenStyleValue`, `SpacingStyleValue`, `LayoutStyleValue`, `BackgroundStyleValue`, `ResponsiveStyleValue`, `SectionAppearanceStyleValue`, `ButtonStyleValue`, … |
| `normalizeValue`, `withSchemaVersion` | `Client/src/shared/contracts.ts` | Legacy value readers |

**Nothing new is needed as a primitive.** R03 is consolidation, not invention.

## The five rules

1. **Compose, don't re-implement.** A new choice adds a `VisualChoiceSet` and a thin element that maps the stored
   value. Selection chrome, keyboard handling, focus ring and inherit rendering come from the primitive. Native
   Umbraco editors (toggle, media, link, RTE, numeric, text) stay in use for simple settings.
2. **Store ids.** Never a label, never an index. Section and button style ids come from `StyleRegistry`:
   sequential, immutable, monotonic; unchanged by rename, reorder, duplicate or reset.
3. **Three states, not two.** Empty means *inherit*; an explicit `none`/`0`/`off` is a *value*; anything else is
   a *value*. Reset writes inherit. This is `StyleValueMode = "inherit" | "preset" | "custom"`.
4. **A missing id degrades safely and visibly.** The editor shows the stored id with a warning and offers the
   inherited value; the renderer uses the inherited value; the stored id is **kept**, so restoring the style
   later resumes working. The render path never throws (ADR-0015 applies: no third-party call either).
5. **The server is the authority.** Choices are read from a scoped, authorised Starter Kit API. Every value is
   validated server-side on save by the same normalisation the renderer uses — an unresolvable id or an
   out-of-range value is clamped or dropped, exactly as the theme projection does (ADR-0020).

## The refactor list

Stored values do not change; the existing readers stay. Each row is independently testable.

| Editor | Lines | Stored today | After |
| --- | --- | --- | --- |
| `columns-picker` | 54 | `VisualChoiceSet` tile | Already on the primitive — reference implementation |
| `spacing-picker` | 128 | `SpacingStyleValue` + `withSchemaVersion` | Primitive for the choice, `stopSlider` for the scale step |
| `layout-picker` | 171 | `LayoutStyleValue` + `withSchemaVersion` | Primitive tiles |
| `button-style-picker` | 184 | `ButtonStyleValue` + `withSchemaVersion` | Primitive tiles, style ids from the API |
| `page-layout-picker` | 195 | `string[]` (first entry) | Primitive tiles, same `string[]` out |
| `breadcrumb-style-picker` | 223 | `string[]` via `readDropdownLabel` | Primitive tiles, same `string[]` out |
| `breadcrumb-placement-picker` | 334 | `string[]` via `readDropdownLabel` | Primitive tiles, same `string[]` out |
| `variant-picker` | 1,353 | `string[]` (first entry) | Primitive tiles + the variant catalogue; the largest of the seven, taken last |

Retain unchanged: `media-source`, `icon-picker`, `tracking-settings`, `newsletter-target`,
`analytics-provider-picker`, `layout-preview`, `choice`, `dropdown-chip-picker`.
Elsewhere: `theme-designer` is replaced by native tabs (#432, done), `heading-editor` becomes native fields
(#435), `section-appearance` grows to the full section-style contract (#433).

## Selectors #433 and #436 may rely on

Each is a stable id or a token name, read from the authorised API, validated server-side, with inherit as the
empty state: section style, button style, spacing step, alignment, width, columns/ratio, image ratio and fit,
media position, border width, radius, shadow preset, effect preset, and a responsive variant of any of them
where the setting supports one.

## Accessibility and workspace

Properties of the primitive, tested once: arrow-key traversal within a group (`onRadioKeys`), a visible focus
ring, an accessible name per option, a disabled/missing state, label and help text, and usability at narrow
workspace widths. Conditional display may hide a control that does not apply but **keeps its stored value**.

## Out of scope for V1

Advanced animation preview, a custom workspace view, client-side CSS compilation, a second value contract, and a
heading preview (heading tag is a compact native field, #435).
