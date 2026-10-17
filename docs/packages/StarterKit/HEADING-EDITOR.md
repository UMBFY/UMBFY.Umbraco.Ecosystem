# Heading Editor (SK-UX-HEADING-01)

| Field | Value |
| --- | --- |
| Alias | `Umbfy.StarterKit.PropertyEditorUi.HeadingEditor` |
| Schema | `Umbraco.Plain.Json` |
| Data type | `UMBFY - Heading Editor` |
| Package | 0.47.1 / schema `starter-kit-component-schema-v12` |

## Layout

1. **Heading** label + compact live preview (eyebrow, title, short decorative line).
2. One **Heading Settings** accordion. Collapsed summary example: `H2 · Large · Below heading`.
3. Accordion open/closed is UI-only and is never stored on the content value.

### Settings order

1. Heading text (multiline)
2. HTML tag — H1 H2 H3 H4 H5 H6 P (single-select chips)
3. Typography — Small / Medium / Large / Display
4. Eyebrow text + Top / Bottom / None
5. Decorative line — None / Above heading / Below heading / Above eyebrow / Below eyebrow
6. Line width — Short / Medium / Long (only when a line is enabled)
7. Alignment — Left / Center / Right

## Defaults

| Key | Default |
| --- | --- |
| `element` | `h2` |
| `eyebrowPosition` | `top` |
| `eyebrowAlign` | `start` |
| `weight` | `m` |
| `line` | `none` |
| `lineWidth` | `m` (80px) |

Line widths resolve through CSS tokens `--umbfy-heading-line-short|medium|long` (40 / 80 / 120px). Rules never stretch the full heading container.

## Theme integration

Preview and front-end use theme colour (`--umbfy-color-primary`) and type scale tokens. Weight `d` (Display) uses `--umbfy-type-display-xl-size` when present. HTML tag remains independent of visual size.

## Backward compatibility

- Existing JSON keys unchanged; `lineWidth` and `eyebrowPosition: none` / `weight: d` are additive.
- Unknown values fall back to defaults.
- Legacy plain-string headings and Advanced eyebrow textbox still resolve via `HeadingValue.Read`.
- Block labels use UFM `${heading.text || 'Untitled'}` so Plain.Json headings show `Edit Hero: We build…` instead of `[object Object]` or an empty label.

## Related

- [SK-UX-HEADING-01-AUDIT.md](./SK-UX-HEADING-01-AUDIT.md)
- [HERO.md](./HERO.md)
