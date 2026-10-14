# Starter Kit testing

## Unit / architecture

| Project | Coverage |
| --- | --- |
| `UMBFY.Umbraco.StarterKit.Tests` | Design system, theme engine, property editors/auth, asset pipeline, **component framework** (registry/catalog/variants/links/buttons/tracking/rendering/schema aliases), bootstrap, Umbraco 18 metadata |
| `UMBFY.Umbraco.StarterKit.ArchitectureTests` | Assembly dependency boundaries, module registration |
| `UMBFY.Umbraco.StarterKit.Umbraco17.Tests` | Umbraco 17 channel metadata / composer compatibility |

## Packaging

```powershell
.\scripts\Pack-Extension.ps1 -Name StarterKit
.\scripts\Validate-Package.ps1 -Name StarterKit
```

## Clean consumer installation (NuGet smoke)

```powershell
.\scripts\Validate-StarterKit-CleanInstall.ps1 -UmbracoMajor Both
```

Creates temporary hosts outside the monorepo, restores the packed nupkg from a local feed, builds against Umbraco 17.6.2 and 18.1.1, and smoke-checks package identity + static web assets. This is **not** a CMS RuntimeLevel proof.

## Clean CMS installation (SK-00.1)

```powershell
.\scripts\Pack-Extension.ps1 -Name Shared
.\scripts\Pack-Extension.ps1 -Name StarterKit
$env:UMBFY_SK001_ADMIN_PASSWORD = '…'
.\scripts\Validate-StarterKitCmsInstall.ps1 -UmbracoMajor Both
```

Provisions isolated SQLite databases under `artifacts/starter-kit/runs/`, boots real Umbraco hosts (vanilla + Starter Kit installed) for channels 17 and 18, verifies `RuntimeLevel.Run`, backoffice auth, absence of third-party Clean schema, theme/component registration, asset pipeline, **SK-05 Element Type provisioning + Text Section render smoke**, static assets, and restart persistence. Full design: [CLEAN-VALIDATION.md](./CLEAN-VALIDATION.md).

The property-editor harness (`/__umbfy/validation/property-editors/harness`) only proves the App_Plugins
bundle is served. The editors import Umbraco's backoffice modules and need its contexts, so they can't be
mounted on a plain page. The real gallery is the backoffice itself; see below.

## Backoffice editor gallery (browser)

Opens every UMBFY editor in the real backoffice on an imported Starter Site, and fails if one doesn't render or
the browser logs an error.

```bash
UMBFY_BO_USER=admin@example.com UMBFY_BO_PASSWORD='…' \
  node scripts/sk-backoffice-gallery.mjs --base https://localhost:44317 --site "Northwind Studio" --out artifacts/sk-gallery
```

- Finds the site's Home, Site Settings, Theme, Header, Footer and Menu through the Management API.
- Opens each workspace and clicks every tab.
- Opens the Home page's blocks: Content, Settings, Responsive and Design & Motion. It also opens one nested item
  per block (feature, button, menu link), then other pages until every editor family has been seen.
- Writes one screenshot per editor (`artifacts/sk-gallery/umbfy-sk-*.png`) and `report.json` (where each one was
  found, and any browser errors). Exit code 1 if an editor is missing.

| Editor family | Found on |
| --- | --- |
| Theme Designer | Theme node |
| Header / Menu / Footer Designer | Site Settings › Header & Menu / Footer, and Header/Menu/Footer nodes |
| Component Designer | Block › Design & Motion |
| Variant, Background, Spacing, Layout, Text Color | Block › Settings |
| Responsive | Block › Responsive |
| Text Style (Typography) | Text Section block › Settings |
| Button Style, Icon, Tracking | A button or feature item inside a block |
| Fallback Style (theme selector), Newsletter List | Site Settings › Design / Marketing |

**Result on 0.26.0 (Umbraco 18):**

- A SaaS kit imported on 0.25: all 17 families render, with no browser errors.
- An Agency site imported back in 0.12: 16/17, no browser errors. It predates Theme nodes, so there is no Theme
  Designer to open. Run the gallery on a site imported with the current package.

## Kit audit screenshots (browser)

Imports every kit through the Starter Sites dashboard and screenshots each new website, unattended.

