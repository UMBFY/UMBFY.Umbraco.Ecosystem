# Heading Editor (SK-UX-HEADING-01)

| Field | Value |
| --- | --- |
| Alias | `Umbfy.StarterKit.PropertyEditorUi.HeadingEditor` |
| Schema | `Umbraco.Plain.Json` |
| Data type | `UMBFY - Heading Editor` |
| Package | 0.47.1; layout and alignment 0.87; one-field layout: unreleased |

## Layout (one field, unreleased)

One required field in view, everything else behind one panel: an editor who only wants a heading writes a heading
and stops. Nothing is removed — the panel holds every choice the editor had before.

1. **Heading text**: the only field shown. It grows with the text and shows the chosen size.
2. **Heading options** (collapsed). Its summary says what is set without opening it, e.g.
   `H2 · Medium · Follow section · Eyebrow “OUR SERVICES” above · Line above heading`, so nothing is hidden from
   someone reading a block someone else built. Opened, it holds three named groups:
   - **Appearance** — HTML tag (H1 H2 H3 H4 H5 H6 P; H1 shows a one-per-page reminder), Size (Small / Medium /
     Large / Display), Alignment (Follow section / Left / Centre / Right, as icons, the current one named beside
     the label).
   - **Eyebrow** — the optional eyebrow text, and its position (Above / Below / Hidden) once there is text to
     position.
   - **Decorative line** — None / Above heading / Below heading / Above eyebrow / Below eyebrow (eyebrow lines
     need a visible eyebrow), and Line width (Short / Medium / Long) once a line is chosen.

The panel stays open while you work in it: every keystroke commits a value, and the open state survives those
re-renders.

Each choice row is a radio group: one tab stop, arrow keys move and select. Read-only users see the same layout,
disabled.

**No preview.** The canvas behind the sidebar is the preview, and the old one duplicated it at a size and
typeface that were not the site's — one more thing to read in a panel that is meant to be short.

### Before this layout

Eyebrow and heading text were both fields at the top, tag / size / alignment sat in a row under them always
visible, "More heading options" held the eyebrow position and the decorative line, and a preview with a caption
closed the editor. Stored values are unchanged: this is a layout change only, and nothing needs migrating.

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
