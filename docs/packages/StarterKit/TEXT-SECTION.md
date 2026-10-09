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

## Implemented vs deferred

Implemented: vertical slice with Block Grid schema, theme CSS, multi-button group. SK-06 extends Button Group Element Types and Hero/layout siblings; media-rich Text Section and marketing catalogue remain later.