```bash
UMBFY_BO_USER=admin@example.com UMBFY_BO_PASSWORD='…' \
  node scripts/sk-audit-screenshots.mjs --base https://localhost:44317 --out artifacts/sk-audit
```

- New websites get hostnames under `--suffix` (default `sk-audit.test`). Chromium maps them to `--resolve-to`
  (default 127.0.0.1) with `--host-resolver-rules`, so no `/etc/hosts` entry or `Host` header is needed.
- `--site-url "http://{host}:5080"` when the front end is on another scheme or port than the backoffice.
- Imports use the dashboard's own controls (kit card, Site name, Domain, Create website), so no API token is needed.
- Each run uses new names and hostnames, so it can be repeated on the same database.
- Writes the home, the first menu pages and the phone home per kit, plus `report.json`. Exit code 1 on a failed
  import, a page that doesn't answer 200, or two identical homes.

**Result on 0.27.0 (Umbraco 18):** 5/5 kits imported, 27/27 pages answered 200, 5 distinct homes.

## Footer Builder (browser, 0.28.0)

- Upgrade v14 → v15 on the test host: success, 23 items created; 243/243 existing pages byte-identical.
- Agency kit imported with its custom footer (statement, four-column row, bottom bar), checked at 1440 / 900 / 390 px.
- "Start from this style" through the Management API on four kit sites (SaaS, Consultant, Local Business, Blank):
  - each created a draft and then published;
  - a second call refused without `replace`;
  - the backoffice button flow worked (create, reload, rows in the Block Grid).
- axe-core on five sites with custom footers: 0 violations.

## Header Builder (browser, 0.29.0)

- Upgrade v15 → v16 on the test host: success, 20 items created, no errors; 243/243 existing pages byte-identical.
- SaaS kit imported with its custom header (announcement bar, floating main bar with the mega menu), checked at
  1440 / 900 / 390 px:
  - desktop: the mega menu spans the row, the header stays sticky, no horizontal scroll;
  - tablet and phone: the menu button replaces the menu, blocks moved into the phone menu leave the bar;
  - phone menu: opens from the keyboard with focus inside, the main navigation first, then the moved blocks;
    Escape closes it and returns focus to the button; no script errors.
- "Start from this style" through the Management API on two kit sites (Northlight, Trailhead): each created a
  draft and published, a second call refused without `replace`, an existing layout (Skyline) was refused; the
  converted header matches the Header Style (same 72px bar, menu and button placement).
- axe-core on the SaaS kit with its custom header plus Agency and SaaS with Header Styles (home and contact,
  desktop and phone): 0 violations.
- Backoffice gallery on the custom-header site: 17/17 editors, 0 browser errors; the Header Designer shows the
  "Build it yourself" panel.

## Website Header / Footer and Layout Preview (browser, 0.30.0)

- Upgrade v16 → v17 on the test host: success, no errors. The Layout Previews sit directly above the Custom
  Layouts on Site Settings, Global Defaults, Header and Footer nodes (sort orders 10/11 and 12/13).
- Crawl: 213/243 pages identical; the 30 that differ are the two sites converted to custom headers by the 0.29
  "Start from this style" test (Northlight, Trailhead), not this change.
- Website Header on Trailhead set to its Landing page header: every page renders it; Website Footer set to the
  Minimal footer likewise; clearing both restores the site's own header and footer.
- Layout Preview on the SaaS kit's custom header (desktop and Phone, phone menu listed) and the Agency kit's
  custom footer (column widths): renders with no browser errors.
- Backoffice gallery: 18/18 editors (Layout Preview included), 0 browser errors.

## Header Search, Language Switcher and clean-up (browser, 0.31.0)

- Upgrade v17 → v18 on the test host: success (46 changes). New folders hold the right types; no element type
  name starts with "UMBFY "; Component Variant, Hero Variant (generic), Alignment and Section Appearance are gone;
  the per-block picker is "UMBFY - Hero Variant" again (no "(1)").
- Crawl before seeding: 243/243 pages identical to 0.30. After adding the Search and Language blocks to Northlight:
  225 identical, the 18 that differ are Northlight's pages (its header).
