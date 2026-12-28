# Header Builder (0.29.0, SK-08.7)

A header built from **rows of blocks** instead of a fixed Header Style. Put the logo, menus (with dropdowns and
mega menus), buttons, links, contact details, social links and an announcement anywhere in a row, stack rows
(e.g. a top bar above the main bar), and make a row **float** as a rounded bar over the page. Header Styles stay
the fast path; the builder is opt-in, per header.

- Property: **Custom Header Layout** (`headerLayout`) on Header nodes (Navigation). Since 0.32.0 a website's header is
  always a Header node: its **Website header**, picked under Settings › Website Header.
- Data type: **UMBFY - Header Layout**, a core Umbraco Block Grid.
- **When the layout has a row, it replaces the Header Style.** Empty means the Header Style renders exactly as
  before. Existing websites are unchanged by the upgrade (243/243 pages identical on the test host).

## 1. For editors

### Rows

Add a **Header Row**, then add blocks to its **start**, **centre** and **end** zones. A row without a centre
puts start and end at the two edges; with a centre, the centre block (e.g. the logo or the menu) stays exactly
in the middle.

| Row setting | Choices | Effect |
| --- | --- | --- |
| Shape | Standard, Floating | Standard is a full-width bar. Floating is an inset bar with rounded corners and a shadow, floating over the page (Header Design's corners, shadow and distance from the top apply). |
| Height | Standard, Compact, Tall | Compact suits top bars (smaller text); Tall gives the logo room. |
| Bottom Edge | None, Line, Shadow | A line or a soft shadow under the row. |
| Background, Text Colour, Spacing, Width & Alignment, Visibility | The section design editors | e.g. a dark top bar above a white main bar. On a floating row they style the bar itself. |
| Anchor Id, Hide This Row | | As on sections. |

### Blocks

| Block | Shows | Options |
| --- | --- | --- |
| Logo | The site logo (Settings › Company) linking to the home page | Size (site, small, medium, large) |
| Menu | A menu with dropdowns and mega menus | Pick a **Menu**, or leave empty for the website's menu (including automatic menus). Menu Design applies. |
| Buttons | Call-to-action buttons (the standard button editor) | |
| Links | Small links side by side (Support, Careers, Log in) | Pick a Menu (its top-level entries) or add links |
| Contact Details | Phone and email from Settings › Company | Show phone, show email |
| Social Links | The social profiles from Settings › Company | Text or outline |
| Text | A short line, e.g. an announcement | Optional link; plain or badge |
| Search (0.31) | A search box, or a search button that opens one | **Search Results Page** (required: a page with the Search Results block), placeholder, style (box or button). Use **button** when the bar is busy. |
| Language Switcher (0.31) | The current page in each language of the website | Label (code "EN" or name "Deutsch"), style (side by side or dropdown), **Other Websites** for languages that are separate websites (the link text is the language code, e.g. `da-DK`) |

Every block has **Move into the Phone Menu** and **Visibility** (hide on phone/tablet/desktop) in Settings.

### Layout Preview (0.30.0)

Right above the grid, **Layout Preview** sketches the header: each row as a band (floating rows inset and rounded,
dark rows dark, compact rows thin), each block as a labelled placeholder in its zone, with a hint such as the
announcement text or "2 buttons". **Phone** shows the bar as it is on phones (the menu button at the end) and,
below it, what the phone menu holds. It reads the grid as you edit and saves nothing.

### One header for the whole website

Each website's header is its **Website header** node (Navigation), picked under **Website Header** on Site Settings ›
Header & Menu. New Site Settings get their own Website header, already picked. A page's own Header (Layout tab) still wins.

### Phones and tablets

Below 64rem (1024px):

- The **first Menu block is the main navigation**: it becomes the menu button, and its entries lead the phone
  menu. A second Menu block (e.g. a top-bar menu) moves into the phone menu entirely.
- Blocks with **Move into the Phone Menu** on (the default) leave the bar and appear in the phone menu, in block
  order, after the main navigation. Turn it off to keep a block in the bar, e.g. an announcement.
- The logo always stays in the bar. A row left with nothing to show on phones is hidden.
- Header Design's **Menu on phones** (panel, full screen, dropdown) applies.

### Header Design still applies

Sticky, transparent over an opening Hero, hide while scrolling down, background after scrolling, corners,
shadow, distance from the top and Menu on phones all work on a custom header. Layout options of Header Design
(logo, menu and button positions, height) only affect Header Styles: in a custom header the rows decide.

### Start from this style

On a Header node, **Header Design › Build it yourself › Build a custom header from this style** turns the
current Header Style into rows:

| Header Style | Rows created |
| --- | --- |
| Utility bar on | A compact dark top row: contact details (start), the Utility Menu as links (end) |
| Classic, Minimal (compact), Overlay | Logo (start); menu and buttons (end) |
| Floating | The same as a **floating** row |
| Centered Navigation | Logo (start), menu (centre), buttons (end) |
| Centered Logo | Menu (start), logo (centre), buttons (end) |
| Landing | Logo (start), buttons (end) |

The Menu block is left empty, so it keeps following the header's Menu. Buttons are copied with new block keys.
The result is **saved, not published**. It refuses to overwrite an existing custom layout unless you confirm
**Replace**. You need Update permission on the node.

## 2. Architecture

```
UmbfyHeaderAsync (Razor helper)
 ├─ site.HeaderLayout has rows?  ──no──▶ IFoundationMarkupRenderer.RenderHeader (Header Style, unchanged)
 └─ yes ▶ IUmbfyBlockRenderer.RenderGridAsync(layout, render with { Header = HeaderBuildState })
           └─ HeaderBuilderBlockMapper (rows + items) → view folders HeaderRow, HeaderLogo, HeaderMenu, …
         ▶ HeaderBuilderMarkup.RenderHeader (<header> landmark + Header Design classes + phone menu)
```

- **One rendering pipeline.** Header blocks go through the same block renderer as page and footer blocks:
  mappers, Razor views with fallbacks, preview notes, error isolation.
- **Same header contract as the Header Styles.** A custom header keeps `umbfy-component--header`, the primary
  `umbfy-nav` (`#umbfy-primary-nav`), `umbfy-header__menu-toggle` and `#umbfy-mobile-nav`. The existing
  JavaScript (dropdowns, mega menus, phone menu with focus handling, sticky / transparent / hide on scroll) works
  unchanged; its selectors were widened to `:is(.umbfy-header__inner, .umbfy-header-menu) > .umbfy-nav` with the
  same specificity.
- **`HeaderBuildState`** carries the header's content to the blocks for one render: the brand, a resolver for
  menus (`MenuFor`, current page aware, with the Menu Design that applies), contact details, social links, which
  Menu is the main navigation, and the phone menu collected from the blocks. Items outside a header render
  nothing.
- **Theme-agnostic CSS.** Rows are a three-track grid (`minmax(0,1fr) auto minmax(0,1fr)`, two tracks without a
  centre) and read only theme tokens and Header Design variables (`--umbfy-header-*`). Mega menus position
  against the row, so they span its container.
- **Configuration builder.** `BlockGridConfigurationBuilder` builds all three package grids (page, footer,
  header) and keeps blocks, groups and area allowances a site added itself.

## 3. Upgrade safety (Umbraco 17 → 18 → next)

- Only public, stable Umbraco APIs: the core Block Grid editor, element and data types created through the
  content type and data type services, `IContentService`, `IIdKeyMap`, and the Management API controller base.
  No custom property editor stores header content, so it survives any package or Umbraco upgrade.
- **Additive schema (`starter-kit-site-builder-v16`).** Ten element types (row, row settings, seven blocks, block settings), six dropdown data types, one Block
  Grid data type and one property, all with fixed keys in the `a1000001-6667-…` range. Nothing is renamed or
  removed; the upgrade runs on start-up like every schema step.
- **Stored choice values never change meaning.** Dropdowns store ids (`floating`, `compact`, …); unknown values
  read as the first choice, so content from a newer package never breaks an older one.
- **Binary compatibility.** `Package_OnlyReferencesUmbracoMembersThatExistAtRuntime` guards Umbraco 17 and 18;
  the builder loads documents through `IIdKeyMap` and reads names through `PublishedContentCompat`.

## 4. Extending it (agencies)

| Need | How |
| --- | --- |
| Restyle one block | Add `Views/Partials/Umbfy/Components/HeaderLogo/Default.cshtml` (or `HeaderMenu`, `HeaderLinks`, `HeaderButtons`, `HeaderContact`, `HeaderSocial`, `HeaderText`). Rows use `HeaderRow/{standard\|floating}.cshtml`. The model is the block's `*RenderModel`. |
| Add your own header block (e.g. a cart) | Create an element type, add it to **UMBFY - Header Layout** and to the Header Row's zones, and register an `IUmbfyBlockMapper` for its alias. Read `context.Render.Header` (`HeaderBuildState`) for site data and call `AddToDrawer` to put a copy in the phone menu. Package upgrades keep blocks you added. |
| Ship a header in a kit | `"headerLayout": [{ "type": "headerRow", "settings": { "shape": "floating" }, "areas": { "start": [{ "type": "headerLogo" }], "center": [{ "type": "headerMenu" }], "end": [{ "type": "headerButtons", "buttons": […] }] } }]`; short names: `headerRow`, `headerLogo`, `headerMenu`, `headerLinks`, `headerButtons`, `headerContact`, `headerSocial`, `headerText`, `headerSearch`, `headerLanguages`. Item settings: `{ "inPhoneMenu": false }`. See the SaaS kit. |
| Seed headers from code | `HeaderLayoutSeeder.Seed(HeaderSeedSource)` returns the Block Grid value; it's pure and has no database access. |

## 5. API

`POST /umbraco/management/api/v1/umbfy/starter-kit/header-builder/{documentKey}/start-from-style[?replace=true]`

- Requires backoffice Content access and Update permission on the node.
- Returns `{ created, message, rows[] }`.
- `created: false` with a message when a custom layout already exists and `replace` isn't set.
- Saves; never publishes.

## 6. Accessibility

- One `<header>` landmark; the main navigation is `<nav aria-label="Primary">`, every Links block a named `<nav>`.
- The menu button has `aria-expanded` and `aria-controls="umbfy-mobile-nav"`; the phone menu is a dialog (or a
  region with Menu on phones › Dropdown), moves focus inside, closes on Escape and returns focus to the button.
- Dropdowns and mega menus keep the Header Styles' disclosure buttons and keyboard handling.
- axe-core (WCAG 2.2 A/AA) on the SaaS kit with its custom header plus two websites with Header Styles (home and
  contact, desktop and phone): 0 violations.

## 7. Site search (0.31.0)

1. Add a page (e.g. **Search**), put a **Search Results** block on it, tick **Hide From Search Engines** and
   **Hide in navigation**, and publish.
2. Add a **Search** block to a header row and pick that page as its **Search Results Page**.

The results page reads `?q=` and `?p=`, searches **only this website's** published pages through Umbraco's
External index, and leaves out pages with **Hide From Search Engines**. The text is passed as plain terms
(`ManagedQuery`, never Lucene syntax) and cut to 100 characters; results are 1–50 per page (default 10). Pages
with the block are never output-cached. Replace `ISiteSearch` to use another search service.

