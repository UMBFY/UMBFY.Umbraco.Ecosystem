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

### Section Appearance

| Item | Value |
| --- | --- |
| Alias | `Umbfy.StarterKit.PropertyEditorUi.SectionAppearance` |
| Role | Composite section appearance (existing advanced PE) |

Blocks use Background Editor / Component Design (colour schemes) for per-block chrome; that is the only section colour model since 0.69.

## Content & Section Style Pickers (retired in 0.69)

Both pickers and their data types were removed; no page used them (data types are deleted on upgrade only when unused). Typography uses the Typography Picker / Heading Editor and the theme's Content Styles; section colour uses colour schemes.

## Inheritance model (product)

| Surface | Cascade |
| --- | --- |
| Content | Theme Default Content → selected Content Style / typography role → optional component typography overrides |
| Buttons | Theme Default Button / built-in Primary → component Button Style Picker → individual button in a group |
| Sections | Block Background / Component Design colour scheme |

## Shared UX patterns

The Button Style Picker uses: status badge, Reset to theme, visual preview cards from the design palette, unknown-style warning, and `mode: "inherit"`.
