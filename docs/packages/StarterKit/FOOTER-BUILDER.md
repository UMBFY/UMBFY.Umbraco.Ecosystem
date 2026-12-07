# Footer Builder (0.28.0, SK-08.6)

A footer built from **rows of blocks** instead of a fixed Footer Style. Every part can be moved, removed and
restyled, and each row has its own background, text colour, spacing and width: the same design editors as page
sections. Footer Styles stay the fast path; the builder is opt-in, per footer.

- Property: **Custom Footer Layout** (`footerLayout`) on Footer nodes (Navigation). Since 0.32.0 a website's footer is
  always a Footer node: its **Website footer**, picked under Settings › Website Footer.
- Data type: **UMBFY - Footer Layout**, a core Umbraco Block Grid.
- **When the layout has a row, it replaces the Footer Style.** Empty means the Footer Style renders exactly as
  before. Existing websites are unchanged by the upgrade (243/243 pages identical on the test host).

## 1. For editors

### Rows

Add a **Footer Row**, then add blocks to its four columns. Empty columns are left out, so one row can be one,
two, three or four columns.

| Row setting | Choices | Effect |
| --- | --- | --- |
| Column Widths | Equal, Wide first, Wide middle, Wide last | How filled columns share the width on desktop (one column twice as wide). |
| Vertical Alignment | Start, Centre, End, Stretch | How columns of different heights line up. |
| Gap | Spacing presets | Space between the columns. |
| On Phones | Stack, Two, Centre | One column per row, two per row, or stacked and centred. Tablets show two per row. |
| Line Above This Row | On / off | A thin divider aligned with the content. |
| Background, Text Colour, Spacing, Width & Alignment, Visibility | The section design editors | A light row in a dark footer gets dark text and the logo in its own colours automatically; a dark row in a light footer the opposite. |
| Anchor Id, Hide This Row | | As on sections. |

Rows without their own background read as one surface: the space between them isn't doubled.

### Blocks

| Block | Shows | Options |
| --- | --- | --- |
| Logo & Tagline | The site logo (Settings › Company), or its name as text | Show Logo, Tagline |
| Links | A titled list of links | Pick a **Menu** (its top-level entries, so editing the Menu updates the footer) or add links; List or Inline (for bottom bars) |
| Contact Details | Email, phone, address, opening hours from Settings › Company | Title; List or Large (big email/phone links); show/hide each detail |
| Social Links | The social profiles from Settings › Company | Title; Outline, Filled or Text |
| Text | Heading and rich text | Standard (small heading) or **Statement** (large display heading, e.g. "Have a project in mind?") |
| Buttons | One or more buttons (the standard button editor) | |
| Image | A badge, certification or partner logo | Alternative text, link, Small / Medium / Large |
| Newsletter | The newsletter signup block as a compact form | As the page block; only shown when the newsletter list works |
| Copyright & Legal Links | The copyright line and legal links | Leave empty to use the footer's Copyright Text and Legal Links |

Every block has **Alignment** (start, centre, end) and **Visibility** (hide on phone/tablet/desktop) in Settings.

Site-wide details stay in one place: the logo, contact details, social profiles, copyright and legal links are
edited once on Settings and the blocks show them. A footer with a custom layout shows contact details and social
links wherever their blocks are placed; the Show Contact Details / Show Social Links switches belong to Footer
Styles.

### Layout Preview (0.30.0)

Right above the grid, **Layout Preview** sketches the footer: each row with its filled columns at their widths
(e.g. wide first) and a labelled placeholder for each block, such as a Links block's title. **Phone** stacks the
columns as phones do. It reads the grid as you edit and saves nothing.

Each website's footer is its **Website footer** node (Navigation), picked under **Website Footer** on Site Settings › Footer.

### Footer Design still applies

**Footer Design** sets the base look of the whole custom footer: background (dark, light, soft grey, brand),
link contrast, top edge, shape (rounded, floating), column titles, social style and logo colours. A row's own
settings change that row only. The column, call-to-action and phone options of Footer Design only affect Footer
Styles.

### Start from this style

You don't have to start from an empty grid. On a Footer node, **Footer Design › Build it yourself › Build a
custom footer from this style** turns the current Footer Style and its content into rows:

| Footer Style | Rows created |
| --- | --- |
| Agency | Statement (call to action + large email/phone), main row (logo, social, link columns), bottom bar |
| Campaign | Call to action on the brand colour, main row, bottom bar |
| Minimal | One row: logo, social links, copyright and legal links |
| Centered | Main row with everything centred, bottom bar |
| Others | Call to action as a light band (when there is one), main row, newsletter (Product, Corporate), bottom bar |

The footer's own content is copied into the blocks (link columns, call to action text and buttons, newsletter),
with new block keys. The result is **saved, not published**: review it, then publish. It refuses to overwrite an
existing custom layout unless you confirm **Replace**. You need Update permission on the node.

