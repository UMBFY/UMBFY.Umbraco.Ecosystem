# SK-R01 — Release-candidate audit, component matrix and migration contract

Issue: [#265](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues/265) · Epic: [#430](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues/430)

**Audited baseline:** `develop` @ `1a0113ac391e2f58e92ac922338f21edb40fa3f1`, package `0.103.0`.
**Integration branch:** `feature/starterkit-enterprise-design-system` (from that commit).
**Scope:** `src/Extensions/StarterKit` only. Counts below were extracted from the code at that commit, not from
earlier audit documents (`AUDIT-2026-10-11.md`, `SCHEMA-AUDIT.md`, `SK-08-12-DESIGN-EDITOR-AUDIT.md`,
`SK-UX-HEADING-01-AUDIT.md` are superseded as release-candidate evidence).

`feature/starter-kit` (0.104.0, first-boot starter site) is 2 commits ahead of this baseline and 187 behind it.
That work is **not** in scope here and must be rebased onto `develop` separately before it can ship.

---

## 1. Verified inventory (counts from code at the baseline)

| Area | Count | Source of truth |
| --- | --- | --- |
| Component descriptors (`IComponentDescriptor`) | **36** | `Components/FoundationComponents.cs`, `Components/TextSectionComponent.cs`, `Components/Marketing/MarketingComponents.cs` |
| Component ids (`StarterKitConstants.*ComponentId`) | **36** | `StarterKitConstants.cs` — 1:1 with descriptors |
| Declared variants | **179** | descriptor `SupportedVariants` |
| Catalogue categories | **9** | `Components/Catalog/ComponentCategories.cs` |
| Element/Document type aliases | **88** consts | `Components/Schema/ComponentSchemaAliases.cs` |
| Site Builder aliases | **156** consts | `SiteBuilder/SiteBuilderAliases.cs` (+21 header, +22 footer) |
| Shared element compositions | **3** | `BlockHeading`, `BlockActions`, `BlockChrome` |
| Property editor UIs | **29** | `PropertyEditors/PropertyEditorCatalog.cs`, mirrored in `Client/src/constants.ts` |
| Lit elements | **39** (30 property editors + 9 dashboards) | `Client/src/**/*.element.ts` |
| Razor partials | **73** across 32 component view folders | `Views/Partials/Umbfy/Components` |
| Design token id constants | colour, `type.*` (14 roles), `space.0–32` (13), `radius.*`, `shadow.*`, `motion.*`, `breakpoint.*` | `DesignSystem/DesignTokenIds.cs` |
| Test files / assertions | **88 files**, **909** `[Fact]`/`[Theory]` | `tests/` (Tests, Umbraco17.Tests, ArchitectureTests) |
| Package docs | 135+ markdown files | `docs/packages/StarterKit` |

Capability flags are `SupportsVariants`, `SupportsAppearanceTokens`, `SupportsNesting`, `Previewable`,
`SupportsButtonGroup`, `SupportsResponsive`, `SupportsTracking`. Marketing components use two shorthands:
`Mc.Standard` (variants + appearance + responsive + previewable) and `Mc.WithButtons` (`Standard` + button group +
tracking).

`Image`, `Spacer`, `TwoColumns` and `ThreeColumns` exist as **views only**, rendered through the
`section-container` / `columns` descriptors. Contact Form and Newsletter live in `SiteBuilder/Forms` and
`SiteBuilder/Marketing`, not in the component registry. There is no Divider, Document Centre, Data Table or
Callout component, and no Search Results component.

---

## 2. Component acceptance matrix

Columns: **Cat** = catalogue category · **V** = declared variants · **H** = Block Heading composition ·
**A** = Block Actions composition · **C** = Block Chrome composition (background / spacing / visibility) ·
**Caps** = `S` Standard, `B` WithButtons, `T` tracking, `N` nesting · **Class** = audit classification.

| Component (id suffix) | Cat | V | H | A | C | Caps | Default variant | Class |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| hero | heroes | 9 | ✓ | ✓ | ✓ | S+B+T | centered | Refactor |
| text-section | content | 0 | ✓ | ✓ | ✓ | S+B | default | Refactor |
| feature-grid | features | 5 | ✓ | ✓ | ✓ | B | icon-top | Refactor |
| card-grid | cards | 6 | ✓ | ✓ | ✓ | B | standard | Refactor |
| content-media | content | 9 | ✓ | ✓ | ✓ | B | image-right | Refactor |
| cta-banner | cta | 5 | ✓ | ✓ | ✓ | B | centered | Refactor |
| faq-accordion | content | 6 | ✓ | — | ✓ | S | single-column | Refactor |
| testimonials | cards | 8 | ✓ | — | ✓ | S | grid | Refactor |
| statistics | content | 6 | ✓ | — | ✓ | S | grid | Refactor |
| logo-cloud | cards | 7 | ✓ | — | ✓ | S | static-grid | Refactor |
| pricing-table | cta | 6 | ✓ | ✓ | ✓ | B | three-plans | Refactor |
| image-gallery | media | 5 | ✓ | — | ✓ | B | grid | Refactor |
| icon-list | features | 7 | ✓ | — | ✓ | B | vertical | Refactor |
| related-content | cards | 5 | ✓ | — | ✓ | B | standard | Refactor (Page Listing) |
| video-embed | media | 4 | ✓ | — | ✓ | B+T | responsive | Refactor |
| tabs | content | 5 | ✓ | — | ✓ | S | horizontal | Refactor |
| team | cards | 7 | ✓ | — | ✓ | S | grid | Refactor |
| process | features | 7 | ✓ | — | ✓ | S | numbered | Refactor |
| countdown | cta | 6 | ✓ | — | ✓ | B | stacked | Refactor |
| schedule | content | 5 | ✓ | — | ✓ | B | list | Refactor |
| case-study | cards | 6 | ✓ | — | ✓ | B | grid | Refactor |
| map | media | 6 | ✓ | — | ✓ | B | split | Refactor |
| instagram-feed | media | 3 | ✓ | — | ✓ | B | grid | Retain |
| embed | media | 3 | ✓ | — | ✓ | B | contained | Retain |
| html-embed | media | 3 | ✓ | — | ✓ | B | contained | Retain |
| code | content | 3 | ✓ | — | ✓ | B | dark | Retain |
| site-map | cards | 3 | ✓ | — | ✓ | B | tree | Retain |
| section-container | layout | 1 | — | — | — | S+N | default | Retain |
| columns | layout | 6 | — | — | — | S+N | two-equal | Refactor (responsive columns) |
| button-group | cta | 2 | — | — | — | B+T | default | Retain |
| header | navigation | 8 | — | — | — | S+B | standard | Refactor (#437) |
| navigation | navigation | 5 | — | — | — | S | horizontal | Refactor (#437) |
| footer | navigation | 9 | — | — | — | S | multi-column | Refactor (#437) |
| branding | navigation | 1 | — | — | — | S | default | Consolidate into global branding (#432) |
| social-links | navigation | 1 | — | — | — | T | default | Consolidate into global business info (#432) |
| breadcrumbs | navigation | 1 | — | — | — | — | default | Retain |

**Composition coverage:** Heading 27 targets, Actions 7 targets, Chrome 27 targets. Every content element that is
in the Heading target list is a candidate for the Intro/Outro refactor in #435; the 7 Actions targets already own
a `buttons` property whose alias must be preserved.

**Gaps common to all marketing components:** no Outro, no `showIntro`/`showOutro` toggle, no separate eyebrow or
description property (description is per-block, eyebrow is inside the heading JSON), no section-style reference,
no image/background effect setting beyond `ComponentDesign`/`MotionSettings`, and no component-owned global
defaults.

---

## 3. Design system audit

| Contract | Today | Target (#432/#433) | Class |
| --- | --- | --- | --- |
| Theme persistence | **one** property `themeDesign` on `umbfyTheme`, one JSON `ThemeRecipe` (`SchemaVersion`, 11 sub-records), edited by a **2,079-line** single Lit editor `theme-designer.element.ts` | native Umbraco tabs/groups (General, Colours, Fonts, Spaces, Buttons, Sections, Effects, Components, Advanced) as the authoritative values, projected onto the **same** `ThemeRecipe` compiler contract; `themeDesign` becomes the derived snapshot (ADR-0020, §5.2) | Refactor |
| Colour tokens | `DesignTokenIds` colour ids (brand, surface, text, border, status, button) + `RecipeColors` (primary/secondary/accent/background/text/heading/hover/dark) | add customer-defined colours and shades; keep ids | Refactor |
| Palettes | `ColorSchemes.BuiltIn`, `DesignPresets`, `ThemeRecipePresets`, `BrandThemes`, `BuiltInThemes` | Corporate/Modern/Minimal/Creative/Technology/Luxury as editable starting configurations | Consolidate (5 preset sources) |
| Typography | `RecipeTextStyles` = **unlimited named presets** keyed to a `RoleId` (`type.h2`), plus `TypographyScale`, 14 `type.*` roles | HTML tag-driven global typography (h1–h6, p, small, strong, em, ul, ol, li, a, blockquote, table, caption, code, pre) + eyebrow and button roles | Retire named presets after migration |
| Visual size vs tag | `HeadingValue.Element` (tag) + `Weight` (s/m/l/d) — partially separate already | explicit tag/size separation | Refactor |
| Spacing | `SpacingScale` canonical rem map `space.0,1,2,3,4,6,8,10,12,16,20,24,32`; `RecipeSpacing` (unit/section/mobile/gutter/cardPadding/gap/rhythm) | one global scale None→4XL. **Maps onto existing ids with no renames:** 0→`space.0`, 8px→`space.2`, 16→`space.4`, 24→`space.6`, 32→`space.8`, 48→`space.12`, 64→`space.16`, 96→`space.24`, 128→`space.32` | Retain + extend defaults |
| Section styles | `RecipeScheme` (`umbfy-c{n}`, `ContentDefaultId`) — **colour scheme only**: bg, fg, muted, link, border, hover | full section style: background image/gradient/overlay/effects, border/surface, heading, eyebrow, description, links, buttons, layout, effects | **Largest missing piece** |
| Button styles | `RecipeButtonStyle` (`umbfy-btn-{n}`, base/scheme/shape/size/case/weight) + `ButtonStyleCatalog.BuiltIn` + `ButtonStylePreset` | add padding, border, radius, shadow, icon, and explicit hover/focus/active/disabled states | Refactor |
| Effects / motion | `MotionSettings`, `ComponentDesign`, `UmbfyMotion`, `umbfy-motion.js` (parallax intensity, hover effects) | reuse as-is; add background/image effect vocabulary | Retain |
| Component defaults | `ComponentAppearanceSettings` + descriptor `DefaultAppearance` | global per-component defaults in theme | Extend |
| Resolution order | `AppearanceResolution`, `TokenReferenceResolver`, `BlockAppearanceMapper` | one documented property-specific precedence model | Refactor + document |
| CSS output | `ThemeCssCompiler` (324 lines), `CssVariableGenerator` (168), `CssOptimizer`, `CssContentHasher`, `LocalFileAssetStorageProvider`, `ThemeAssetEndpointExtensions` | unchanged pipeline; add section/button style CSS | Retain |
| Style ids | `StyleRegistry` — sequential, immutable, monotonic, `SoftMaxStyles = 48` | unchanged; this already satisfies the "stable IDs" requirement | **Retain as-is** |

Style id limits are a soft 48 per registry, which is the "reasonable technical limit" the specification allows
for "unlimited-in-principle" named section styles. No change needed.

---

## 4. Property editors (29)

Twelve JSON-schema editors (`ALL_PROPERTY_EDITOR_ALIASES`): ThemeSelector, ColorTokenPicker, TypographyPicker,
HeadingEditor, MediaSource, SpacingPicker, LayoutPicker, BackgroundEditor, ResponsiveEditor, SectionAppearance,
ButtonStylePicker, TrackingSettings. Seventeen Site Builder editors: VariantPicker, IconPicker, Choice,
DropdownChipPicker, ThemeDesigner, NewsletterTarget, HeaderDesigner, MenuDesigner, FooterDesigner,
ComponentDesigner, LayoutPreview, VisualChoice, ColumnsPicker, PageLayoutPicker, AnalyticsProviderPicker,
BreadcrumbStylePicker, BreadcrumbPlacementPicker.

`visual-choice.element.ts` already exposes `UmbfyVisualChoiceBase` (95 lines) — the shared primitive #434 calls
for. It is **under-used**: only `columns-picker` extends it. LayoutPicker, VariantPicker, ButtonStylePicker,
SpacingPicker, PageLayoutPicker, BreadcrumbStylePicker and BreadcrumbPlacementPicker each extend `UmbLitElement`
and re-implement selection chrome. Consolidating those seven onto `UmbfyVisualChoiceBase` is the #434 work;
no new primitive is needed.

Classification: **Retain** MediaSource, IconPicker, TrackingSettings, NewsletterTarget, AnalyticsProviderPicker,
LayoutPreview, Choice, DropdownChipPicker. **Retain as-is** ColumnsPicker (already on the base). **Refactor onto `UmbfyVisualChoiceBase`** the seven
listed above.
**Consolidate** ThemeDesigner into native tabs (#432). **Refactor** HeadingEditor into separate native fields
(#435). **Extend** SectionAppearance to the full section-style contract (#433).

---

## 5. Migration contract (binding for #432–#438)

Existing infrastructure to reuse — do not add a parallel upgrader: `Composers/StarterKitSchemaUpgrader.cs`,
`StarterKitSchemaStartupHandler.cs`, `ComponentSchemaAliases.SchemaInstallerVersion`
(currently `starter-kit-component-schema-v18`), `LegacyEyebrowUpgrade`, `LegacyPropertyValueAdapters`,
`CountdownDateUpgrade`, `StarterKitSchemaRetirement`, `StarterKitThemePackageMigrationPlan`,
`HeaderFooterConsolidator`, `GlobalDefaultsRetirement`, `EnsureMissingPropertiesAsync` /
`RepointPropertyAsync` (ADR-0011, additive only).

### 5.1 Heading → Intro/Outro (highest risk)

`HeadingValue` is a single JSON value on alias `heading` (data type `dts.Heading`) carrying
`Text, Element, Eyebrow, EyebrowPosition, EyebrowAlign, Weight, Line, LineWidth, Align`, with a documented
`LabelExpression` UFM fragment, a plain-string legacy path, a legacy `levelAlias` dropdown path and a legacy
separate-eyebrow path. It is attached to **27** content elements.

Contract:

- `heading` keeps its alias, data type and stored JSON. New native properties are **added**:
  `showIntro, introEyebrow, introHeading, introHeadingTag, introDescription, introButtons` and the matching
  `showOutro, outroEyebrow, outroHeading, outroHeadingTag, outroDescription, outroButtons`.
- Read order stays `intro* → heading JSON → legacy string`. `HeadingValue.Read` and `HeadingMarkup` keep working
  unchanged so existing custom Razor and views do not break.
- Projection is one-way at read time first; a backfill writes `intro*` from `heading` only where `intro*` is
  empty, per culture, for draft and published versions, and is idempotent.
- `Weight`, `Line`, `LineWidth`, `Align`, `EyebrowPosition` move to the section style. The values stay readable
  on `heading` until #433 ships their section-style equivalents; only then is the appearance half of
  `HeadingValue` marked obsolete, and the property is never removed in V1.
- `heading` is **not** deleted in V1. Retirement is a post-V1 decision with its own ADR.

### 5.2 Theme

> **Superseded by [ADR-0020](../../architecture/adr/0020-starterkit-native-theme-persistence.md).** The audit, written
> before that ADR was accepted, called `themeDesign` the canonical persisted contract. It is not. The accepted
> model is: **the Theme node's native properties are the authoritative persisted values**, `ThemeRecipe` is the
> **compiler contract** that `ThemeRecipeBuilder` and the CSS pipeline consume, and the `design` property
> (alias `themeDesign`) is a **derived compatibility snapshot** — written only by
> `ThemeNotificationHandler` from the projection on save, and read only as the migration input for values whose
> native owner does not exist yet. Nothing else writes it.
>
> What follows from that, and holds for the rest of this document:
>
> - An empty native property is a value, not an absence, once the theme holds any native value: it clears the
>   setting (`ThemeRecipeProjection` documents all five states). Before #432 this fell back to the snapshot, so
>   Custom CSS and Custom JavaScript could not be removed.
> - A new theme is seeded by writing native properties (starter-site import, theme presets), never by writing
>   the snapshot.
> - `ThemeRecipe.SchemaVersion` still gates the recipe's own shape; the one-time backfill from the snapshot to
>   the native properties is gated by the `UMBFY.StarterKit.NativeTheme` stamp and is idempotent.

`RecipeTextStyles.Styles`
(named typography presets) are mapped onto HTML tag roles by `RoleId`, kept in the payload during V1 and
resolved last in precedence so existing sites render identically. `Locks` and `LockablePanels`
(`colors, fonts, type, shape, layout, motion, advanced`) must gain `sections` and `buttons` entries if those
panels become lockable, appended, never reordered.

### 5.3 Non-negotiable

Preserve: stable GUID keys, content GUIDs and relationships, draft and published values, every culture variant,
values of disabled components, explicit zero spacing distinct from inherited, customer Razor files and CSS,
registered custom layouts, nested Block Grid/Block List JSON, documented public CSS variables (compatibility
mappings where a name must change). Every migration must be idempotent and tested twice-applied. Nothing is
silently deleted; no two competing implementations survive a completed migration.

### 5.4 Open verification items

- Native conditional property visibility on Umbraco 17 **and** 18 is unverified at this baseline. If 17 cannot
  express `showIntro`-driven visibility natively, the fallback is the existing UMBFY infrastructure or a minimal
  shared extension — **not** a new dependency on `UMBFY.Umbraco.PropertyRules` without owner approval.
- `ThemeRecipe.CustomCss` / `CustomJs` sanitisation boundaries must be re-reviewed when section styles gain
  background images and gradients (#268).

---

## 6. Release blockers and risks

| # | Item | Impact | Owner decision needed |
| --- | --- | --- | --- |
| B1 | Section styles are colour schemes only; the full contract in #433 §3.5 is largely new | Blocks #433, #436, #437 | No |
| B2 | Theme editing is one 2,079-line Lit editor; native tabs are a large rewrite of the editing surface over an unchanged payload | Blocks #432 | No |
| B3 | Named typography presets must be retired in favour of HTML tag typography while existing sites keep rendering | Blocks #433 | No |
| B4 | Heading JSON → Intro/Outro across 27 elements, with draft/published/culture backfill | Blocks #435, then #436 | No |
| B5 | Native conditional visibility unverified on Umbraco 17 | Blocks #435 field hiding | Only if a package dependency is the answer |
| B6 | Content Guard Publish Guard can cancel the starter Home publish on fresh installs (`IndexUnhealthy`) | Blocks #266, #273 | No — existing known issue |
| B7 | Instagram snapshot storage is per-server file system | Resolved: state moved to the site database (key/value); multi-server needs a shared DataProtection key ring | Closed |
| B8 | 5 overlapping preset sources (`DesignPresets`, `ThemeRecipePresets`, `BrandThemes`, `BuiltInThemes`, `ColorSchemes.BuiltIn`) | Consolidation needed before #433 presets | No |
| B9 | `feature/starter-kit` 0.104.0 is 187 commits behind `develop` | First-boot starter site work must be rebased or it is lost | Yes — confirm it rebases onto develop |
| B10 | Commercial feature allocation and permanent expiry policy | #269 | Yes — per epic #430 |

Not blockers, explicitly out of V1 scope: Hub simplification (#431), every P2 item in the specification, and all
components listed in Phase 10 beyond the P1 candidates.

## 7. Sequence confirmed

`#265` (this document) → `#432` → `#433` (coordinated with `#434`) → `#434` → `#435` → `#436` → `#437` → `#438`
→ P1 evaluation → `#266`/`#267`/`#268`/`#273` → `#269`. `#431` last, non-blocking.

Re-run the component acceptance matrix in §2 against the final release candidate; this inventory is scope
freeze, not release verification.

## 8. Release-candidate re-run (2026-12-21, package 0.104.0)

§2 has been re-run as asked above, against the release candidate rather than the frozen baseline, and is now
generated rather than written: [COMPONENT-ACCEPTANCE.md](./COMPONENT-ACCEPTANCE.md), produced by
`ComponentAcceptanceTests` from `IComponentRegistry` and the showcase plan, so it cannot drift from the code.

- **36 components, 185 variants, every one with an explicit result. 0 PENDING.** Each variant is rendered
  through the real renderer and has to carry its own `data-umbfy-variant`, on Umbraco 18 and 17.
- **158 Accepted** — rendered and demonstrated on a Component Showcase page a customer can open.
- **27 render but are not demonstrated as a page block**, each with its reason: 25 are site chrome (one header,
  footer, navigation, branding, breadcrumbs and social-links design is in force at a time, chosen in Site
  Settings), and 2 are the Button Group editor, which other components use for their button fields.

Two registry/schema mismatches that §2 recorded as gaps are closed rather than carried forward:

| Mismatch | Closed by |
| --- | --- |
| Columns advertised `one` and `four-equal`, which no block can store | The component now advertises the five ratios the Two Columns block really accepts (50/50, 30/70, 70/30, 25/75, 75/25), written to its own Column Widths setting, plus `three-equal`, demonstrated with the Three Columns block |
| Button Group was described as a stand-alone Block Grid component; no `umbfyButtonGroup` element type exists | Its catalogue description now says it is configured inside another component's buttons, so no editor looks for a block that cannot be added |

Still open on #265: a human visual pass over all 185 variants. The browser suites cover the showcase pages and
the design-system pages, not every variant, and no row in the report claims a person has looked at it.
