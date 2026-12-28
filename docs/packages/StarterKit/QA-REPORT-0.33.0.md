# Starter Kit QA report — 0.33.0

**Branch:** `feature/starter-kit` @ `08983d7`  
**Package:** `UMBFY.Umbraco.StarterKit` **0.33.0** (schema `starter-kit-site-builder-v20`, component schema v4)  
**Validated:** 2026-10-12  

## 1. Validation results

| Gate | Result |
| --- | --- |
| Client build (Vite) | Pass |
| Unit tests | **582** passed |
| Architecture tests | **6** passed |
| Umbraco 17 compat tests | **5** passed |
| Pack `0.33.0.nupkg` | Pass (`Validate-Package.ps1`) |
| Clean install U18 | Pass |
| CMS install U18 baseline + installed (+ restart) | **Pass** — report `artifacts/starter-kit/runs/20261012-174044-d71175d3/` |
| Inventory (installed) | **102** document/element aliases; **no** `umbfyGlobalSettings`; Search/Languages/Header Builder types present |
| Themes / components registered | 5 / 25 |
| Schema validation | OK |

**Docs drift found:** `src/Extensions/StarterKit/README.md` still says package `0.30.0` / SK-08.8 while csproj + docs README are **0.33.0** / SK-08.11.

---

## 2. Where to set things up (after 0.33)

Global Defaults are gone. Each website is complete under its own Site Settings.

| What | Right place | Notes |
| --- | --- | --- |
| Create a site | **Content › Starter Sites** or new **Home (Website)** | Home auto-creates Site Settings + Website header/footer |
| Company (name, logo, logo for dark, contact, social) | **Global Configuration › {Site} › Company** | Used by every header/footer |
| Website chrome (breadcrumbs, 404, form email) | **Site Settings › Website** | |
| Site theme | **Site Settings › Design** → Theme in **Designs** | `siteTheme`; Fallback Style only if no Theme picked |
| **Which** header/footer the site uses | **Site Settings › Header & Menu / Footer** | Only `websiteHeader` / `websiteFooter` pickers |
| Header style, sticky, menu, buttons, **Custom Header Layout** | **Navigation › Header** node | Designers + Header Builder live here (0.32+) |
| Menu items, mega menu, Menu Design | **Navigation › Menu** node | Not on Site Settings |
| Footer style, CTA, columns, **Custom Footer Layout** | **Navigation › Footer** node | |
| Domains | **Site Settings › Domains** | Unbound host → first root (documented) |
| Marketing / privacy | **Site Settings › Marketing** / **Privacy & Analytics** | |
| Per-page override | Page › **Layout** | `pageHeader`, `pageFooter`, `pageTheme`, `pageLayout` |
| Page sections | Page › **blocks** (Block Grid) | |
| Clone / form inbox / upgrade status | **Starter Sites** tabs | Installation tab for schema upgrade |

**Do not** look for header/footer field editors on Site Settings anymore — only the Website Header/Footer pickers remain there.

---

## 3. Feature inventory (shipped)

### 3.1 Starter Sites & provisioning

| Feature | Status | Notes |
| --- | --- | --- |
| Kits: blank, agency, saas, local-business, consultant | Shipped | Distinct themes + page trees |
| Themes: Neutral, Studio, Launch, Harbor, Advisor | Shipped | |
| Clone website, domains, editor groups | Shipped (0.24 / SK-08.5) | |
| Form submissions + CSV | Shipped | |
| Schema / upgrade status dashboard | Shipped | |

### 3.2 Design system & themes

| Feature | Status |
| --- | --- |
| Design tokens, light/dark, Theme Designer | Shipped |
| Theme preview (`?umbfyThemePreview=`) | Shipped |
| Per-page / per-site theme | Shipped |
| CSS asset pipeline (hashed themes) | Shipped |

### 3.3 Header / Footer systems (two layers)

| Layer | Status | When to use |
| --- | --- | --- |
| **Header Style** (`headerVariant`) | Shipped — Classic, Floating, Centered Nav, Centered Logo, Minimal, Overlay, Landing | Quick pick; kits still seed styles |
| **Header Builder** (`headerLayout`) | Shipped 0.29 — rows + blocks; overrides Style when non-empty | Custom chrome (SaaS kit) |
| **Footer Style** (`footerVariant`) | Shipped — 9 styles | Quick pick |
| **Footer Builder** (`footerLayout`) | Shipped 0.28 — rows + blocks | Custom chrome (Agency kit) |
| Layout Preview | Shipped 0.30 | Read-only sketch above Custom Layout |
| Start from this style → Builder | Shipped | Header/Footer Design › Build it yourself |

### 3.4 Header Builder blocks

