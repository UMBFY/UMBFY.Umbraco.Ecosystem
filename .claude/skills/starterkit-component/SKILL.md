---
name: starterkit-component
description: Checklist for adding a new Starter Kit Block Grid component or bringing an existing one in line with the others ("set it up like the other components"). Use for any work on src/Extensions/StarterKit components, their schema, mapper, renderer, Razor partial, CSS, variant picker, kit JSON or tests.
---

# Starter Kit component checklist

A component is consistent only when **every row** below is done (ADR-0012). Use an existing, complete component as
the reference: Map (`MapContentKey`) or Gallery (`ImageGalleryContentKey`). Grep its key/alias and mirror each hit.

Base path: `src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/` (`K/` below). Tests:
`src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests/`.

## 1. Identity

- [ ] `K/StarterKitConstants.cs`: `<Name>ComponentId = "umbfy.component.<kebab>"`.
- [ ] `K/Components/Schema/ComponentSchemaAliases.cs`: content + settings aliases and **new fixed GUID keys** (next free in the `a1000001-0007-…` series). Never reuse or change a shipped key.
- [ ] `K/Components/Marketing/MarketingComponents.cs`: `IComponentDescriptor` (id, aliases, `ViewFolder`, variants) and add it to the registry list.

## 2. Schema (see `starterkit-schema` skill for upgrade rules)

- [ ] `StarterKitComponentSchemaInstaller.cs`: `EnsureSectionPairAsync(...)` with content props and `AppearanceProps(dts, <Settings>Key, minimal: true)`. Do **not** declare `heading`, `buttons`, `background`, `spacing`, `responsive` here; compositions provide them.
- [ ] `…ElementCompositions.cs`: content key in `HeadingCompositionTargets`; settings key in `ChromeCompositionTargets`. Add to `ActionsCompositionTargets` only if buttons belong on the composition (most newer blocks add `buttons` in their own fields step instead).
- [ ] `…Fields.cs`: content key in `HeadingEditorElements`; a `ContentTabLayouts` entry starting with `"heading"` and ending with `"buttons"`; `EyebrowInHeadingElements` if eyebrow lives in the heading.
- [ ] `…Design.cs`: settings key in `GridSettingsKeys` if it has columns; call your `Ensure<Name>FieldsAsync` next to `EnsureMapFieldsAsync`.
- [ ] `StarterKitComponentSchemaInstaller.<Name>.cs` (partial): buttons via `EnsureMissingPropertiesAsync`, settings choices via `ChoiceAsync`/`EnsureDropdownAsync` with visual pickers, toggles that default on use `SiteBuilderAliases.ToggleOnDataTypeKey`.
- [ ] `…SiteBuilder.cs`: `ComponentSettings` (component id → settings key; gives variant picker + Design & Motion), `FriendlyElements` (editor name, description, icon), `FriendlyNames` (settings name).
- [ ] `K/Components/Schema/BlockGridLayout.cs`: Block Grid entry in the right group.

## 3. Model, mapping, rendering

- [ ] `Components/Marketing/MarketingSectionModels.cs`: immutable `record <Name>Content(string Heading, …, int HeadingLevel = 2, UmbfyButtonGroup? Buttons = null)`.
- [ ] `Components/Marketing/<Name>Layout.cs`: `Variants`, `Normalize` (map old ids), `UsesColumns` if relevant.
- [ ] `SiteBuilder/Rendering/ComponentBlockMappers.cs`: `Build(context, <Id>, "<kind>", () => new …, content => <has something to show>, _markup.Render<Name>)`. The predicate must be false when there is nothing visible (block hidden live, like every other block).
- [ ] `Components/Marketing/MarketingMarkupRenderer.cs` + `IMarketingMarkupRenderer`: `Render<Name>`; open with `OpenSection(model, "<kind>", c.HeadingLevel, c.Heading, …, c.Description)`; encode everything (`E(...)`); `AppendButtons`; `Close(sb)`.
- [ ] `K/Views/Partials/Umbfy/Components/<ViewFolder>/Default.cshtml` calling `renderer.Render<Name>(Model)` (copy Map's).
- [ ] CSS: `K/Client/public/umbfy-site.css`, BEM `umbfy-<kind>__…`, tokens only; place the block **before** the "page layout (SK-08.4.7)" section; support `.umbfy-grid--fixed` if it has a grid.
- [ ] Variant picker: `K/Client/src/shared/variants.ts` (variant → thumbnail), then regenerate `variants.generated.ts` (see `validate-change`).
- [ ] Never call an external service while rendering (ADR-0015).

## 4. Licensing, kits, catalogue, docs

- [ ] `Licensing/UmbfyFeatureCatalog.cs`: `Block(<Id>, "<Name>", <ContentAlias>)` unless it is a Basic; regenerate the portal catalogue (`umbfy-licensing` skill).
- [ ] `StarterSites/BlueprintValueConverter.cs` `BlockTypes`: short name(s) → content alias.
- [ ] `StarterSites/Kits/blank.json` component library: one realistic instance (no fake URLs). Other kits where it fits.
- [ ] `Components/Demo/ComponentLibraryDocument.cs` and `Components/Catalog/ComponentPlayground.cs` sample.
- [ ] Docs: `docs/packages/StarterKit/<NAME>.md` + package `CHANGELOG.md` entry under the version that ships it.

## 5. Tests (add to the component's `Sk0xx<Name>Tests.cs`)

- [ ] Renderer: every variant, encoding of hostile input, empty state.
- [ ] Schema parity via reflection: in `HeadingCompositionTargets`, `HeadingEditorElements`, `ChromeCompositionTargets`, `ContentTabLayouts` (see `Sk100InstagramFeedTests.Schema_SetsUpInstagramFeed_LikeTheOtherBlocks`).
- [ ] `Sk098KitRefreshTests`: importer alias `InlineData` + Blank component library list.
- [ ] Component design count / catalogue tests if they pin a number.

Then run `validate-change` (both Umbraco channels + a host import of the Blank kit).
