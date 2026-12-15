# ADR-0020: Starter Kit theme: native properties persist, the recipe compiles

- **Status:** Proposed
- **Date:** 2026-12-13
- **Scope:** Starter Kit

## Context

A Theme node (`umbfyTheme`) stores its entire design in **one** property, alias `design`, holding a serialised
`ThemeRecipe`. That one property is edited by one Lit property editor, `theme-designer.element.ts`, which is
2,079 lines and growing. Everything the editor can express has to be expressed by that editor: tabs, groups,
collections, validation, keyboard behaviour, responsive workspace widths and backoffice conventions are all
hand-built instead of inherited from Umbraco.

This blocks the V1 programme (#430). The design system has to grow HTML tag typography, a global spacing scale,
full section styles and full button styles (#433). Adding each of those to a single bespoke editor costs more
than adding it to native tabs, and the result is less consistent with the rest of the backoffice than a stock
Umbraco property group. Editors asked for native, and reviewers cannot review a 2,000-line editor diff.

The naive fix — add native properties and keep the JSON blob editable too — gives two editable models for the
same value, which silently lose each other's edits. The opposite naive fix — delete `design` and persist only
native properties — breaks six existing readers, theme import/export, the starter-site blueprints that seed a
theme from a preset, the compiler's single input, and any rollback to a previous package version.

`ThemeRecipe` itself is not the problem. It is a good compiler input: one normalised object, versioned by
`SchemaVersion`, deterministic, already feeding `ThemeRecipeBuilder` → semantic tokens → hashed scoped CSS
(ADR-0013). The problem is that it is also the storage format and the editing surface.

## Decision

Separate the three roles that `design` currently plays.

1. **Native properties on `umbfyTheme` are the authoritative persisted values.** They live in native tabs and
   property groups — General, Colours, Fonts, Spaces, Buttons, Sections, Effects, Components, Advanced — using
   native fields and native Block List collections for the repeating ones (colour schemes, section styles, button
   styles). A custom property editor is used only where it carries real visual value, per #434; a dropdown that
   picks an appearance becomes a visual choice, a text field stays a text field.

2. **`ThemeRecipe` stays the canonical compiled contract.** Nothing downstream changes. `ThemeRecipeBuilder`,
   the token resolvers, `ThemeCssCompiler`, `CssVariableGenerator`, the asset pipeline, caching, hashing and the
   `[data-umbfy-theme="umbfy.design.{nodeKey:N}"]` scoping all keep their current input and behaviour.
   `ThemeRecipe.SchemaVersion` keeps gating upgrades.

3. **`design` becomes a derived snapshot, not an editing surface.** On save, the theme's native properties are
   projected into a `ThemeRecipe` and that recipe is written back to `design`. The property keeps its alias, its
   stored JSON shape and its `SchemaVersion`, so every existing reader keeps working untouched:
   `StarterKitDesignController`, `StarterKitThemeDesignerController` (gallery and preview), `StarterSiteImporter`,
   `ThemeNotificationHandler` and `UmbfyThemeAssets`. The property is removed from the editing surface; it is
   never presented as editable alongside the native tabs.

Rules that follow:

- **One owner per value.** A value is owned by exactly one native property. The projection is the only writer of
  `design`. No code path writes a native property from `design` except the one-time migration below.
- **Projection is pure and total.** `native properties → ThemeRecipe` is a pure function with no I/O, unit-tested
  field by field, and it must produce a recipe that round-trips: projecting, serialising, parsing and normalising
  yields an equal recipe. Determinism is a test, not an aspiration — the same native values must give the same
  JSON and therefore the same CSS hash.
- **Migration is additive and idempotent** (ADR-0011). On upgrade, native properties are backfilled from the
  existing `design` JSON, per culture, for draft and published versions, and **only where the native property is
  empty**. Running it twice changes nothing. An explicit zero or an explicit "none" is a value, not emptiness.
  <br>This includes the named style registries, which are collections rather than scalars: the upgrade writes the
  stored Section and Button Style registries into their native collections. It has to, because the node's other
  native values make an empty collection read as "the editor deleted every style"; until the registry is in the
  collection, that reading would be wrong and the styles would be lost on the first save (V1 issue #432).
- **Nothing is deleted in V1.** `design` is not removed, not renamed and not emptied. `theme-designer.element.ts`
  and its property editor alias stay registered so a site mid-upgrade still renders, and so that rolling the
  package back restores the old editor over data it still understands.
  <br>*(Owner decision, 2026-12-15: the native tabs are the final V1 editing surface. The Theme Designer visual
  editor is retired — it is not bound to any property, and it will not be re-bound to a workspace view in V1.
  What stays registered is a rollback path, not a second way to edit a theme, so no feature is added to it: the
  own-font card written for it while this was still open was taken out again, and the capability it offered is
  the Font Library's custom entries on the native Fonts tab. Nothing in this ADR's "nothing is deleted" rule
  changes; `design` remains the derived snapshot and the handler remains its only writer.)*
- **Stable ids survive, and the Block List item's key is what carries them.** A style's id must not change when
  it is renamed or reordered. The implementation takes the item's own Umbraco key as the style's identity
  (`StyleRegistry.SectionIdFor`, `ButtonIdFor`), because a key is unique, never reused and untouched by a rename
  or a reorder — so nothing has to allocate an id or write one back into the editor's content. The Content Style
  registry, which has no native collection yet, still uses the sequential `umbfy-c{n}` allocator, and the soft
  limit of 48 per registry is unchanged.
  <br>Registries written before the collections existed numbered their styles (`umbfy-s1`, `umbfy-btn-1`) and
  pages hold those numbers. Each such id maps to a fixed, derived key (`StyleRegistry.SectionKeyFor`), so the
  upgrade writes a legacy style into the collection under a key that resolves back to the id its pages
  reference. Renumbering a page's stored value is never necessary and never done.
  <br>*(This paragraph replaces the original wording, "the item's own Umbraco key is not the style id". That was
  the intent before the collections were built; the delivered design is the opposite and is the stronger
  guarantee, because an id derived from the key cannot drift from the item it names. V1 issue #432.)*
- **Scope and culture isolation.** A theme is content. Per-site and per-page theme assignment
  (`siteTheme`, `pageTheme`) is unchanged, variant values stay per culture, and draft stays separate from
  published: the projection runs on the version being saved, and the compiler keeps publishing from the published
  version.
- **Validation at the boundary.** Token references, token types and cycles are validated server-side on save by
  the existing `DesignTokenValidator`, `ThemeConfigurationValidator`, `TokenReferenceResolver` and
  `CssValueValidation`. An invalid reference fails the save with a message on the owning property; it never
  reaches the compiler and never produces partial CSS.
- **Presets stay presets.** `ThemeRecipePresets`, `DesignPresets`, `BrandThemes`, `BuiltInThemes` and
  `ColorSchemes.BuiltIn` are editable starting configurations applied *into* native properties. Applying one is a
  write to native properties, not a second persistence path.

## Consequences

Easier: every new design-system field in #433 is a native property plus a projection line plus a token, reviewable
in isolation. Editors get stock Umbraco behaviour for free. The theme editor stops being a single file that every
design change has to pass through.

Harder: the projection is a new contract that must be kept complete. A native property added without a projection
line is a value that is persisted and silently ignored by the compiler — a whole-class bug. A test must assert
that every native theme property alias is covered by the projection, so the omission fails CI rather than
shipping.

Must now always be true:

- `design` is written only by the projection, and read-only to editors.
- Every native theme property is projected; every projected value has exactly one native owner.
- The projection round-trips and is deterministic.
- The migration is idempotent, additive, per culture, and runs on draft and published alike.
- No downstream consumer of `ThemeRecipe` has to know that native properties exist.

This extends ADR-0013 rather than replacing it: recipe → semantic tokens → hashed scoped CSS is unchanged. It
supersedes ADR-0013 only in where the recipe comes from. ADR-0011's additive schema rules apply unchanged.

## Enforced by

- `ThemeEngine/Designer/ThemeRecipe.cs`, `ThemeRecipeBuilder.cs`, `StyleRegistry.cs`
- `Components/Schema/StarterKitComponentSchemaInstaller.Themes.cs` (native tabs and groups)
- `Composers/StarterKitSchemaUpgrader.cs` (idempotent backfill)
- `SiteBuilder/Themes/ThemeNotificationHandler.cs` (projection on save; the only writer of `design`)
- Starter Kit tests: projection completeness, round-trip, determinism and twice-applied migration
- [docs/packages/StarterKit/NATIVE-THEME-PERSISTENCE.md](../../packages/StarterKit/NATIVE-THEME-PERSISTENCE.md),
  [SK-R01-AUDIT-MATRIX.md](../../packages/StarterKit/SK-R01-AUDIT-MATRIX.md)
