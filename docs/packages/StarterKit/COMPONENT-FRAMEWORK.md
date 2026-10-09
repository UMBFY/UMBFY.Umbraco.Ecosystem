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

## Deferred

- Marketing catalogue (testimonials, pricing, galleries) — SK-07+
- Full mega-menu visual composition
- Custom Component Explorer UI
- Analytics dispatch (tracking metadata only)
- Corporate document type library (SK-08)
