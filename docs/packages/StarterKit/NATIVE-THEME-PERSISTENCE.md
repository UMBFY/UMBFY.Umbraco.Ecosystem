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
idempotent (ADR-0011): it only fills a native property that is empty, per culture, on draft and published alike,
and running it twice changes nothing.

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

## Adding a theme setting

1. Add a `NativeThemeProperty` to `NativeThemeProperties.All` with a stable alias and the recipe path it owns.
2. Read it in `ThemeRecipeProjection.Project` and write it in `Flatten`.
3. Add the token and the CSS, as ADR-0013 already requires.

Step 2 is not optional: the round-trip test fails without it. Never rename or repurpose an alias or a recipe
path — both are a public contract. Style ids stay with `StyleRegistry`: sequential, immutable, monotonic, soft
limit 48 per registry; an item's Umbraco key is not its style id, and a reorder or rename must not change one.

## The property catalogue

60 native properties across 7 tabs. The Sections and Components tabs arrive with the section-style and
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
