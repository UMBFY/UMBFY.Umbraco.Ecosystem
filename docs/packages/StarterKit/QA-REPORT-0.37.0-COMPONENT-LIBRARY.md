# Starter Kit QA — 0.37.0 component library

**Branch tip:** `feature/sk-07-marketing-components` @ `edc1f76` (#183 kits wiring merged)  
**Package:** `UMBFY.Umbraco.StarterKit` **0.37.0**  
**Validated:** 2026-10-14  
**Demo host:** CleanHost U18 HTTPS `https://localhost:55248` (run `libqa-20261014-021726`)

## 1. What was validated

| Gate | Result |
| --- | --- |
| Tip inventory | SK-00 → themes/Team/Process (#181) → Countdown/Schedule/Case Study (#182) → kit wiring (#183) |
| Pack | `UMBFY.Umbraco.StarterKit.0.37.0.nupkg` |
| CleanHost library route | `GET /__umbfy/validation/component-library` → **200** |
| Library JSON index | **30** components · **122** variants |
| Blank kit import (API) | **success**, `pagesCreated: 7`, `mediaCreated: 2` |
| Agency kit import (API) | **success**, `pagesCreated: 18`, `mediaCreated: 19`, no warnings |
| Blank FE pages | Home, Component library, About, Contact (**200**); `/privacy` + `/terms` **404** (BO pages: Privacy Policy / Terms of Use) |
| Agency FE pages | Home, About, Work (**200**) — Team present on About |
| Backoffice | Login, Content, Starter Sites, Blank + Agency trees, Component library blocks, Settings, Media, PE harness |
| Variant screenshots | **122 / 122** (`missingVariants: []`) |

## 2. Component library demo

1. **CleanHost validation page** (full matrix)  
   - HTML: `/__umbfy/validation/component-library`  
   - Index: `/__umbfy/validation/component-library/index`  
   - Implementation: `IComponentLibraryDocument` / `ComponentLibraryDocument`

2. **Blank Starter Site page** (editor-facing)  
   - Kit `blank.json` **Component library** under Home with one sample of each *core* block  
   - **0.37 gap:** blank Component library still omits Team, Process, Countdown, Schedule, Case Study (those ship on Agency/SaaS/Event kits + CleanHost matrix)

3. **Agency kit**  
   - About includes **Team** block (“Meet the people.”)  
   - Work / Services pages captured in BO

## 3. Variant matrix (30 / 122)

| Component | Variants |
| --- | --- |
| Hero | centered, split-left, split-right, background, minimal, **video**, **app-mock** |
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
| **Team** | grid, cards, featured, compact, circle |
| **Process** | numbered, horizontal, vertical, cards, icons |
| **Countdown** | stacked, inline, cards, minimal |
| **Schedule** | list, days, cards, compact |
| **Case Study** | grid, featured, alternating, compact, overlay |
| Header | standard, floating, centered, split, minimal, overlay, landing, navbar |
| Footer | simple, multi-column, centered, compact, corporate, agency, minimal, product, campaign |
| Navigation | horizontal, dropdown, vertical, mobile, mega |
| Section Container | default |
| Columns | one, two-equal, thirty-seventy, seventy-thirty, three-equal, four-equal |
| Button Group | default, stacked |
| Social Links | default |
| Breadcrumbs | default |
| Branding | default |

Site-scoped chrome (Header, Footer, Navigation, Section, Columns, Button Group, Social, Breadcrumbs, Branding) still renders a configure-on-Navigation/Block-Grid note on the CleanHost library page.

**Delta vs 0.36:** +5 components (Team, Process, Countdown, Schedule, Case Study), +Hero video/app-mock, +Header navbar → **25→30** components, **96→122** variants.

## 4. Findings (this run)

| Finding | Severity | Notes |
| --- | --- | --- |
| Blank Privacy/Terms FE URLs `/privacy` and `/terms` return **404** | Low | BO pages exist as **Privacy Policy** / **Terms of Use**; footer legal links vs `urlSegment` mismatch (same as 0.36) |
| Blank kit Related Content warning: `'umbfyRelatedContent' has no property 'items'` | Low | Kit still passes `items`; value skipped on import |
| Blank Component library omits Team / Process / Countdown / Schedule / Case Study | Medium | New blocks validated on CleanHost matrix + Agency About (Team); blank sample page not updated |
| Process **numbered** shows icons when `IconKey` is set | Low | Sample steps include IconKey → icons win over large step numbers; document or prefer numbers when variant=`numbered` |
| Hero **video** sample has no video URL | Info | Layout/chrome render; background stays empty without media |
| Site-scoped chrome on CleanHost library | Info | Placeholder notes; live chrome on site pages / Navigation nodes |
| BO block-entry click flaky on Component library | Info | Catalogue + page workspace still captured; “No block entry” note in `bo-docs-report.json` |

## 5. Screenshot index

Directory: `/opt/cursor/artifacts/screenshots/sk-component-library-qa-037/`  
(**195** files total)

| Area | Files |
| --- | --- |
| FE library | `fe-component-library-top.png`, `fe-component-library-full.png`, `fe-component-library-mobile.png`, `fe-comp-*` (**30**), `fe-var-*` (**122**) |
| FE blank site | `fe-blank-home.png`, `fe-blank-component-library.png`, `fe-blank-about.png`, `fe-blank-contact.png`, `fe-blank-privacy.png`, `fe-blank-terms.png` |
| FE agency site | `fe-agency-home.png`, `fe-agency-about.png`, `fe-agency-work.png` |
| Backoffice | `bo-01-after-login.png`, `bo-02-*`, `bo-03-*`, `bo-doc-*`, `bo-page-*`, `bo-40-component-library-page.png`, `bo-41-*`, `bo-44-block-catalogue.png`, `bo-agency-*`, `bo-20*`, `bo-21*`, `bo-30-pe-harness.png` (**24** PNGs) |

Machine-readable: `report.json`, `component-library-index.json`, `import-blank.json`, `import-agency.json`, `document-roots.json`, `bo-docs-report.json` in the same folder.

### Representative captures

| Shot | Path |
| --- | --- |
| Team · Grid | `fe-var-team-grid.png` |
| Process · Numbered | `fe-var-process-numbered.png` |
| Countdown · Stacked | `fe-var-countdown-stacked.png` |
| Schedule · List | `fe-var-schedule-list.png` |
| Case Study · Grid | `fe-var-case-study-grid.png` |
| Hero · Video | `fe-var-hero-video.png` |
| Blank Component library FE | `fe-blank-component-library.png` |
| Agency About FE | `fe-agency-about.png` |
| BO after login / Starter Sites | `bo-01-after-login.png` |
| BO Blank Component library blocks | `bo-40-component-library-page.png` |
| BO Agency About (Team block) | `bo-agency-about.png` |

## 6. How to re-run

```powershell
pwsh ./scripts/Pack-Extension.ps1 -Name StarterKit
pwsh ./scripts/Initialize-StarterKitTestDb.ps1 -Channel 18 -Scenario installed -RunId libqa-<id>
# Start installed U18 host with HTTPS cert, then:
# HOME=/home/ubuntu node /tmp/sk-libqa-037-pw/run.mjs
# HOME=/home/ubuntu node /tmp/sk-libqa-037-pw/bo-docs.mjs
```

Open:

- Matrix: `https://localhost:<port>/__umbfy/validation/component-library`
- Blank site: `https://blank.localhost:<port>/` and `/component-library`
- Agency site: `https://agency.localhost:<port>/` and `/about`
