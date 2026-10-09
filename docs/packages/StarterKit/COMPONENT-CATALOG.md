# Component Catalogue

`IComponentCatalog` / `ComponentCatalog` wraps the registry with category metadata for future backoffice UI.

## Categories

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

Prefers native Block Grid catalogue initially. Custom Component Explorer is deferred.
