# Document Type Structure

Root folder: **UMBFY Starter Kit** (`a1000001-1111-4000-8000-000000000001`)

| Folder | Purpose |
|---|---|
| 01 Pages | Future page catalogue (SK-08); reserved |
| 02 Compositions | Reusable compositions when required |
| 03 Components | Component content Element Types |
| → Heroes & Introductions | `umbfyHero` |
| → Content & Text | `umbfyTextSection`, `umbfyContentMedia` |
| → Features & Benefits | `umbfyFeatureGrid`, `umbfyIconList` |
| → Cards & Listings | `umbfyCardGrid`, `umbfyRelatedContent` |
| → Media & Galleries | `umbfyImageGallery`, `umbfyVideoEmbed` |
| → Conversion & CTA | `umbfyCtaBanner`, `umbfyPricing` |
| → Social Proof | `umbfyTestimonials`, `umbfyStatistics`, `umbfyLogoCloud` |
| → Interactive Content | `umbfyFaq`, `umbfyTabs`, `umbfySearchResults` |
| → Layout | `umbfySection`, `umbfyTwoColumns`, `umbfyThreeColumns`, `umbfySpacer` (0.31) |
| → Forms | `umbfyContactForm`, `umbfyNewsletter` (0.31) |
| → Header & Footer Builder | Header and Footer rows and blocks (0.31) |
| 04 Component Settings | `*Settings` Element Types |
| 05 Shared Items | Button, Feature/Card/FAQ/Testimonial/Statistic/Logo/Gallery/Tab items, Pricing Plan, Social Link |
| 06 Site Settings | `umbfySiteConfig`, `umbfyWebsiteSettings`, Header, Footer, Menu, Theme (the SK-06 `umbfySiteSettings` element was removed in 0.25.0) |
| 07 Internal | SK-05/06/07 demo Document Types |

Element Types share Document Type containers in Umbraco 17/18.

Since 0.31.0 settings and item element types use plain names ("Hero Settings", "Button", "Menu Item"); the
upgrade renames only names that still start with "UMBFY ", so names an agency chose stay.

