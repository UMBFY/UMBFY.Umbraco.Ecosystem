# Production validation (0.23.0, SK-08.4.7)

This report validates SK-08.4.1–08.4.6 together, plus the 0.23 Global Configuration and Page Layout changes
([GLOBAL-CONFIGURATION.md](./GLOBAL-CONFIGURATION.md)), as one production feature.

**Environment:**

- A real Umbraco 18.1.1 host with the Starter Kit project reference, on SQLite.
- Authenticated backoffice and frontend, driven by Playwright (Chromium).
- Clean NuGet installs on Umbraco 17.x and 18.x.

No step used mocked responses or mocked screenshots.

## 1. Environments

| Environment | Result |
| --- | --- |
| Umbraco 17.x, fresh NuGet install (`Validate-StarterKit-CleanInstall -UmbracoMajor Both`) | PASS (0.23.0) |
| Umbraco 18.x, fresh NuGet install | PASS (0.23.0) |
| Upgrade 0.22.0 → 0.23.0: 15 sites, 216 pages | PASS: byte-identical HTML for all 216 pages; 32 folders created, 27 menus/headers/footers/themes moved |
| Upgrade 0.15.0 → 0.23.0 (schema site-builder v6 → v12), database not reset | PASS: 8 sites; 103 pages return 200; 18 folders created, 4 nodes moved |
| Desktop 1440 / tablet 820 / phone 390 | PASS (§ 4) |

**Finding fixed during validation:**

- The first 0.15 → 0.23 run hung. A page request arrived while a document type was being saved at startup.
- Umbraco's content type save holds the database write lock and then needs the published content type
  cache lock. The request held that cache lock and was waiting for the database.
- 0.23 answers requests with 503 + `Retry-After` while an upgrade runs (see GLOBAL-CONFIGURATION.md § 4).
  On the rerun the probe saw 503 for about 14 s, then 200, with no hang.
- This was the SQLite concurrency observation carried over from SK-08.4.5/08.4.6.

## 2. Browser acceptance workflow (spec § 13)

The run was on the CampCo site in the authenticated backoffice, from a clean copy of the upgraded database.
It ran twice end to end, 30/30 both times.

| # | Step | Result |
|---|---|---|
| 1–3 | Package installed, Umbraco started, log in | PASS |
| 4 | Open the website's settings (Global Configuration › CampCo) | PASS |
| 5 | Open the Theme node (Designs › CampCo theme) | PASS |
| 6 | Select a design preset (Advisor) | PASS |
| 7 | Change spacing (section padding Compact) | PASS |
| 8 | Change typography (compact heading sizes, medium weight) | PASS |
| 9 | Change border radius (corners Subtle) | PASS |
| 10 | Change container width (content width Wide) | PASS |
| 11 | Select the header variant (Standard) | PASS |
| 12 | Configure the dropdown menu style (Main menu › Design: Bordered) | PASS |
| 13 | Configure the mega menu (Product › 3 columns) | PASS |
| 14 | Configure the footer style (Corporate) | PASS |
| 15–18 | Open Features, add a Call to Action block, override its appearance (Split), enable Fade in | PASS |
| 19–20 | Save and preview: desktop, then the phone viewport | PASS |
| 21–22 | Save, publish | PASS (200) |
| 23–24 | Frontend shows the new theme CSS, bordered menu, 3-column mega menu, corporate footer, the new block with `variant-split umbfy-cd--anim-fade`, and the motion runtime | PASS |
| 25 | Restart the application | PASS |
| 26–27 | Reopen the content; changes persisted in the backoffice and on the frontend (same CSS file) | PASS |
| 28–29 | Publish a second change (corners Rounded): the theme CSS file name changes `…4e1bf0c85b194509.css` → `…7dbbddbae3af1107.css` | PASS |
| 30 | Rollback the Theme to the previous version and publish: the CSS is back to `…4e1bf0c85b194509.css` | PASS |

**Backoffice structure checks: 14/14 PASS, 0 console errors.**

- The tree root is Global Configuration, and each site's settings hold only Navigation and Designs.
- **Create** in Navigation offers Menu, Header and Footer only; in Designs, Theme only.
- Settings tabs: Company, Website, Design, Header & Menu, Footer, Domains, Marketing, Privacy & Analytics.
- Home tabs: Content, Configuration, Layout, SEO. Page tabs: Content, Layout, Navigation, SEO.
- Page Layout "Full width" publishes and adds `umbfy-layout--full` to `<main>` on that page only.

