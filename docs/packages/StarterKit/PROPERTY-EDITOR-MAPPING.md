# Property Editor Mapping

| Requirement | Editor alias | UI alias | Data Type |
|---|---|---|---|
| Section heading | `Umbraco.Plain.Json` | Heading Editor | Title + h1–h6/p + optional eyebrow chrome (`UMBFY - Heading Editor`) |
| Hero / typed media | `Umbraco.Plain.Json` | Media Source | Image / video file / YouTube / Vimeo (`UMBFY - Media Source`) |
| Description | `Umbraco.TextArea` | TextArea | UMBFY - Description |
| Formatted body | `Umbraco.RichText` | **TipTap** (`Umb.PropertyEditorUi.Tiptap`) | UMBFY - Rich Text (never inherits TinyMCE from the host) |
| Single image | `Umbraco.MediaPicker3` | MediaPicker | UMBFY - Single Image |
| Multiple images | `Umbraco.MediaPicker3` | MediaPicker | UMBFY - Multiple Images |
| Single link | `Umbraco.MultiUrlPicker` (max 1) | MultiUrlPicker | UMBFY - Single Link |
| Button group | `Umbraco.BlockList` | BlockList | UMBFY - Button Group |
| Repeated items | `Umbraco.BlockList` | BlockList | Feature/Card/FAQ/… Items |
| Page sections | `Umbraco.BlockGrid` | BlockGrid | UMBFY Starter Kit Block Grid |
| Boolean | `Umbraco.TrueFalse` | Toggle | UMBFY - True/False |
| Variant / size | `Umbraco.DropDown.Flexible` | Dropdown | Variant / Size Data Types |
| Number | `Umbraco.Integer` / `Umbraco.Decimal` | Integer / Decimal | UMBFY Integer/Decimal |
| Color token | `Umbraco.Plain.Json` | `Umbfy.StarterKit.PropertyEditorUi.ColorTokenPicker` | UMBFY - Color Token Picker |
| Background | `Umbraco.Plain.Json` | `…BackgroundEditor` | UMBFY - Background Editor |
| Typography | `Umbraco.Plain.Json` | `…TypographyPicker` | UMBFY - Typography Picker |
| Spacing | `Umbraco.Plain.Json` | `…SpacingPicker` | UMBFY - Spacing Picker |
| Layout | `Umbraco.Plain.Json` | `…LayoutPicker` | UMBFY - Layout Picker |
| Responsive | `Umbraco.Plain.Json` | `…ResponsiveEditor` | UMBFY - Responsive Settings |
| Button style | `Umbraco.Plain.Json` | `…ButtonStylePicker` | UMBFY - Button Style Picker |
| Tracking | `Umbraco.Plain.Json` | `…TrackingSettings` | UMBFY - Tracking Settings |
| Related content | `Umbraco.ContentPicker` | ContentPicker | UMBFY - Related Content Picker |
