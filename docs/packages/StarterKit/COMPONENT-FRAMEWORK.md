# Component Framework (SK-05)

Production-ready, extensible component framework for UMBFY Starter Kit.

## Status

**Implemented** in package `0.6.x` (Text Section) and extended in `0.7.0` (SK-06 foundation library). Text Section + Hero Block Grid slices; site-scoped Header/Footer; typed models; Razor/markup rendering; theme appearance; SK-04 CSS assets.

## Pipeline

```text
Umbraco Published Page → Block Grid Item → Component Lookup → Content Mapping
→ Settings Validation → Theme Resolution → Appearance Resolution → Variant Selection
→ Asset Dependencies → Razor / Markup Rendering → Semantic HTML
```

## Key types

| Contract | Role |
| --- | --- |
| `IComponentDescriptor` | Metadata, variants, schemas, assets, capabilities |
| `IComponentRegistry` | Duplicate-safe registration (single registry) |
| `IComponentCatalog` | Category/search/capability filtering |
| `IComponentVariantResolver` | Validated variant → view mapping |
| `IComponentRenderer` | Typed `ComponentRenderContext` |
| `ITextSectionMarkupRenderer` | Deterministic HTML for tests/CMS smoke |
| `IFoundationComponentRenderer` / `IFoundationMarkupRenderer` | Header/Footer/Hero (+ shared) models and HTML |
| `IStarterKitComponentSchemaInstaller` | Idempotent Element Type provisioning (v2) |

## Content vs settings

- **Content**: heading, body, introduction, button group
- **Settings**: variant, section appearance tokens, responsive overrides

Do not embed arbitrary styling JSON in content text fields.

## Extensibility

Third-party packages register components via DI:

```csharp
registry.Register(new MyComponentDescriptor(...));
```

- Namespaced ids (`umbfy.component.*` or vendor prefix)
- Duplicate ids throw
- No reflection-based plugin discovery

## Status

Shipped since this framework was introduced:

- Marketing catalogue: feature/card grids, testimonials, statistics, logo cloud, pricing, gallery, FAQ, tabs, icon list,
  related content, video, newsletter ([MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md)).
- Mega menu: Menu item › Show as Mega Menu, the Mega Menu tab and the Menu Designer
  ([MENU-STYLES.md](./MENU-STYLES.md), [MENUS-HEADERS-FOOTERS.md](./MENUS-HEADERS-FOOTERS.md)).
- Analytics: consent-gated GA4/GTM/Matomo and marketing pixels read the tracking metadata
  ([COMPONENT-TRACKING.md](./COMPONENT-TRACKING.md), [MARKETING.md](./MARKETING.md)).
- Site document types: Home, Page, Article, Contact, Site Settings, Theme, Menu, Header, Footer (SK-08).

Not planned for the core package: a separate Component Explorer screen. Editors pick components from the Block Grid
catalogue, and the Starter Sites dashboard shows complete sites.