## 3. Security (server side; requests tampered after the editor UI)

**15/15 PASS.**

| Check | Result |
| --- | --- |
| A Theme or Menu from another website, injected into the save request | 400. The editor sees "The theme "UMBFY Studio theme" belongs to the settings of "UMBFY Studio". Choose a theme from this website's settings (CampCo) or from Global Defaults." |
| A Theme from the site's own Designs folder | Accepted |
| A Theme recipe with `</style><script>`, `url(javascript:)`, `expression()`, injected token names and an out-of-range text size | Published, and the 43 KB generated CSS contains none of it; size clamped |
| A Component Design and a Menu Design with quoted/escaped values | Unknown values dropped; nothing reaches the markup |
| A `javascript:` link in a menu | Not rendered |
| An editor changing a locked panel, or removing a lock | 400: "These parts of the theme are locked by an administrator: Colours…" / "Only administrators can change which parts of a theme are locked." |
| An unknown preview token | Normal theme. Preview requests bypass the output cache. Tokens are 128-bit random and expire after 30 minutes |

## 4. Performance and layout

| Check | Result |
| --- | --- |
| Pages | 285 page loads (16 sites × up to 6 pages × 3 viewports) |
| Theme CSS per page | Exactly one (designed themes as a hashed file, built-in themes inline) on 285/285 |
| Duplicate stylesheets | None |
| Horizontal overflow | None. One found and fixed: Trailhead's "99.95%" statistic at tablet width overflowed by 7 px; values now shrink to their column |
| Generated theme CSS (10 files) | Balanced expressions; no empty or broken `calc()`, `clamp()` or `var()`, NaN or undefined |
| Theme CSS caching | `immutable` with a long max-age |
| JavaScript | No new script in 0.23. Same-origin JS ≤ 31 KB per page; the motion runtime only on animated pages |
| Layout shift | Max CLS 0.091 (SaaS "Customers" page on phones). Below 0.1, and the same with 0.22 CSS: a web-font swap above the Statistics section |
| Page Layout | 3 sites × 5 layouts × 3 widths: desktop sections 1024 / 1280 / 1440 / full; header unchanged; phones and tablets unaffected; no overflow |

## 5. Regression

| Area | Result |
| --- | --- |
| Existing themes, blueprints, menus, mega menus, footers, page themes, analytics and consent markup, multi-site | 216/216 pages byte-identical after the upgrade, 15 sites on their own domains |
| Starter Site blueprint after the upgrade | Agency kit imported: header and footer in Navigation, theme in Designs, all published, 17/17 pages 200 |
| Contact form | A real submission on Harbor Physio succeeds and shows the thank-you message |
| Cookie consent | Analytics only after Accept; withdraw removes it; the phone banner fits |
| Theme locks | Enforced on the server (§ 3) |
| Unit and component tests | StarterKit 455/455, Umbraco 17 5/5, Architecture 6/6; client lint, check, test (237) and build pass |

## 6. Visual scenarios (spec § 14)

Both use the same component system and package; brand content lives only in the site's own content and settings.

| | UMBFY Agency (Agency kit + Studio theme) | CampCo Corporate (after the acceptance run) |
| --- | --- | --- |
| Theme | Studio: ink surfaces, serif display, orange accent | Advisor: navy, gold accent, restrained corners, compact spacing |
| Navigation | Minimal service dropdowns | Standard full-width header, bordered dropdowns, 3-column product mega menu |
| Footer | Agency footer with a large call to action | Corporate multi-column footer |
| Motion | Subtle entrances (motion runtime on the home page) | None on the home page; one fade on Features |

## 7. Known limitations

- The 30 solution tests that need Docker (Redis, SQL Server via Testcontainers) cannot run in this sandbox.
  CI runs them.
- `umbfy-site.css` and other `App_Plugins` files are served with the host's static-file defaults (ETag, no
  `Cache-Control`). Set a long cache in the site's static file options or at the CDN (CDN-AND-CACHING.md).
- During an upgrade start, the site answers 503 for the seconds the upgrade takes. Plan upgrades like
  any deployment; load balancers retry on `Retry-After`.
