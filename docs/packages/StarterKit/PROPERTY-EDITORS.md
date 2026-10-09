# Property Editors (SK-03)

Ten reusable Umbraco property editor UIs for Starter Kit styling configuration.

| Alias | Name | Group |
| --- | --- | --- |
| `Umbfy.StarterKit.PropertyEditorUi.ThemeSelector` | Theme Selector | Theme |
| `Umbfy.StarterKit.PropertyEditorUi.ColorTokenPicker` | Color Token Picker | Colors |
| `Umbfy.StarterKit.PropertyEditorUi.TypographyPicker` | Typography Picker | Typography |
| `Umbfy.StarterKit.PropertyEditorUi.SpacingPicker` | Spacing Picker | Spacing |
| `Umbfy.StarterKit.PropertyEditorUi.LayoutPicker` | Layout Picker | Layout |
| `Umbfy.StarterKit.PropertyEditorUi.BackgroundEditor` | Background Editor | Background |
| `Umbfy.StarterKit.PropertyEditorUi.ResponsiveEditor` | Responsive Settings | Responsive |
| `Umbfy.StarterKit.PropertyEditorUi.SectionAppearance` | Section Appearance | Advanced |
| `Umbfy.StarterKit.PropertyEditorUi.ButtonStylePicker` | Button Style Picker | Buttons |
| `Umbfy.StarterKit.PropertyEditorUi.TrackingSettings` | Tracking Settings | Tracking |

## Shared behavior

- Modes: `inherit` | `preset` | `custom` (where allowed)
- Schema: `umbfy.starterkit.property-editor-value/1`
- Schema alias: `Umbraco.Plain.Json`
- Server validation via `PropertyEditorValueValidator`
- Previews use resolved theme tokens from Management API when authenticated

## Page theme vs site activation

`ThemeSelector` stores a **content-level** theme preference. Global site activation requires administrator permission via `POST .../themes/activate`.
