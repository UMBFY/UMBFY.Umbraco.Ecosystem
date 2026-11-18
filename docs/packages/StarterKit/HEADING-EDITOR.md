# Heading Editor (SK-UX-HEADING-01)

| Field | Value |
| --- | --- |
| Alias | `Umbfy.StarterKit.PropertyEditorUi.HeadingEditor` |
| Schema | `Umbraco.Plain.Json` |
| Data type | `UMBFY - Heading Editor` |
| Package | 0.47.1; layout and alignment 0.87 |

## Layout (0.87)

What is typed is always in view; nothing needs opening to write a heading.

1. **Eyebrow** (optional) and **Heading text**: plain fields at the top. The heading field grows with the text and
   shows the chosen size.
2. One row of visual choices:
   - **HTML tag:** H1 H2 H3 H4 H5 H6 P. H1 shows a one-per-page reminder.
   - **Size:** Small / Medium / Large / Display.
   - **Alignment:** Follow section / Left / Centre / Right, as icons, with the current choice named beside the label.
3. **More heading options** (collapsed; its summary says what is set, e.g. `Eyebrow below · Line above heading`):
   - Eyebrow position: Above / Below / Hidden.
   - Decorative line: None / Above heading / Below heading / Above eyebrow / Below eyebrow. Eyebrow lines need a
     visible eyebrow.
   - Line width: Short / Medium / Long (only with a line).
4. **Preview** with the tag, size and alignment in its caption.

Each choice row is a radio group: one tab stop, arrow keys move and select. Read-only users see the same layout,
disabled.

## Alignment (0.87)

| Choice | Stored `align` | On the website |
| --- | --- | --- |
| Follow section (default) | `auto` | The section's text alignment (Settings › Width & Alignment): centred in a centred section, else left. |
| Left | `start` | Always left, also in a centred section. |
| Centre | `center` | Always centred. |
| Right | `end` | Always right. |

The editor also writes `eyebrowAlign` (`start` for Follow section and Left), so a site rolled back to an older
version renders the same as before.

Values saved before 0.87 have no `align`. They keep their behaviour: `eyebrowAlign: start` follows the section
(as it always did), `center` / `end` stay fixed. They open in the editor as Follow section, Centre or Right.

Server: `HeadingValue.Align` (null for older values), `HeadingValue.FollowsSection`, and
`HeadingMarkup.FollowSection(heading, sectionAlign)`, used by Hero, Text Section and the marketing section headers.
An explicit Left also renders the heading chrome on form-style blocks (Contact Form, Newsletter), so it applies there.

## Defaults

| Key | Default |
| --- | --- |
| `element` | `h2` |
| `eyebrowPosition` | `top` |
| `align` | `auto` |
| `eyebrowAlign` | `start` |
| `weight` | `m` |
| `line` | `none` |
| `lineWidth` | `m` (80px) |

Line widths resolve through CSS tokens `--umbfy-heading-line-short|medium|long` (40 / 80 / 120px). Rules never stretch the full heading container.

## Theme integration

Preview and front-end use theme colour (`--umbfy-color-primary`) and type scale tokens. Weight `d` (Display) uses `--umbfy-type-display-xl-size` when present. HTML tag remains independent of visual size.

## Backward compatibility

- Existing JSON keys unchanged; `lineWidth`, `eyebrowPosition: none`, `weight: d` and `align` (0.87) are additive.
- Unknown values fall back to defaults.
- Legacy plain-string headings and Advanced eyebrow textbox still resolve via `HeadingValue.Read`.
- Block labels use UFM `${heading.text || 'Untitled'}` so Plain.Json headings show `Edit Hero: We build…` instead of `[object Object]` or an empty label.

## Related

- [SK-UX-HEADING-01-AUDIT.md](./SK-UX-HEADING-01-AUDIT.md)
- [HERO.md](./HERO.md)