| Block alias | Role | Item options |
| --- | --- | --- |
| `umbfyHeaderRow` | Row (start / center / end) | shape: standard\|floating; height; edge |
| `umbfyHeaderLogo` | Logo | size |
| `umbfyHeaderMenu` | Menu | empty = site menu |
| `umbfyHeaderLinks` | Quick links | |
| `umbfyHeaderButtons` | Buttons | |
| `umbfyHeaderContact` | Contact | |
| `umbfyHeaderSocial` | Social | text\|outline |
| `umbfyHeaderText` | Text | plain\|badge |
| `umbfyHeaderSearch` | Search (0.31) | box\|button; needs Search Results page |
| `umbfyHeaderLanguages` | Language switcher (0.31) | inline\|menu; code\|name |

### 3.5 Footer Builder blocks

| Block alias | Role | Item options |
| --- | --- | --- |
| `umbfyFooterRow` | Up to 4 columns | widths, phone layout, divider |
| `umbfyFooterBrand` | Logo & tagline | |
| `umbfyFooterLinks` | Links | list\|inline |
| `umbfyFooterContact` | Contact | list\|large |
| `umbfyFooterSocial` | Social | outline\|filled\|text |
| `umbfyFooterText` | Text | standard\|statement |
| `umbfyFooterButtons` | Buttons | |
| `umbfyFooterImage` | Image | size |
| `umbfyFooterLegal` | Copyright & legal | |

### 3.6 Page / layout blocks (Block Grid)

| Alias | Component | Role |
| --- | --- | --- |
| `umbfyHero` | Hero | Intro |
| `umbfyTextSection` | Text Section | Rich text section |
| `umbfySection` | Section Container | Wrapper |
| `umbfyTwoColumns` / `umbfyThreeColumns` | Columns | Layout |
| `umbfyImage` / `umbfySpacer` | Media / spacing | |
| `umbfyFeatureGrid` | Feature Grid | Marketing |
| `umbfyCardGrid` | Card Grid | |
| `umbfyContentMedia` | Content + Media | |
| `umbfyCtaBanner` | CTA Banner | |
| `umbfyFaq` | FAQ Accordion | |
| `umbfyTestimonials` | Testimonials | |
| `umbfyStatistics` | Statistics | |
| `umbfyLogoCloud` | Logo Cloud | |
| `umbfyPricing` | Pricing Table | |
| `umbfyImageGallery` | Image Gallery | |
| `umbfyIconList` | Icon List | |
| `umbfyRelatedContent` | Related Content | |
| `umbfyVideoEmbed` | Video Embed | |
| `umbfyTabs` | Tabs | |
| `umbfyContactForm` / `umbfyNewsletterSignup` | Forms | |
| `umbfySearchResults` | Search Results (0.31) | Site-scoped Examine search |

### 3.7 Property editors

**SK-03 catalog (10):** Theme Selector, Color Token, Typography, Spacing, Layout, Background, Responsive, Section Appearance, Button Style, Tracking.

**Site-builder UIs:** Theme / Header / Menu / Footer / Component Designer, Layout Preview, Variant Picker, Icon Picker, Newsletter Target, Header/Footer “Build it yourself” panel.

---

## 4. Element variants — full list & work status

Legend: **OK** = styled / used in production path · **GAP** = catalog choice needs dedicated polish or kit coverage · **LEGACY VIEW** = Razor file missing (runtime uses markup/CSS instead)

### 4.1 Header Style (`umbfy.component.header`)

| Variant | Label | Razor view | Runtime | QA note |
| --- | --- | --- | --- | --- |
| `standard` | Classic | `Header/Standard.cshtml` | Markup + CSS | OK |
| `centered` | Centered Navigation | `Header/Centered.cshtml` | OK | |
| `split` | Centered Logo | `Header/Split.cshtml` | OK | |
| `minimal` | Minimal | `Header/Minimal.cshtml` | OK | |
| `floating` | Floating | **missing** `Floating.cshtml` | Markup/CSS | **LEGACY VIEW** — confirm CSS parity; Builder is preferred for floating bars (SaaS) |
| `overlay` | Overlay | **missing** | Markup/CSS | **GAP** — needs Hero pairing checklist in EDITOR-GUIDE |
| `landing` | Landing | **missing** | Markup/CSS | Used by kits on legal/minimal pages; OK if markup covers no-nav |

### 4.2 Footer Style (`umbfy.component.footer`)

| Variant | Label | Razor view | Kit use | QA note |
| --- | --- | --- | --- | --- |
| `simple` | Simple | `Footer/Simple.cshtml` | | OK |
| `multi-column` | Multi-column | `Footer/MultiColumn.cshtml` | | OK |
| `centered` | Centered | `Footer/Centered.cshtml` | | OK |
| `compact` | Compact | `Footer/Compact.cshtml` | | OK |
| `corporate` | Corporate | **missing** | Consultant | Markup via `FooterLayouts` — **LEGACY VIEW** |
| `agency` | Agency | **missing** | Agency (overridden by `footerLayout`) | Prefer Builder; Style alone less used |
| `minimal` | Minimal | **missing** | Legal pages all kits | Markup OK — add Razor or document markup-only |
| `product` | Product | **missing** | SaaS | Newsletter path — **GAP** visual QA |
| `campaign` | Campaign | **missing** | | **GAP** — no kit seeds it |

