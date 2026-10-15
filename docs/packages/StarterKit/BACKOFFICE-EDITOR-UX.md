# Backoffice Editor UX

Element Types use Umbraco **tabs** (`PropertyGroupType.Tab`):

| Tab | Typical fields |
|---|---|
| Content | Headings, descriptions, media, links, toggles |
| Items | Block List collections (buttons, features, FAQ, …) |
| Appearance | Variant dropdowns, UMBFY background/color/typography/spacing/layout |
| Responsive | UMBFY Responsive Settings |
| Tracking | UMBFY Tracking Settings (buttons) |
| Advanced | Legacy JSON/URL fields, interaction ids |

Editors should not need to author raw JSON for new content. Legacy fields remain visible under Advanced for migration/rollback.

## Theme Designer & Component Designer (0.38)

- **Theme Designer** defaults to **Simple**: brand colours, fonts, type size/weight, spacing, corners /
  buttons / shadows, layout and motion intensity. Switch to **Advanced** for colour schemes, button /
  text style libraries, per-element shape overrides, motion fine-tune, font hosting and token import.
- **Component Designer** (Design & Motion): Style opens first; animation timing shows only after an
  entrance is chosen; overlap extras show only with a position; Hover / Parallax / Position live under
  **Effects** and stay collapsed until used.
