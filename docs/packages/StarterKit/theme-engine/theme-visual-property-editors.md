# Theme Visual Property Editors

**Status:** Documented as implemented + planned (THEME-R05)  
**Source:** `PropertyEditorCatalog.cs`, `Client/src/constants.ts`, `button-style-picker.element.ts`, `typography-picker.element.ts`, `contracts.ts`

Style pickers store **style ids** (or inherit), never raw CSS. Theme Designer owns registry definitions; components consume them through property editors.

## Implemented today

### Button Style Picker

| Item | Value |
| --- | --- |
| Alias | `Umbfy.StarterKit.PropertyEditorUi.ButtonStylePicker` |
| Element | `umbfy-sk-button-style-picker` |
| Data type | `UMBFY - Button Style Picker` |
| Value | `ButtonStyleValue` |

```ts
interface ButtonStyleValue {
  schemaVersion: string; // umbfy.starterkit.property-editor-value/1
  mode: "inherit" | "preset" | "custom";
  variant?: string;      // style id: built-in or theme registry id
  size?: string;         // small | medium | large
  fullWidthMobile?: boolean;
}
```

**Inheritance**

- Default value: `{ mode: "inherit" }` → renders as theme Primary (`primary`) with “Reset to theme”.
- Choosing a chip sets `mode: "preset"` and `variant` to the style id.
- Palette source: `DesignPalette.buttonStyles` when available, else built-in list (`primary` … `destructive`).
- Missing / unknown `variant` for the active theme: warning + falls back to Primary visually.

Component buttons also apply size / full-width-on-mobile modifiers in markup (`umbfy-btn--…`).

### Typography Picker (content style consumption today)

| Item | Value |
| --- | --- |
| Alias | `Umbfy.StarterKit.PropertyEditorUi.TypographyPicker` |
| Role | Picks type roles and alignments; custom Content Styles appear as roles `text-style.{id}` |

Custom Content Style CSS is emitted for `.umbfy-type-preset--{id}` / `.umbfy-content--{id}`; the picker stores the role id, not CSS.

Heading Editor (`Umbfy.StarterKit.PropertyEditorUi.HeadingEditor`) remains the compact heading composition UI and can reference typography roles.

### Section Appearance (not Section Style Picker)

| Item | Value |
| --- | --- |
| Alias | `Umbfy.StarterKit.PropertyEditorUi.SectionAppearance` |
| Role | Composite section appearance (existing advanced PE) — **not** the theme Section Style registry picker |

Blocks still use Background Editor / Component Design for per-block chrome. Theme Section Styles (`umbfy-section--{id}`) are defined in the recipe; a dedicated Section Style Picker is planned (below).

## Planned aliases (THEME-R05 / R07 — not in `PropertyEditorCatalog` yet)

Do not invent other aliases. When added, use:

| Editor | Planned alias |
| --- | --- |
| Content Style Picker | `Umbfy.StarterKit.PropertyEditorUi.ContentStylePicker` |
| Section Style Picker | `Umbfy.StarterKit.PropertyEditorUi.SectionStylePicker` |

**Intended behaviour (aligned with Button Style Picker):**

| Concern | Target |
| --- | --- |
| Value shape | `{ schemaVersion, mode: "inherit" \| "preset", styleId? }` (exact field names TBD to match existing PE contract patterns) |
| Options | Theme Default + sequential customs (+ Content: built-in type roles if product keeps them) |
| Inheritance | Inherit → Theme Default → selected style; Reset clears to inherit |
| Missing style | Fall back to Default; surface a warning like Button Style Picker |

## Inheritance model (product)

| Surface | Cascade |
| --- | --- |
| Content | Theme Default Content → selected Content Style / typography role → optional component typography overrides |
| Buttons | Theme Default Button / built-in Primary → component Button Style Picker → individual button in a group |
| Sections | Theme Default Section → selected Section Style (when picker exists) → block Background / Component Design overlays |

## Shared UX patterns (existing)

Button Style Picker already demonstrates the shared card/chip framework: status badge, Reset to theme, visual previews from palette schemes, unknown-style warning. Content / Section pickers should reuse the same Lit editor styles (`editorStyles`) and `mode: "inherit"` contract.