### 4.3 Navigation (`umbfy.component.navigation`)

| Variant | Status | QA note |
| --- | --- | --- |
| `horizontal` / `dropdown` / `mobile` | OK (markup) | No `Views/.../Navigation/` folder |
| `vertical` | **GAP** | Rarely surfaced in kits/UI |
| `mega` | OK (SaaS) | Configured on Menu item, not Style picker alone |

### 4.4 Hero

| Variant | View | Status |
| --- | --- | --- |
| `centered`, `split-left`, `split-right`, `background`, `minimal` | Dedicated cshtml each | OK |

### 4.5 Text Section

| Variant | View | Status |
| --- | --- | --- |
| `default`, `centered` | Yes | OK |

### 4.6 Marketing components (Style = CSS class on Default.cshtml)

Per SCHEMA-AUDIT 0.25, variants are CSS-driven. Still worth a **visual matrix** pass:

| Component | Variants | Kit coverage | Suggestion |
| --- | --- | --- | --- |
| Feature Grid | icon-top, icon-left, bordered, minimal, **featured-first** | Mostly icon-top | Seed **featured-first** in one kit home |
| Card Grid | standard, image-top, image-side, horizontal, featured, minimal | image-top common | Showcase **featured** + **horizontal** |
| Content + Media | image-left/right/top, overlapping, contained | left/right common | Seed **overlapping** |
| CTA Banner | centered, horizontal, split, full-background, compact | centered common | Seed **split** / **full-background** |
| FAQ | single-column, two-column, bordered, minimal | single | Seed **two-column** |
| Testimonials | single, grid, highlighted, featured-card, **carousel** | grid | **carousel** needs swipe/keyboard demo page |
| Statistics | inline, grid, cards, highlighted | grid/highlighted | Seed **cards** |
| Logo Cloud | static-grid, inline-row, bordered, muted | inline-row | Seed **bordered** |
| Pricing | two-plans, three-plans, comparison, compact | three-plans (SaaS /pricing) | Seed **comparison** |
| Image Gallery | grid, masonry, featured, carousel | — | Underused in kits — **GAP** kit content |
| Icon List | vertical, two-column, inline, checklist | | Seed **checklist** |
| Related Content | standard, compact | | OK |
| Video Embed | responsive, contained | | Underused — **GAP** |
| Tabs | horizontal, vertical | | Underused — **GAP** |

### 4.7 Header / Footer Builder row options (not Style variants)

| Area | Options | QA note |
| --- | --- | --- |
| Header row shape | standard, floating | SaaS uses floating — OK |
| Header row height | standard, compact, tall | |
| Footer column widths | equal, wide-first/middle/last | Agency custom footer — OK |
| Footer phone layout | stack, two, center | Mobile screenshot pass recommended |

### 4.8 Page Layout

| Value | Status |
| --- | --- |
| Default, Narrow, Wide, Full, Landing | Shipped — verify each on a demo page |

---

## 5. Unused / removable / transitional fields

### 5.1 Already removed (do not re-add)

| Item | When | Alias / key |
| --- | --- | --- |
| Header/Footer/Columns/Site Settings element types | 0.25 SK-10 | `umbfyHeaderSettings`, `umbfyFooterSettings`, `umbfyColumnsSettings`, `umbfySiteSettings` |
| Card Grid Data Source; Button Color Token; Equal Height; Menu Item description/icon | 0.25 | see SCHEMA-AUDIT |
| Generic Component/Hero Variant + Alignment + Section Appearance data types | 0.31 | when unused |
| Duplicate header/footer editors on Site Settings (25 fields) | 0.32 | moved to Header/Footer/Menu nodes |
| Global Defaults node + type | 0.33 | `umbfyGlobalSettings` |
| Simple Menu Links (`mainNavigation`) | 0.32 | removed when unused |

### 5.2 Safe to retire later (candidates)

