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

1. **Heading** — UMBFY Heading Editor (editable preview on top; level dropdown + chrome chips below). Eyebrow is inside Heading (legacy Content eyebrow moved to Advanced).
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

Still plain dropdowns (good candidates for a later visual PE): **Contact Form Style**, and long option lists
that do not benefit from a sketch (e.g. currency codes — keep Choice / dropdown).

## Newsletter credentials in backoffice (0.42+)

**Marketing › Newsletter** shows every shipped provider as toggleable cards. Selecting one reveals API key
(and provider-specific) fields, then **Load lists**. Credentials are stored on the content value; named
`UMBFY:StarterKit:Marketing:Connections` entries remain optional for secrets outside content.
