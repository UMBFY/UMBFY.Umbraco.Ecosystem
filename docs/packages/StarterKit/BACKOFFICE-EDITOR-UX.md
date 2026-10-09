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
