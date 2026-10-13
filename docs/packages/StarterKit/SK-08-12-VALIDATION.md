# SK-08.12 validation (0.34.0)

Status legend: **PASS** (executed, evidence below), **FAIL**, **BLOCKED**, **NOT RUN**. Evidence (screenshots,
JSON reports, logs, scripts) is in `artifacts/starter-kit/sk-08-12/` on the validation machine (git-ignored).

## Automated tests

| Suite | Result |
| --- | --- |
| .NET unit/integration (`UMBFY.Umbraco.StarterKit.Tests`, Debug and Release) | **PASS** 620/620 |
| Client (Vitest) | **PASS** 79/79 |
| TypeScript (`tsc --noEmit`), ESLint | **PASS** (0 errors) |
| Release build | **PASS** (0 warnings, 0 errors) |
| `Pack-Extension` + `Validate-Package -Version 0.34.0` | **PASS** (`UMBFY.Umbraco.StarterKit.0.34.0.nupkg` VALID) |
| `Validate-StarterKit-CleanInstall -UmbracoMajor Both` (restore + build against 17.6.2 / 18.1.1) | **PASS** U17, **PASS** U18 |
| `Validate-StarterKitCmsInstall -UmbracoMajor Both` (runtime boot, backoffice login, schema install) | U17 **PASS** (baseline, installed: stamp `…site-builder-v21`, 424 changes, no notes); U18 **PASS** (baseline, installed: same stamp, 424 changes, no notes) |

New tests: `DesignEditorTests` (schemes, contrast, typography, buttons, validator, stylesheet invariants incl.
overlap and the kept button cascade), `DesignAdoptionTests` (cards, grid layout, CSS class safety, overlap,
heading semantics, field review), client tests for typography, background, grid layout, choice, component
design, manifest/catalogue sync.

## Upgrade 0.33.0 → 0.34.0 (test host, Umbraco 18, kit dataset: 17 websites)

| Check | Result |
| --- | --- |
| HTML of every sitemap page + 404 (216 pages), before vs after | **PASS** identical, apart from 12 added theme-CSS rules (colour scheme variables, light and dark per theme); 0 rules removed. Baseline noise check: two 0.33 crawls identical (216/216). |
| Screenshots of 18 kit pages × desktop/phone vs 0.33 | **PASS** 36/36 pixel-identical (after the button-border fix below) |
| Schema: 8 field-review data types + design data types created, re-points applied, settings tabs Design/Layout/Responsive/Advanced, stamp v21 | **PASS** (DB queries) |
| Idempotency: data types, properties, groups, content types before vs after restart | **PASS** identical |

## Browser e2e on the upgraded host

| Scenario | Result |
| --- | --- |
| Showcase page (Northwind Studio, saved/published via Management API): Hero h1 with Display XL look; Card Grid with three cards (brand scheme, light dashed + lift, photo card on dark); Grid Layout 3/2/1; CTA overlapping the cards as an inverted panel, off on phones; 21:9 video | **PASS**: computed columns 3 / 2 / 1 (desktop/tablet/phone), card backgrounds `#C2410C` / `#FFFFFF` / `#111111` with readable text, dashed border, panel rises 64px (0 on phones) and covers no card, one `h1`, `aspect-ratio: 21 / 9`, no horizontal scroll |
| axe-core WCAG 2.0/2.1/2.2 A+AA on the showcase, desktop/tablet/phone | **PASS** 0 violations |
| Backoffice: block settings tabs, Heading Style (Typography Picker), Background Picker previewing the page's theme (Studio), Grid Layout on Layout tab, CSS Class on Advanced, Video Shape as Choice showing a stored `21:9` | **PASS** 9/9, no page errors |
| Theme Designer (Northlight theme): 12 schemes with AA verdicts (5.0–18.9:1), add a scheme and a button style, save and publish, live theme CSS contains `.umbfy-scheme--scheme-1` and `.umbfy-btn.umbfy-btn--button-1`; palette API for a Northlight page offers `button-1` / `scheme-1` | **PASS** 8/8 + API check |

## Defects found by this validation and fixed in this PR

1. Button border cascade change made outline buttons show a border on every kit (pixel diff) → 0.33 rule restored.
2. Per-card Design & Motion (border/shadow/radius/hover) had no effect on cards → card-level rules.
3. Section overlap invisible on blocks with a background and the neighbour's protective border resolved to 0 →
   content rises instead of the band; neighbour uses its own `--umbfy-overlap-room`; `flow-root`.
4. Pickers on websites using a built-in brand theme previewed the default theme → palette follows the Theme
   selector.

## Known gaps

| Gap | Status |
| --- | --- |
| Raster images: `?width=` srcset URLs return 400 on the test host (unsigned ImageSharp requests); the photo card shows the browser's broken-image fallback. Pre-existing since 0.11 (`ResponsiveImages`), not introduced here; kits use SVG media so it was not visible before. | Open: needs a decision on HMAC-signed URLs / imaging config |
| Built-in Outline buttons render without a visible border on websites (site CSS overrides the theme's border) while picker previews show one | Pre-existing; kept for zero visual change on upgrade |
| Per-card settings exist for Card Grid only; Feature Grid items, Statistics, Pricing plans and Testimonials keep grid-level styling | **Feature items: done in 0.35 (SK-08.13.1).** Statistics / Testimonials / Pricing plan item settings still planned under SK-08.13 |
| Visual regression is a pixel diff on the test host, not a CI-tracked baseline | NOT RUN in CI |
