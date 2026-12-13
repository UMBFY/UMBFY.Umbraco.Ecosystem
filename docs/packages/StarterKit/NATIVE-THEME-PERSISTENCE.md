# Native theme persistence

How a Theme node stores its design from the V1 design-system programme onwards. The decision and its rules are
[ADR-0020](../../architecture/adr/0020-starterkit-native-theme-persistence.md); the compilation pipeline it feeds
is unchanged and documented in [THEME-COMPILATION.md](./THEME-COMPILATION.md) and
[THEME-ENGINE.md](./THEME-ENGINE.md).

## The three roles

| Role | Where it lives | Who writes it |
| --- | --- | --- |
| Authoritative persisted values | **Native properties** on `umbfyTheme`, in native tabs and groups | Editors, in the backoffice |
| Canonical compiled contract | `ThemeRecipe` | `ThemeRecipeProjection.Project` |
| Derived snapshot, for compatibility | the `design` property (JSON `ThemeRecipe`) | `ThemeRecipeProjection` only |

Before this change, `design` was all three at once and was edited by one 2,000-line property editor. It is now
the derived snapshot alone: still the same alias, the same JSON shape and the same `SchemaVersion`, so every
reader keeps working — `StarterKitDesignController`, `StarterKitThemeDesignerController` (gallery and preview),
`StarterSiteImporter`, `ThemeNotificationHandler` and `UmbfyThemeAssets` — and so does theme import/export. It is
no longer an editing surface.

## Reading the values

`ThemeRecipeProjection.Project(values, previous)` is pure: no I/O, no clock, no Umbraco dependency. `values` is
the native property values keyed by alias, exactly as Umbraco stores them.

- **An empty value means "not set"** and falls back to `previous`, the recipe already stored on the node. That is
  what makes partial adoption and the one-time backfill safe.
- **An explicit `none`, `0` or `off` is a value**, not emptiness. Explicit zero spacing stays distinct from
  inherited spacing.
- **An unreadable toggle is "not set"**, never `false`, so a bad value cannot silently turn a setting off.
- Anything the recipe does not own natively yet is **carried forward untouched**: the colour-scheme, text-style
  and button-style collections, header and footer appearance, token overrides and panel locks. Those move onto
  native properties with the section-style and button-style work, so no value is lost in the meantime.
- The result is always `Normalize()`d, so every value is clamped to its supported range and unsafe input is
  dropped before it can reach the compiler.

`ThemeRecipeProjection.Flatten(recipe)` is the reverse, used once per theme by the upgrade to backfill native
properties from the recipe already in `design`. It returns a value for every alias; an alias whose recipe value is
unset maps to `null`, which the backfill leaves alone rather than writing as empty. The backfill is additive and
idempotent (ADR-0011): it only fills a native property that is empty, and running it twice changes nothing. The
Theme document type is invariant, so values are read and written invariantly; a test holds the Starter Kit schema
free of culture variance so that assumption cannot drift. A theme that was published with no pending changes is
republished after the backfill, so an upgrade does not leave every theme showing as edited.

## The editing surface

- **Who writes `design`.** `ThemeNotificationHandler` is the only writer. On every theme save it projects the
  native properties into a recipe, checks the administrator panel locks against that projection, and then writes
  the recipe to `design`. A theme saved before the native properties existed (no native values at all) keeps its
  stored recipe untouched rather than being overwritten with defaults.
- **The snapshot is out of the way.** `design` is renamed "Stored design (read-only)" and moved to the **Advanced**
  tab at sort order 1000 by the installer, idempotently. It stays a real property, so import/export, blueprints,
  rollback and the six existing readers keep working.
- **Dropdowns come from `ThemeChoiceSets`.** Each set has a stable id, a backoffice data-type name and a fixed
  data-type key in the `a1000001-0020-…` series, and owns its allowed values. A property references a set by id
  (`NativeThemeProperty.ChoiceSetId`); `Allowed` resolves through the set, so one data type serves every property
  that means the same thing. Sets are shared only where the values *and* the meaning match, so the data-type name
  an editor sees stays truthful.
- **Colours use a stock control.** The eye-dropper colour picker (`Umbraco.ColorPicker.EyeDropper`, UI
  `Umb.PropertyEditorUi.EyeDropper`) is provisioned once under the design data-type folder — present in both
  Umbraco channels — so no custom property editor is needed for colour in this step.
- **Text, long text, number and toggle data types are reused** from `StarterKitDataTypeSet`. Colour and the
  dropdowns are the only data types this step adds.
- **Validation at the boundary.** The projection always `Normalize()`s, so an out-of-range or unsafe value is
  clamped or dropped before it reaches the compiler, and a value offered in a dropdown is never discarded — a test
  pairs every offered value with the projection's own normalisation.
- **The upgrade.** `StarterKitSchemaUpgrader` runs `INativeThemeBackfill` once, stamped under
  `UMBFY.StarterKit.NativeTheme`; the stamp is only set when every theme was filled without an error, so a failed
  run is retried on the next startup.

## Guarantees held by tests

`NativeThemePersistenceTests` holds:

