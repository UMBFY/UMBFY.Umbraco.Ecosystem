# Property Editors (SK-03)

Ten reusable Umbraco property editor UIs for Starter Kit styling configuration.

| Alias | Name | Group |
| --- | --- | --- |
| `Umbfy.StarterKit.PropertyEditorUi.ThemeSelector` | Theme Selector | Theme |
| `Umbfy.StarterKit.PropertyEditorUi.ColorTokenPicker` | Color Token Picker | Colors |
| `Umbfy.StarterKit.PropertyEditorUi.TypographyPicker` | Typography Picker | Typography |
| `Umbfy.StarterKit.PropertyEditorUi.HeadingEditor` | Heading Editor | Typography |
| `Umbfy.StarterKit.PropertyEditorUi.MediaSource` | Media Source | Media |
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

`ThemeSelector` stores a **content-level** theme preference (the website's **Fallback Style**: a built-in theme used when a page has no Theme node). Site-wide theme activation was retired in 0.69.

## Shared design editor framework (0.34.0, SK-08.12)

| Concern | How |
| --- | --- |
| Theme awareness | Every design editor reads the **design palette** of the page being edited (`GET umbfy/starter-kit/design/palette`): the page's Theme node, else its website's Theme node, else the built-in theme its settings select. Previews and choices match the live website. |
| Values | Classes and theme references only (`schemeId`, `roleId`, `variant` …). No free CSS, no JavaScript, no font URLs. |
| Validation | `PropertyEditorValueValidator` on save; renderers ignore unknown ids, so an old or foreign value never breaks a page. |
| Additive | An empty value renders the previous markup byte for byte (verified on 216 kit pages, see [SK-08-12-VALIDATION.md](./SK-08-12-VALIDATION.md)). |
| Editor UX | All component settings use the same tabs: **Design**, **Layout**, **Responsive**, **Advanced**. |
| CSS class | Advanced → CSS Class: up to 3 classes, `^[a-z][a-z0-9-]{1,40}$`, `umbfy-` prefix reserved. |

New editors and data types:

| Editor / data type | Doc |
| --- | --- |
| Typography Picker: Heading / Text / Card Title Style | [TYPOGRAPHY-PICKER.md](./TYPOGRAPHY-PICKER.md) |
| Background Picker (schemes, gradients, images + overlay) | [BACKGROUND-PICKER.md](./BACKGROUND-PICKER.md) |
| Button Style Picker (theme styles) | [BUTTON-STYLE-PICKER.md](./BUTTON-STYLE-PICKER.md) |
| Colour schemes (theme palette) | [THEME-COLOR-PALETTE.md](./THEME-COLOR-PALETTE.md) |
| Card Settings | [CARD-GRID.md](./CARD-GRID.md#card-settings-0340-sk-0812) |
| Grid Layout | [RESPONSIVE-EDITOR.md](./RESPONSIVE-EDITOR.md#grid-layout-mode-0340) |
| Section overlap | [COMPONENT-MOTION.md](./COMPONENT-MOTION.md#6-position-and-section-overlap-0340) |

### Choice editor (`Umbfy.StarterKit.PropertyEditorUi.Choice`)

A dropdown on `Umbraco.Plain.String` (nvarchar, like Textstring), so a free-text field can become a choice
without touching stored values. Configuration: `items` ("value|Label" per line or comma separated) and
`allowCustom` (adds "Other…"). A stored value that is not an option is shown as "Other…" and stays editable.

### Heading Editor + Media Source (0.44–0.47)

| Alias | Use |
| --- | --- |
| `Umbfy.StarterKit.PropertyEditorUi.HeadingEditor` | Compact live preview + one **Heading Settings** accordion (H1–H6/P, typography, eyebrow Top/Bottom/None, line + Short/Medium/Long width, alignment) |
| `Umbfy.StarterKit.PropertyEditorUi.MediaSource` | Typed media cards: Image / Video (media picker) / YouTube / Vimeo + poster picker (Hero — single item) |
| `Umbfy.StarterKit.PropertyEditorUi.DropdownChipPicker` | Visual checkbox/chip UI for DropDown.Flexible (Button Size / Shape / Icon Position) |

See [HERO.md](./HERO.md) and [SK-UX-HEADING-01-AUDIT.md](./SK-UX-HEADING-01-AUDIT.md).

### Visual DropDown.Flexible pickers (0.41)

Same schema as Umbraco’s dropdown (`Umbraco.DropDown.Flexible`); only the Property Editor UI changes:

| Alias | Use |
| --- | --- |
| `Umbfy.StarterKit.PropertyEditorUi.PageLayoutPicker` | Page Layout (width sketches) |
| `Umbfy.StarterKit.PropertyEditorUi.AnalyticsProviderPicker` | Privacy & Analytics provider cards (toggle / clear) |
| `Umbfy.StarterKit.PropertyEditorUi.BreadcrumbStylePicker` | Breadcrumb Style sketches (toggle; default Simple) |
| `Umbfy.StarterKit.PropertyEditorUi.BreadcrumbPlacementPicker` | Breadcrumb Placement sketches (toggle; default After header) |

### Component field review (0.34.0)

Aliases unchanged; only properties still on the package's original data type are re-pointed.

| Element | Field | Before | Now |
| --- | --- | --- | --- |
| Video Embed | Shape (`aspectRatio`) | Textstring | Choice: 16:9, 4:3, 1:1, 21:9, 9:16, Other |
| Social Link | Platform (`platformId`) | Textstring | Choice: platforms with an icon, Other website |
| Pricing Plan | Currency (`currencyCode`) | Textstring | Choice: 20 ISO currencies (renderer allow-list extended to match), Other |
| Statistic | Description | Textstring | Text area |
| Card / Feature Grid | Columns | Integer | Integer 1–6 |
| Testimonial | Rating | Integer | Integer 1–5 |
| Related Content | Number of Items (`maxItems`) | Integer | Integer 1–24 |
| Search Results | Results per Page | Integer | Integer 1–50 |
| Tabs | Open Tab (`defaultActiveIndex`) | Integer | Integer 1–20 (1 = first tab) |

Clearer names and help text: statistics (number, before/after, display text), pricing (price text, highlight),
video, tabs, gallery (images with captions vs quick-add images), FAQ anchors, grid columns. The bounds are the
ones the renderer already applied, so rendering does not change; a value outside them now shows a validation
message when saved.
