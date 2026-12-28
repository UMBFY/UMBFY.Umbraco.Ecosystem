# Starter Kit — Component Inventory

**Source:** `IComponentRegistry` (Foundation + Marketing) + Site Builder utility blocks  
**QA baseline:** `QA-REPORT-0.37.0-COMPONENT-LIBRARY.md` — 30 components / 122 variants validated on CleanHost FE library

## Playground taxonomy (SK-NEXT-01)

Maps registry categories and utilities onto editor-facing groups:

| Playground group | Registry / notes |
| --- | --- |
| Layout | `layout` (+ Spacer utility) |
| Content | `heroes`, `content`, `features`, `cards` |
| Media | `media` (+ Image utility) |
| Navigation | `navigation` |
| Interactive | `cta` + FAQ, Tabs, Countdown, Button Group |
| Forms | Contact Form, Newsletter (schema blocks; not in registry) |
| Integrations | `advanced` (empty) — Maps / custom embeds planned |
| Commerce | Pricing Table |

## Registered components (30)

### Foundation (11)

| Component | Id | Category | Variants | Razor | Status |
| --- | --- | --- | --- | --- | --- |
| Header | `umbfy.component.header` | navigation | 8 | Partial set + markup | Implemented and validated |
| Navigation | `umbfy.component.navigation` | navigation | 5 | Markup | Implemented and validated |
| Footer | `umbfy.component.footer` | navigation | 9 | Partial set + markup | Implemented and validated |
| Branding | `umbfy.component.branding` | navigation | 1 | Markup | Implemented and validated |
| Hero | `umbfy.component.hero` | heroes | 7 | Full | Implemented and validated |
| Section Container | `umbfy.component.section-container` | layout | 1 | Yes | Implemented and validated |
| Columns | `umbfy.component.columns` | layout | 6 | Yes | Implemented and validated |
| Button Group | `umbfy.component.button-group` | content* | 2 | Shared partial | Implemented and validated |
| Social Links | `umbfy.component.social-links` | navigation | 1 | Markup | Implemented and validated |
| Breadcrumbs | `umbfy.component.breadcrumbs` | navigation | 1 | Markup | Implemented and validated |
| Text Section | `umbfy.component.text-section` | content | 2 | Full | Implemented and validated |

\*Button Group is Interactive in playground taxonomy.

### Marketing (19)

| Component | Id | Category | Variants | Status |
| --- | --- | --- | --- | --- |
| Feature Grid | `umbfy.component.feature-grid` | features | 5 | Implemented and validated |
| Card Grid | `umbfy.component.card-grid` | cards | 6 | Implemented and validated |
| Content + Media | `umbfy.component.content-media` | content | 5 | Implemented and validated |
| CTA Banner | `umbfy.component.cta-banner` | cta | 5 | Implemented and validated |
| FAQ Accordion | `umbfy.component.faq-accordion` | content* | 4 | Implemented and validated |
| Testimonials | `umbfy.component.testimonials` | content | 5 | Implemented and validated |
| Statistics | `umbfy.component.statistics` | content | 4 | Implemented and validated |
| Logo Cloud | `umbfy.component.logo-cloud` | content | 4 | Implemented and validated |
| Pricing Table | `umbfy.component.pricing-table` | cards* | 4 | Implemented and validated (Commerce playground) |
| Image Gallery | `umbfy.component.image-gallery` | media | 4 | Implemented and validated |
| Icon List | `umbfy.component.icon-list` | features | 4 | Implemented and validated |
| Related Content | `umbfy.component.related-content` | cards | 2 | Implemented and validated |
| Video Embed | `umbfy.component.video-embed` | media | 2 | Implemented and validated |
| Tabs | `umbfy.component.tabs` | content* | 2 | Implemented and validated |
| Team | `umbfy.component.team` | content | 5 | Implemented and validated |
| Process | `umbfy.component.process` | features | 5 | Implemented and validated |
| Countdown | `umbfy.component.countdown` | advanced* | 4 | Implemented and validated |
| Schedule | `umbfy.component.schedule` | content | 4 | Implemented and validated |
| Case Studies | `umbfy.component.case-study` | cards | 5 | Implemented and validated |

\*Playground Interactive / Commerce overrides noted above.

## Utility blocks (not in `IComponentRegistry`)

| Block | Alias | Playground group | Status |
| --- | --- | --- | --- |
| Image | `umbfyImage` | Media | Partially implemented (utility) |
| Spacer | `umbfySpacer` | Layout | Partially implemented (utility) |
| Three Columns | `umbfyThreeColumns` | Layout | Partially implemented (covered by Columns) |
| Contact Form | `umbfyContactForm` | Forms | Implemented and validated (unregistered) |
| Newsletter | `umbfyNewsletterSignup` | Forms | Implemented and validated (unregistered) |

## Missing (SK-NEXT-03 candidates — do not implement in SK-NEXT-01)

| Capability | Status |
| --- | --- |
| Google Maps / Leaflet | Missing |
| Trusted HTML / iframe / calendar embeds (beyond Video) | Missing |
| Before/after comparison | Missing |
| Video gallery (distinct from Image Gallery / Video Embed) | Missing |
| Comparison table (beyond Pricing comparison variant) | Missing |
| Carousel/slider as first-class component | Partially implemented (gallery/testimonials carousel variants) |
| Content listing/filter | Partially implemented (Related Content) |

## Catalog / Playground surfaces

| Surface | Status |
| --- | --- |
| `IComponentCatalog` (search, category, capability) | Implemented and validated |
| FE `ComponentLibraryDocument` (`/__umbfy/validation/component-library` via CleanHost) | Implemented and validated |
| Blank kit Component library page | Partially implemented (omits newer marketing blocks) |
| Backoffice Component Playground dashboard | Missing → **SK-NEXT-01 deliverable** |
| Custom Visual Editor | Missing (excluded) |