- `Flatten` covers exactly the property catalogue — a catalogue entry cannot be forgotten.
- Flattening a fully customised recipe and projecting it back reproduces it. **This is the completeness
  guarantee**: a native property the projection forgets to read loses its value here, so the test fails instead
  of the setting silently never reaching the CSS.
- The projection is deterministic — the same native values give the same JSON, therefore the same CSS hash.
- Aliases and recipe paths are unique: exactly one native property owns each recipe value.
- Every property belongs to a declared tab and every tab owns at least one property, so no empty backoffice panel
  ships.

`NativeThemeTabsTests` holds:

- Every Choice property resolves to a set and no other kind declares one; every set is used by at least one
  property; ids, names and data-type keys are unique and distinct from the colour data type.
- **Every value an editor can pick survives the projection** — `Project` then `Flatten` returns the same value,
  so a dropdown can never offer something the recipe discards.
- Every property declares a label, description and group.
- The schema installer never makes a type culture-variant, which is what lets the projection and the backfill
  read invariant values.
- The backfill plan (`NativeThemeBackfill.Plan`, pure) fills only empty declared properties, never overwrites an
  editor's value, and yields nothing on a second run.

## Adding a theme setting

1. Add a `NativeThemeProperty` to `NativeThemeProperties.All` with a stable alias and the recipe path it owns.
   For a dropdown, add or reuse a `ThemeChoiceSet` (new set ⇒ a new fixed key in the series) and reference its id.
2. Read it in `ThemeRecipeProjection.Project` and write it in `Flatten`.
3. Add the token and the CSS, as ADR-0013 already requires.

Step 2 is not optional: the round-trip test fails without it. Never rename or repurpose an alias or a recipe
path — both are a public contract. Style ids stay with `StyleRegistry`: sequential, immutable, monotonic, soft
limit 48 per registry; an item's Umbraco key is not its style id, and a reorder or rename must not change one.

## The property catalogue

65 native properties across 7 tabs. The Sections and Components tabs arrive with the section-style and
component-default work.

### General

| Alias | Label | Kind | Recipe path | Allowed |
| --- | --- | --- | --- | --- |
| `basedOn` | Based on | Text | `BasedOn` | — |
| `darkMode` | Dark mode | Choice | `DarkMode` | `off`, `auto` |

### Colours

| Alias | Label | Kind | Recipe path | Allowed |
| --- | --- | --- | --- | --- |
| `colorPrimary` | Primary | Color | `Colors.Primary` | — |
| `colorPrimaryHover` | Primary hover | Color | `Colors.PrimaryHover` | — |
| `colorSecondary` | Secondary | Color | `Colors.Secondary` | — |
| `colorAccent` | Accent | Color | `Colors.Accent` | — |
| `colorBackground` | Page background | Color | `Colors.Background` | — |
| `colorText` | Body text | Color | `Colors.Text` | — |
| `colorHeading` | Heading text | Color | `Colors.Heading` | — |
| `colorLinkHover` | Link hover | Color | `Colors.LinkHover` | — |
| `colorDark` | Dark surface | Color | `Colors.Dark` | — |

### Fonts

| Alias | Label | Kind | Recipe path | Allowed |
| --- | --- | --- | --- | --- |
| `fontHeadingId` | Heading font | Text | `Fonts.Heading.Id` | — |
| `fontHeadingName` | Heading font name | Text | `Fonts.Heading.Name` | — |
| `fontHeadingCategory` | Heading font category | Text | `Fonts.Heading.Category` | — |
| `fontBodyId` | Body font | Text | `Fonts.Body.Id` | — |
| `fontBodyName` | Body font name | Text | `Fonts.Body.Name` | — |
| `fontBodyCategory` | Body font category | Text | `Fonts.Body.Category` | — |
| `fontHosting` | Font hosting | Choice | `Fonts.Hosting` | `google`, `self` |
| `typeBaseSize` | Base text size | Integer | `Type.BaseSize` | — |
| `typeScale` | Heading scale | Choice | `Type.Scale` | `compact`, `balanced`, `dramatic` |
| `typeHeadingWeight` | Heading weight | Integer | `Type.HeadingWeight` | — |
| `typeUppercaseHeadings` | Uppercase headings | Boolean | `Type.UppercaseHeadings` | — |
| `typeLineHeight` | Body line height | Choice | `Type.LineHeight` | `tight`, `normal`, `relaxed` |
| `typeHeadingLineHeight` | Heading line height | Choice | `Type.HeadingLineHeight` | `tight`, `normal`, `relaxed` |
| `typeHeadingTracking` | Heading letter spacing | Choice | `Type.HeadingTracking` | `tight`, `normal`, `wide` |
| `typeBodyTracking` | Body letter spacing | Choice | `Type.BodyTracking` | `normal`, `wide` |
| `typeParagraphSpacing` | Paragraph spacing | Choice | `Type.ParagraphSpacing` | `compact`, `normal`, `relaxed` |
| `typeBodyWeight` | Body weight | Choice | `Type.BodyWeight` | `light`, `regular`, `medium` |
| `typeStrongWeight` | Bold text weight | Choice | `Type.StrongWeight` | `regular`, `semibold`, `bold` |
| `typeListIndent` | List indent | Choice | `Type.ListIndent` | `compact`, `standard`, `wide` |
| `typeListItemSpace` | List item spacing | Choice | `Type.ListItemSpace` | `tight`, `normal`, `relaxed` |
| `typeTableHeadWeight` | Table header weight | Choice | `Type.TableHeadWeight` | `regular`, `semibold`, `bold` |
| `typeLinkUnderline` | Link underline | Choice | `Type.LinkUnderline` | `underline`, `none` |