## 2. Architecture

```
UmbfyFooterAsync (Razor helper)
 ├─ site.FooterLayout has rows?  ──no──▶ IFoundationMarkupRenderer.RenderFooter (Footer Style, unchanged)
 └─ yes ▶ IUmbfyBlockRenderer.RenderGridAsync(layout, render with { Footer = site.Footer, FooterSourceKey })
           ├─ FooterBuilderBlockMapper (rows + items)   → view folders FooterRow, FooterBrand, FooterLinks, …
           └─ NewsletterBlockMapper (footer mode)        → compact form, posts back with the holder node key
         ▶ FooterBuilderMarkup.RenderFooter  (<footer> landmark + Footer Design classes)
```

- **One rendering pipeline.** Footer blocks go through the same block renderer as page blocks: mappers, Razor
  views with fallbacks, preview notes, error isolation (a broken block never takes the page down).
- **Site data flows in, not duplicated.** `UmbfyRenderContext.Footer` carries the resolved footer content (brand,
  contact, social, copyright, legal links) to the items. Items outside a footer render nothing.
- **Theme-agnostic.** All CSS reads theme tokens (`--umbfy-color-*`, `--umbfy-space-*`) and the shared
  appearance classes (`umbfy-on-dark`, `umbfy-has-bg`, `umbfy-pad-*`, `umbfy-width-*`). Rows set
  `--umbfy-footer-row-cols` for desktop; phones and tablets fall back to CSS.
- **Logo pair.** With a Logo for Dark Backgrounds, both logos are in the markup and the surface (footer design or
  row background) decides which one shows.
- **Configuration builder.** `BlockGridConfigurationBuilder` builds both package grids (page and footer) from
  definitions, keeping blocks and groups a site added itself when it reconciles on upgrade.

## 3. Upgrade safety (Umbraco 17 → 18 → next)

- Only public, stable Umbraco APIs: the core Block Grid editor, element and data types created through the
  content type and data type services, `IContentService`, `IIdKeyMap`, and the Management API controller base.
  No custom property editor stores footer content, so the content survives any package or Umbraco upgrade.
- **Additive schema (`starter-kit-site-builder-v15`).** New element types, one data type and one property, all with
  fixed keys in the `a1000001-6666-…` range. Nothing is renamed or removed; the upgrade runs on start-up like
  every schema step.
- **Stored choice values never change meaning.** Dropdowns store ids (`wide-first`, `stack`, …); unknown values read as
  the first choice (`FooterBuilderChoices.Pick`), so content from a newer package never breaks an older one.
- **Binary compatibility.** The package must run on Umbraco 17 and 18.
  `Package_OnlyReferencesUmbracoMembersThatExistAtRuntime` fails the test run when code uses a member that
  doesn't exist at runtime. For example, it flags `IContentService.GetById(Guid)`, which moved in 18; the Footer
  Builder loads documents through `IIdKeyMap` and reads names through `PublishedContentCompat`, like the rest of
  the package.

## 4. Extending it (agencies)

| Need | How |
| --- | --- |
| Restyle one block | Add `Views/Partials/Umbfy/Components/FooterBrand/Default.cshtml` (or `FooterRow`, `FooterLinks`, `FooterContact`, `FooterSocial`, `FooterText`, `FooterButtons`, `FooterImage`, `FooterLegal`). The model is the block's `*RenderModel`. |
| Add your own footer block | Create an element type, add it to **UMBFY - Footer Layout** (Settings › Data Types) and to the Footer Row's column areas, and register an `IUmbfyBlockMapper` for its alias. Read `context.Render.Footer` for site data. Package upgrades keep blocks you added. |
| Ship a footer in a kit | `"footerLayout": [{ "type": "footerRow", "settings": {…}, "areas": { "column1": [{ "type": "footerBrand" }] } }]`; short names: `footerRow`, `footerBrand`, `footerLinks`, `footerContact`, `footerSocial`, `footerText`, `footerButtons`, `footerImage`, `footerLegal`, `newsletter`. See the Agency kit. |
| Seed footers from code | `FooterLayoutSeeder.Seed(FooterSeedSource)` returns the Block Grid value; it's pure and has no database access. |

## 5. API

`POST /umbraco/management/api/v1/umbfy/starter-kit/footer-builder/{documentKey}/start-from-style[?replace=true]`

- Requires backoffice Content access and Update permission on the node.
- Returns `{ created, message, rows[] }`.
- `created: false` with a message when a custom layout already exists and `replace` isn't set.
- Saves; never publishes.

## 6. Accessibility

- One `<footer>` landmark.
- Every Links block is a `<nav>` named by its title (or Menu name).
- Contact details are an `<address>`; legal links are `<nav aria-label="Legal">`.
- Titles are `<h2>`, as in the Footer Styles.
- axe-core (WCAG 2.2 A/AA) on five websites with custom footers (home and contact, desktop and phone): 0 violations.
