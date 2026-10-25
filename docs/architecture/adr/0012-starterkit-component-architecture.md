# ADR-0012: Starter Kit components: element pair + shared compositions + mapper + markup renderer + optional Razor override

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded; shape settled through SK-08.12 and 0.77–0.100)
- **Scope:** Starter Kit Block Grid components

## Context

Thirty-plus marketing blocks must look and behave consistently for editors (same tabs, heading editor, settings
chrome, visual pickers) and for visitors (same tokens, accessibility, resilience), while agencies can re-skin or
override any of them without forking the package.

## Decision

Each component is the same set of parts:

| Part | Where |
| --- | --- |
| Descriptor (id, aliases, view folder, variants, capabilities) | `Components/Marketing/MarketingComponents.cs` (`IComponentDescriptor`), registered in `ComponentRegistry` |
| Content + settings element pair with fixed keys | `StarterKitComponentSchemaInstaller.cs` → `EnsureSectionPairAsync` |
| Shared compositions | Block Heading (`heading`), Block Actions (`buttons`), Block Chrome (`background`, `spacing`, `responsive`) |
| Editor conventions | `HeadingEditorElements`, `ContentTabLayouts`, `EyebrowInHeadingElements`, `GridSettingsKeys`, visual-picker data types |
| Typed content model | `Components/Marketing/MarketingSectionModels.cs` (immutable records) |
| Layout ids | `Components/Marketing/<Name>Layout.cs` (`Normalize`, aliases for old ids) |
| Mapper (published element → model) | `SiteBuilder/Rendering/ComponentBlockMappers.cs` (`Build(...)` with a has-content predicate) |
| HTML | `IMarketingMarkupRenderer.Render<Name>` (`MarketingMarkupRenderer.cs`) |
| Razor override point | `Views/Partials/Umbfy/Components/<Folder>/Default.cshtml` (site may add `<Variant>.cshtml`) |
| Styles | `Client/public/umbfy-site.css`, BEM `umbfy-<component>__…`, theme tokens only |
| Variant pickers | `Client/src/shared/variants.ts` + generated `variants.generated.ts` |
| Licensing | feature key in `UmbfyFeatureCatalog` (ADR-0009) |
| Kits / importer | short type name in `BlueprintValueConverter.BlockTypes`; shown in the Blank kit's component library |

Rules:

- A block with nothing to show maps to `null` and renders nothing on the live site (preview shows a note).
- A block that throws is logged and skipped; the page still renders.
- All output is encoded; rich text is sanitised; CSS values are tokens or validated literals.

## Consequences

- Adding or aligning a component touches all rows above; skipping one leaves an inconsistent editor or a dead
  property. The `starterkit-component` skill holds the checklist.

## Enforced by

- `ComponentFrameworkTests`, `HeadingEditorTests`, `SiteBuilderTests` (variant catalogue), per-component `Sk0xx*Tests`
- [docs/packages/StarterKit/SITE-BUILDER.md](../../packages/StarterKit/SITE-BUILDER.md) (§2 pipeline, §5 custom components)