### Spaces

| Alias | Label | Kind | Recipe path | Allowed |
| --- | --- | --- | --- | --- |
| `spacingUnit` | Spacing scale | Choice | `Spacing.Unit` | `compact`, `standard`, `roomy` |
| `spacingSection` | Section padding | Choice | `Spacing.Section` | `compact`, `comfortable`, `spacious`, `extra` |
| `spacingMobile` | Section padding on mobile | Choice | `Spacing.Mobile` | `same`, `reduced`, `compact` |
| `spacingGutter` | Container gutters | Choice | `Spacing.Gutter` | `tight`, `standard`, `roomy` |
| `spacingCardPadding` | Card padding | Choice | `Spacing.CardPadding` | `compact`, `comfortable`, `spacious` |
| `spacingGap` | Grid gap | Choice | `Spacing.Gap` | `tight`, `standard`, `loose` |
| `spacingRhythm` | Vertical rhythm | Choice | `Spacing.Rhythm` | `tight`, `normal`, `relaxed` |
| `layoutWidth` | Content width | Choice | `Layout.Width` | `narrow`, `standard`, `wide`, `fluid` |
| `layoutDensity` | Layout density | Choice | `Layout.Density` | `compact`, `balanced`, `airy` |
| `layoutSectionWidth` | Section width | Choice | `Layout.SectionWidth` | `standard`, `wide`, `extra-wide`, `full` |
| `layoutHeadingAlign` | Heading alignment | Choice | `Layout.HeadingAlign` | `start`, `center`, `end` |

### Buttons

| Alias | Label | Kind | Recipe path | Allowed |
| --- | --- | --- | --- | --- |
| `shapeButtons` | Button corners | Choice | `Shape.Buttons` | `square`, `rounded`, `pill` |
| `shapeButtonCase` | Button text case | Choice | `Shape.ButtonCase` | `normal`, `uppercase` |

### Effects

| Alias | Label | Kind | Recipe path | Allowed |
| --- | --- | --- | --- | --- |
| `shapeCorners` | Corner radius | Choice | `Shape.Corners` | `sharp`, `subtle`, `soft`, `rounded`, `extra`, `pill` |
| `shapeCards` | Card corners | Choice | `Shape.Cards` | `sharp`, `subtle`, `soft`, `rounded`, `extra`, `pill`, `leaf` |
| `shapeImages` | Image corners | Choice | `Shape.Images` | `sharp`, `subtle`, `soft`, `rounded`, `extra`, `pill`, `leaf` |
| `shapeInputs` | Field corners | Choice | `Shape.Inputs` | `sharp`, `subtle`, `soft`, `rounded`, `pill` |
| `shapeDropdowns` | Menu corners | Choice | `Shape.Dropdowns` | `sharp`, `subtle`, `soft`, `rounded`, `extra` |
| `shapeBorderWidth` | Border width | Choice | `Shape.BorderWidth` | `none`, `thin`, `medium`, `thick` |
| `shapeShadows` | Shadows | Choice | `Shape.Shadows` | `none`, `subtle`, `strong` |
| `shapeCardShadow` | Card shadow | Choice | `Shape.CardShadow` | `none`, `subtle`, `soft`, `elevated`, `floating`, `strong` |
| `shapeDropdownShadow` | Menu shadow | Choice | `Shape.DropdownShadow` | `none`, `subtle`, `soft`, `elevated`, `floating`, `strong` |
| `shapeHeaderShadow` | Header shadow | Choice | `Shape.HeaderShadow` | `none`, `subtle`, `soft`, `elevated`, `floating`, `strong` |
| `motionSpeed` | Motion speed | Choice | `Motion.Speed` | `instant`, `fast`, `normal`, `slow` |
| `motionEasing` | Motion easing | Choice | `Motion.Easing` | `standard`, `smooth`, `snappy`, `gentle` |
| `motionHoverLift` | Hover lift | Choice | `Motion.HoverLift` | `none`, `subtle`, `normal`, `strong` |

### Advanced

| Alias | Label | Kind | Recipe path | Allowed |
| --- | --- | --- | --- | --- |
| `breakpointPreset` | Breakpoints | Choice | `Breakpoints.Preset` | `compact`, `standard`, `wide` |
| `logoSize` | Logo size | Choice | `Logo.Size` | `small`, `medium`, `large`, `xlarge` |
| `logoHeight` | Logo height | Integer | `Logo.Height` | — |
| `logoShowName` | Show site name beside the logo | Boolean | `Logo.ShowName` | — |
| `customCss` | Custom CSS | Text | `CustomCss` | — |
| `customJs` | Custom JavaScript | Text | `CustomJs` | — |
