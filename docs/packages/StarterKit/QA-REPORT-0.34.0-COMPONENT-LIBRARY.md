# Starter Kit QA — 0.34.0 component library

**Branch tip:** `feature/starter-kit` @ `8c67801` (SK-08.12 merged)  
**Package:** `UMBFY.Umbraco.StarterKit` **0.34.0**  
**Validated:** 2026-10-13  
**Demo host:** CleanHost U18 HTTPS `https://127.0.0.1:55219` (run `libqa-20261013-120820`)

## 1. What was validated

| Gate | Result |
| --- | --- |
| Tip inventory (roadmap / shipped) | SK-00 → SK-08.12, SK-09, SK-10 + audit/core close-out |
| Unit / architecture tests (prior pack) | **621** passed with `0.34.0` pack |
| CleanHost library route | `GET /__umbfy/validation/component-library` → **200** |
| Library JSON index | **25** components · **96** variants |
| Blank kit import (UI) | **success**, `pagesCreated: 7`, `mediaCreated: 2` |
| Blank FE pages | Home, Component library, About, Contact |
| Backoffice | Login, Content, Starter Sites, document workspaces, Settings, Media, PE harness |
| Screenshot issues | none recorded in prior pass; full matrix re-shot this run |

## 2. Component library demo (set up)

Two surfaces:

1. **CleanHost validation page** (full matrix)  
   - HTML: `/__umbfy/validation/component-library`  
   - Index: `/__umbfy/validation/component-library/index`  
   - Implementation: `IComponentLibraryDocument` / `ComponentLibraryDocument`  
   - Registered in `StarterKitComposer`; routes in CleanHost `Program.Installed.cs.template`

2. **Blank Starter Site page** (editor-facing)  
   - Kit `blank.json` adds **Component library** under Home with one sample of each core block  
   - Menu link + FAQ points editors to the CleanHost matrix for every Style variant  
   - Editors change Style / Settings on each Block Grid block in the backoffice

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

Site-scoped / layout components (Header, Footer, Navigation, Section, Columns, Button Group, Social, Breadcrumbs, Branding) render a configure-on-Navigation/Block-Grid note on the library page rather than full chrome markup.

## 4. Remaining plan / features

Roadmap source: [README.md#roadmap](./README.md#roadmap). Nothing from SK-08.12 remains open.

| ID | Focus | Status |
| --- | --- | --- |
| **SK-08.13** | Elements / Block Grid elements reviewed one by one (fields, defaults, kit usage) | **Done in 0.36** — see [QA-REPORT-0.36.0-COMPONENT-LIBRARY.md](./QA-REPORT-0.36.0-COMPONENT-LIBRARY.md) |
| **SK-08.14** | Core polish (Privacy/Terms slugs, Related Content kit sample, Search seed, editor clarity) | **Next** |
| SK-08-CORP | Corporate Starter Kit package (`UMBFY.Umbraco.StarterKit.Corporate`) | Planned |
| SK-11 | Pro package boundaries | Planned |
| SK-12 | Enterprise package boundaries | Planned |
| SK-13 | Marketplace / NuGet.org readiness | Planned |
| SK-14 – SK-15 | Production hardening, release acceptance | Planned |
| SK-UX-1 | Design Studio / Component Explorer | Deferred (library demo is a CleanHost / blank-kit stopgap) |
| SK-UX-2 | Analytics dispatch runtime (consent-gated) | Not started |

### Shipped at tip (recap)

- SK-00 → SK-08.12 (through shared design editors 0.34)
- SK-09 marketing integrations
- SK-10 schema audit + audit/core close-out (0.25–0.27)
- Header/Footer Builders, Website Header/Footer pickers, Layout Preview
- Global Defaults removed (0.33)
- Five Starter Site kits + themes

### QA findings (this run)

| Finding | Severity | Notes |
| --- | --- | --- |
| Pricing plan `features` as JSON string arrays imported as `List.ToString()` | **Fixed in this PR** | Blank kit + `BlueprintValueConverter` now join arrays to newline text |
| Feature Grid / Content+Media icons & media empty on blank library page | Low | Kit samples omit media refs; Style variants still editable |
| Site-scoped chrome (Header/Footer/Nav/…) on CleanHost library | Info | Placeholder notes; live chrome on site pages / Navigation nodes |
| SK-UX-1 Design Studio still deferred | Info | CleanHost matrix + blank page are the interim explorer |

### Suggested follow-ups from this QA (feed SK-08.13)

1. Finalise each Block Grid element’s content defaults against the blank Component library page samples.
2. Promote or document the CleanHost library route for local/CI visual regression.
3. Expand kit coverage so agency/saas/etc. optionally include a library page (blank only today).
4. Site-scoped chrome (Header/Footer/Nav) still needs live page screenshots per style — Builder + Style layers.

## 5. Screenshot index

Directory: `/opt/cursor/artifacts/screenshots/sk-component-library-qa/`

| Area | Files |
| --- | --- |
| FE library | `fe-component-library-top.png`, `fe-component-library-full.png`, `fe-component-library-mobile.png`, `fe-comp-*`, `fe-var-*` |
| FE blank site | `fe-blank-home.png`, `fe-blank-component-library.png`, `fe-blank-about.png`, `fe-blank-contact.png` |
| Backoffice | `bo-01-after-login.png`, `bo-02-*`, `bo-03-*`, `bo-doc-*`, `bo-40-component-library-page.png`, `bo-41-*`, `bo-20-settings.png`, `bo-21-media.png`, `bo-30-pe-harness.png` |

Machine-readable: `report.json` in the same folder.

## 6. How to re-run the demo

```powershell
# Pack + CleanHost (example run id)
pwsh ./scripts/Pack-Extension.ps1 -Name StarterKit
# Start installed U18 host via existing Validate / run-host-fixed helpers, then:
# open https://localhost:<port>/__umbfy/validation/component-library
# In backoffice: Starter Sites → import Blank → open Component library page
```
