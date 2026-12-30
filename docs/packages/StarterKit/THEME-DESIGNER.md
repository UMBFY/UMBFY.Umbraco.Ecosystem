# Theme Designer (0.15.0, 2.0 in 0.18.0, IA 2.0 in 0.55.0)

> **Theme Engine Refinement:** target IA and gap inventory —
> [theme-engine/theme-designer-architecture.md](./theme-engine/theme-designer-architecture.md),
> [theme-engine/theme-engine-audit.md](./theme-engine/theme-engine-audit.md).

> **0.23.0:** themes live in each site's **Designs** folder (Global Configuration › site › Designs), and the
> site's Theme is chosen on its **Design** tab. The pre-0.15 selector is labelled **Fallback Style**.
> See [GLOBAL-CONFIGURATION.md](./GLOBAL-CONFIGURATION.md).

> **ADR-0020 (0.104.0):** a theme is edited on **native Umbraco tabs**, one property per setting. Those
> properties are the only place a value is stored; `design` is the snapshot they compile to, written by the save
> handler and read-only in the backoffice, and the Theme Designer property editor is no longer bound to it.
> An empty native property on a migrated theme means *cleared*, not *inherit the old recipe*.

> **Owner decision (2026-12-15): the native tabs are final for V1.** The Theme Designer visual editor is
> retired as an editing surface and will not be bound to a workspace view in V1. It stays registered only as the
> rollback path ADR-0020 keeps, so nothing new is built into it; where this document describes designing a theme
> "visually" in that editor, read it as a record of how 0.103 worked. Everything an editor needs is on the
> theme's own tabs — Colours, Fonts (Font Library and Typography), Shape, Sections, Buttons, Layout and Motion —
> each a native property with the picture selectors and live previews described below.

> **Colour fields (schema v56).** Every theme colour is edited with the package's own **Theme Colour** control
> (`Umbfy.StarterKit.PropertyEditorUi.ThemeColor`), not the core eye-dropper: a swatch that opens the system
> colour picker, the value as editable hex text, a **Clear** button, the sentence "Empty: the theme derives this
> colour." on an empty field, and one-click swatches of the colours the theme's own schemes already use. The
> stored value is unchanged (a hex string), and the data type keeps its `Umbraco.ColorPicker.EyeDropper` schema
> alias so a fresh install and an upgraded one store it the same way; the installer repairs the UI alias on an
> existing data type, so upgrades converge without touching content. **Page background** has its own data type
> (`UMBFY - Theme Page Background`, `words=backgrounds`) because it is the one colour that also accepts the
> words `white`, `warm`, `cool` and `tinted`, offered there as chips and nowhere else.

> **Colour scheme fields (schema v57).** *Base button colours* and the *Base colours* / gradient fields on
> Sections were the last plain `<select>`s on the theme tabs. They now use the **Scheme Picker**
> (`Umbfy.StarterKit.PropertyEditorUi.SchemePicker`): each of the theme's own schemes is drawn in its own
> colours — surface, heading, body, link and border — with its text-on-surface contrast beside it, read from the
> scoped design API for the document being edited. The stored value is unchanged (the same
> `Umbraco.DropDown.Flexible` string the core drop-down stored), and when the API cannot be reached the schemes
> are listed by name so the field still works. Of the theme's choice sets, only **Font hosting** is still a
> plain drop-down: its values are words with nothing to draw.

> **One picker, many sources.** Every field that names something the theme itself defines uses the same
> **Design Picker**. What the options are lives in `Client/src/shared/design-options.ts` — one module with a
> `source` per registry (`buttons`, `sections`, `fonts`, `schemes`), the drawing of each option and the note it
> shows when a source is empty or the palette could not be loaded. What a picker decides is only *how the value
> is stored*: `umbfy-sk-style-id-picker` stores the id as plain text, `umbfy-sk-scheme-picker` stores what
> Umbraco's own drop-down stores. A data type points either at any registry with its `source` setting (the
> older name `registry` is still read), so a new registry is added in one place and every picker can use it.

SK-08.3 builds on [Website Settings](./WEBSITE-SETTINGS.md). A website's look (colours, fonts, text,
buttons, spacing) is a **Theme** node under its Website Settings. Editors design it visually and see
their own pages update as they go. Pages can use another Theme, for example for a campaign.

- Editors: [EDITOR-GUIDE.md](./EDITOR-GUIDE.md) § 6, "Change the look".
- Schema 2 (0.17.0) adds spacing, motion and per-element shapes: [GLOBAL-STYLE-TOKENS.md](./GLOBAL-STYLE-TOKENS.md), [THEME-MIGRATION.md](./THEME-MIGRATION.md).
- Underlying engine (tokens, compiler, hashed CSS files): [THEME-ENGINE.md](./THEME-ENGINE.md), [CSS-ASSET-PIPELINE.md](./CSS-ASSET-PIPELINE.md).
- **SK-NEXT-02 (0.55.0):** left-nav regroup into ten groups, dedicated Backgrounds and Breakpoints panels.

---

## 1. Content structure

```
Website Settings
└─ ⚙ Acme                        Site Settings  › Theme = "Acme theme"
    ├─ 🖌 Acme theme              umbfyTheme
    └─ 🖌 Spring campaign         umbfyTheme   picked on a page's Layout tab
```

| Type / property | Alias | Notes |
| --- | --- | --- |
| Theme | `umbfyTheme` | Allowed under Site Settings (Designs). Designed on its own native tabs (General, Colours, Fonts, …). |
| Based on | `basedOn` | General tab. The **Theme Preset Picker** (`Umbfy.StarterKit.PropertyEditorUi.ThemePresetPicker`): picking a design fills in the tabs below, as ordinary unsaved property values. Before a pick replaces a value changed since the previous design, a colour of the palette in use, or a value the previous design left behind, a dialog lists each one with what it becomes and asks whether to **keep** or **replace** them; cancelling changes nothing. Other fields no design sets (custom CSS, logo size) are kept. |
| Design | `design` | Advanced tab, **read-only** (`Umbfy.StarterKit.PropertyEditorUi.DesignSnapshot`). The *theme recipe* the tabs compile to, derived on save — see [ADR-0020](../../architecture/adr/0020-starterkit-native-theme-persistence.md). |
| Theme (site) | `siteTheme` | On the website's Site Settings, **Design** tab. Picker limited to Theme nodes. |
| Built-in Theme | `theme` | The pre-0.15 theme selector, now the fallback when no Theme is picked. |
| Theme (page) | `pageTheme` | **Layout** tab on pages and articles. Applies to the page and the pages below it. |

Picks are checked on save like the 08.2 pickers: a Theme must belong to the same website's settings.

## 2. Which theme a page gets

