# Button Group

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.button-group` |
| Content element | `umbfyButton` |
| Group / data type | `umbfyButtonGroup` / `UMBFY - Button Group` |
| Purpose | Repeatable, independently styled buttons (priority feature) |

## Per-button fields

| Field | Editor / source |
| --- | --- |
| Link | Multi URL Picker (one link) or `UmbfyLinkInput` |
| Label / accessible label | Text |
| Style preset | Button Style Picker (SK-03) |
| Color token | Theme-approved token |
| Size | small / medium / large |
| Shape | square / rounded / pill |
| Icon + position | Optional |
| Tracking | Tracking Settings editor (metadata only) |

## Visual styles

`primary`, `secondary`, `outline`, `ghost`, `text`

## Group appearance (`ButtonGroupAppearance`)

- Alignment, gap, wrap, mobile stacking
- Default size (overridable per button)
- Min / max items (configurable per parent)

| Preset | Min | Max |
| --- | --- | --- |
| `HeroDefaults` | 0 | 3 |
| `CtaDefaults` | 1 | 3 |
| `SectionDefaults` | 0 | 5 |

## Inheritance

Group defaults apply; individual buttons may override size/style within allowed presets. Unresolved or unsafe links are dropped — no empty nonfunctional buttons.

## Implementation approach

Prefer Block List / Element Type (`umbfyButton`) for repeatable entries. Appearance lives on the button element, not on Multi URL Picker link items. Canonical models from SK-05 (`UmbfyButton`, `IButtonGroupResolver`) remain authoritative.

## Rendering

Navigation actions render as `<a>`. True `<button>` only for submit / dialog actions. Theme token classes — no hardcoded CSS colors.

## Backoffice UX

Add → link → label → style → color → size/icon → optional tracking → reorder → publish. Keyboard navigable; no raw JSON textarea as the primary editor.

## Tracking

Inert validated metadata only (event name, consent category, placement). No GA4/GTM/pixel dispatch in SK-06.

## Related

[BUTTON-GROUP-CONTRACT.md](./BUTTON-GROUP-CONTRACT.md) · [LINK-RESOLUTION.md](./LINK-RESOLUTION.md) · [COMPONENT-TRACKING.md](./COMPONENT-TRACKING.md)