- Search e2e on Northlight (22/22): search button opens the box, Enter goes to the results page, results paged
  (Previous/Next), "no results" text, keyboard only (Tab → button → Enter → box → type → Enter), phone menu has
  an open search box and the languages; the language dropdown marks the current language. Box style checked too.
- Search safety: another website's text finds nothing (results are per website); Lucene syntax and `<script>` are
  treated as text; the results page with Hide From Search Engines never appears; different queries never share a
  cached page.
- axe-core (WCAG 2.2 A/AA): 0 violations on the search open, languages open, results (desktop and phone) and the
  phone menu; 0 on seven kits' home and contact pages (desktop and phone).
- Backoffice gallery: 18/18 editors, 0 browser errors.

## Headers and footers on nodes only (host upgrade, 0.32.0)

- Upgrade 0.31 → 0.32 on the test host (25 websites, Global Defaults): 57 Header/Footer/Menu nodes created, 26
  settings updated, 25 fields removed from the settings types; a second start does nothing.
- Crawl before and after: **243/243 pages identical** (run twice: with the first and the final code, from the same
  database backup).
- Unpublished edits: a copyright changed only in a website's draft settings stays unpublished: the live footer node
  has the old text, its draft the new one; the website keeps showing the old text.
- Menu Design: the four websites with a website-wide Menu Design got a Menu without entries carrying it (automatic
  menu unchanged).
- Kit import (SaaS): the new website gets Website header, Website footer and its menus in Navigation; its header and
  footer HTML are byte-identical to the same kit imported with 0.31 (apart from names and hosts).
- Clone a website: the copy's Website Header and Footer point at its own copied nodes; header identical.
- Fresh install + Blank kit: Global Defaults gets its own Website header and footer (built-in defaults, picked);
  the website gets its own; the settings types carry only the two pickers.
- Backoffice gallery: 18/18 editors (Header, Footer and Menu designers on their nodes), 0 browser errors.
- Search e2e (Northlight, blocks now on its Website header): 22/22. axe-core on eight kits (home and contact,
  desktop and phone): 0 violations.

## Global Defaults removed (host upgrade, 0.33.0)

- Seeded on 0.32 before upgrading: Global Defaults' header set to Centered, a phone number and a published cookie
  text that websites inherit, plus a cookie text changed only in Global's draft; one website with its Website
  Header/Footer cleared (so it used Global's nodes), one with an empty cookie text, and a page (Token Lab › About)
  whose Layout-tab Footer was Global's Website footer.
- Upgrade 0.32 → 0.33 on the test host (28 websites): Global Defaults and `umbfyGlobalSettings` deleted; Privacy Co
  got copies of Global's Website header and footer in its Navigation with its pickers pointing at them; Token Lab's
  About page points at its own copy; phone and cookie text copied into every website that had none.
- Crawl before and after: **243/243 pages identical** (run twice, from the same database backup: before and after
  the draft fix below).
- Unpublished edits: every website's live cookie text is Global's published text; the draft-only Global text is an
  unpublished edit on the websites that inherited it. Apart from that, pending drafts are the same as before.
  (The first run showed the draft value was dropped on documents without pending edits; fixed in `ContentVersions`.)
- Fresh install: no Global Defaults node or type. Blank and SaaS kits each get exactly one Website header and footer
  (picked, in their own Navigation); Clone a website copies them and its pickers point at the copies.
- axe-core on the fresh Blank, SaaS and cloned websites (home and contact, desktop and phone): 0 violations; phone
  menu closes on Escape and returns focus.
- Unit tests: `GlobalDefaultsRetirementTests` (which fields are copied, switches and domains never, keys found and
  rewritten in both forms, drafts saved only when a value changes).

## Accessibility sweep (browser)

The 0.26 close-out ran axe-core (WCAG 2.2 A/AA) on every kit's home and contact page at 1440 and 390 px.
It also checked the skip link, the closed mobile menu (`hidden`, not exposed twice), Escape-to-close and focus
return. The run found 0 violations on 16 sites. Repeat it with axe-core in Playwright after visual or theme
changes; contrast on brand-coloured sections is the usual regression.

## Ecosystem regression

```powershell
dotnet test UMBFY.Umbraco.Ecosystem.sln -c Release --filter "FullyQualifiedName!~SqlServerPersistenceTests"
```
