# Component Catalogue

For the per-component list of styles, shared compositions and capabilities, see
[COMPONENT-MATRIX.md](COMPONENT-MATRIX.md) (generated from the registry).

`IComponentCatalog` / `ComponentCatalog` wraps the registry with category metadata for Block Grid grouping and APIs.

## Registry categories

| Id | Display name | Sort |
| --- | --- | --- |
| heroes | Heroes & Introductions | 10 |
| content | Content & Text | 20 |
| features | Features & Benefits | 30 |
| cards | Cards & Listings | 40 |
| media | Media & Galleries | 50 |
| cta | Conversion & CTA | 60 |
| layout | Layout & Structure | 70 |
| navigation | Navigation & Global | 80 |
| advanced | Advanced & Integrations | 90 |

## Features

- Category listing and `GetByCategory`
- Keyword / name / description search
- Capability filtering (`SupportsButtonGroup`, `SupportsResponsive`, …)
- Catalog sort order per component

## Catalogue API

Lists every component with its styles and renders a sample of each. The automatic render checks use it
([QA pipeline](./QA-PIPELINE.md)); there is no screen for it. The Component Playground dashboard that showed it was removed.

| Piece | Path |
| --- | --- |
| Groups | `Components/Catalog/ComponentPlayground.cs` — Layout, Content, Media, Navigation, Interactive, Forms, Integrations, Commerce |
| Management API | `GET …/umbfy/starter-kit/components/catalog`, `…/{id}`, `…/{id}/preview` |
| Sample HTML | `IComponentLibraryDocument.RenderComponentHtmlAsync` (same pipeline as the FE library document) |

Utility / planned entries (Contact Form, Newsletter, Image, Spacer, Maps placeholder) appear with status badges and are not in `IComponentRegistry`.

See also `docs/packages/StarterKit/sk-next/`.
