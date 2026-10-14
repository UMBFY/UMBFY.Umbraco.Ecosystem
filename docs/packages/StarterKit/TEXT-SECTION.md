# Text Section component contract

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.text-section` |
| Content alias | `umbfyTextSection` |
| Settings alias | `umbfyTextSectionSettings` |
| Category | `content` |
| Purpose | Editorial text section with optional button group |
| Content fields | heading, introduction, body, buttonsJson |
| Settings fields | variant, backgroundToken, textToken, alignment |
| Variants | `default`, `centered` |
| Default settings | `ComponentAppearanceSettings.TextSectionDefaults` |
| CSS dependencies | `theme-css`, `component:text-section` |
| Rendering | Razor partial + markup renderer |
| Validation | HTML safety, variant fallback, link rejection |
| Accessibility | semantic `<section>`/`<h2>`, anchors for buttons, aria-label on action group |
| Example | See CleanHost `/__umbfy/validation/component-framework/smoke` |

## Status

Implemented: Block Grid schema, theme CSS, multi-button group, typography (Text Style) and Design & Motion settings.
For text next to an image use Content + Media ([CONTENT-MEDIA.md](./CONTENT-MEDIA.md)); the rest of the marketing
catalogue is in [MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md).
