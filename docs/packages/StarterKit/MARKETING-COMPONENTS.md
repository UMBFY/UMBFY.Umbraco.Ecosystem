# Marketing Components (SK-07)

Production content & marketing library built on the SK-05/SK-06 Component Framework.

**Package version:** `0.8.0`  
**Schema installer:** `starter-kit-component-schema-v3` / `umbfy.starterkit.component-schema/3`

## Status

**Implemented** — 14 marketing components registered on the shared `IComponentRegistry`. CleanHost smoke: `/__umbfy/validation/marketing-components/smoke`.

## Catalogue

| Component | Id | Content alias | Category |
| --- | --- | --- | --- |
| Feature Grid | `umbfy.component.feature-grid` | `umbfyFeatureGrid` | features |
| Card Grid | `umbfy.component.card-grid` | `umbfyCardGrid` | cards |
| Content + Media | `umbfy.component.content-media` | `umbfyContentMedia` | content |
| CTA Banner | `umbfy.component.cta-banner` | `umbfyCtaBanner` | cta |
| Accordion / FAQ | `umbfy.component.faq-accordion` | `umbfyFaq` | content |
| Testimonials | `umbfy.component.testimonials` | `umbfyTestimonials` | cards |
| Statistics | `umbfy.component.statistics` | `umbfyStatistics` | content |
| Logo Cloud | `umbfy.component.logo-cloud` | `umbfyLogoCloud` | cards |
| Pricing Table | `umbfy.component.pricing-table` | `umbfyPricing` | cta |
| Image Gallery | `umbfy.component.image-gallery` | `umbfyImageGallery` | media |
| Icon List | `umbfy.component.icon-list` | `umbfyIconList` | features |
| Related Content | `umbfy.component.related-content` | `umbfyRelatedContent` | cards |
| Video Embed | `umbfy.component.video-embed` | `umbfyVideoEmbed` | media |
| Tabs | `umbfy.component.tabs` | `umbfyTabs` | content |

## Architecture notes

- Reuses Button Group, Link resolution, AppearanceResolver, Theme Engine, SK-04 assets.
- Item models are typed (`FeatureItem`, `CardItem`, …); Block List Element Types provisioned for items.
- Native Media Picker / Multi URL Picker / Rich Text / Toggle / Numeric used when available; CleanHost falls back to text editors without destructive overwrite.
- Compatibility fields (`itemsJson`, `buttonsJson`) remain for SK-05/SK-06 hosts — not the preferred editor UX.
- Video embeds allow-list YouTube (nocookie) and Vimeo only — no arbitrary iframe HTML.
- FAQ uses `details`/`summary`; Tabs use WAI-ARIA + `umbfy-tabs.js`.

## Compatibility migration

Existing SK-05/SK-06 Element Types are not rewritten. Schema installer v3 is additive. JSON compat fields are transitional adapters only.

## Related docs

Per-component guides in this folder (`FEATURE-GRID.md`, `CTA-COMPONENTS.md`, …). Schema details: [MARKETING-SCHEMA.md](./MARKETING-SCHEMA.md).