1. The nearest `pageTheme`: the page itself, then its ancestors up to Home.
2. The site's `siteTheme`, from the Site Settings its Home picks. Each website's settings are complete on their own
   (0.33.0: Global Defaults, which used to fill an empty `siteTheme`, was removed and its value copied into each
   website that used it; see [WEBSITE-SETTINGS.md § 9](./WEBSITE-SETTINGS.md#9-upgrading-from-032-or-earlier)).
3. The built-in `theme` selector (the 0.14 behaviour), then the active theme.

Only published Themes count. A Theme that cannot be built is logged as an error, and the built-in theme
(step 3) is used instead, so a page never breaks over its theme.
Existing sites keep their built-in theme until someone picks a Theme, so upgrading changes nothing visually.

## 3. The recipe

The `design` value is a small JSON document of *choices*, not CSS. Every value is checked and clamped
(`ThemeRecipe.Normalize`), so a hand-edited or imported recipe can never produce broken CSS.

```json
{
  "schemaVersion": 1,
  "basedOn": "umbfy.theme.studio",
  "colors": { "primary": "#C2410C", "secondary": null, "accent": "#0F766E", "background": "warm", "text": null, "dark": null },
  "fonts": { "heading": { "id": "google:fraunces" }, "body": { "id": "google:inter" }, "hosting": "self" },
  "type": { "baseSize": 17, "scale": "balanced", "headingWeight": 700, "uppercaseHeadings": false, "lineHeight": "normal" },
  "shape": { "corners": "soft", "buttons": "pill", "buttonCase": "normal", "shadows": "subtle" },
  "layout": { "width": "standard", "density": "balanced" },
  "darkMode": "off",
  "overrides": { "color.status.error": "#B91C1C" },
  "locks": ["colors", "fonts"]
}
```

| Section | Values |
| --- | --- |
| `colors` | `primary` (required), `secondary`/`accent`/`text`/`heading`/`primaryHover`/`linkHover`/`dark` (`null` = derived), `background`: `white`, `warm`, `cool`, `tinted` or a hex colour |
| `fonts` | Font ids: `system:sans`, `system:serif`, `system:humanist`, `system:geometric`, `system:transitional`, `system:old-style`, `system:mono`, about 77 `google:*` fonts (sans, serif, display and monospace), or `custom` with a family name, a fallback category and up to 8 uploaded `.woff2`/`.woff` files (`/media/…`); headings and body text can each use a different custom font. `hosting`: `self` (default) or `google` |
| `type` | `baseSize` 15–20 px; `scale` `compact` (1.2), `balanced` (1.25), `dramatic` (1.333); `headingWeight` 400–800; `lineHeight` `tight`, `normal`, `relaxed` |
| `shape` | `corners` `sharp`, `soft`, `rounded`, `extra`; `buttons` `square`, `rounded`, `pill`; `buttonCase`; `shadows` `none`, `subtle`, `strong` |
| `layout` | `width` `narrow`, `standard`, `wide`, `fluid`; `density` `compact`, `balanced`, `airy`; schema 2: `sectionWidth`, `headingAlign` |
| `logo` | Optional. `size` `small`/`medium`/`large`/`xlarge`, or `height` (20–120 px); `showName` shows Site Name beside the logo image. Emits `--umbfy-logo-height`. Site name always shows when Company › Logo is empty. |
| `spacing`, `motion`, more `type`/`shape` fields | Schema 2 (0.17–0.18), optional. See [GLOBAL-STYLE-TOKENS.md](./GLOBAL-STYLE-TOKENS.md) |
| `breakpoints` | Optional (0.55). `preset`: `compact`, `standard` or `wide`. Null inherits design-system defaults (tablet 40rem / desktop 64rem / wide 80rem). |
| `darkMode` | `off` or `auto` (follows `prefers-color-scheme`) |
| `overrides` | Token id → value. Wins over everything above. Only known token ids with valid values are kept. |
| `locks` | Panels only administrators may change: `colors`, `fonts`, `type`, `shape`, `layout`, `advanced` |

`ThemeRecipeBuilder` turns a recipe into a full token set:
- a palette with derived shades;
- a fluid modular type scale (`clamp()`, display sizes capped);
- radii, shadows, spacing and container widths;
- three extension tokens read by `umbfy-site.css`: `--umbfy-button-radius`, `--umbfy-button-text-transform` and `--umbfy-heading-text-transform`.

The token set is then compiled by the Theme Engine.

## 4. Readability (WCAG)

Every build runs `ThemeContrastChecker`:

| Check | Needs | Blocks publishing |
| --- | --- | --- |
| Body text on the page background | 4.5:1 | yes |
| Text on dark sections and the footer | 4.5:1 | yes |
| Small grey text on the page | 4.5:1 | no |
| Button labels on the primary colour | 4.5:1 | no (derived labels always pass) |
| Links on the page background | 4.5:1 | no |
| Primary colour as an outline or icon | 3:1 | no |

Derived colours (`null` values) are always chosen to pass. When a chosen colour fails, the check carries a
suggestion about 20% above the minimum, so the result reads comfortably. **Fix** in the designer applies it.
Publishing a Theme with a blocking failure is cancelled with a message naming the problem and the suggested colour.

## 5. Delivery

- On first use, each published Theme is compiled once into a hashed file:
  - The file is `/assets/umbfy/themes/umbfy-theme.{hash}.css`, served with an immutable cache header.
  - It is cached in memory per recipe hash and rewritten on any server that lacks it (load balancing).
  - Publishing a change produces a new hash, so no cache purge is needed.
- The CSS is scoped to `[data-umbfy-theme="umbfy.design.{nodeKey:N}"]`. Page-level Themes therefore apply to one page without affecting the rest of the site.
- **Google fonts:**
  - The default is `self`. Loading from Google sends every visitor's IP address to Google before any cookie choice.
  - With `hosting: google`, one `<link>` to Google Fonts is added, with `preconnect` hints.
  - With `hosting: self`, the CSS and `.woff2` files are downloaded once and stored as `fonts/g-{hash}.css` and `fonts/*.woff2` through the asset storage provider, then served from `/assets/umbfy/fonts/`. Visitors' browsers never contact Google (GDPR).
  - If the download fails, the page links Google instead and logs a warning. The copy is retried after 5 minutes.
- **Your own fonts** become `@font-face` rules pointing at the media files, one per file, with
  `font-weight`, `font-style` and `font-display: swap`. Nothing is fetched from a third party.
  - The editor picks files in the Media library; `GET umbfy/starter-kit/theme-designer/font-file?mediaKey=…`
    resolves one to its URL and reads the family name, weight and italic from the file name
    (`brand-sans-bold.woff2` → "Brand Sans", 700, normal). Only `.woff2` and `.woff` are accepted: anything
    else comes back as a message for the editor, and `RecipeFontFile.Normalize()` drops it again on save.
  - Headings and body text hold their own `custom` font, so a display face can pair with a text face.

## 6. The designer

The **Design** property of a Theme node shows the designer full width:

| Left: choices | Centre: selected panel | Right: live preview |
| --- | --- | --- |
| Searchable left-nav groups (below) | One section at a time with a live summary | The site's own pages (home and up to six top-level pages per site) |
| Essentials / All settings (0.61+: Essentials = Start → Brand → Fonts → Size & space → Corners; style libraries under All settings) | Readability tips and **Fix**; first-run checklist | Desktop, tablet and phone widths; **Compare with saved**; **Open ↗** (preview URLs are same-origin) |

### Left-nav layout (0.52+, IA 2.0 in 0.55.0)

The left column is a **grouped navigation** (not an accordion). Each group lists its panels; the
selected panel opens in the centre column. Collapsed rows are not used — each nav item shows a
one-line **summary** of the current values (for example "Soft corners · Rounded buttons · Subtle
shadows"). 🔒 marks locked sections. A search field filters panels by title and familiar terms.

**THEME-R02 groups** (target 10-section IA; Header/Footer palettes deferred to R06):

| Group | Panels |
| --- | --- |
| 01. General | General (presets + logo colours) |
| 02. Colors | Main colour palette, Colour schemes, Page & surfaces |
| 03. Typography | Font families, Body & headings |
| 04. Content Styles | Content Styles (named text surfaces; sequential IDs in R03) |
| 05. Button Styles | Button Styles (shape + reusable styles; sequential IDs in R04) |
| 08. Shape & Motion | Borders & shadows, Motion & transitions (the Section Style registry was retired in 0.69) |
| 09. Layout & Responsive | Containers & widths, Section spacing, Breakpoints |
| 10. Advanced | CSS & developer (All settings), Editor permissions (administrators) |

Header, Menu and Footer **layout** designers stay separate; Theme Designer Header/Footer **appearance** palettes arrive in R06.

### Theme Designer 2.0 panels (0.18.0 tokens + 0.55.0 IA)

The designer exposes the [semantic tokens](./GLOBAL-STYLE-TOKENS.md). Every recipe choice has a panel:

| Panel | Simple mode | Advanced mode adds | Lock |
| --- | --- | --- | --- |
| **Brand colours** | Brand colours, headings, dark mode; readability collapsed (opens on failures) | Body text, link hover | `colors` |
| **Colour schemes** | Built-in + custom schemes | | `colors` |
| **Page & surfaces** | Page background, dark sections & footer | | `colors` |
| **Fonts** | Pairings, heading and body fonts | Google Fonts vs self-host | `fonts` |
| **Text sizes & spacing** | Text size, heading sizes, heading weight, capitals; body line spacing | Heading line / letter spacing; body weight, letter spacing, paragraph rhythm | `type` |
| **Text styles** | Named heading / paragraph styles (incl. gradients) | | `colors` |
| **Spacing & sizing** | Overall whitespace, section padding, on phones, card padding, grid gap, page gutters | Stacked blocks, small spacing | `layout` |
| **Borders & shadows** | Corners, shadows | Per-element corners, card shadow, border width, menus, menu / header shadow | `shape` |
| **Containers & layout** | Content width, section width, logo, section headings | Custom logo height | `layout` |
| **Breakpoints** | Compact / Standard / Wide presets (or Default inherit) | | `layout` |
| **Button styles** | Default button shape / case + reusable styles | | `shape` + `colors` |
| **Animations & transitions** | Intensity (None / Calm / Balanced / Lively), a "Try it" card | Transition speed, feel, hover lift | `motion` |

- **Inheritance in the UI.** Schema 2 choices are optional: the first tile, **Default**, clears the value so the theme inherits, and names what it inherits (for example "Same as corners"). **Reset adjustments to defaults** clears every optional choice of a section; the original 0.15 choices stay.
- **Motion intensity** is a shortcut that sets speed, feel and hover together; changing one of them afterwards shows the intensity as customised.
- **Breakpoints** are optional named presets. Theme-generated responsive spacing media queries follow the chosen scale. Most component layout in the shared site stylesheet still uses the standard 40 / 64 rem steps.
- **Locks:** Spacing and Breakpoints are protected by the *Containers, layout, spacing & breakpoints* lock; Backgrounds by the colours lock; Motion by its own lock. The server refuses changes to locked panels on save from any client.
- **Accessibility.** Tiles are buttons in labelled groups with `aria-pressed`, visuals are hidden from assistive technology, focus is always visible, and the motion demo respects `prefers-reduced-motion`.
- **Reveal animations** are configured per component in SK-08.4.6 (they need the motion runtime); the global `motion.reveal` duration is already reserved.

How the preview works:

1. Each change, debounced, is sent to `POST /umbraco/management/api/v1/umbfy/starter-kit/theme-designer/preview`.
   The server normalises the recipe, compiles it, runs the readability checks and stores the CSS under a
   random token for 30 minutes (`ThemePreviewStore`, in memory).
2. The frame loads the real page with `?umbfyThemePreview={token}`. That request:
   - renders with the preview CSS inline;
   - bypasses output caching and adds `noindex`;
   - renders no cookie banner or analytics.
3. Later changes reuse the token. The designer sends the new CSS to the page with `postMessage`, and the page swaps the stylesheet without reloading.

The preview endpoint requires access to the Content section. The token reveals only CSS, never content
that is not already published.

`GET …/theme-designer/options?themeKey=` returns presets, fonts, lockable panels, whether the current
user may manage locks, and the sites and pages to preview.

> The preview frame loads the site's own URL. If the backoffice is served over HTTPS, the site must be
> too, or the browser blocks the frame as mixed content. Sites with a strict `frame-ancestors` /
> `X-Frame-Options` policy must allow the backoffice origin.

## 7. Locks

Administrators can lock panels. For other users:
- locked panels are read-only in the designer, with a notice;
- the server (`ThemeNotificationHandler`, on save) refuses any change to a locked panel or to the locks themselves, even from a modified client.

Changes made by code (imports, migrations, scheduled jobs), where there is no backoffice user, are not restricted.

A Theme that a site's settings use cannot be moved to the recycle bin. The message names the site.

## 8. Starter sites and upgrades

- New starter sites get a Theme node named "{Site} theme", built from the preset matching the kit's look, and pick it as the site's Theme. Sites imported with a custom Theme Engine theme keep the built-in selector.
- **Upgrading from 0.14 (automatic):**
  - The schema moves to site-builder v6, which adds the Theme type, the `siteTheme` and `pageTheme` pickers, and relabels `theme` as "Built-in Theme".
  - No content is moved, and existing sites render byte-identical HTML (verified on seven sites upgraded from 0.13).

## Ready palettes (0.105)

The top of the theme's **Colours** tab offers twelve ready colour combinations: Ocean, Corporate, Midnight,
Lavender, Forest, Mint, Sunset, Terracotta, Rose, Coral, Gold and Monochrome. Each card draws the
palette's brand, second, highlight, page and dark colours, a heading sample and a button, and says in one line
where it suits.

- **What a pick does.** It fills all nine colour fields on the open draft, the way **Based on** fills the tabs,
  so the fields stay the one owner of each value: **Save and publish** saves them, **Discard changes** undoes
  them. Fonts, shapes, spacing and the button and section styles are not touched.
- **After a pick.** Any colour can be changed by hand. The picker then says the colours were started from that
  palette and have changed since. Using a palette while colours are changed asks first: **Keep values** takes only
  the other colours, **Replace values** takes them all, Cancel changes nothing.
- **Reset.** While a colour differs from the palette or design it came from, the Colours tab lists it under "Changed
  since …" with a reset for that colour, its block (Brand, Text, Page and sections) or all of them. The field itself
  (Advanced › Colour values) has a **Reset** button too. In the sidebar of one of the theme's own palettes, Reset
  goes back to the colours the palette was opened with. If a theme names both a palette and a design, the one more of
  its colours match counts (`colourSource` in `theme-sources.ts`). A theme that names neither offers no reset.
- **Every colour picker follows the draft.** The swatches under each colour field ("This theme's colours", then
  lighter and darker variations of primary, secondary and accent) and every colour scheme card (Page, Brand,
  Accent, Dark…) follow the colour fields as they stand on the open draft. That includes the fields inside a
  Button or Section style. A palette pick, or any colour change, shows everywhere at once, before the theme is
  saved. The scheme cards come from `POST design/palette/draft`, which builds the palette from the saved recipe
  with only its colours replaced. It is read only, and a value that is not a colour keeps the saved one
  (`DraftColors`). Evidence: [swatches](evidence/2026-12-22-live-theme-swatches.png),
  [scheme cards](evidence/2026-12-22-live-scheme-cards.png).
- **Readability.** Every palette passes every check in section 4, the warnings as well as the blocking ones,
  so a fresh pick never opens with a readability warning. `ThemePaletteTests` holds them to that.
- **Where they come from.** `ThemePaletteCatalog` on the server, sent with the theme designer's options, so a
  later package version's palettes reach a site without a data type change. Values are written through
  `ThemeRecipeProjection.Flatten`, exactly as a preset writes them. The field itself (`colorPalette`, editor
  `Umbfy.StarterKit.PropertyEditorUi.ColourPalette`) only stores the id of the palette last applied; the
  projection never reads it. Ids are stored on themes and are never renamed or removed.


### Colour scales (0.105)

The palette sidebar draws a ten-step scale under each colour (`colourScale` in `palette-library.ts`: 50–400
towards white, 500 the colour, 600–900 towards black). Clicking a step sets that field. A field's scale comes
from `scaleSource`: Primary hover and Link hover use the Primary; an empty Secondary or Accent uses the Primary;
an empty Heading uses Text, then Dark; an empty Text uses Dark. Each step's tooltip gives its contrast on the
page background, and "Aa" marks the readable ones (4.5:1).
Evidence: [scales](evidence/2026-12-22-palette-colour-scales.png).

### Block background: Image or Video (0.105)

A block takes its colours from **Settings › Section style** (cards drawn from the Sections library), so its
**Background** is only for a picture behind the text: **Theme** (nothing), **Image**, or **Video**. Video
(`kind: "video"`, `mediaKey` the file, optional `posterMediaKey`) renders as classes plus
`--umbfy-bg-video:url(...)` on the block, and `umbfy-bg-video.js` adds a muted, looping, inline `<video>`
under the overlay and a pause/play button. The poster is the block's ordinary background image, so it shows
without JavaScript, before playback and for reduced motion. Only `.mp4`, `.webm`, `.m4v` and `.ogv` render;
the URL passes the same checks as image URLs. Older Colour, Gradient, None, Custom and Theme colour values
keep rendering and show as an "Older setting" tile only on a block that already uses one.
Evidence: [editor](evidence/2026-12-22-block-background-video-editor.png),
[older value](evidence/2026-12-22-block-background-older-colour.png),
[site](evidence/2026-12-22-block-background-video-site.png) (QA page restored afterwards).

### Button styles library (0.105)

The Buttons tab is a library too, built on the same parts as Sections (`StyleLibraries.Buttons`): the Base
button and each named style as cards showing the button at rest and on hover, and **New button style**. The
sidebar's preview shows the button at rest, on hover/focus/press, with an icon (live: hover it to see the hover
effect), on a dark band, and on a phone (full width when the style says so). Settings are grouped: Kind and
colour scheme; Colours (fill, label, border, gradient); Hover, focus and press (hover colours, hover gradient,
hover effect); Shape and size; Label; Icon; On mobile; and, for the Base button only, Every button on the site
(the theme-wide corners and case). The fields and `themeButtonStyles` moved to **Advanced › Button style
values** (component schema v35). A solid style with its own fill and no hover colour now darkens its own fill
on hover rather than switching to the scheme's hover colour.
Evidence: [library](evidence/2026-12-22-button-library.png), [sidebar](evidence/2026-12-22-button-style-sidebar.png).

### Heading styles library (0.105)

A block's own **Heading override**, **Intro text override** and **Body text override** are on its Advanced tab
(schema v37): the theme's heading styles cover them, so the Design tab shows only Style, Section style, Background
and Design & Motion. A value set before 0.105 is kept and still wins.

The Headings tab (after Fonts) is a library of fixed styles (`StyleLibraries.Headings`, `Roles` in its
configuration): the **Base heading** and one card per role of `TypographyRoles.All`, grouped Display, Headings,
Body text, Small text. A role's style is its typography row (`themeTypography`, keyed by role); there is no "New
style", the sidebar has no name box, and **Reset to base** removes the row. Settings: Font, colour and weight;
Case and spacing; Size on each screen. The preview (`typeLook`) mirrors `ThemeRecipeBuilder.Typography`, so card
and sidebar sizes match the site. The Base heading holds the scale, weight, uppercase, line height and letter
spacing; the heading font pickers stay on Fonts.

CSS: a row writes `--umbfy-type-<role>-weight`, `-color` and, for its own letter spacing, `-tracking` (read by
`h1`–`h6` before the Base heading's spacing, since the scale always sets `-letter-spacing`). `h1`–`h6` and
`.umbfy-type-*` read `-color`; `.umbfy-scheme`, `.umbfy-on-dark`, `.umbfy-has-bg-image` and any Section style
that sets heading or text colour reset it to `initial`, so a band keeps readable headings. A heading block's
weight class (`umbfy-heading--weight-*`) still wins. Fields moved to **Advanced › Heading style values**
(component schema v36). Fix: dropdown picks inside a block are stored as JSON text and are now read as the pick.
Evidence: [library](evidence/2026-12-22-heading-library.png), [base](evidence/2026-12-22-heading-base-sidebar.png),
[Heading 2 sidebar](evidence/2026-12-22-heading-style-sidebar.png), [site](evidence/2026-12-22-heading-style-site.png).

### Section styles library (0.105)

The Sections tab holds one field, **Section styles**: the Base section and each named style as a card drawn in
its own colours, and **New section style**. Clicking a card opens a sidebar:

- A **live preview** stays at the top and follows every change: eyebrow (and its rule), heading, description,
  body text, a link (hover it), highlighted words, list markers, muted text and a button with a text link.
  A named style is drawn over the Base section, as on the site.
- The settings below are grouped: Background; Text; Links and highlights; Buttons; Border, corners and shadow;
  Spacing and alignment; On mobile. Each group says how many of its settings the style sets. Every field uses
  the editor it has always had (scheme tiles, colour swatches, the angle dial).
- **Save** (or **Add style**), **Duplicate**, **Delete style**. Nothing changes on the theme until then, and the
  theme is still saved with its own Save; Discard changes undoes it.

Storage is unchanged. The library (`sectionStyleLibrary`, data type "UMBFY - Section Style Library") stores
nothing: it writes the base fields and the `themeSectionStyles` Block List, which moved to **Advanced › Section
style values** (component schema v34). A named style keeps its block key, so blocks that use it keep it after
a rename. The field map (base alias, named alias, role, group) is `StyleLibraries.cs`; the client receives it
as the data type's configuration, and `StyleLibraryTests` fails if a field is left out of it.
Evidence: [library](evidence/2026-12-22-section-library.png),
[sidebar](evidence/2026-12-22-section-style-sidebar.png).

### Your palettes (0.105)

The Colours tab holds only the palettes. Clicking a card opens it in a sidebar rather than applying it:

- **A ready palette** shows a preview (page, heading, body text, link, button, dark section), its colours in
  three groups (Brand; Text; Page and sections) and its contrast. **Use this palette** fills the theme's
  colours with it. **Copy to my palettes** adds an editable copy and opens it.
- **One of your palettes** can be renamed and have any colour changed (colour picker or hex; optional colours
  have Clear, which lets the theme derive them). **Save** keeps the changes, **Save and use** also applies it,
  **Delete palette** removes the palette, not the colours.
- **New palette** opens the sidebar on the theme's current colours.

Nothing changes on the theme until an action is chosen, and the theme is still saved with its own Save. The
card in use is marked **In use**. Fields that were empty when a palette was saved are cleared again when it is
used, so the theme derives them as before.

The nine colour fields themselves are in **Advanced › Colour values** (moved, not removed: component schema
v33 moves them into the group on upgrade and relabels the palette field "Palettes"). If one is changed there,
the Colours tab says the theme started from its palette and has been changed since.
Evidence: [Colours tab](evidence/2026-12-22-palettes-tab.png),
[ready palette sidebar](evidence/2026-12-22-palette-sidebar-ready.png),
[own palette sidebar](evidence/2026-12-22-palette-sidebar-own.png).

- Each card shows its contrast: body text and headings on the background, and a white button label on the
  primary, against WCAG AA 4.5:1. "Check contrast" names the pair that fails. Saving is never blocked; the
  built-in palettes are the ones guaranteed to pass.
- Every colour field offers the saved palettes' colours as a **Your palettes** swatch row, after the theme's
  own colours and their variations. That includes the fields inside Button and Section styles.
- Storage: the palette field's own value. With no saved palettes it is the id last applied, as before. With
  any, it is `{"selected":"…","custom":[{"id":"custom-1","name":"…","values":{alias: colour}}]}`. Up to 24
  palettes per theme; names up to 40 characters; ids are never reused. On read, anything that is not a hex
  colour (or a background word) is dropped, so nothing else reaches a style attribute. The field moved to
  "UMBFY - Colour Palettes" (text storage), because the first data type held 512 characters. Upgraded sites
  are re-pointed; only the id of the palette last applied was stored before, and it is not carried over.
- Palettes belong to one theme. Copying them to another theme is not built yet.

Evidence: [Your palettes](evidence/2026-12-22-your-palettes.png).

## Colour schemes and button styles (0.34.0)

Two libraries live under **Colours → Advanced** (Simple mode links across so everyday brand editing stays short):

- **Colour schemes**: the 12 built-in schemes of this theme with their AA verdict, and up to 8 custom schemes
  (name, background, optional text colour; "Auto text" picks a readable one). See
  [THEME-COLOR-PALETTE.md](./THEME-COLOR-PALETTE.md).
- **Button styles**: Primary, Secondary, Outline, Ghost, Text link and Destructive are always there; add up to 6
  of your own (kind filled/outline/ghost/text link, colour scheme, shape, size, letter case, weight). They compile
  to `.umbfy-btn.umbfy-btn--{id}` with hover and focus states and appear in every Button Style Picker on the
  websites using this theme ([BUTTON-STYLE-PICKER.md](./BUTTON-STYLE-PICKER.md)).
- **Text styles** (0.37+): named heading / paragraph looks; also Advanced-only in the designer.

Both are stored in the recipe (`palette.schemes`, `buttons.styles`) and compiled into the theme's stylesheet;
the preview API returns the resolved schemes.

## The Fonts tab (0.105)

The Fonts tab shows only what an editor needs, in the order they decide it; it works like the Colours tab:

| Group | Fields |
| --- | --- |
| Fonts | **Font set**, Heading font, Body font, Font hosting |
| Body text | Base text size, body line height |
| Your fonts | The one place to add a font of your own (upload .woff2 files to Media, one entry per cut) |

- **Font set:** ready heading + body pairings (Clean, Modern, Editorial, Classic, Friendly, Corporate, Elegant, Bold,
  Geometric, Bookish, and two system sets that download nothing), each card drawn in its own fonts. Picking one
  fills Heading font and Body font on the draft, the same way a palette fills the colours. Save keeps the change
  and Discard undoes it. The set only records which pairing was applied; the two font fields hold the fonts. If a
  font is changed afterwards, the card says so.
- **One font for everything, or per element:** a set with one family (Clean, Corporate, Bookish, the system set)
  uses it everywhere. To differ, change **Heading font** (all headings, H1 to H6) or **Body font** (paragraphs,
  lists, buttons, forms) on its own. Per-level heading styles are on the **Headings** tab.
- **Font picker sources:** Google Fonts (Sans, Serif, Display and Mono filters), System fonts, and **Your fonts**
  (what is added under Fonts › Your fonts). The earlier "Your own font" source, with its own name, category and
  files fields, is shown only for a theme that still uses it. Those fields are kept under **Advanced › Own font
  (earlier versions)**.
- **Fine-tuning** (body weight, letter spacing, paragraph spacing, bold weight, list indent and spacing, table
  header weight, link underline) is under **Advanced › Text details**.
- **Upgrades (component schema v39):** the fields move to their new groups with their values, the emptied
  groups are removed, and the Font library is renamed "Your fonts" unless the site had renamed it itself. Nothing
  is removed. Verified on a copy of a populated v37 database: the theme went from 120 to 121 properties (the new
  Font set); picking Modern and saving stored `fontSet=modern`, `google:space-grotesk` and `google:inter`.

Evidence: [groups](evidence/2026-12-22-fonts-tab-groups.png), [providers](evidence/2026-12-22-font-providers.png).

## Gradient shapes, image repeat and text on images (0.105)

- **Gradient shape:** section styles (and the Base Content Section) have a **Gradient shape** field: Linear (a
  straight blend at the angle), Radial (spreads from the centre) or Angular (CSS `conic-gradient`, turning round
  the centre from the angle). The block **Background** setting offers the same three shapes. Empty is linear, so
  existing gradients look the same. One helper (`GradientCss`) writes the CSS for both.
- **Image repeat:** an image background can be **Fill area**, **Show whole image** or, new, **Natural size**.
  When the image does not fill the area, **Repeat** offers Once, Tile, Across and Down. Empty is no-repeat, as
  before. Only those four values reach the page.
- **Text on an image:** the text takes the overlay colour scheme's text colour, or light text when no overlay
  colour is set. Under the overlay the editor shows whether the text reads on any photo. It checks the worst case
  (white under light text, black under dark) through the overlay at WCAG AA 4.5:1. When the text fails, a button
  raises the overlay to the weakest strength that passes. If the overlay colour is too close to its own text
  colour, it says to pick another. A new image background starts at that strength (60% or more), so it is
  readable before anyone touches it. On the QA host the Dark overlay needed 65% (4.9:1); Brand needed 85%.

Evidence: [gradient shape tiles](evidence/2026-12-22-gradient-shapes.png),
[image fit and repeat](evidence/2026-12-22-background-image-repeat.png),
[readability check](evidence/2026-12-22-background-readability.png).

## Tag-based typography (SK-R02B, V1 issue #433)

Typography is set once per theme and applies by HTML tag, so a heading, a list, a quote, a caption, a table or a
code span looks the same whether it came from a component or from rich text.

- **Every tag reads its type role.** `h1`–`h6` take size, weight and line height from `--umbfy-type-h{n}-*`;
  `small` and table cells from `type-body-small`, `li` from `type-body`, `blockquote` from `type-body-large`,
  `figcaption`/`caption` from `type-caption`, and `code`/`kbd`/`samp`/`pre` from the mono family. Each fallback is
  the value that shipped before, so a theme that sets nothing looks unchanged.
- **Rich text shares the same tokens.** Long-form text keeps its own rhythm (heading margins, quote rules, table
  borders) but no longer carries hard-coded sizes, so one global typography change moves components and rich text
  together.
- **A tag is not a size.** The semantic tag and the visual size are separate: a component's typography value
  stores `Element` (the tag) and `RoleId` (the visual size), and `UmbfyTextStyle` emits the size as a
  `umbfy-type-*` class on whichever tag was chosen — with `umbfy-md-type-*` and `umbfy-sm-type-*` for tablet and
  phone. A tag outside the allowed set falls back to the component's default, so markup stays valid.
- **No unlimited named presets.** Content Styles remain a bounded registry (`StyleRegistry`, stable ids), on top
  of the tag layer rather than instead of it.

Five settings were added to the Fonts tab, each a theme-controlled semantic token with its previous value as the
CSS fallback: bold text weight (`strong.weight`), list indent (`list.indent`), list item spacing
(`list.item-space`), table header weight (`table.head-weight`) and link underline (`link.decoration`).

## The spacing scale (V1, issue #433)

Every space on a site is a multiple of one step, so the whole system scales from a single value.

- **The step is editable**: *Spacing step (px)* on the **Spaces** tab (`spacingBase` → `Spacing.BaseStep`), 2 to
  8, default 4 (`0.25rem`). `ThemeRecipeBuilder.Spacing(density, unit, baseStep)` builds the `--umbfy-space-*`
  scale from it, so a theme that leaves it unset compiles to exactly the canonical scale it always did.
- **Density and tightness still apply on top**: *Layout density* scales the large steps (sections), *Spacing
  scale* the small ones (inside components). The step is the base both multiply.
- **Role defaults come off the same scale.** Section padding, container gutters, card padding, grid gap and
  vertical rhythm each pick a step (`SemanticValues`), so changing the step moves every role together while a
  role setting still says what that role does differently.
- **An explicit none is a value, not an absence** (acceptance criterion of #433). Section padding, container
  gutters, card padding, grid gap and vertical rhythm each offer `none`, which compiles to `0`. Leaving the
  property empty is *inherit*: the role contributes no token at all and the stylesheet's own default stands. The
  two are distinguishable in the projection as well — clearing the step returns it to inheriting the canonical 4,
  and an unreadable value changes nothing (ADR-0020 value semantics).
- **Responsive defaults** stay where they were: *Section padding on mobile* scales section padding on phones
  (`--umbfy-section-mobile-factor`) and gutters resolve per breakpoint. Local overrides remain token-based —
  a block sets `--umbfy-block-pad`, a section style the `--umbfy-section-space` it falls back to.

## Compilation guarantees (V1, issue #433)

Three properties the theme engine has to keep, each held by `ThemeCompilationGatesTests`:

- **Determinism.** The same recipe compiles to the same stylesheet, byte for byte — including when the native
  values arrive in a different order, and whatever culture the server runs under (checked in `tr-TR`, `de-DE` and
  `ar-SA`, so a comma decimal separator or a dotless *i* in a class name can never ship).
- **Preview parity.** A preview and a published page are the same stylesheet: both go through
  `ThemeRecipeBuilder.Build` and the same compiler, and the theme's display name never reaches the CSS, so the
  only thing that differs between them is which theme a request resolves.
- **Migration.** A recipe stored by any shipped schema version (1, 2 or 3) parses, backfills the native
  properties, reads back identical and compiles to the same stylesheet — tested from stored JSON as each version
  actually wrote it, not from an object built with today's model, so a renamed or moved property is caught. The
  backfill is idempotent.

## Effects and motion (V1, issue #433, P0)

The Effects tab's surfaces, shadows and motion settings are unchanged; what #433 adds is proof that the P0
criteria hold, and one source of truth for parallax depth.

- **Depth is declared in the stylesheet.** `.umbfy-cd--parallax-{subtle|medium|strong}` set
  `--umbfy-parallax-strength` (8 / 16 / 28) and `umbfy-motion.js` reads that variable once per element when it
  collects the targets — never inside the scroll tick. The runtime no longer carries its own copy of the three
  numbers, and a theme can override the strength in CSS.
- **Reduced motion**: the runtime returns before it adds `html.umbfy-motion-on` or writes `--umbfy-parallax`, and
  the stylesheet neutralises transforms and transitions for entrances, hovers and parallax as well.
- **No JavaScript**: every "before" state (`opacity: 0`) lives under `html.umbfy-motion-on`, which only the
  runtime sets, so a page without JavaScript shows everything.
- **Keyboard parity**: every `umbfy-cd--hover-*` rule reacts to `:focus-within` as well as `:hover`, and the
  runtime reveals an entrance on `focusin`, so tabbing into a component never lands on invisible content.
- **No layout shift**: the motion layer only transitions `opacity` and `transform`; parallax moves media with
  `translate3d` and a background with `background-position`.

These are locked by `EffectsMotionP0Tests` and were checked in a real browser (Chromium, with and without
reduced motion, and with JavaScript disabled).

## Section styles (V1, issue #433)

A **section style** is the band a component sits in: background, vertical padding, frame and alignment. The theme
owns a bounded registry of them, like Content Styles and Button Styles.

- **The Base Content Section is permanent and editable, and it is stored only once it is edited.**
  `umbfy-section-default` always resolves (`SectionStyleCatalog.Find` / `For` supply it), so a block that
  references it never loses its band, but nothing is written into a theme that has not customised it — a theme
  that defines no section style compiles to byte-identical CSS, which the schema-1 CSS hash tests hold us to.
  It is edited in the **Base content section** group at the top of the Sections tab: native fields (Colours,
  Gradient from / to / angle, Padding, Frame, Corners, Shadow, Text alignment), not an entry in the collection,
  so it cannot be deleted, renamed or reordered. Edit it and it is stored as the registry's first entry, keeps
  being the style every named style inherits from, and its classes go on every page band that leaves Section
  style on "Theme default" as well as on a block that picks it by name — until then, it adds nothing, exactly
  as before. A band is a top-level block of the page's content: `UmbfyBlockRenderer` sets
  `IActiveSectionStyles.ContentBand` just before each block is mapped, so a block inside a Columns or Section
  area, a header or footer row and an embedded block never take the base a second time.
- **Named styles have stable ids.** `umbfy-s1`, `umbfy-s2`, … allocated by `StyleRegistry` with a monotonic
  `nextId`; a deleted style's number is never reused, so stored content never silently picks up a different look.
  The soft limit is 48 per registry; renaming a style does not change its id.
- **Inheritance is "state only what changes", and it is resolved.** Every field is nullable and `null` means
  *inherit the Base Content Section*. `SectionStyleCatalog.Resolved` fills each empty field from the base before
  anything is compiled, so a style really does inherit the base rather than fall through to the theme root; a
  style then emits the properties it declares *and* the ones it inherited. An explicit choice always wins,
  `none` included — "no padding at all" is a decision, not an absence. A theme that has not edited the base
  inherits nothing and renders exactly as it did before.
- **A style lays out what sits inside the band (V1 issue #433).** Inner spacing sets `--umbfy-stack-gap`, the
  variable the stack already reads, so it overrides the theme's vertical rhythm for this band only and a block's
  own spacing still wins through the same chain; **None** means no space at all, empty means follow the theme.
  The eyebrow can sit above the heading (the default) or below it — the heading components lay their parts out
  in a grid, so position is `order` — and can carry a short decorative rule above or below itself, mirroring
  what the heading's own `umbfy-heading--line-eyebrow-*` classes draw but scoped to the band, so a band can
  decorate an eyebrow without every block being set up for it. The rule paints with `currentColor`, so it
  follows the band's eyebrow colour.
- **A style names the band's own buttons (V1 issue #433).** The chosen button style is compiled again under the
  band, for buttons that carry no named style of their own — the same `:not([class*="umbfy-btn--umbfy-b"])`
  guard the colour schemes already use, so a button the editor styled is never overruled by the band it sits in.
  The list is the Base Button and the six built-in variants; a theme's own named button styles become pickable
  here with the shared style picker (#434), and the model already accepts their ids.
- **A button style owns its label font and its icon (V1 issue #433).** Label font picks one of the theme's two
  families (`--umbfy-font-family-heading` / `--umbfy-font-family-body`); empty keeps whatever the page gives the
  button, which is what a button has always used. Label letter spacing is emitted after the case switch, so an
  explicit value wins over the tracking an uppercase label gets. Icon size is written against
  `.umbfy-btn__icon` rather than the button, because that is where the shipped stylesheet sets
  `--umbfy-icon-size`; icon spacing sets the button's own `gap`. All four inherit the Base Button when empty,
  and a style that sets none of them compiles exactly the CSS it compiled before.
- **A style says what changes on a small screen (V1 issue #433).** Padding and text alignment on mobile compile
  inside `@media (max-width:39.99rem)`, the width the site stylesheet already switches at. Mobile padding also
  sets `--umbfy-section-mobile-factor:1` for that band, because an explicit mobile value is the value the
  editor picked, not a fraction of it; mobile alignment sits behind `:where()` for the same reason the desktop
  one does. Both inherit the Base Content Section when empty, and a style that sets neither compiles no media
  query at all. A button style does the same with padding and width on mobile — **Full** makes the button span
  its container — and a link button takes no mobile padding, the same exception its desktop padding makes.
- **Focus follows the band (V1 issue #433).** `.umbfy-scheme` maps `--umbfy-focus-ring-color` and
  `--umbfy-color-focus-ring` to the scheme's foreground. The ring sits outside the control
  (`outline-offset: 2px`), so the colour it has to be told apart from is the band's, and the scheme's
  foreground is already held to 4.5:1 against it. `ButtonStateContrastTests` measures the resting, hover,
  inverted-hover and focus pairs across twenty backgrounds.
- **The choices are pictures (V1 issue #434).** A `ThemeChoiceSet` may name a picture set in
  `Client/src/shared/visual-choices.ts`; the installer then provisions that drop-down with the shared Visual
  Choice editor (`Umbfy.StarterKit.PropertyEditorUi.VisualChoice`) and its `visual` setting, exactly as a
  block's settings are provisioned. The stored value is unchanged — the same id in the same field, reconciled
  on the next schema run — so this is a rendering choice, not a schema one. A theme field's **Default** tile
  means empty, so none of these sets folds a stored value into it; a test holds both halves in step.
- **A field that names a style is a picker, not a drop-down (V1 issue #434).** `NativeThemeValueKind.StyleId`
  stores a plain id (`Umbraco.Plain.String`) and is drawn by `Umbfy.StarterKit.PropertyEditorUi.StyleIdPicker`,
  whose options come from the scoped design API for the document being edited — a theme node resolves to itself,
  so the tiles are this theme's own styles with a preview of each. Its `registry` setting chooses `buttons`
  (default) or `sections`. A stored id the theme no longer defines is kept and reported: `optionGrid` renders it
  as the current value and the picker says so, so save and reload never lose it. The drop-down this replaced is
  retired, its key kept for the repoint, and the compiler still validates the id — a value it does not know is
  dropped at compile time, not silently rendered.
- **A font field is a picker, and a font of the site's own is native (V1 issue #434).**
  `NativeThemeValueKind.Font` stores the catalogue id (`Umbraco.Plain.String`) and is drawn by
  `Umbfy.StarterKit.PropertyEditorUi.FontPicker`: a searchable list with a chip per category (no download,
  sans, serif, display, mono, your own), every web font drawn in itself from a Google stylesheet that carries
  only the glyphs of the sample. The options come from `GET umbfy/starter-kit/theme-designer/fonts`, so the
  catalogue grows with the package without a schema change, and a stored id this version does not know is kept
  and reported rather than dropped. The text boxes this replaced are repointed on upgrade; the stored ids are
  untouched.
  Choosing **Your own font** stores `custom` and uses the three fields beside it: the family name, the category
  it falls back to, and `fontHeadingFiles` / `fontBodyFiles` — `NativeThemeValueKind.MediaFiles`, a core media
  picker (up to 8). On save, `ThemeNotificationHandler` resolves the selection to the URLs the recipe stores,
  reading the weight and italic from each file name (`brand-sans-bold.woff2` → 700, normal) and dropping a file
  a browser cannot load, so a `.ttf` picked by mistake never becomes an `@font-face` rule that 404s. Because a
  URL cannot name the Media item it came from, these two properties stay outside `Flatten` (like the native
  collections); the projection reads them, and an empty selection clears the files.
- **The Font Library holds every face the site may use (V1 issue #434).** `themeFontLibrary` is a native Block
  List on the Fonts tab, one entry per cut: source (system / Google / your own), family (the Font Picker),
  style, weight, a label, and for a font of the site's own its family name, fallback stack and `.woff2`/`.woff`
  files. An entry's identity is the Block List entry's own key — `StyleRegistry.FontIdFor` turns it into
  `umbfy-f-<key>` — so renaming or reordering the library never changes the face text already pointing at it
  renders in. Value semantics are the Section and Button collections': an absent value keeps the stored
  library, an emptied collection on a migrated theme clears it, and JSON that will not parse keeps what is
  stored rather than throwing a theme's fonts away. `NativeStyleCollections.Fonts` is the migration direction,
  so a theme upgraded from the `design` snapshot arrives in the collection under the ids it already had.
  The library compiles to a variable per entry (`--umbfy-f-<key>: "Brand Sans", serif`) plus an `@font-face`
  rule per file of a custom entry, and a Google entry's weight is added to the stylesheet the theme fetches (or
  copies in, when hosting is `self`), so a 900 cut is really downloaded instead of synthesised by the browser.
  Media is resolved when the theme is saved, inside the collection's JSON, so no render path ever looks a Media
  item up (ADR-0015). Adobe Fonts are **not** offered: a Typekit kit can only be loaded from Adobe's own CDN on
  every render, which ADR-0015 forbids; that needs an owner decision and a superseding ADR before it can ship.
- **Typography sets one role at a time, per screen (V1 issue #434).** `themeTypography` is a native Block List
  on the Fonts tab, one entry per role, and the role *is* the row's identity: a role set twice keeps the first
  row, because two rows for one role could only contradict each other. The roles are the fourteen the site
  stylesheet already reads (`TypographyRoles.All` ↔ `TextStyleCatalog.RoleSuffix`), so a row an editor fills in
  always changes rendered text. A row carries a Font Library entry, line height as a percentage, letter spacing
  in px, letter case, and a size for each of the theme's four breakpoints; every field is optional and an empty
  one inherits whatever the theme's own type settings already produce, so a row overrides only what it fills
  in. `TypographyRoleCss` writes the non-size fields plus the smallest size into the theme's own block and then
  one `@media (min-width:…)` per breakpoint that a row actually sets a size at — a theme that sets one size
  does not carry four empty media queries. Sizes are clamped to 8–240px, line height to 80–250% and tracking to
  -5–20px, so a typo cannot make a page unreadable. Value semantics and the `NativeStyleCollections.Typography`
  migration direction are the Font Library's. There are four size slots rather than uSkinned's five because
  the theme defines four real breakpoints; a fifth would have no media query behind it.
- **Colour sets are the Section and Button registries, with previews (V1 issue #434).** A repeatable content
  colour set is a named Section Style: it already carries a solid or gradient background, heading, text, muted,
  eyebrow, link, link-hover, marker and border colours, and now a **highlight background and highlight text**
  for `<mark>` and `.umbfy-highlight`. A theme that sets neither keeps the browser's own highlight (the `Mark`
  system colours), so no existing site changes. A button colour set is a named Button Style: its Normal and
  Hover colours were already one value each across hover, focus and press, and it now also takes a **gradient
  fill**, resting and on hover. A gradient is a pair or nothing — a single end would leave the button with no
  fill — and the angle is clamped to one turn.
  The scoped design API now returns each style's colours **resolved to real CSS values** (`DesignStylePreview`,
  `DesignButtonPreview`), so the backoffice draws what will render rather than deriving a swatch from a token
  name: the Band Style picker shows a live specimen (eyebrow, heading, secondary heading, body with a link and
  highlighted words, a blockquote and a table) and the button pickers draw gradients and hand-picked hovers as
  they are. Resolution happens where the token map already exists, on the server; nothing new is fetched at
  render time (ADR-0015).
- **A style owns the ink inside its band (V1 issue #433).** Heading, text, muted text, eyebrow, link, link
  hover/focus, list marker and border each take a theme colour token (`color.text.heading`), a colour scheme id
  or a hex colour; anything else is dropped, so a value can never break out of the generated CSS. They compile to
  the role tokens the site stylesheet already reads (`--umbfy-color-text-heading`, `--umbfy-color-text-muted`,
  `--umbfy-eyebrow-color`, `--umbfy-color-text-link`, `--umbfy-color-text-link-hover`,
  `--umbfy-list-marker-color`, `--umbfy-color-border-*`), on a class of their own
  (`umbfy-section-ink--{id}`, written twice so it beats `.umbfy-scheme`'s mapping of the same tokens whatever
  order the stylesheets load in). Link hover and keyboard focus are one value, so the two can never disagree.
- **The ink class comes after the structural class.** `ClassesFor` returns the structural class first and the
  colour classes after it, and the renderer keeps only the first when the block paints its own Background — so a
  block background replaces the band's colours and keeps its structure (ADR-0022), ink included.
- **Nesting needs nothing extra.** The ink sets tokens, not colours on elements: a nested band sets them again
  for its own subtree, a band that sets none inherits the band it sits in, and neither rule reaches into the
  other.
- **Colour comes from colour schemes, not a second colour model.** A style names a scheme and renders with
  `umbfy-scheme umbfy-scheme--{id}` (`SectionStyleCatalog.ClassesFor`), so the text, muted, link, border and
  hover colours — and the contrast guarantees behind them — are the ones that already shipped. Section Styles
  were retired in 0.69 for duplicating that model; this registry adds the band's *structure* on top of it, and
  reuses no retired data type. Pre-0.69 recipes that still carry a `sections` payload parse into it again; since
  those styles only ever held a scheme, and schemes now come from the scheme classes, they emit no CSS.
- **Each property is declared where it must win** (ADR-0022): padding, frame and gradient sit on the style class
  (`.umbfy-section-style--{id}`, one class) so they beat the theme root, and padding is written as
  `--umbfy-section-space`, the variable a block's own `umbfy-pad-*` choice overrides — so the block still wins.
  Alignment is written behind `:where()` so a block's `umbfy-text-*` class wins. Colours are not emitted at all.

### Editing them (the Sections tab)

Section styles are edited on the theme's own **Sections** tab, as a native Umbraco Block List of *Section Style*
elements (`umbfyThemeSectionStyle`) — ADR-0020: native properties persist, the recipe compiles, `design` is the
derived snapshot. Each entry has Name, Colours, Padding, Frame, Corners, Shadow and Text alignment; leaving a
field empty inherits the Base Content Section. A style can also paint a gradient instead of a flat scheme
(Gradient from / Gradient to / Gradient angle): the recipe has carried those three since schema 3, and the
collection gained them in schema `v38` so a stored gradient survives a native save.

- **A style's id is the Block List entry's own key**, `umbfy-s{key:N}`. A key is unique, never reused, and
  unaffected by renaming or reordering, so a page referencing a style keeps its look — and nothing has to write
  an id back into the editor's content. The sequential form (`umbfy-s1`) stays valid for a registry stored
  before the collection existed.
- **The upgrade writes a stored registry into the collection.** `ThemeRecipeProjection` parses the block value
  into the registry on save, and `NativeThemeBackfill` fills the collection once from the registry already in
  `design` (`NativeStyleCollections`). It has to: the node's other native values make an empty collection read as
  a deliberate deletion, so a theme upgraded from before the collection existed would lose every named style on
  its next save, and with it every page referencing one. Each style is written under the key its id maps to
  (`StyleRegistry.SectionKeyFor`), so `umbfy-s1` stays `umbfy-s1`; nothing renumbers a page's stored value. The
  write happens only while the collection is empty, so it is idempotent and never overwrites an editor's work.
- **An empty collection is a value**: remove every entry and the registry goes away. An unset or unreadable
  property keeps the stored registry, like every other native value.
- **Tab order is reconciled on upgrade.** The installer adds a property group after the groups already there, so
  a tab introduced later would otherwise sit at the end of an upgraded site's Theme. The install step writes the
  declared sort order onto the package's own tabs, which puts Sections between Buttons and Effects; a tab a site
  added itself keeps its position.
- **Colours are the built-in schemes for now.** The field is a dropdown of the twelve built-in scheme ids; a
  theme's own custom schemes cannot be picked yet. #434 replaces it with a visual scheme picker that lists the
  theme's schemes.

## Button styles (V1, issue #433)

A **button style** is a reusable button look: kind, colour scheme, corners, padding, label case and label
weight. The theme owns a bounded registry of them, the same shape as the section style registry.

- **The Base Button is permanent and editable.** `umbfy-button-default` is always in the registry and is what
  every named style inherits from; `ButtonStyleCatalog.For` supplies it even for a theme that has never defined
  one, so a stored id never points at nothing. It is edited in the **Base button** group at the top of the
  Buttons tab — native fields, not an entry in the collection, so it cannot be deleted, renamed or reordered.
  A theme that never edits it keeps the model's own solid brand button, so an upgraded site compiles the CSS it
  already had.
- **"Theme default" on a button is the Base Button.** It renders `umbfy-btn--primary umbfy-btn--umbfy-button-default`,
  so the Base Button's rules apply and a theme that never edited it still shows Primary. A stored value with no look,
  and the `{"variant":"primary"}` with no mode that older content and starter sites saved, both count as Theme
  default (`ButtonGroupResolver.IsThemeDefault`, mirrored by the picker's `currentLook`), so the card the editor
  sees selected is the button the page draws. New starter websites seed their main buttons as Theme default. A
  button's own Size and Shape win over its style (`umbfy-btn--sized`, `umbfy-btn--shape-*`); "Default" corners are
  `umbfy-btn--shape-theme`, which follows Button corners.
- **Inheritance is real, one property at a time.** A named style's empty field takes the base's value as the
  entry is read (`ThemeRecipeProjection`), because Kind and Colours are not nullable on the recipe and emptiness
  is only visible while the entry is still the editor's JSON. An explicit choice always wins, `normal` included:
  "no uppercase" is a decision, not an absence.
- **The six built-in styles stay** — Primary, Secondary, Outline, Ghost, Text link and Destructive — and are
  what a theme starts from. Named styles are added on top, up to the soft maximum (`StyleRegistry.SoftMaxStyles`).
- **A style can name its own colours (V1 issue #433).** Fill, label and border, plus the same three for hover,
  keyboard focus and press — one set for all three states, so an editor cannot leave focus looking like the
  resting state while hover changes — and a border width. Each takes a theme colour token, a colour scheme id or
  a hex colour; anything else is dropped, so a value can never break out of the generated CSS. They are written
  last in the style's own block, so they override what its kind and colour scheme derived.
- **Hover and focus are still derived when a style names nothing**: the compiler takes them from the chosen
  colour scheme, so the contrast guarantees that already shipped still hold. The focus and press rule is emitted
  only for a style that names its own colours, so a theme that names none compiles byte-identical CSS — the
  guarantee the schema-1 CSS hash fixtures exist for — and focus stays visible through the site stylesheet's own
  `:focus-visible` ring.
- **Disabled is one rule for every style**, in the site stylesheet rather than the theme's: 55% opacity, the
  not-allowed cursor, no shadow, and no hover change, for `:disabled`, `[aria-disabled="true"]` and
  `.umbfy-btn--disabled`.

### Editing them (the Buttons tab)

Button styles are edited on the theme's own **Buttons** tab, as a native Umbraco Block List of *Button Style*
elements (`umbfyThemeButtonStyle`) — ADR-0020: native properties persist, the recipe compiles, `design` is the
derived snapshot. Each entry has Name, Kind, Colours, Corners, Padding, Label case and Label weight; leaving a
field empty inherits the Base Button, which the **Base button** group above the collection owns.

- **A style's id is the Block List entry's own key**, `umbfy-btn-{key:N}` (`StyleRegistry.ButtonIdFor`). A key is
  unique, never reused, and unaffected by renaming or reordering, so a page referencing a style keeps its look,
  and no id is written back into editor content. The sequential form (`umbfy-btn-1`) stays valid for a registry
  stored before the collection existed, and `umbfy-button-default` is always accepted.
- **The projection reads the collection, and the upgrade writes a stored registry into it.**
  `ThemeRecipeProjection` parses the block value into `recipe.Buttons` on save, exactly as it does for sections;
  the one-time backfill writes the stored registry into the empty collection (`NativeStyleCollections`) under
  keys that preserve each style's id, and carries the stored base into the Base button fields.
- **An empty collection is a value**: remove every entry and the theme's own styles go, leaving the built-ins and
  the permanent Base Button. An unset or unreadable property keeps the stored registry, like every other native
  value.
- **Colours are the built-in schemes for now.** The field is a dropdown of the twelve built-in scheme ids; #434
  replaces it with the visual scheme picker.

### Using them on a block (the Section style setting)

Every block that carries the Block Chrome composition has a **Section style** setting at the top of its Design
tab, above Background. It lists the styles of the page's theme, drawn as the band each one produces, and stores
nothing but the style's id (`SectionStyleValue`): the look stays in the theme, so changing a style there changes
every block using it.

- **`UMBFY - Section Style`** (`a1000001-4444-4000-8000-000000000053`) is a new data type with its own editor UI,
  `Umbfy.StarterKit.PropertyEditorUi.SectionStylePicker`. The 0.69 *Section Style Picker* (`…3e`) is retired and
  stays retired; reusing its key would have it deleted again by the retirement step.
- **The choices come from the design palette.** `design/palette` gained `sectionStyles`
  (`SectionStyleCatalog.For(recipe)`), so the picker offers exactly the styles of the theme that will render the
  page — the same source the button and text pickers use.
- **The renderer resolves the id against the theme in use.** `IActiveSectionStyles` is a scoped service the site
  context fills as soon as the page's theme is resolved (the designed theme, or a Theme Designer preview), and
  `BlockAppearanceMapper` turns a stored id into `SectionStyleCatalog.ClassesFor`. An id the theme does not
  define, an empty value, or an unedited Base Content Section add no class at all: the block renders as the base
  band rather than reference a class no stylesheet defines. Once the base is edited, picking it applies its own
  classes like any other style (`SectionStyleCatalog.DeclaresBase`).
- **A block's own settings still win (ADR-0022).** A Background on the block (level 5) keeps the style's padding,
  frame and alignment but replaces its colour scheme, so one element never carries two `umbfy-scheme--*` classes.
  A Spacing choice wins through the var chain: the block sets `--umbfy-block-pad`, the style sets the
  `--umbfy-section-space` it falls back to.
- **Except the older "Theme colour" Background (ADR-0034).** Starter content saved that older value on most
  bands, so picking a coloured style used to change nothing. A style picked on the block that sets colours of its
  own (a background, a gradient or any text colour: `SectionStyleCatalog.PaintsColours`) now replaces it. A colour
  scheme, gradient, custom colour, image, video or Transparent chosen in the current Background picker still wins,
  and a style that sets only spacing, frame or alignment leaves the older colour in place.
- **The built-in brand bands step aside.** A block whose picked style paints its colours carries
  `umbfy-section-colours`; the CTA Banner's and the Newsletter banner's own brand band, and the buttons inverted on
  it, do not apply to it.
- **A band's Buttons reach the buttons on Theme default.** The style's button style is compiled under the band for
  `.umbfy-btn.umbfy-btn--umbfy-button-default`: buttons left on Theme default, and a component's own action (form
  submit, Search, an embed's Show button), which use the same classes (`StyleRegistry.ThemeDefaultButtonClasses`).
  A style picked on the button itself (Outline, Secondary, Ghost, Text link or a theme style) keeps its look.
  Before ADR-0034 the guard skipped the Base Button class, so a band's button style missed most buttons.
- **A dark band reads like a dark background.** A style whose scheme is one of the dark built-ins, or a hex colour
  that is dark (`SectionSurfaceColours.IsDarkLiteral`), adds `umbfy-on-dark` and the inverse text colour, exactly
  as picking that scheme as a Background does.
