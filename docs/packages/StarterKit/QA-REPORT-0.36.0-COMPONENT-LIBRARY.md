# Starter Kit QA — 0.36.0 component library

**Branch tip:** `feature/starter-kit` @ `31bfb51` (SK-08.13 / 0.36 merged)  
**Package:** `UMBFY.Umbraco.StarterKit` **0.36.0**  
**Validated:** 2026-10-13  
**Demo host:** CleanHost U18 HTTPS `https://localhost:55238` (run `libqa-20261013-165022`)

## 1. What was validated

| Gate | Result |
| --- | --- |
| Tip inventory | SK-00 → SK-08.13 (0.36 item Design settings + field polish) |
| Unit tests (pack) | **627** passed |
| Pack | `UMBFY.Umbraco.StarterKit.0.36.0.nupkg` |
| CleanHost library route | `GET /__umbfy/validation/component-library` → **200** |
| Library JSON index | **25** components · **96** variants |
| Blank kit import (API) | **success**, `pagesCreated: 7`, `mediaCreated: 2` |
| Blank FE pages | Home, Component library, About, Contact (**200**); Privacy/Terms FE slugs **404** (pages exist in BO as Privacy Policy / Terms of Use) |
| Backoffice | Login, Content, Starter Sites, Home + child workspaces, Component library, Settings, Media, PE harness |
| Variant screenshots | **96 / 96** (no missing anchors) |

## 2. Component library demo

1. **CleanHost validation page** (full matrix)  
   - HTML: `/__umbfy/validation/component-library`  
   - Index: `/__umbfy/validation/component-library/index`  
   - Implementation: `IComponentLibraryDocument` / `ComponentLibraryDocument`

2. **Blank Starter Site page** (editor-facing)  
   - Kit `blank.json` **Component library** under Home with one sample of each core block  
   - 0.36: statistic icons, canonical field names, pricing feature arrays, per-item Design settings available in BO

## 3. Variant matrix (25 / 96)

| Component | Variants |
| --- | --- |
| Hero | centered, split-left, split-right, background, minimal |
| Text Section | default, centered |
| Feature Grid | icon-top, icon-left, bordered, minimal, featured-first |
| Card Grid | standard, image-top, image-side, horizontal, featured, minimal |
| Content + Media | image-left, image-right, image-top, overlapping, contained |
| CTA Banner | centered, horizontal, split, full-background, compact |
| FAQ Accordion | single-column, two-column, bordered, minimal |
| Testimonials | single, grid, highlighted, featured-card, carousel |
| Statistics | inline, grid, cards, highlighted |
| Logo Cloud | static-grid, inline-row, bordered, muted |
| Pricing Table | two-plans, three-plans, comparison, compact |
| Image Gallery | grid, masonry, featured, carousel |
| Icon List | vertical, two-column, inline, checklist |
| Related Content | standard, compact |
| Video Embed | responsive, contained |
| Tabs | horizontal, vertical |
| Header | standard, floating, centered, split, minimal, overlay, landing |
| Footer | simple, multi-column, centered, compact, corporate, agency, minimal, product, campaign |
| Navigation | horizontal, dropdown, vertical, mobile, mega |
| Section Container | default |
| Columns | one, two-equal, thirty-seventy, seventy-thirty, three-equal, four-equal |
| Button Group | default, stacked |
| Social Links | default |
| Breadcrumbs | default |
| Branding | default |

Site-scoped chrome (Header, Footer, Navigation, Section, Columns, Button Group, Social, Breadcrumbs, Branding) still renders a configure-on-Navigation/Block-Grid note on the CleanHost library page.

## 4. Findings (this run)

| Finding | Severity | Notes |
| --- | --- | --- |
| Blank Privacy/Terms FE URLs `/privacy` and `/terms` return **404** | Low | BO pages exist as **Privacy Policy** / **Terms of Use**; footer links may use different slugs — confirm kit `urlSegment` vs footer legal links |
| Related Content blank kit warning: `'umbfyRelatedContent' has no property 'items'` | Low | Kit still passes `items`; Related Content uses another data source — Expand/kit sample should stop sending `items` or map to the real property |
| Content + Media / Gallery on blank page often without media | Info | Kit samples omit media refs; Style variants still editable; CleanHost matrix shows markup samples |
| Site-scoped chrome on CleanHost library | Info | Placeholder notes; live chrome on site pages / Navigation nodes |

## 5. Screenshot index

Directory: `/opt/cursor/artifacts/screenshots/sk-component-library-qa-036/`

| Area | Files |
| --- | --- |
| FE library | `fe-component-library-top.png`, `fe-component-library-full.png`, `fe-component-library-mobile.png`, `fe-comp-*` (25), `fe-var-*` (**96**) |
| FE blank site | `fe-blank-home.png`, `fe-blank-component-library.png`, `fe-blank-about.png`, `fe-blank-contact.png` (+ privacy/terms 404 captures) |
| Backoffice | `bo-01-after-login.png`, `bo-02-*`, `bo-03-*`, `bo-doc-*`, `bo-page-*`, `bo-40-component-library-page.png`, `bo-41-*`, `bo-20-settings.png`, `bo-21-media.png`, `bo-30-pe-harness.png` |

Machine-readable: `report.json`, `component-library-index.json`, `import-blank.json`, `document-children.json` in the same folder.

## 6. How to re-run

```powershell
pwsh ./scripts/Pack-Extension.ps1 -Name StarterKit
pwsh ./scripts/Initialize-StarterKitTestDb.ps1 -Channel 18 -Scenario installed -RunId libqa-<id>
# Start installed U18 host with HTTPS cert (see prior run-host-fixed.sh pattern), then:
# node /tmp/sk-libqa-036-pw/run.mjs   # SK_BASE / SK_BLANK / SK_OUT env vars
```

Open:

- Matrix: `https://localhost:<port>/__umbfy/validation/component-library`
- Blank site: `https://blank.localhost:<port>/` and `/component-library`
