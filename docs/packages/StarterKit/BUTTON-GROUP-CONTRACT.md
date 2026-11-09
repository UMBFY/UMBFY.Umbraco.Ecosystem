# Button Group Contract

Reusable multi-button collection — not hardcoded Primary/Secondary link fields.

## Models

| Type | Role |
| --- | --- |
| `UmbfyButtonInput` | Editor / JSON input |
| `UmbfyButton` | Validated render model |
| `UmbfyButtonGroup` | Ordered collection |
| `IButtonGroupResolver` | Link + style + tracking resolution |
| `ButtonGroupJson` | CamelCase serialize/deserialize |

## Per-button fields

- Link (internal/external/media via `UmbfyLinkInput`)
- Style preset: primary, secondary, outline, ghost, text
- Color token, size, shape
- Optional icon + position
- Tracking metadata reference

Unresolved or unsafe links are dropped from the renderable group.

## SK-05 / SK-06 scope

Canonical models + Text Section integration (SK-05). SK-06 adds `ButtonGroupAppearance` (min/max, alignment, shapes), Hero/CTA/section presets, Element Type `umbfyButton`, data type `UMBFY - Button Group`, and stand-alone Button Group component registration. See [BUTTON-GROUP.md](./BUTTON-GROUP.md).