| Candidate | Why | Action |
| --- | --- | --- |
| **Orphan Razor Header/Footer views vs markup** | Live path is `FoundationMarkupRenderer`; only 4/7 header and 4/9 footer Razor files exist | Either add missing views **or** stop advertising RazorPartial for Header/Footer and delete unused views |
| **Navigation component ViewFolder** | No `Views/.../Navigation` exists; always markup | Align catalog `RenderingStrategy` / docs |
| **Demo document types** `umbfySk05/06/07DemoPage` | Internal CleanHost only | Keep internal; hide from editor folders in production if visible |
| **Fallback Style (`theme`) on Design tab** | Confusing next to Theme picker (`siteTheme`) | Rename help text / hide when Theme selected |
| **Legacy JSON property adapters** | `buttonsJson`, `itemsJson`, … still read | Keep until analytics show zero; then remove adapters |
| **Constants for retired aliases** in `ComponentSchemaAliases` | Needed so keys are never reused | Keep (do not delete keys) |
| **Header Style vs Header Builder dual UX** | Editors may edit Style while `headerLayout` overrides it | UI: disable/hide Style when Custom Layout has rows (or show banner) |

### 5.3 Not unused — but not seeded in kits

| Feature | Schema | Kits |
| --- | --- | --- |
| Header Search + Search Results page | 0.31 | **None** seed them |
| Header Language Switcher | 0.31 | **None** |
| Gallery / Video / Tabs blocks | Yes | Sparse / none |
| Campaign footer style | Yes | **None** |
| Overlay header style | Yes | **None** as primary site header |

---

## 6. Kit matrix (what each kit exercises)

| Kit | Theme | Header | Footer | Mega | Custom Builder | Search/Lang |
| --- | --- | --- | --- | --- | --- | --- |
| blank | Neutral | landing (pages) | minimal | No | No | No |
| agency | Studio | landing + styles | **agency + footerLayout** | No | Footer Builder | No |
| saas | Launch | landing + **headerLayout** | product | **Yes** | Header Builder | No |
| local-business | Harbor | landing | minimal | No | No | No |
| consultant | Advisor | landing | corporate | No | No | No |

---

## 7. Suggestions (prioritized)

### P0 — Docs / editor clarity

1. **Bump `src/Extensions/StarterKit/README.md` status to 0.33.0 / SK-08.11** (docs README already correct).  
2. **Editor banner on Header/Footer nodes:** “Custom Layout overrides Style when it has rows.”  
3. **Clarify Theme vs Fallback Style** on Site Settings › Design.

### P1 — Variant & kit coverage

4. **Seed SK-08.9 in one kit** (e.g. Blank or SaaS): Header Search block + Search Results page; optional Languages on a multi-language sample.  
5. **Visual matrix page** (internal demo or Blank “Kitchen sink”): one block per marketing variant (carousel testimonials, comparison pricing, masonry gallery, vertical tabs, overlapping content-media, campaign footer).  
6. **Align Header/Footer Razor with runtime:** add missing views **or** document markup-only and remove dead partials to avoid false “RazorPartial” expectations.  
7. **Overlay header** recipe in EDITOR-GUIDE (transparent + Hero background + scroll solid).

### P2 — Removals / consolidation

8. When Style is unused because Builder is set, **don’t show conflicting Style fields** (or show read-only summary).  
9. After telemetry: remove legacy JSON adapters.  
10. Consider collapsing rarely used Navigation variants (`vertical`) from the Style picker if unused in UI.  
11. Hide Internal demo types from backoffice tree for non-dev installs.

### P3 — Product next

12. Corporate / Pro / Enterprise package split (roadmap).  
13. NuGet.org / marketplace publish.  
14. Design Studio / component explorer (still deferred).  
15. Analytics dispatch runtime (metadata only today).

---

## 8. QA checklist for manual / browser passes

- [ ] Import all five kits on fresh 0.33 host; confirm no Global Defaults node  
- [ ] Site Settings Header/Footer tabs = pickers only; open Navigation nodes to edit  
- [ ] SaaS: custom header (announcement + floating) + mega menu  
- [ ] Agency: custom footer layout  
- [ ] Switch Header Style with empty Custom Layout; then add Builder rows and confirm Style ignored  
- [ ] Add Search Results page + Header Search; query returns only that site’s pages  
- [ ] Language switcher with 2 cultures (or Other Websites links)  
- [ ] Each Hero variant on a throwaway page  
- [ ] Marketing variant matrix (§4.6)  
- [ ] Page Layout Default / Narrow / Wide / Full / Landing  
- [ ] Mobile: phone menu order matches Header Builder “Move into Phone Menu”  
- [ ] axe on kit homes (0.26 claimed 0 violations — re-run after 0.28–0.33 builders)

---

## 9. Related docs

- Changelog: `src/Extensions/StarterKit/CHANGELOG.md` (0.25–0.33)  
- Schema audit: `docs/packages/StarterKit/SCHEMA-AUDIT.md`  
- Editor guide: `docs/packages/StarterKit/EDITOR-GUIDE.md`  
- Header/Footer builders: `HEADER-BUILDER.md`, `FOOTER-BUILDER.md`  
- Prior tip audit: `AUDIT-2026-10-11.md` / `AUDIT-TASKS-2026-10-11.md`  

---

*Generated from package source + CleanHost U18 CMS install validation on 2026-10-12.*
