# Changelog

## Unreleased

### Fixed

- **One `h1` per page.** A Hero or Hero Slider that is not the page's first block now renders its heading as `h2` at the
  same size, because the page's `h1` already comes from the opening Hero or from the page title. Before, a Hero Slider
  under a Hero (the Blank starter site's Component library page does this) gave the page two `h1` elements, which search
  engines and screen readers read as two page titles. A Hero that opens the page, and the first slide of a slider that
  does, keep their `h1`; pages of other document types keep the editor's choice. Found by the rc.6 validation crawl.

## 1.0.0-rc.6

Sixth and last V1 release candidate. Same requirements as rc.5: UMBFY.Umbraco.Shared 1.2.0, UMBFY.Umbraco.Hub 1.1.1,
Umbraco 17 or 18. Install it over rc.5 or any earlier version. It adds the Hero Slider, Card Background and the
showcase's every-option pages, makes every Design & Motion option act on the components that have it, and gives a
picked Section style's colours and buttons precedence over the older block colour (ADR-0034). The schema upgrade is
additive (stamp `starter-kit-site-builder-v66`): new element types, data types and one property; nothing deleted.

### Changed

- **Package icon.** The NuGet icon and the icon on the Hub's Packages page are the UMBFY brand icon (a page built
  from blocks, in the UMBFY ring). Hub 1.1.1 still shows the initials on its pages; the icon shows from Hub 1.2.

### Added

- **Hero Slider block.** Up to six heroes in one place, shown one at a time. Five styles: Slide, Fade, Thumbnails,
  Thumbnails at the Side and Preview; a click on a preview picture opens that slide. Every slide is a full Hero
  block with its own style, image, video, background, Section style, buttons and form. Arrows, dots and swipe; optional
  automatic change with a pause button. Videos play only on the slide that shows. New element types and data types are
  added on upgrade (schema stamp `starter-kit-site-builder-v65`, now v66); nothing existing changes. Docs: `docs/packages/StarterKit/HERO-SLIDER.md`.

- **Card Background.** Every block with Design & Motion (except the Hero, whose Background paints its card already) can
  put its content on a card with its own colour scheme, custom colour, gradient, image or video. Background and Section
  style show around the card, and text, links and buttons follow the card. Empty keeps today's look. Adds one property
  and one data type on upgrade (schema stamp `starter-kit-site-builder-v66`). Docs: `docs/packages/StarterKit/COMPONENT-MOTION.md`.

- **Component Showcase: a page for every option.** `UMBFY:StarterKit:Showcase:AllOptions` adds pages under each
  component with every background, panel look, setting and motion choice. Off by default. Docs:
  `docs/packages/StarterKit/COMPONENT-SHOWCASE.md`.

### Fixed

- **Design & Motion did nothing on many components.** Space inside had no effect on 24 components, Space between
  columns on 20 and Hover on 11. Each now reaches what the component has: rows, steps, tabs, a picture beside the copy.
  The editor hides a choice that has nothing to act on (for example Hover on a Text Section). A block that already has
  one of these set changes look.
- **A Background colour, scheme or light gradient did nothing on a Hero with its own photo or video.** It is now the
  layer over the media: a dark one keeps light text, a light one brings dark text.
- **Hero Height** Small, Medium and Large looked the same on Centered with a picture; they now set the picture's height.
- **The Component Showcase could not be removed while Content Guard was installed and something linked to it,** and the
  message blamed the customer's own pages. The dashboard now shows how many links there are, and removing confirms them.
  A policy that blocks the delete is respected and explained.
- **Headings with a colour per level were unreadable** inside a Section Container or Columns on a dark or coloured
  background, and on the CTA Banner's and Newsletter's own brand band.
- **Card Grid › Bento:** the picture fills the tall first tile; half of it was empty.
- **Small text over a bright photo or video:** the default dark layer is 55% (was 45 to 50%), the least that keeps white
  text at 4.5:1 on a pure white picture. Measurements: `docs/packages/StarterKit/OPTION-EFFECT-2027-01-01.md`.
- **Headings were invisible on the light panel of a dark Section Container or Columns block** (Card, Elevated or
  Tinted look): the blocks inside kept the dark section's light heading colour.
- **A CTA Banner with a Card, Elevated or Tinted look lost its text:** heading, text and outline button were white on
  the light panel.
- **The Component Showcase's index and category pages listed the website instead of the showcase's own pages.** A
  showcase that is already installed keeps its pages: remove it and install it again for the new lists.
- **Testimonial stars over a photo or video** take the text colour; the theme's amber could disappear.
- **A Section style's gradient did not show on a Hero.** The band rendered as the gradient's flat first colour in
  every Hero style, because the Hero's default background reset it. It now shows on the band, or on the panel with
  Card / Elevated / Inverted. A block's own Background still wins (ADR-0022).
- **A Hero's own photo or video under a dark Section style was dimmed with black.** It is now tinted with the
  style's gradient or background colour. An overlay colour picked in Background still wins. The gradient tint needs
  the theme's stylesheet to be compiled again; until then the style's background colour is used.
- **The heading of a Card, Elevated or Tinted Hero was invisible on a dark background.** With a dark colour scheme or
  a dark Section style the panel is painted dark, but its heading and eyebrow took a light panel's dark text (1:1).
  They are light now, over the Hero's own photo or video too.
- **A Background gradient hid the Hero's own photo.** It now tints the photo or video, as a Section style's gradient
  does.
- **A Background video did not show on a Hero with a panel look,** and a Hero's own video left an empty strip at the
  panel's start. Both now fill the panel. A tiled Background image also tiles on the panel.
- **Light text on a light Background:** a photo or video with a light colour scheme, and an Inverted Hero with a
  light colour of its own, now have dark text. The eyebrow over a photo or video under a light Section style is light.
- **With a theme that sets its own H1 colour,** the heading of a Hero with its own video kept that colour over the
  video. It is light now, as over a photo.
- **A Transparent Background removed the Hero's own photo** and left a grey layer. The photo stays.
- **A Hero moved when its image loaded:** the image reserved 960 x 640 whatever its size. It now reserves its own.
- **A Section style picked on a block did not change its colours (CTA Banner and most starter blocks).** The
  starter sites saved the older "Theme colour" Background on most bands, and a block's own Background beat the
  style's colours, so the style's spacing applied but its colours never did. A Section style with colours of its
  own (background, gradient or text colours) now replaces that older colour on every component, on pages already
  published; a current Background choice (colour scheme, gradient, custom colour, image, video, Transparent)
  still wins (ADR-0034). The CTA Banner's and the Newsletter banner's built-in brand band steps aside for it.
- **A Section style's button style missed the buttons left on Theme default, and overruled the ones an editor
  styled.** It now reaches exactly the Theme default buttons, plus the components' own action buttons (Contact
  form and Newsletter submit, Search, the Show button of a map, video or embed), which now use the theme's Base
  Button like them. A button set to Outline, Secondary, Ghost, Text link or a theme style keeps its look.
- **A Theme default button on the CTA Banner's brand band (or any Brand band) was brand on brand.** It is now
  inverted like Primary.
- **A Section style with a dark custom colour did not count as a dark band:** Ghost and Text link buttons on it
  had white text on a near-white fill. A dark hex background now gives the band light-surface handling, as the
  built-in dark schemes do.
- **The Background picker's "Theme" tile said "Page background" on the CTA Banner,** whose default is the brand
  colour; it now says so (and notes the Banner style on the Newsletter). The note on a block with the older
  Theme colour says a coloured Section style now replaces it.

## 1.0.0-rc.5

Fifth V1 release candidate. Same requirements as rc.4: UMBFY.Umbraco.Shared 1.2.0, UMBFY.Umbraco.Hub 1.1.1,
Umbraco 17 or 18. Install it over rc.4 or any earlier version. The fixes come from hand-checking the theme,
section style, header, footer and menu designers, and from a CI fresh-install failure. The only schema change is
the help text of Logo for Dark Backgrounds, which the upgrade reconciles in place; no content is rewritten.

### Fixed

- **A first install could lose a section's Description (seen on Card Grid in CI).** The installer moves each
  section's own Description into the Intro Text composition. On a fresh host a background reader could put a
  copy read before that move back into the cache, and a later step saved it: the old field's row no longer
  existed, so the Description was dropped and the starter content's descriptions were skipped. The installer
  now checks, inside the write lock, that a copy it saves has no field the database has since removed; such a
  copy is not saved, and the run repeats with fresh copies (every step is additive). Sites already installed
  are not affected.
- **Design & Motion › Look › Inverted on a block with its own background was still unreadable.** rc.4 treated
  the Inverted panel as a dark surface only when the block had no background or section style of its own. With
  one, the panel was dark but its text kept the background's dark colours: Testimonials quotes and stars at
  1.03:1, Schedule times at 1.94:1, inactive Tabs at 3.3:1. The content sits on the panel, so the panel now
  takes the dark-surface text colours whatever the block's background. A colour scheme keeps its own colours.
- **Grid Layout put six columns on a tablet.** A tablet without its own column count followed the desktop, and
  six columns ran 8px past a 768px screen. It now follows the desktop up to four columns; a tablet value still
  wins.
- **Dark mode put the header logo on a dark bar as it was, and halved the page margins.** The theme's dark
  blocks repeated every token with a more specific selector than the tablet and desktop blocks, so dark mode
  put the phone gutter (24px) back on desktops. This also hit sites *without* dark mode for visitors whose
  device is set to dark: their dark blocks were a copy of the light ones. The dark blocks now carry only what
  dark mode changes, and a theme without dark mode has none (its CSS is about half the size). In dark mode
  the header shows the Logo for Dark Backgrounds (Site Settings › Company), or the logo in white when there
  is none.
- **A Dark or Dark Glass header (Header Design › Background) kept the dark logo.** It now shows the Logo for
  Dark Backgrounds, or the logo in white, as dark mode does; so does Scrolled Appearance Dark. The help text of
  Logo for Dark Backgrounds says so, on existing sites too.
- **Header Design › Logo › Centre could put the logo over a menu entry.** The menu is split around the logo by
  count, so a long second half (with the header buttons) ran under the logo. The split point now moves entry
  by entry until the logo sits in the gap; when no split fits, the header tightens and then collapses, as a
  full header already did.
- **A Brand colour footer hid its primary button in a Custom Footer Layout.** The button was inverted only in
  the footer styles, so in rows it was a brand-coloured button on the brand band. Rows on the footer's
  background now invert it too; a row with its own background keeps its buttons.
- **Theme › Sections previewed buttons in slate instead of the site's colours.** A section without a colour
  scheme sits on the page, so its preview now takes the theme's Page colours (links and buttons), as the
  website does.

## 1.0.0-rc.4

Fourth V1 release candidate. Same requirements as rc.3: UMBFY.Umbraco.Shared 1.2.0, UMBFY.Umbraco.Hub 1.1.1,
Umbraco 17 or 18. Install it over rc.3, rc.2, rc.1 or any 0.x version. The fixes below come from checking every
backoffice option on the website at desktop, tablet and phone widths. The only schema change is the Countdown Units
labels, which the upgrade reconciles in place; no content is rewritten.

### Fixed

- **Countdown › Units offered broken choices.** Its labels held commas ("Days, hours, minutes and seconds"), and the
  Choice editor splits its list on commas, so the field showed seven options: "Days" twice, plus "hours",
  "minutes and seconds" and "hours and minutes". Those three stored values the countdown does not know and rendered
  every unit. The labels are now "Days to seconds", "Days to minutes", "Days and hours" and "Days only"; the data type
  is reconciled on upgrade. A countdown that stored one of the broken values keeps showing every unit until a unit is
  chosen again. A test now checks every Choice list the way the editor reads it.
- **Header › Split put the logo over the menu.** On screens from 1024 px the menu ran from the left edge under the
  centred logo once it had more than three or four entries. The menu now keeps to the space left of the logo; a
  longer one moves behind the menu button, which then sits on the left (button, logo in the middle, header button).
  **Logo: Centre** (the menu split around the logo) is unchanged.
- **Icons and star ratings vanished on a Brand background.** They are painted in the brand colour (or the warning
  colour for stars), so on a Brand, Accent or status band they had no contrast at all: the Icon List icons, the icons
  of an Icon List inside Two or Three Columns, the Map's address icons and pin, and Testimonial stars. On those bands
  they now take the band's text colour; cards inside the band keep their own.
- **Map › on a dark or Brand background its placeholder text was unreadable.** The light map panel stayed light while
  its message and "Open in OpenStreetMap" link turned light. The panel is now transparent on dark bands, with the grid
  lines in the band's colour.
- **Phones › the Pricing Table comparison widened the whole page.** Its hidden "Included" / "Not included" labels for
  screen readers were placed relative to the section, outside the table's scrolling frame, so a 390 px phone could
  scroll the page sideways by 114 px. They now stay inside the frame; only the table scrolls.
- **Phones › Countdown › Inline ran 7 px off the screen.** Its units are meant to wrap whole on a narrow screen and
  now do.
- **Component Showcase › the Parallax demonstrations had no image.** The three bands named the image by its starter
  reference (`$media:hero`), which the import did not resolve inside a Background value, so the stored background
  was unreadable. Background, phone and poster images in style values are now resolved like every other image. Sites
  created before this keep the empty bands: choose an image for them in the Background setting.
- **Component Showcase › CTA Banner showed no image,** so Centred, Split and Full Background looked the same. The
  demonstration now carries the shipped hero picture, as Card Grid does.
- **Design & Motion › Look › Inverted left text unreadable on 62 of 384 components.** The panel was painted dark
  but its content kept the light theme's colours: accordion questions at 1:1, card text white on white cards,
  schedule times, inactive tabs, site map and page listing links, form consent links. The renderer now marks an
  Inverted panel as a dark surface (`umbfy-on-dark`), so the same readable colours and translucent cards apply as
  on the Dark scheme. A block with a background of its own keeps the colours that background gives it.
- **Grid Layout put the desktop column count on phones.** Setting only the desktop columns, gap or alignment of a
  Feature Grid, Card Grid, Statistics, Team and the other grid components gave a 390px screen three to six cramped
  columns, up to 76px wider than the screen. A phone without its own column count now shows one column, as without
  Grid Layout; gap and alignment still follow the larger device, and a phone value still wins.
- **CTA Banner: unreadable text after five choices.**
  - *Look › Card, Elevated or Tinted, and Overlap › Float:* the intro line stayed white on the light panel (1.02:1).
  - *Background › Transparent:* the banner's own orange band went but its white heading, intro and outline button
    stayed (1.05:1 on the page). A transparent background is now marked (`umbfy-bg-transparent`) and the banner's
    default band steps aside with its colours. The Newsletter banner does the same.
  - *Heading Style › Colour › Link* on a dark band: the theme's link colour, 1:1 on a Brand band. On a dark band the
    link colour now follows the band's text colour, as links already did; a colour scheme keeps its own link colour.

## 1.0.0-rc.3

Third V1 release candidate. Requires UMBFY.Umbraco.Hub 1.1.1 (was 1.1.0) and UMBFY.Umbraco.Shared 1.2.0, Umbraco 17
or 18. No schema, content or code change in the Starter Kit itself: install it over 1.0.0-rc.2, rc.1 or any 0.x
version.

### Fixed

- **The UMBFY login screen and logos show when a site runs with `dotnet run`.** The Hub 1.1.0 images were served only
  from a published site; under `dotnet run` the login banner and logos were missing. Hub 1.1.1 fixes it, and the
  Starter Kit now requires that version, so a new install gets it. A site that already has Hub 1.1.1 needs nothing.

## 1.0.0-rc.2

Second V1 release candidate. Same requirements as 1.0.0-rc.1: UMBFY.Umbraco.Shared 1.2.0 and UMBFY.Umbraco.Hub 1.1.0
(or later 1.x), Umbraco 17 or 18. Install it over 1.0.0-rc.1 (published as a pre-release on 2026-12-28) or any 0.x
version.

### Added

- **Reset for theme colours.** A colour you changed can go back to its palette's or design's own: one colour, a block
  (Brand, Text, Page and sections) or all of them on the **Colours** tab, one colour on its own field, and one colour or
  a block while you edit one of your own palettes.

### Fixed

- **Saving a theme no longer loses its dropdown choices.** Corners, shadows, heading scale, content width, button shape
  and every other dropdown were stored in a form the backoffice cannot read, so the next save of the theme dropped them
  and the site fell back to the defaults. This hit new websites (Umbraco 17 and 18), designs picked under **Based on**,
  and the named button and section styles of themes upgraded from before the style libraries. All of them are now stored
  the way the backoffice stores its own picks.
- **Picking another design or palette asks before it replaces your changes.** A dialog lists the values you changed, the
  colours of the palette in use and what the previous design leaves behind, each with what it becomes. Choose Keep,
  Replace or Cancel. Nothing is asked when only the previous design's or palette's own values are replaced, and nothing
  is saved until you save the theme. Custom CSS and JavaScript, logo size and height, card and field corners and your
  named styles are always kept.

### Upgrading

- The first start repairs existing themes once: dropdown values that are still there are rewritten in the right form, and
  the design does not change. A theme without unpublished changes is published again; one with unpublished changes keeps
  them as a draft.
- **Choices already lost are not restored.** An empty field that was lost looks the same as one left empty on purpose, so
  the upgrade leaves both empty. If a theme was saved in the backoffice on an earlier version, open it, check its choices
  (or pick its design again under **Based on**) and publish.

### Changed

- **The UMBFY backoffice branding comes with the Starter Kit.** A site with the Starter Kit shows the UMBFY login
  screen (banner and logo) and the UMBFY logo in the backoffice header, with no setting of its own. Until now this
  needed `UMBFY:Hub:Branding:Enabled = true`, which only the repository's validation host had, so a site installed
  from NuGet kept Umbraco's own login screen. The Starter Kit supplies that value as the lowest-priority
  configuration, so the site's own wins: set `UMBFY:Hub:Branding:Enabled` to `false` (or
  `UMBFY__Hub__Branding__Enabled=false`) to keep Umbraco's login screen, or set Umbraco's own
  `Umbraco:CMS:Content` images to use a client's logo. The Hub alone (or another UMBFY package without the Starter
  Kit) still leaves the backoffice as it is.

## 1.0.0-rc.1

First release candidate of V1. Requires UMBFY.Umbraco.Shared 1.2.0 and UMBFY.Umbraco.Hub 1.1.0 (or later 1.x) and
Umbraco 17 or 18. Upgrading from 0.x is in place: the schema is additive and nothing is deleted.

### Added

- **A picture for every item too.** The entries a block holds (a Logo, Feature, Card, Step, Question, Testimonial,
  Statistic, Pricing plan, Gallery image, Tab, Team member, Session, Case study, Social link, Button, Menu item and
  link, Footer column, the hero's forms, and the Theme designer's button styles, section styles, fonts and type roles)
  show a drawing in the same style in their "Add content" picker. 22 new SVGs, and the hero form reuses the Contact Form
  and Newsletter pictures. A picture or card colour a site chose for one of these lists is kept, and an agency's own
  item type in a package list is left alone. Existing sites get them at the next Starter Kit version.
- **A picture for every block in the "Add section or block" picker.** All 35 page blocks show a drawing of how they
  are laid out (a hero beside its image, three cards, an open question, a raised price plan…) in UMBFY navy and blue,
  so editors find the right block at a glance. The pictures are SVGs of 2 to 5 KB in
  `App_Plugins/UMBFY.StarterKit/block-thumbnails/`, drawn by `tools/block-thumbnails/generate.py`. A picture or card
  colour a site set for a package block is kept; until now the schema step replaced it. Existing sites get the pictures
  with the next version of the package (the Block Grid is reconciled when the version changes).
- Design tokens `color.button.outline.fg` and `color.button.outline.hover`: the text of an outline button.
- **Free plans with limits.** The portal's free plan (billing type Free) works for the Starter Kit: its features are
  ticked in Admin like any plan, and two limits per website can be set on it, counted by the UMBFY portal:
  `starter-kit.websites` (Create a website and Clone) and `starter-kit.pages` (new Page and Article pages, also by
  copying). A limit applies only when the subscription lists it and no licence key is installed; plans without a
  limit send nothing. The Licence tab shows each limit and what is used. Needs Shared 1.2.0 and Hub 1.1.0.
  See LICENSING.md › Free plans and their limits.

- **Every word the Starter Kit writes itself can be translated.** Menus, search, carousels, video controls, the picture
  viewer, "Back to top", "min read", pricing and countdown labels used to be English on every website. They are now
  dictionary items next to the form texts (Translation › Umbfy.Forms), also for the scripts and for screen readers.
  Carousel buttons now read "Previous: Images" instead of "Previous images". A copied `Layout.cshtml` or `Article.cshtml`
  keeps its own words; take the `site.Render.Texts[…]` lines from the packaged view.
- **The cookie banner speaks the page's language.** All its texts, and the "Cookie settings" link, are dictionary items
  (`Umbfy.Forms.Cookie…`). A **Cookie Banner Text** on the website still wins; leave it empty on multilingual websites.

### Changed

- Starter Sites and Getting Started have the same title, width and spacing.
- **Form submissions, Licence and Installation are in the UMBFY section**, under Starter Kit. Starter Sites in Content keeps
  what it is for: Create a website and Clone a website. The user's role decides what is shown: the messages need access to
  Content; the licence and the installation status are for administrators. Someone without the UMBFY section finds the
  messages as a tab in Content.
- Editors no longer see "Export CSV" and "Delete" on the messages; both were refused, as they are for administrators.
- **Google Fonts are copied to the website by default**, so visitors' browsers never contact Google. Themes that say
  "From Google" keep doing so; themes without a choice switch over. If a font cannot be copied, the page links Google as before.
- **YouTube and Vimeo wait for consent on websites that show the cookie banner.** A hero video starts after "Marketing"
  consent or when the visitor presses play, a Video block starts on play, and the provider's cover image is not loaded.
  Give these videos a poster. Websites without the banner are unchanged.
- **Withdrawing cookie consent deletes the refused tools' cookies** on the website's domain, not only the tools.
- **A Page Title that only repeats the page name gets the site name.** "Services" becomes "Services | Your site", as if the
  field were empty; on the home page the title is the site name. Any other title is used exactly as written. Content Studio
  fills an empty title with the page name, and the Component Showcase does the same.

### Removed

- **Component Playground**, the tab in Content. Blocks are chosen in the page editor. The API behind it stays, because the
  automatic checks render every block and style with it.

### Fixed

- **"Run upgrade", Create website, Clone and the showcase finish even if the browser goes away.** They ran on the
  request, so closing the tab, navigating away or a client timeout stopped the schema upgrade halfway
  (`SK-07 … OperationCanceledException`, the site left upgrade-pending). They now stop only when the application shuts
  down, and a run stopped that way is logged as a warning that resumes on the next start, not as a failure.
- **Every choice made on the Theme reaches the website.** A choice picked in the backoffice (Button corners, Dark
  mode, Corners and every other list) is stored as a list of one, which the theme did not read: the old value stayed.
  Square button corners now give square buttons, and so on for each list on the Theme.
- **The Base Content Section styles every section.** Its colours, padding, frame, corners, shadow, alignment, eyebrow
  (colour, position, line), buttons and mobile values applied only to a block that picked it by name. Every top-level
  section left on "Theme default" takes it now; blocks inside a Columns or Section block do not take it a second time.
- **"Theme default" buttons are the theme's Base Button.** They rendered as Primary, so colours, corners and size set
  on the Base Button never showed. A button saved as Primary without a mode (older content) also counts as Theme
  default, as the picker always showed it. New starter websites seed their main buttons as Theme default; buttons
  an editor set to Primary stay Primary.
- A button's own Size and Shape win over its style, and "Default" corners follow the theme (Button corners) instead of
  being rounded. The Size chips in the button style picker are gone: the button's Size field is the one that applies.
- A solid button style with a fill and no border colour is edged in its fill, not in the primary colour.
- **Heading line height** (Theme, Advanced) changes every heading level. Each level kept its own line height.
- **An enquiry is never lost without a word.** When a contact form message can be neither stored nor sent by email, the
  visitor is asked to use email. They saw "Thanks" before.
- **Editors of one website see all its enquiries and signups**, however many other websites and pages receive them. Above
  2,000 pages the older ones could be missing.
- Enquiries that arrive at the same moment no longer repeat or go missing between two pages of the list or in the export.
- **A new website next to Content Guard is complete.** Content Guard refuses to publish something that links to an
  unpublished page, and the settings, header and footer were published before the pages they link to: the website
  started without them. The pages now come first.
- **Creating or copying a website works behind a proxy with small header limits** (nginx). Umbraco repeated one message
  per page in a response header of 12 KB and more.
- **Text is readable on every section colour (WCAG AA).** On a dark, brand or image section the cards, frames and form
  fields of ten blocks stayed white under white text: Card Grid, Statistics, Team, Process, Schedule, Countdown, Icon
  List, Safe Embed, Contact Form and Newsletter. Cards are translucent there now, and form fields keep dark text. Small
  text is no longer faded on a coloured section, and ghost and text buttons take the section's colours.
- **Themes with a light primary colour** (orange, teal, rose): small accent text, links and outline buttons use a darker
  shade of it where the colour itself cannot be read, and a section on the primary colour takes the theme's own text
  colour for it, dark or light. Themes that were readable keep their colours.
- A feature or card with a colour scheme of its own shows it in the Bordered and Minimal styles too.
- A heading set to "Follow section" is centred under a theme that centres its section headings.
- The Brand style of the page banner uses the theme's primary colour; it was always blue.
- **Fresh-site provisioning could fail after creating a document type.** Concurrent background readers could repopulate
  Umbraco’s content-type caches before the schema write committed. The installer now invalidates the composition and
  document-type caches after a successful write and performs a bounded, identity-checked reload if necessary.

- **"database is locked" when a website is created on SQLite (RELEASE-GATES §26, root cause).**
  - Cause: after each save, Umbraco updates the item's automatic relations in a transaction of its own that reads, then deletes, and takes no lock. Umbraco opens SQLite transactions as deferred, and SQLite cannot make a transaction that has read into a writer once another connection has committed since (`SQLITE_BUSY_SNAPSHOT`, reported as "database is locked"). Umbraco's distributed background-job runner commits to `umbracoDistributedJob` every five seconds on every site, so any save could fail, and a website with the Component Showcase (forty-odd saves) often did. It failed Starter Kit QA's first step in CI.
  - Fix: on SQLite the Starter Kit wraps that Umbraco handler so its transaction starts as the writer (a write that matches no row, as Content Studio's job store does). A writer waits for the lock instead of failing. Same handler, same notifications, same phase; on other databases nothing changes. A startup warning names the handler if a future Umbraco renames it, and a test pins it on Umbraco 17 and 18.
  - Starter Kit QA no longer retries the showcase install on "database is locked"; a lock there is now a regression.
- **The first start could hang on SQLite (RELEASE-GATES §26).** Creating the schema folders, the block and page types
  and the form texts, and removing retired types, read before they wrote and took no lock. Any other write at that moment stopped the
  installation, and the site kept answering 503. They now take Umbraco's write lock first, like the data types.
- **Creating a website could hang for minutes on SQLite (RELEASE-GATES §26).**
  - Cause: the starter site import and the Component Showcase saved everything in one transaction. After it commits, Umbraco updates the relations of every saved item in a second transaction that reads first and writes later, without a lock. For a whole site that took seconds. On SQLite (WAL), any other commit landing in that time makes the write fail with `SQLITE_BUSY_SNAPSHOT` on every retry, and Umbraco retries it for minutes. Umbraco's own server heartbeat or a package's background job was enough.
  - Fix: each save and publish now commits on its own, so each relations update covers one item and takes milliseconds.
  - Import: a failed import deletes the home page, Website Settings and media folder it created, where the outer transaction used to roll back. If that clean-up fails, the error names what to delete.
  - Showcase: the ownership record is written as each item lands, so installing again finishes an interrupted install instead of duplicating it.
  - Showcase removal commits each delete on its own for the same reason. It hung the same way in CI. A removal that stops part-way is finished by removing again.
  - Schema: the Starter Kit's data type saves take Umbraco's content-type write lock before they read. Umbraco's data type save takes no lock, and it hung the same way when the schema was installed during website creation.
  - Verified on a Production-mode SQLite host (Umbraco 18): 6 of 6 website creations succeeded in 40–45 s. Before the fix, about 5 of 6 hung.

### Security

- Newsletter credentials are left out of Umbraco's Content Delivery API.
- The enquiry and newsletter signup lists follow the user's content start nodes.
- Assigning a website theme needs Update and Publish on that website's settings; its gallery needs access to its
  Designs folder.

## 0.106.2

### Changed

- **Heading-style section colour picker.** Section backgrounds and gradient stops now reuse Heading colour's compact editable swatch, HEX field, Clear action and small colour swatches, with eleven dynamically generated shade choices.

### Fixed

- **Dynamic section colours publish successfully.** The section-colour data type keeps its key and single
  string-array storage but uses a dedicated editor schema that accepts valid colour references and HEX shades,
  rather than the fixed dropdown membership validator. Existing section selections are preserved on upgrade;
  other dropdowns continue to validate against their own configured option lists.

## 0.106.1

### Added

- **Section background colours and shades.** Base and named sections now reuse the visual colour swatches for
  a theme scheme or editable HEX colour, with eleven tints and shades, automatic foreground colours, and a
  live preview. Theme-linked shades follow changes to the theme; literal custom bases remain fixed. Gradient
  endpoints use the same picker. Existing section scheme selections and data type keys remain unchanged.

## 0.106.0

### Added

- **Languages in one website (opt-in, ADR-0023).**
  - What it does: with `UMBFY:StarterKit:Multilingual:Enabled: true`, Home, Page and Article and the SEO and Navigation compositions vary by culture. Each language has its own name, page content, search fields and menu title; pictures, dates, switches and layouts are shared.
  - Existing content: it becomes the default language and renders the same. Measured on 52 pages, identical apart from live countdowns.
  - Off by default, and one-way: turning the option off later changes nothing, because going back would merge every translation.
  - Imports: the starter sites, the Component Showcase and website copies write in the default language. See `docs/packages/StarterKit/MULTILINGUAL.md`.
- **`hreflang` alternates.** A page published in two or more languages lists each version as `<link rel="alternate" hreflang>`.
- `tests/qa/suites/21-variant-gallery.spec.mjs` (opt-in, `UMBFY_QA_VARIANT_GALLERY=1`): one picture of every
  component design on the showcase plus an `index.html` contact sheet, for the human visual pass.

### Fixed

- Two Columns, Three Columns and Section blocks now write `data-umbfy-variant` and a real
  `umbfy-component--variant-*` class (`two-equal`, `thirty-seventy`, …, `three-equal`, `default`) like every other
  component. Before, they always said `variant-default`, so the designs could not be told apart in the page (#265).
- The Columns designs are labelled 33/67 and 67/33, as stored and rendered, instead of 30/70 and 70/30. Ids
  unchanged.
- The Agency & Studio home page no longer asks "Have a project in mind?" twice in a row. Its call-to-action band
  ("Let's make your next launch count", "Book an intro call") now leads into the footer's question instead of
  repeating it. Only new websites change; an existing site keeps its content. A kit test now fails for any kit
  page whose CTA band repeats the footer's heading.

- **An upgrade reaches returning visitors at once (#268).** The kit's own front-end files (`umbfy-site.css`,
  `umbfy-icons.css`, `umbfy-enhance.js` and every script it loads, the header menu, Back to top, consent and
  motion) are served from fixed paths with no `Cache-Control`. A browser could keep its old copy and pair an
  upgraded page with the previous stylesheet or script. Every tag the package writes now carries the package
  version (`umbfy-site.css?v=0.105.0`), and `umbfy-enhance.js` gives the scripts it imports the same query, so a
  page never reaches one script by two URLs. Sites that link these files from their own views keep working; add
  `StarterKitAssets.Url("umbfy-site.css")` to version them as well.

- **The NuGet package no longer ships source maps** (73 files, 1.8 MB with the TypeScript source). The
  backoffice scripts are unchanged.

- **`/sitemap.xml` on a website whose pages vary by culture** listed only the home page. It now lists each language's pages with their own URLs.

## 0.105.0

### Added

- **The SaaS starter site has search.** New SaaS sites get a hidden **Search** page with the Search Results
  block (kept out of search engines), a search button in the top bar and the website's Search Results Page
  setting, so visitors can search from the first day. Before, no starter site used the search that shipped in
  0.31. Existing sites are not changed: add a Header Search item and a page with Search Results to get it.
- **Footer credit.** Every footer (all five styles and the Footer Builder's copyright row) shows "Designed &
  developed by UMBFY" after the copyright, linking to https://www.umbfy.com. The link is `nofollow`, as search
  engines ask for a credit repeated on every page of many websites. **Settings › Website › Show UMBFY Credit**
  turns it off. It is on by default, including on existing websites after the upgrade (site builder schema
  `v61`). The Umbraco version is deliberately not shown.

- **Rich Text has a toolbar.** `UMBFY - Rich Text` shipped with no toolbar, so editors got no buttons. It now has
  Source code, undo/redo, Heading 2–4, bold/italic/underline/strike, sub/superscript, alignment, lists, quote,
  divider, link/unlink/anchor, media, table, special characters and clear formatting, plus element path and word
  count. Raw HTML from Source view is still sanitised when the page renders (no scripts, iframes or event
  handlers). Font family, size and colours are left out so text follows the theme. Existing sites get it on
  upgrade (component schema `v40`) only while their toolbar is still empty; a toolbar a site configured is kept.
- **Pages load only the scripts they use.** A page now writes three scripts (header menu, Back to top and
  `umbfy-enhance.js`); the loader imports tabs, countdown, forms, hero video, carousels, statistics, lightbox, maps
  and embeds, code copy and block video backgrounds only on a page that has them. Before, every page loaded all
  twelve, which broke the release performance budget of ten. A site's own `<script>` tag for one of them keeps
  working. `UmbfyScripts()` is unchanged for layouts that call it.
- **Page Listing is demonstrated.** The blank starter site's Page Listing lists Home's pages, and the Component
  Showcase's lists the showcase's own sections, so both show every listing style. A reference to a starter-site
  page the showcase does not create now points at the showcase index.

- **Fonts tab simplified, like Colours.** A new **Font set** picker at the top offers twelve ready heading + body
  pairings, each drawn in its own fonts. Picking one fills Heading font and Body font, which can still be changed
  one by one. The Fonts tab now shows only Font set, Heading font, Body font, Font hosting, base text size, line
  height and **Your fonts**, which is the one place to add a font of your own. The pickers' duplicate "Your own
  font" source is gone, except for a theme that still uses it. The earlier own-font fields and the text
  fine-tuning moved to Advanced (Own font (earlier versions), Text details), with their values kept. Schema stamp
  `starter-kit-component-schema-v40`. 42 visual property editors.

- **Intro, Content and Outro groups on every section's Content tab.** A headed section's Content tab is now three
  groups: **Intro** (Show intro, Heading, the text under it), **Content** (what the block is about) and **Outro**
  (Show outro and the closing block). The intro's text (`description`) moved into a new shared composition,
  **UMBFY Block Intro Text** (`umbfyBlockIntroText`, fixed key `…000053`), next to the existing Heading and Intro
  compositions; Text Section and FAQ keep their own `introduction`, which also sits in Intro. Block values are
  stored by alias, so every block keeps its text; a site that had pointed a section's description at its own data
  type keeps it there. Hero and CTA Banner get the same groups (no intro switch). Schema stamp
  `starter-kit-component-schema-v38`. Verified on a copy of a populated v37 database: the upgrade reports
  success, every section's fields are in the three groups, and pages render the existing intro text unchanged.
- **Property Rules: the intro rule no longer hides the heading of untouched blocks.** "Show intro" is on unless
  turned off, so a block nobody has opened since it arrived stores no value, which Property Rules reads as not
  ticked: the old "is ticked → show" rule hid Heading and Description while the switch showed on. The intro rule
  now fires on an explicit off only ("equals false → hide, otherwise show"); the outro rule is unchanged. The
  export also covers Text Section's and FAQ's `introduction`. **After upgrading, fetch the rules again and import
  them with Overwrite** — the moved `description` has a new property key. Checked in the backoffice on Feature
  Grid: as opened, off, back on, and with the outro on.
- **Articles follow the theme and the page's Page Layout.** The article text used the theme's bare narrow
  container, which a "narrow" theme sets to 36rem (576px), too tight for long-form reading. The text column is now
  the theme's narrow width plus 8rem, kept between 44rem and 52rem (narrow theme 44rem, standard 48rem, wide
  52rem). The cover image breaks out wider than the text, up to the page's content width. The article's own
  **Page Layout** now applies: Narrow (reading width), Wide, Full width / Landing (image edge to edge, square
  corners). `--umbfy-article-width` and `--umbfy-article-media-width` override both. Measured at 1920px on a
  narrow theme: text 576 → 704px, image 896px; Narrow 576/704, Wide 832/1088, Full 896/full width; phones unchanged.

- **Header and card polish.** A sticky header with no shadow setting gets a soft shadow once the page scrolls (an
  explicit Header › Shadow setting still wins; floating and transparent headers are unchanged). Linked cards underline
  their title on hover and keyboard focus, so it is clear the whole card opens.

- **Default typography polish.** Headings with no tracking set now use their level's optical tracking from the type
  scale (h1/h2 slightly tight, h6 slightly open) instead of browser-normal. Running text (paragraphs, list items,
  quotes, captions) uses `text-wrap: pretty`, so no single-word last lines. The site uses antialiased font smoothing
  and kerning. A heading row or theme tracking still wins.

- **Real photos in the starter sites.** Heroes (agency, consultant, physiotherapy), article and case-study covers,
  and the workspace image are now real photos instead of flat illustrations: ten CC0 photos (public domain, no
  attribution, no identifiable people), WebP at 1200px, about 500KB in all, recorded with their sources in
  `StarterSites/Media/PHOTOS.md`. They install as Umbraco Image media and the component showcase picks them up from
  the kits. Logos, avatars and the SaaS product screen stay themed SVG. Existing sites are untouched: only sites
  created from a kit after the upgrade get the photos. Evidence:
  `evidence/2026-12-22-starter-photos-{agency,physio-and-cases}.png`.

- **Heading styles library (new Headings tab).** The Base heading (scale, weight, case, line height, letter
  spacing of every heading) and a card per text role: Display XL and L, Heading 1–6, Body large, Body, Body
  small, Caption, Eyebrow and label, Button label. Each card draws the role in its own font, colour, weight and
  size. Opening one shows a live preview with its size on phone, tablet, desktop and wide screens; every setting
  is optional and an empty one follows the base. "Reset to base" removes the role's own settings. Roles gain
  **Weight** and **Colour**; a colour applies to headings on the page, and a band with colours of its own
  (a colour scheme, a dark or image background, or a Section style that sets text colours) keeps its own
  heading colour so text stays readable. Heading tags now also read their level's case and letter spacing.
  A heading block's own weight still wins over the theme. The base fields and `themeTypography` moved from
  Fonts to **Advanced › Heading style values** (component schema v36).

- **Colour scales in the palette sidebar.** Under every colour, ten steps from lightest (50) to darkest (900),
  so an editor sees the colour's range and picks a step with one click. Hover colours and an empty Secondary or
  Accent show the Primary's steps; an empty Heading or Text colour shows the Dark colour's. Each step names its
  contrast on the page, and "Aa" marks the steps that are readable as text (4.5:1). Built-in palettes show their
  scales read-only.
- **Block background: Image or Video.** A block's colours now come from its Section style, so its Background
  offers only Theme, **Image** and the new **Video**: an MP4/WebM file, muted and looping behind the content,
  with an optional poster image and the same overlay as an image. The poster shows without JavaScript, until
  the film plays, and for visitors who ask for reduced motion; a pause/play button meets WCAG 2.2.2
  (`umbfy-bg-video.js`, added to `UmbfyScripts()`). Only video files render (.mp4, .webm, .m4v, .ogv).
  The older Colour, Gradient, None and Custom backgrounds still render, and still show in the editor on a block
  that uses one, marked "Older setting", with a pointer to Section style.
- **Button styles library.** The Buttons tab works the same way: the Base button and each named style as
  cards (at rest and on hover), plus **New button style**. The sidebar previews the button at rest, on
  hover/focus/press, with an icon (live, try it), on a dark band and on a phone, with its hover effect. Settings
  are grouped: Kind and colour scheme; Colours; Hover, focus and press; Shape and size; Label; Icon; On mobile;
  and, on the Base button only, Every button on the site. The 21 fields and the collection moved to
  **Advanced › Button style values** (component schema v35).
- **Section styles library.** The Sections tab shows the Base section and every named section style as cards
  drawn in their own colours, plus **New section style**. Opening one edits it in a sidebar: a live preview
  (eyebrow, heading, description, body text, link with hover, highlight, list markers, muted text, button) on
  top, and its settings below in groups (Background; Text; Links and highlights; Buttons; Border, corners and
  shadow; Spacing and alignment; On mobile), each on the editor it already had. Save, Duplicate and Delete
  style. The 24 base fields and the Section styles collection moved to **Advanced › Section style values**:
  moved, not removed, and they still do all the rendering (component schema v34).
- **Palettes open in a sidebar.** On the theme's Colours tab, opening a palette shows it in a sidebar: a
  preview, its colours grouped as Brand, Text, and Page and sections, and its contrast. A ready palette can be
  used or copied to the theme's own palettes. One of the theme's own can be renamed, have any colour changed,
  be saved, used or deleted. **New palette** starts from the theme's current colours. The card in use is
  marked "In use" (component schema v33).
- **Colours tab holds only the palettes.** The nine colour fields moved to **Advanced › Colour values**. They
  are kept, not removed, so every theme keeps its colours and an expert can still type a value. The palette
  field is relabelled "Palettes" on upgraded sites.
- **New image backgrounds start readable.** A new image starts at the weakest overlay (60% or more) that keeps
  its overlay scheme's text readable, instead of a fixed 60%.

- **Gradient shapes.** Linear, Radial and Angular (conic) for section styles, the Base Content Section and
  the block Background setting (component schema v31). Empty stays linear.
- **Image repeat and natural size.** An image background can keep its natural size and repeat once, tiled,
  across or down.
- **Readable text on images.** The Background editor checks the text against the worst-case photo through the
  overlay (AA 4.5:1). One click raises the overlay to the weakest strength that passes.

- **Fonts tab in groups.** Font families, Body text, Headings, Heading styles and Text details, in that order.
  Upgraded sites have their fields moved into the groups with their values (component schema v30).
- **Font provider step.** The font picker starts with Google Fonts, System fonts, Font library or Your own font,
  then lists that provider's fonts (Google with category filters). The body font previews running text.
- **Property Rules for own fonts.** The rules export now includes two Theme rules: a font's name, category and
  files fields show only while "Your own font" is picked.

- **Your palettes.** The Colours tab saves the theme's current colours as a named palette, next to the ready
  ones. Pick it again later, or delete it. Each saved palette shows its text and button contrast. Every colour
  field, including those in Button and Section styles, offers the saved palettes' colours as a swatch row. The
  palette field moves to a text-stored data type ("UMBFY - Colour Palettes"); upgraded sites are re-pointed.

- **Back to top.** Every page gets a round "Back to top" button in the theme's brand colours. It appears after
  60% of a screen of scrolling, respects reduced motion, moves keyboard focus to the main content, and is hidden
  in print. The footer's last row keeps clear of it.
- **Font hosting is a picker**: "From Google" or "On your site" tiles, like every other theme choice.

- **Every colour picker follows the theme as you edit it.** A colour field's swatches now show the theme's
  own colours and lighter and darker variations of its brand colours. The swatches and every colour scheme card
  follow the open draft, inside Button and Section styles too. Picking a ready palette or changing a colour shows
  everywhere at once, before saving. New read-only endpoint `POST design/palette/draft`.

- **Starter sites read as designed pages** (new sites only). Every themed kit keeps four composition rules,
  now tested: at most three plain sections in a row, no two neighbouring sections on the same band, every page
  ends with a next step, and no page asks for the same thing twice. SaaS Home's launch agenda now follows its
  countdown; SaaS Blog ends with the free trial instead of a second email ask; Local Business Prices and
  Consultant Services and Case studies end with a booking or consultation call to action.

- **Card Grid › Bento** layout: a large lead card, a wide card and smaller tiles in a pattern of six that
  fills whole rows and repeats, with no card sizing by the editor. Grids that stop mid-pattern close their last
  row; a card's own Width or Height still wins; phones get one even column. Variants 185 to 186.

- **Ready palettes** on the theme's Colours tab: twelve colour combinations (Ocean, Corporate, Midnight,
  Lavender, Forest, Mint, Sunset, Terracotta, Rose, Coral, Gold, Monochrome), drawn as cards with a heading and
  button sample. A pick fills every colour field on the draft, like **Based on**, so save, publish and discard
  work as usual, and nothing else in the theme changes. Every palette passes every readability check, warnings
  included. New property editor `Umbfy.StarterKit.PropertyEditorUi.ColourPalette`.

- **Gradient angle dial.** The angle of a button style's, a section style's and the Sections tab's base
  gradient is turned on a dial that draws the direction, with eight detents and **Follow the theme** to clear
  it, in place of a number box. A new property editor, `Umbfy.StarterKit.PropertyEditorUi.AngleDial`, over the
  same `Umbraco.Integer` value, so a stored angle keeps its meaning; an upgrade moves the three existing fields
  onto it. The angle still applies only when both gradient ends are set.

- **Page title banner look** (Site Settings › Website): Plain, Muted band, Brand band, Dark band or Centred with
  a rule, chosen from a picker that draws each one. The band a page gets when it does not open with a Hero was a
  bare line of text, so an otherwise themed site met an unstyled title on every ordinary page. The breadcrumb trail
  keeps its own place above the band in every placement. Plain is the default, so an upgraded site looks as it
  did, and each page can still hide the band on its Layout tab.

- Breadcrumbs: two more looks beside Simple, Pills and Underline — **Buttons**, each step in the theme's own
  button shape with the current page filled, and **Floating card**, the trail on a raised panel. Over a banner
  the card keeps its own surface and a blur behind it, which is what makes a trail readable on a photograph;
  the buttons' outline follows the band's text colour, so it stays visible on a dark image as well as a light one.
- Fonts: a face in the theme's Font Library is now pickable by name for the heading and body fonts, in both
  the Theme Designer and the native Fonts tab, instead of its name, fallback category and files being typed
  again beside every role. The Theme Designer's Fonts panel now lists the library itself and says where it is
  edited. A role naming an entry that no longer exists still falls back to the catalogue.
- Theme Designer: a button style now carries its own hover, focus and pressed colours and a movement
  (lift, grow, sheen or press) in the style card itself, with a live normal/hover preview. One set of colours
  serves all three states, so a button cannot answer the mouse and ignore the keyboard, and the movement sits
  inside `prefers-reduced-motion: no-preference`, so a person whose system asks for less motion keeps the
  colour change alone.

### Fixed

- **Header search and language menu are readable in a dark header row.** The pop-overs painted the page's light
  surface but took the dark row's near-white text, so typed text and the search icon were white on white
  (1.05:1). They now use the page's own colours (18.9:1 in the SaaS kit's top bar). The search box style had
  the same fault in a dark row.

- **Split heroes no longer end in a band of empty space, and their text centres against the image.** The hero media
  spanned six grid rows; with three text items the three empty rows still added their gaps, about 96px under the
  content (agency hero 725 → 629px tall at 1440px), and a photo taller than the text pushed the text to the top. Split
  left / right and app-mock heroes now use a flexible row above and below the text. Spacing between heading,
  description and buttons is unchanged. On phones the default hero padding is `space-12` instead of `space-20`, so
  the heading and first button fit on the first screen; an explicit Spacing setting still wins.
  Evidence: `evidence/2026-12-23-frontend-hero.png`.

- **Desktop headers no longer break menu labels or the header button.** With a long menu in a narrow container,
  labels wrapped mid-label ("Case / studies") and the button went onto two lines. Labels and buttons now stay on one
  line. When the row is too full, the menu gap narrows (`umbfy-header--tight`); if it still does not fit, the menu moves
  behind the menu button, as on a tablet (`umbfy-header--collapsed`), and the drawer works the same at any width.
  Without JavaScript, whole items wrap to a second row. Evidence: `evidence/2026-12-22-frontend-header-collapse.png`.

- **Starter-site logos no longer cut off long site names.** The generated logo was a fixed 260px canvas, so a
  name like "Northbridge Design Collective" showed as "Northbridge Desi". The canvas now grows with the name
  (`SvgTemplates.LogoWidth`). Logos of existing sites are unchanged; re-create the logo media to pick this up.
  Evidence: `evidence/2026-12-22-frontend-logo-and-type.png`.

- **Frontend layout: rows line up and component lists lose a stray indent.** The site's base list rules outranked
  every component's own list class, so ten component lists (social links, logo cloud, countdown, pricing plans,
  statistics, testimonials, process, schedule…) carried a 20px text indent, and every list item but the first got a
  top margin, which pushed header, top-bar, footer, social and legal links out of line by 2–6px. The base rules now
  sit at element specificity and the item rhythm applies only to text lists. Also: the countdown stays on one row
  above phone width (it wrapped 3 + 1 in narrow sections), a phone shows two logos per row instead of one, the
  footer brand lines up with the top of its link columns, and desktop footers lose the 56px empty band under the
  copyright (kept below 64rem, where the back-to-top button would cover the legal links). Evidence:
  `evidence/2026-12-22-frontend-footer-{before,after}.png`.
- **Showcase removal reads every child (merge blocker).** Removing the showcase checked only the first 500
  children of each page (and the first 200 relations of each image) for customer content, so a customer page
  past that limit could be deleted with its parent, and an image used by the customer's own pages could be
  deleted. Every paged read now goes to the end (`ShowcaseInstaller.AllPages`).
- **Instagram connections are stored one row per connection (merge blocker).** Every save rewrote one shared
  list, so saves of different connections on two servers at once lost one of them. Each connection now has its
  own key/value row; the old list is still read and is moved to rows on the next write, and a delete leaves an
  empty row so the old list cannot bring the connection back.
- **Variant acceptance needs this component's own block.** The QA pass accepted any block on the page in the
  variant, so a variant id shared with another component (30 are) could report a missing design as exercised.
  A variant now passes only on an element with this component's kind class, read from its preview render.
- A role picked in the theme's Typography collection in the backoffice was ignored: inside a block Umbraco
  stores a dropdown's pick as JSON text (`"[\"h2\"]"`), which the recipe read literally and dropped. Such
  picks (role, weight, case) are now read as the pick.
- A solid button style with its own fill and no hover colour turned to its colour scheme's hover colour on
  hover. It now darkens its own fill (`color-mix(in srgb,<fill> 86%,#000)`); a hover colour of its own still
  wins, and styles without their own fill compile as before.

- **Saved button and section styles showed their old look in the pickers** until the backoffice was
  reloaded: the theme's palette was cached for the whole session. It is now shared for five seconds, so pickers
  on one screen still make one request and a theme saved a moment ago shows in the next editor opened.
- **Section style tiles** draw each style's own heading, text, eyebrow and link colours, so styles that differ
  only in text colour no longer look the same. The **button style picker** lists the theme's own styles beside
  Theme default and keeps the built-in looks in a "Built-in looks" group (open when the theme has none of its
  own, or when one is in use). A style left unnamed is listed as "Unnamed button style" / "Unnamed section style"
  instead of its internal id.
- **Legacy fields left on the Content tab** on upgraded sites (Hero's "Heading Level", "Video URL" and the
  other fields earlier schemas created) move to the Advanced tab under their "(legacy)" name. Nothing is
  deleted; the renderer still falls back to their values.
- **The theme's empty "Design" tab** left behind when the recipe snapshot moved to Advanced is removed.

- **Site Map with a chosen Start Page listed nothing.** It left out every page marked "Hide From Search
  Engines", so picking a section kept out of search, such as the Component Showcase, emptied the block and it
  hid itself on the live page. A chosen Start Page now lists its section; a page's own "Hide From Site Map
  Page" still leaves it out, the whole-site default is unchanged, and `/sitemap.xml` never lists such pages.
- Blocks whose heading is stored as plain text, which is how the starter sites write them, were labelled
  "Untitled" in the page builder (326 on a showcase site). The label now shows the text either way.
- The theme's Button Styles, Section Styles, Fonts and Type Roles blocks were labelled with the AngularJS
  `{{alias}}` form, which Umbraco 18 prints as written, so an editor adding a button style saw
  "Add {{buttonName}}". They use UFM's `{=alias}` now, and existing sites are updated on upgrade.

- Help text written after a release never reached a site that already had the field: the installer set a
  property's description only when it created it, so every sentence of help added in a later version appeared
  on fresh installs alone, and an upgraded site met the same fields with nothing under them. The installer now
  brings an existing property's help up to the package's on upgrade. A field the package ships no help for is
  left alone, and legacy fields are untouched.

### Changed

- **Block settings: overrides moved to Advanced (schema v37).** Section style, Background and Design & Motion
  are all a block's Design tab shows now. Heading override, Intro text override and Body text override, which
  the Headings and Sections libraries cover, sit on Advanced after Anchor and CSS class, each saying it is
  usually left empty. Nothing is removed and set values are kept; Background's help now says its colours come
  from the Section style.

- Browser evidence for this work, taken on a running Umbraco 18 host and kept in
  `docs/packages/StarterKit/evidence`. Two corrections came out of it: the breadcrumb picker's help line
  still listed only the three original looks, and the page banner help claimed a trail placed in the banner
  would sit on the band and take its colour. The trail renders above the band in every placement, so that
  claim was wrong and the CSS written for it could never match; both are gone.
- Forms, lists and the rest: the last twelve fields with no help at all now have it — the contact form's Ask
  for Phone Number / Company / Subject (and that "Phone Number Is Required" turns the first on by itself),
  the search results' Anchor Id, an article's Author, the video's Description, the mega menu's Featured Text,
  the footer's Call to Action Text and Buttons and Show Social Links, the image's Rounded Corners and the
  spacer's Show Divider Line. A test now fails if a field is declared without help, so the gap cannot regrow.
- A field's name and help come from one place. The declarations said "Variant" while the label map the
  installer applies afterwards said "Style", so what an editor read depended on which ran last; the
  declarations now read the label map.
- Header and footer: the thirteen fields that shipped with no help at all now have it — the header row's
  Anchor Id, the header and footer button groups, the header's Show Phone / Show Email, the four footer
  contact toggles, the footer text's Title and Text, the footer image, and Show Copyright.
- Block settings: the tab and position of each settings field are now declared in one place — the same maps
  the installer's reconciler applies — instead of being written out a second time on each element, where the
  two had drifted (Alignment and Gap were declared on Design, the reconciler moved them to Layout). The
  backoffice is unchanged, because the reconciler runs on every install; what changes is that the two can no
  longer disagree, and a test holds them together. The Hero, which declared its own tabs by hand, now does the
  same.
- Grid blocks: Columns, Gap, Alignment and Grid Layout now say how they relate — Grid Layout sets each device
  and wins over the other three, which was true at render but written down nowhere. Variant, Alignment,
  Typography and Gap carry help text for the first time.
- Theme Designer: a gradient's angle is now a dial carrying the gradient itself, instead of a slider and a
  number. It can be dragged, clicked at any of the eight compass angles, or moved with the arrow keys, and it
  is a slider to assistive technology.

### Fixed

- **A showcase install that failed late said nothing about what it had left behind.** Pages are published
  through the content service, which commits as it goes, so a failure at the end of the install — the site
  database locked while the scope closed, on SQLite — leaves the pages it had already written. The failure
  now reports how many are standing and what to do with them: run the install again, which is idempotent, or
  remove the showcase. A locked site database is also reported in plain words instead of as a raw SQLite
  error, with what causes it and what to do.

- **An upgrade could reset part of a theme's design.** The backfill that fills the native design tabs from the
  stored design ran once and recorded a fixed stamp, so a later release that added a design property never
  filled that one in. The theme already held native values, so the projection read the new property's
  emptiness as a deliberate clear and wrote the package default over what the stored design said — the part of
  the design that property owns was lost on the theme's next save. The stamp now carries the set of design
  properties it covered, so adding one makes the backfill run again; filling is additive and only ever writes
  an empty property, so re-running it changes nothing else.
- **Removing the Component Showcase took a demonstration page the editor had moved out of it.** Removal works
  from the pages it recorded, by key, wherever they now sit. A page moved into the customer's own part of the
  tree is theirs: only the showcase index page and what still sits under it is removed now, and anything moved
  out is kept and reported, as a page with the customer's own pages underneath it already was.

- **A Site Map with a Start Page showed nothing.** The block listed only the pages *below* the chosen page, so
  an editor who picked a page without sub-pages — most pages — got an empty block with nothing to say why. A
  page chosen as the Start Page is now listed itself, with the pages below it; leaving the picker empty still
  lists the whole website from the home page, which stays unlisted. The editor help says so, on a new install
  and on an upgrade.

- **The Component Showcase's Card Grid demonstrated its image styles with cards that had no image.** Four of the
  six card styles — Image Top, Image Side, Horizontal and Featured — are about the picture, but the only cards
  fixture the starter sites ship carries text alone, so those styles showed an empty frame. The showcase now
  puts the packaged, theme-coloured cover SVGs on card items that have none (a card that already has an image
  keeps it), so the page demonstrates what the styles do. Generator version `showcase-v2`: an existing showcase
  page is never overwritten, so a site that installed the old one is reported as outdated — delete its **Card
  Grid** page and install again to pick the new one up.

### Changed

- **Hiding a block moved out of Advanced, next to Visibility.** *Hide This Block* (and *Hide This Row* /
  *Hide This Item* in the header and footer builders) sat under **Advanced**, beside the CSS class, although it
  is one of the settings editors reach for most. All eight places that install it now put it on the
  **Responsive** tab, after the per-device Visibility it extends, and **Advanced** holds only what its name
  promises: the anchor id and an extra CSS class. Stored values are untouched — only the tab changes, and an
  upgraded site is reconciled to it. Schema stamp `starter-kit-component-schema-v22`.

### Fixed

- **A floating header no longer draws a faint full-width line across the page when it scrolls.** The outer
  element of a Floating header (and of a custom header layout whose row floats) spans the viewport while only
  the inner panel is painted, but the scrolled appearance still put a `box-shadow` on it, which showed as a
  thin translucent band edge to edge over the content. The shadow now belongs to the headers that are
  full-width bars, and to the floating panel itself. CSS only; no schema change.

### Added

- **Each page can turn off its title banner and its breadcrumbs.** The band carrying the page title (shown when
  the page does not open with a Hero) and the breadcrumb trail above it were all-or-nothing: the only way to
  drop the breadcrumbs was the "Landing page" layout, which also forced full width, and the banner could not be
  dropped at all. The page's **Layout** tab now holds **Show Page Title Banner** and **Show Breadcrumbs**, both
  on unless turned off, so a page saved before they existed renders exactly as it did. The website's own
  breadcrumb switch still wins: off for the site is off everywhere. Turning the banner off on a page with no
  Hero keeps the page's `h1`, out of sight, rather than leaving the page without one.
  Schema stamp `starter-kit-site-builder-v61`.

- **Every card, feature, statistic, quote and plan can now be hidden per device.** A grid could already be
  hidden on phones or tablets, but not one item inside it: Card, Feature, Statistic, Testimonial and Plan
  Settings had no Visibility field, so an editor had to delete an item to drop it on small screens. All five
  now carry the same **Responsive → Visibility** field as every block, and the renderer already honoured it —
  per-item settings run through the same appearance mapping, so the item keeps its place in the grid and its
  content and simply is not shown. Added on upgrade as well as on install; nothing else changed.
  Schema stamp `starter-kit-component-schema-v22`.

- **The intro and outro switches can now hide the fields they govern (#435).** Umbraco has no conditional
  visibility for content properties, so "Show intro" and "Show outro" governed the page while their heading,
  text and buttons stayed on screen either way. `GET /umbraco/management/api/v1/umbfy/starter-kit/property-rules`
  writes the rules for [UMBFY Property Rules](https://www.nuget.org/packages/UMBFY.Umbraco.PropertyRules) — free,
  MIT and standalone — built from the element types the site actually has, for an administrator to import under
  Settings. Two rules per headed element, both show-on-match and hide-otherwise, nothing made required and
  nothing cleared. This package still does not reference Property Rules, does not install it and behaves exactly
  as before without it. See [PROPERTY-RULES.md](../../../docs/packages/StarterKit/PROPERTY-RULES.md).

### Changed

- **The heading editor shows one field and keeps the rest behind one panel.** Heading text is all an editor
  sees; the HTML tag, size, alignment, eyebrow and decorative line are grouped under "Heading options", whose
  closed summary says what is set (`H2 · Medium · Follow section · Eyebrow “OUR SERVICES” above`). Nothing was
  removed and no stored value changed — a block built before this opens the same. The live preview is gone: the
  canvas behind the sidebar already shows the heading, at the site's own type.

### Security

- **The form-submission export and delete now require an administrator (#268).** Listing enquiries stays with
  the Content section, but taking a CSV copy of every enquiry, or deleting one for good, is personal data and
  irreversible. `StarterKitThemesController` and `StarterKitPropertyEditorsController` also state their own
  policy instead of inheriting "any backoffice user", so every endpoint this package adds names the access it
  needs — held by `Sk268ApiSurfaceTests`.

### Fixed

- **Installing the Component Showcase again now repairs pages that are published but unreachable (#268).** An
  install cut short part-way (a locked database at scope exit) leaves the pages published while the published
  content cache never hears of them: the site answers 404, Umbraco reports no URL for them, and the status
  endpoint still reads "installed, nothing missing". Pressing Install again took the quick path and answered
  success. It now re-registers the pages' URL segments first, reading them by key from the database rather
  than walking the branch, and says plainly when that cannot be done until the next restart.
- **The Component Showcase demonstrated the Image Gallery with an empty page (#268).** The harvested fixture
  had captions and no pictures, and the renderer hides a gallery with no items, so the page showed labels and
  nothing else. The showcase now ships its own gallery fixture with five packaged pictures and the lightbox
  on, and the acceptance pass fails a component whose page carries no block of it at all instead of recording
  it as skipped.
- **Bottom dock labels no longer overlap on a phone (#270).** Five entries at 390px ran into one another,
  because each dock button kept its min-content width. `.umbfy-dock__link` now carries `min-width: 0` and
  `max-width: 100%`, so a long entry name is cut with an ellipsis inside its own column. Give an entry a
  **Short Label** to choose what it reads instead.
- **QA pipeline:** `showcaseUrls` threw on a host whose pages answer with a relative URL, which is every host
  without a domain. It now parses the URL against a base and keeps the path, as the suites expect.

### Changed

- **Column layouts now match what a block can store (#265).** The Columns component advertised a one-column and
  a four-column design that no block could save. It now offers the five widths the Two Columns block really
  accepts — 50/50, 30/70, 70/30, 25/75 and 75/25 — plus three equal columns, which is the Three Columns block.
- **Button Group says where it is used.** It is the shared button editor other components use for their own
  button fields, not a block added to a page, and its catalogue description now says so.

### Added

- **Multisite isolation proven on upgrade (#266).** The real-content upgrade run now snapshots every website
  on the installation and compares them afterwards: a website that does not hold the edited page must keep its
  documents and serve the same bytes from the same address. A run that cannot show isolation, because the seed
  left fewer than two websites, reports that rather than passing quietly.
- **Three artifact-integrity checks (#266).** The packed artifact is opened and refused if it carries a
  `content/` or `contentFiles/` entry, a build file with a `<Target>` that would run inside a consumer's build,
  or a loose `.cshtml` — the three ways a NuGet package could reach a file in a customer's own project.
- **Browser acceptance for maps and embeds (#271, #272).** QA suite `17-maps-and-embeds` proves on a rendered
  page that nothing reaches a map or embed provider before the visitor asks, that every frame is titled, lazy,
  referrer-safe and sandboxed, that HTML Embed's `srcdoc` frame withholds `allow-same-origin`, and that no
  editor content becomes inline script, an event handler or a `javascript:` link.
- **Component acceptance report (#265).** `docs/packages/StarterKit/COMPONENT-ACCEPTANCE.md` gives every
  registered component and variant an explicit result, generated from the registry so it cannot drift. The
  Component Showcase demonstrates four more column layouts than before.

## 0.104.0

**Instagram connections and snapshots now live in the site database, so a farm shares them.** Connections,
encrypted tokens and feed snapshots were files under `umbraco/Data/UMBFY.StarterKit/instagram/`, which each server
keeps its own copy of: in a load-balanced farm the front-end servers never saw what the scheduling server wrote,
and a rebuilt container lost the lot. They are now kept in the site's own database through Umbraco's key/value
table — no second database, no new schema — and are backed up and restored with the site. Render paths still read
from memory, refreshed on write and otherwise every 30 seconds, which is how another node's snapshot becomes
visible. Tokens are still encrypted with Data Protection, so a multi-server install must share its key ring; a
payload a node cannot decrypt is reported as such instead of failing silently. A site upgrading from the file
layout is imported once in the background, idempotently, and its files are left in place, so
`UMBFY:StarterKit:Instagram:Storage: FileSystem` reverts a single server exactly.

**A band's buttons are picked from the theme's own styles, with a preview of each.** V1 issue #434. The field
offered the Base Button and the six built-in variants as words, because a drop-down's values have to be a fixed
list and a theme defines its own button styles. It is now a shared Style Id Picker: a plain id stored as text,
with the options and their previews coming from the scoped design API for the theme being edited, so a theme's
own named styles are pickable and each tile shows what the style actually looks like. A stored id the theme no
longer defines is kept and reported rather than dropped, so nothing is lost by saving. The same picker serves a
band-style field with `registry: sections`. An install provisioned with the old drop-down is repointed on its
next schema run; its stored ids are untouched.

**The Theme Designer's own choices are now pictures, not word lists.** V1 issue #434. Eleven of its drop-downs —
button base, corners, padding and width on mobile; section padding, inner spacing, corners, shadow, border, and
the eyebrow's position and rule — are drawn by the same shared Visual Choice editor a block's settings already
use, with the same tiles, the same keyboard behaviour and the same **Default** tile meaning "follow the theme".
Nothing about what is stored changes: the values are the same stable ids in the same fields, and an existing
install picks the editor up on its next schema run. The sets whose values are words with nothing to draw — a
colour scheme, a style id, a font — keep the plain drop-down.

**The keyboard focus ring now follows the band it is in, and button states are measured.** V1 issue #433. The
theme's focus ring is its link colour, which all but disappears on a brand or dark band — a WCAG 2.1 SC 1.4.11
failure anywhere a coloured band carried a focusable control. A band's colour scheme now maps the ring to its
own foreground, which is held to 4.5:1 against that band, so the ring can be seen wherever the band is used.
The resting, hover, inverted-hover and focus pairs are measured across twenty backgrounds spanning what a
palette can produce, rather than assumed from the scheme's resting guarantee.

**Section and button styles now say what they change on a small screen.** V1 issue #433. A style decided one
look for every screen, so an editor who wanted less padding or a full-width button on mobile had to write CSS.
A section style and the Base Content Section take padding and text alignment on mobile; a button style and the
Base Button take padding and width. They compile into the same query the site stylesheet already switches at.
An explicit mobile padding is the value the editor picked rather than a fraction of it, so it also neutralises
the theme's own mobile reduction for that band. A style that sets nothing for mobile compiles no media query at
all.

**A button style now owns its label font and its icon.** V1 issue #433. A style could set the label's case and
weight but not which of the theme's two fonts it used, its tracking, or the size of and space around an icon
beside the label — so a display-font call to action meant hand-written CSS. All four are now fields on the
style and on the Base Button, inherited the same way the rest of the style is. An explicit tracking wins over
the one an uppercase label gets, and the icon size is written against the icon element itself, which is where
the shipped stylesheet sets it. A style that sets none of them compiles exactly what it compiled before.

**A band can name the button style its own buttons use.** V1 issue #433. The chosen style is compiled again
under the band for buttons that carry no named style of their own, using the same guard the colour schemes
already use, so a button the editor styled is never overruled by the band it sits in. The dropdown offers the
Base Button and the six built-in variants; the model already accepts a theme's own named button style ids, which
become pickable with the shared style picker.

**A section style now lays out what sits inside the band.** V1 issue #433. The style decided how the band looked
but not how its contents were spaced or ordered: there was no way to set the rhythm between a heading, its text
and its buttons, to move the eyebrow below the heading, or to give the eyebrow a decorative rule, all of which
the issue requires. All three are now fields on the style and on the Base Content Section. Inner spacing sets
the variable the stack already reads, so it overrides the theme's vertical rhythm for that band only and a
block's own spacing still wins; **None** means no space at all while empty means follow the theme. The eyebrow
rule mirrors what the heading's own classes draw and paints with the current colour, so it follows the band's
eyebrow colour.

**A button style now owns its colours and its states.** V1 issue #433. A style could pick a kind and a colour
scheme, and every colour was derived from them: there was no way to name a button's fill, label or border
colour, or its border width, and the only state the compiler emitted was hover. A style — and the Base Button —
now names all three colours, the same three for hover, keyboard focus and press (one set, so those three states
cannot disagree), and a border width. Each takes a theme colour token, a colour scheme id or a hex colour;
anything else is dropped, so a value can never break out of the generated CSS. The focus and press rule is
emitted only for a style that names its own colours, so a theme that names none compiles byte-identical CSS and
focus stays visible through the stylesheet's own focus ring. Disabled buttons finally have a state of their own,
as one rule for every style: dimmed, not-allowed, and no hover change.

**A section style now owns the colours inside its band.** V1 issue #433. A style could paint the band and shape
it, but every colour inside it came from the colour scheme: there was no way to set the heading, body, muted
text, eyebrow, link, link hover, list marker or border colour of a band, which the issue requires. Each is now a
field on the style and on the Base Content Section, taking a theme colour token, a colour scheme id or a hex
colour — anything else is dropped, so a value can never break out of the generated CSS. Link hover and keyboard
focus are one value, so the two can never disagree. They compile to the role tokens the site stylesheet already
reads, on a class of their own, so a block that paints its own Background still replaces the band's colours and
keeps its structure, and a nested band's colours stop at its own subtree.

**The Base Content Section and the Base Button are real, editable styles.** V1 issue #433. Both were virtual: the
Theme Designer told the editor that leaving a field empty inherits the base, and there was nothing to inherit
from — an empty field simply emitted nothing and the section or button fell through to the theme's own defaults,
which are not the base. Picking the Base Content Section on a block added no classes at all. Each base is now
edited in a **Base** group at the top of its tab, as native fields rather than an entry in the collection, so it
cannot be deleted, renamed or reordered, and every named style resolves against it one property at a time. An
explicit choice still wins, **None** included: no padding at all is a decision, not an absence. A theme that has
never edited a base keeps exactly the registry it had and compiles the CSS it already compiled, so upgraded sites
render unchanged; the Base Button's picker label is now "Base Button", as the documentation has always called it.

**An upgraded theme keeps its named styles.** V1 issue #432. A theme stored before the native Section and Button
Style collections existed kept its styles in `design`, and the upgrade added the collections empty. Because the
node's other native values make an empty field read as a deliberate choice, the next save of that theme read the
empty collection as "the editor deleted every style" and the registry was lost, taking every page that referenced
one of its styles with it. The upgrade now writes the stored registries into the collections, under keys derived
from each style's existing id, so a page referencing `umbfy-s1` still resolves and an empty collection afterwards
genuinely means a deletion. The Section Style collection also gained the gradient fields (`from`, `to`, `angle`)
the recipe has carried since schema 3: without them a gradient band came back from a native save as a flat one.

**The clean-host gate no longer fails a slow install.** V1 issue #266. The backoffice readiness check shared its
budget with the runtime probe, but Umbraco reports `RuntimeLevel.Run` long before the Starter Kit's first-start
schema install finishes, and that install answers 503 until it does. On a cold machine running both channels it
outlasted the 240s budget, and a correct install was reported as `INVALID` with a bare 503. The install now has its
own `-InstallTimeoutSeconds` (default 900), the run reports how long it waited, and a real timeout says so with the
elapsed time instead of looking like a failed login.

**The Help guide now describes the theme an editor actually sees.** V1 issue #267. The native theme tabs landed in
#448/#450/#451, but the Getting Started Help guide and the checklist's *Choose the look* step still sent people to
"the Theme Designer" and said nothing about the tabs, the read-only `Stored design`, the named section and button
styles or the spacing step. The `look` topic now names the tabs and `Based on`; two topics were added — reusable
section and button styles, and spacing across the website, including that **None** means no space at all while an
empty value means follow the theme's own default. Tests tie the text to the schema, so renaming or adding a theme
tab fails until the guide is updated with it.

**The Umbraco host bump is finished off.** V1 issue #268. Raising the hosts to 17.9.0 / 18.4.0 left the second pin
file, the validation scripts and the architecture pins behind, and made `Umbraco.Cms` 18.4.0 ask for EF Core 10.0.14
(10.0.11 for Relational, via OpenIddict) while the central pins stayed at 10.0.10 — restore failed with NU1109 across
the whole solution. The five EF Core pins now follow the host, `build/ChannelVersions.props`, the four clean-host and
live-validation scripts and the architecture docs name the same versions, and a test fails if the two pin files ever
disagree again.

**A clean-host run now tests the package you just packed.** V1 issue #266. NuGet prefers a package it has already
extracted into the global packages folder over one in a local feed, so re-packing the same version number and
re-running the clean-host validation silently tested the previous binaries — a PASS that proved nothing about the
change in hand. `Run-StarterKitCleanHost.ps1` now drops exactly the ids and versions it feeds from that folder,
and nothing else, so Umbraco and every other package stay cached and restores stay fast. See
`docs/packages/StarterKit/CLEAN-VALIDATION.md`.

**The theme engine's compilation guarantees are tested.** V1 issue #433. Three properties now have tests behind
them: the same recipe compiles to the same stylesheet byte for byte, whatever order the native values arrive in
and whatever culture the server runs under (`tr-TR`, `de-DE`, `ar-SA`); a preview and a published page are the
same stylesheet, and a theme's display name never reaches the CSS; and a recipe stored by any shipped schema
version — from stored JSON as that version wrote it, not an object built with today's model — parses, backfills
the native properties, reads back identical, compiles the same and backfills idempotently.

**Parallax depth has one source of truth.** V1 issue #433. `umbfy-motion.js` read the three depth numbers from
its own copy while the stylesheet declared them in `--umbfy-parallax-strength`, where nothing read them. The
runtime now reads that variable once per element as it collects the targets — never inside the scroll tick — so
the stylesheet is the one place the numbers live and a theme can override them. The P0 motion criteria are now
locked by tests: every hover effect answers keyboard focus as well as the pointer, every hover family is
neutralised under reduced motion, parallax stops for reduced motion and without the runtime, nothing is hidden
without JavaScript, and the motion layer only animates opacity and transform.

**One editable spacing scale, and none means none.** V1 issue #433. The theme sets the size of one spacing step
— *Spacing step (px)* on the Spaces tab, 2 to 8, default 4 — and the whole `--umbfy-space-*` scale is built from
it, so every role moves together; layout density and overall tightness still scale the large and small steps on
top of it. A theme that leaves the step unset compiles to exactly the canonical scale it always did. Section
padding, container gutters, card padding, grid gap and vertical rhythm each gained an explicit **none**, which
compiles to `0` and is distinct from leaving the setting empty: empty inherits, so the role emits no token at all
and the stylesheet's default stands. Clearing the step returns it to inheriting the canonical 4 and an unreadable
value changes nothing, as for every other native value.

**Button styles are edited on the theme's Buttons tab.** V1 issue #433, ADR-0020. A native Block List of Button
Style elements: Name, Kind, Colours, Corners, Padding, Label case and Label weight, with an empty field
inheriting the Base Button. A style's id is the Block List entry's own key (`umbfy-btn-{key:N}`), so renaming or
reordering a style never changes what a page already using it renders. The projection reads the collection on
save; nothing backfills it, and an empty collection leaves the six built-in styles and the permanent Base
Button, which `ButtonStyleCatalog.For` now supplies even for a theme that has never defined one. This restores
editing of the registry, which had no surface of its own once `design` became read-only in #432.

**A block picks its section style.** V1 issue #433, ADR-0022. Every block with the shared chrome has a Section
style setting at the top of its Design tab, listing the styles of the page's own theme drawn as the band each
produces. A block stores only the style's id, so the look stays in one place: change the style on the theme and
every block using it follows. The renderer resolves the id against the theme actually rendering the page, and an
id that theme does not define renders as the base band rather than a class no stylesheet has. The block's own
settings still win — a Background replaces the style's colours, a Spacing choice its padding — and a dark band
switches text to the inverse colour just as a dark background does. The picker is a new data type and editor UI;
the retired 0.69 Section Style Picker stays retired. See `docs/packages/StarterKit/THEME-DESIGNER.md`.

**Section styles are edited on the theme's Sections tab.** V1 issue #433, ADR-0020. A native Block List of
Section Style elements: Name, Colours, Padding, Frame, Corners, Shadow and Text alignment, with an empty field
inheriting the Base Content Section. A style's id is the Block List entry's own key, so renaming or reordering a
style never changes what a page already using it renders, and no id is ever written back into editor content.
The projection reads the collection on save; nothing backfills it, and an empty collection clears the registry.
Colours are the twelve built-in schemes for now — a theme's own custom schemes follow with the visual pickers.

**One owner per theme value.** V1 issue #432, [ADR-0020](../../../docs/architecture/adr/0020-starterkit-native-theme-persistence.md).
The theme's native properties are now the only editable copy of its design. `design` keeps the recipe the tabs
compile to, but is bound to a read-only snapshot editor and is written by the save handler alone; an upgraded site
is re-pointed off the Theme Designer editor without touching the stored JSON, which a package rollback still
reads. "Based on" became a preset picker: choosing a design fills in the theme's own tabs (the server projects
each preset through the same mapping the save path uses) instead of writing a recipe behind the properties' back,
and starter-site creation seeds native properties rather than the snapshot. Clearing a native property now clears
the value instead of falling back to the previous recipe — so custom CSS and JavaScript can be removed — while a
theme whose properties have never been written still keeps everything it had.

**Section styles.** V1 issue #433. The theme now carries a bounded registry of section styles — the band a
component sits in: background, vertical padding, frame and alignment. The Base Content Section
(`umbfy-section-default`) is permanent and is what every named style inherits from; named styles get stable
sequential ids (`umbfy-s1`, …) that are never reused. A style states only what it changes, colour comes from the
existing colour schemes rather than a second colour model, and each property is declared at the precedence it
needs (ADR-0022): padding beats the theme but not a block's own padding choice, alignment loses to a block's
alignment class. The designer panel, the block setting and the renderer follow. See
`docs/packages/StarterKit/THEME-DESIGNER.md`.

**Tag-based typography.** V1 issue #433. Every HTML tag — `h1`–`h6`, `p`, `small`, `strong`/`em`, lists,
links, `blockquote`, tables, captions and `code`/`pre` — takes its size, weight, line height and rhythm from the
theme's type roles, in components and in rich text alike. Rich text no longer carries hard-coded sizes, so one
global typography change moves everything together. A tag stays a tag: the visual size is a `umbfy-type-*` class,
with tablet and phone variants, and never changes the element. Five new Fonts-tab settings (bold text weight,
list indent, list item spacing, table header weight, link underline), each a semantic token whose CSS fallback is
the value that shipped before, so an existing site looks unchanged until the theme says otherwise. See
`docs/packages/StarterKit/THEME-DESIGNER.md`.

**The theme's design is edited in native Umbraco tabs.** V1 issue #432, ADR-0020.

- **Theme document type gains 60 native properties** across General, Colours, Fonts, Spaces, Buttons, Effects and
  Advanced. They are the authoritative persisted values; the recipe stays the compiled contract.
- **`design` becomes a derived snapshot**, renamed "Stored design (read-only)" and moved to the Advanced tab. It
  is written only by the save-time projection, so every existing reader, import/export, blueprints and rollback
  keep working.
- **Dropdowns are provisioned from a stable-keyed choice-set catalogue**; colour uses the stock eye-dropper
  picker, and text/number/toggle data types are reused. No new custom property editor.
- **Administrator panel locks are enforced against the projected recipe**, so they keep working now that editors
  change native properties rather than JSON.
- **One-time additive backfill on upgrade** fills empty native properties from the recipe already stored, never
  overwrites an editor's value, and republishes a theme that had no pending changes. Stamped, so it runs once.
- Site-builder schema version `starter-kit-site-builder-v32` (was v30), so the schema step re-runs on upgrade.
- Docs: `docs/packages/StarterKit/NATIVE-THEME-PERSISTENCE.md`.

**First-boot starter site: a new installation creates its website on its first start, from configuration.** For
automated provisioning (a new client repository, a staging slot); no backoffice click. See
`docs/packages/StarterKit/STARTER-SITES.md` (Creating a site › First boot).

- **`UMBFY:StarterKit:FirstBoot`** (`Kit`, optional `Theme`, `SiteName`, `Hostname`): after the schema upgrade and
  behind the same start-up gate, the kit is imported once as the super user on the scheduling or single server.
- **Once per database** (`UMBFY.StarterKit.FirstBootSite` key-value entry), and never when a Home (Website) already
  exists, so the setting is safe to leave in place and creates nothing on an existing installation.
- **Licence rules shared with the dashboard** (`StarterSiteEntitlements`): a kit or look the plan does not include is
  not created; failures are logged and retried on the next start.
- No schema change.

## 0.103.0

**Getting Started: a setup checklist for every website and a Help guide, in a Content dashboard you can reopen any
time.** V1 issue #267. No schema change; nothing is stored. See `docs/packages/StarterKit/GETTING-STARTED.md`.

- **Content › Getting Started** (the tab after Starter Sites, never opened automatically): for each website, whether it has
  its company name and logo, a theme, a main menu with items, a Website Header and Footer, blocks on Home, a domain
  (optional) and a published Home without pending changes. Each step says what is missing and opens the editor where
  it is done; the next step is highlighted. With no website yet, it points to Starter Sites.
- **Read from content**, not tracked: a step is done however it was done (starter site, clone, by hand), so partial
  progress and existing sites need nothing. **Check again** re-reads.
- **Permissions:** Content section access; administrators see every website, other users only those inside their
  content start nodes. Creating websites stays an administrator action.
- **Help:** seven short topics (pages and blocks, the look, menus/header/footer, forms, SEO, several websites and
  domains, upgrades), inside the package, keyboard-accessible disclosures.
- **API:** `GET umbfy/starter-kit/getting-started` (read-only).
- **Versions in sync:** the backoffice bundle (`package.json`, `umbraco-package.json`) and both READMEs said 0.100 /
  0.68 / 0.69; all now say 0.103.0 (V1 issue #269).

## 0.102.0

**Sitemaps and structured data: an XML sitemap and a Site Map block for visitors, each with its own per-page
switch, and one linked schema.org graph on every page.** See `docs/packages/StarterKit/SEO.md`.

- **One set of rules for both sitemaps** (`IUmbfySitemap`): published pages with the SEO fields or a template, not
  "Hide From Search Engines", not the Page Not Found page, not member-only (Public Access, with their branch), not a
  page type the licence leaves out. A hidden page's sub-pages are still listed.
- **SEO tab:** **Hide From XML Sitemap** and **Hide From Site Map Page**, each affecting only its own sitemap.
- **`/sitemap.xml`** now leaves out the 404 page, member-only pages and non-page nodes, honours the new switch, and is
  cached per site (dropped on every server when content, domains, document types or public access change).
- **New block `umbfySiteMap`** (Features group, a Basic in every plan): the site's pages as nested links in a
  labelled `nav`; Start Page (default the whole site), Levels (1–4 or all), Show Page Descriptions, Buttons; styles
  Nested List / Sections in Columns / Inline Links. Importer types `siteMap` / `sitemap`; the Blank kit has a
  **Site map** page.
- **Structured data graph** in the head of every page: Organization/LocalBusiness, WebSite (with a `SearchAction`
  when **Site Settings › Website › Search Results Page** is set), the WebPage, its BreadcrumbList and, on articles,
  the Article, linked by `@id`. Replaces the home page's Organization script and the separate Breadcrumb and Article
  scripts (a pre-0.102 copy of `Article.cshtml` that calls `article.StructuredData` should drop that line).
- **SEO tab:** **Page Type for Search Engines** (About, Contact, Collection, Item, Profile, Search results,
  Checkout; FAQPage stays with the FAQ block) and **Extra Structured Data** (validated JSON-LD for an Event, Product,
  Course…, refused on save when invalid, re-serialised and `<`-escaped on render).
- **Site Settings › Website › Structured Data** (on by default) turns the graph off for sites that use another SEO
  package.

## 0.101.0

**HTML Embed: paste a provider's widget code (weather, reviews, booking, chat), scripts included, and it runs in an
isolated frame that cannot touch the site.** Google Maps embed code keeps going through Safe Embed.

- **New block `umbfyHtmlEmbed`** (Media group, licensed feature `umbfy.component.html-embed`): heading, description,
  buttons, **HTML and Scripts**, Frame Title; styles Centred / Page Width / Text Beside; Size **Fit content** (default:
  the frame takes the widget's height) or Safe Embed's shapes and fixed heights; Loading click-to-load (default) or
  automatic. Shared heading, chrome, Grid/Design & Motion settings like every block.
- **Isolation (ADR-0017):** the code runs in a `srcdoc` frame sandboxed with `allow-scripts allow-forms allow-popups
  allow-popups-to-escape-sandbox` and **without** `allow-same-origin`: an opaque origin of its own, so it cannot read
  the site's cookies, storage, pages or backoffice, navigate the page or download files. The editor's code reaches the
  page only HTML-encoded inside the attribute.
- **Who may add it:** a save that adds or changes HTML Embed code is refused unless the user is in
  `UMBFY:StarterKit:HtmlEmbed:EditorGroups` (default `admin`). Other editors can still move, hide or delete the block
  and edit its heading. Imports and code without a backoffice user are trusted.
- **Kill switch:** `UMBFY:StarterKit:HtmlEmbed:Enabled: false` hides every HTML Embed on the site (preview says why);
  `MaxLength` (default 50,000 characters).
- **Click to load** names the hosts the code loads from ("This content loads from weatherwidget.io …"), so no
  third-party request or cookie happens before the visitor chooses.
- Importer types `html` / `htmlEmbed`; the Blank kit's component library shows a self-contained live clock widget.
- Safe Embed: tests confirm Google Maps "Embed a map" code works as pasted (`www.google.com/maps/embed`).

## 0.100.0

**Instagram Feed: authorized Business/Creator posts and Reels as a Block Grid component, with encrypted tokens,
server-side sync, and Site Settings › Instagram connection management.**

- **Modes:**
  - **Manual token** — paste a long-lived Instagram User token; validate via Graph; store with DataProtection; refresh when eligible.
  - **Connect Instagram** — Instagram Login (authorization code → short-lived → long-lived). Scope: `instagram_business_basic` only. Not the discontinued Basic Display API.
  - **Curated public posts** — paste individual `instagram.com` / `instagr.am` post or Reel URLs (plus optional username for Follow). Not an automatic public feed; no scraping.
- **Site Settings › Instagram** workspace: connection status, Connect / manual token, refresh feed, disconnect, sync schedule. Never shows raw tokens or the App Secret.
- **Block** `umbfyInstagramFeed`: layouts grid, carousel and masonry; captions, Reel badges, Follow button; Theme Designer / Component Design chrome.
- **Sync:** background job (~60 minutes) on SchedulingPublisher / Single; memory + file snapshot cache; stale serve during outages; farm-safe role gating.
- **Licensing:** feature key `umbfy.component.instagram-feed` (existing plan entitlements). Development hosts stay unlocked.
- **Config:** `UMBFY:StarterKit:Instagram` (AppId, AppSecret, RedirectUri, sync/cache caps). OAuth callback: `/umbraco/umbfy/instagram/callback`.
- **External:** live Meta OAuth and App Review remain **BLOCKED** until a Meta app is configured. Automated tests use mocked Graph responses.
- **Review fixes before release:**
  - Site Settings › Instagram works on Umbraco 18 (no `IContentService.GetById(Guid)`).
  - Website permissions: browse to see a site's connections, update to change them.
  - Expired or revoked tokens (Graph code 190) now show as Expired, so editors know to reconnect.
  - Pasted tokens are refreshed too, at most once a day.
  - Pages render the saved snapshot only and never wait on Instagram.
  - The OAuth state is signed (works after a restart and across servers), and the callback returns to the Instagram
    tab with the result.
  - Exact Instagram/Meta CDN host allow-list for images.
  - A block without a Connection Id uses the website's only account.
  - The feature is in the Portal capability catalogue, so plans can include it.
- See `docs/packages/StarterKit/INSTAGRAM-FEED.md`.

## 0.99.0

**Licensing: sell the Starter Kit in plans. A plan is the set of blocks, modules, looks and starter kits it includes; a
customer's website gets a licence for its production domain and offers and shows only what its plan includes.**

- **Installs the UMBFY Hub** (`UMBFY.Umbraco.Hub` `[1.0.0,2.0.0)`): the UMBFY section, "Connect UMBFY Account" and
  portal subscriptions come with the Starter Kit.

- **Plans (UMBFY issuing install):**
  - Content › Starter Sites › Licence › Plans & licences: tick the features each plan includes.
  - Warns when a ticked starter kit uses features the plan leaves out, and can add them.
  - Issues a one-line licence key for a customer's production domain, with optional extra staging or UAT hosts and an
    end date.
  - Needs the private signing key in `UMBFY:StarterKit:Licensing:Issuer`.
- **Production issuing in UMBFY Admin:** Admin › Licence keys issues the same keys, signed in Azure Key Vault (the
  private key never leaves the vault) and recorded with an audit entry. The backoffice issuer stays for development
  and offline installs. The key format, host rules and signer moved to `UMBFY.Umbraco.Shared`
  (`UmbfyLicenseKeyWriter`, `UmbfyLicenseHosts`), and keys are unchanged.
- **Licences (every website):**
  - Licence tab: paste a key, see the plan and every feature (included or locked).
  - Keys can also be deployed in `UMBFY:StarterKit:Licensing:Keys`.
- **Hosts:**
  - **Production:** the domain and `www.`.
  - **Non-production:** staging, UAT, test and preview subdomains (`staging.`, `uat2.`, `preview-eu.` and so on), plus
    extra hosts named in the licence.
  - **Local development** (localhost, `*.local`, `*.test`): every feature, no licence needed.
- **What a plan changes:**
  - **Blocks outside the plan:** not offered in the backoffice, and **hidden** on pages that already have them. The
    content is kept and returns with the plan.
  - **Without Blog & articles:** article pages show the site's 404 page, are left out of listings and the sitemap, and
    cannot be created.
  - **Without the Phone bottom bar:** no dock.
  - **Kits and looks outside the plan:** cannot be used to create a site.
- **Without a licence:** only the Basics are shown on a production domain: sections, columns, images, spacers, text,
  hero, contact form and search, the Neutral look and the Blank website.
- **UMBFY portal subscriptions:** with the UMBFY Hub installed, the installation's subscription licenses every host
  that has no key of its own, with the features its plan includes (Admin › Commerce › Plans › Features included). It
  is refreshed in the background and shown on the Licence tab, which says whether the plan comes from a licence key or
  the subscription. **Check subscription now** reads it from the portal at once, for example after changing plan.
- **Expiry:** an expired licence works for a 14-day grace period.
- **Checks and caching:** licences are checked offline (RS256, the shared UMBFY licence format), and cached pages are
  cleared when licences change.
- **No schema changes.** See `docs/packages/StarterKit/LICENSING.md`.

## 0.98.0

**Starter kits refresh: every kit now uses the 0.91–0.97 blocks where its visitors expect them, so a new site starts
with working examples of maps, team, process, case studies, code and the phone dock.**

- **Local Business:**
  - Map & Location on Home (Text Beside Map) and as the Contact & booking banner.
  - Team (cards) on Our team and Process ("Your first visit") on Treatments.
  - A bottom dock on phones and tablets: Treatments, Call (the site's phone number), Team, Prices and Menu.
- **SaaS & Product:** a Code Block API sample on Features and Case Studies on Customers.
- **Agency & Studio:** Map & Location on Contact.
- **Consultant:** Team, Case Studies, Process and Map & Location replace the generic cards.
- **Blank Website:** the Component library shows every block, including Map, Safe Embed and Code Block.
- **Importer:**
  - Kits can use `map`, `embed` and `code` as block types.
  - `{{siteName}}` is now replaced in plain-text headings. Before, it showed literally, e.g. in the SaaS "See
    {{siteName}} in action" banner.
- **Bottom dock:** labels about care (Treatments, Therapy, Clinic, Health, …) get the heart icon instead of the plain
  link icon.
- **No schema changes.** Existing sites are unchanged; only new imports get the refreshed content.

## 0.97.0

**Safe Embed and Code Block: a supported, secure way to add third-party widgets and to show code. There is still no
raw HTML or script block.**

- **Safe Embed** (Media group): booking calendars, forms, dashboards and prototypes from approved providers.
  - **What editors paste:** an `https` address or the provider's embed code. Only the iframe's `src` is kept; scripts
    and every other attribute are dropped.
  - **Approved hosts:** a built-in list (Calendly, Google, Microsoft Forms, Typeform, Tally, Vimeo, Spotify, Figma, Loom,
    Power BI and more) plus `UMBFY:StarterKit:Embed:AllowedHosts`; `IncludeDefaultHosts: false` for strict mode.
  - **Other hosts:** never shown to visitors; explained to editors in preview.
  - **Frame:** sandboxed, with a limited `allow`, a referrer policy and a title.
  - **Loading:** click to load by default (shared `umbfy-embed.js`, no third-party cookies before the visitor chooses).
  - **Styles:** Centred, Page Width and Text Beside, with seven frame sizes (four shapes, three fixed heights).
- **Code Block** (Content group): code shown as escaped text, never run.
  - Language label (16 languages) and optional file name.
  - Line numbers from CSS, so they are never copied.
  - Optional line wrapping.
  - **Copy:** copies the exact code (`umbfy-code.js`, with an `execCommand` fallback) and announces "Copied".
  - **Styles:** Dark Panel, Light Panel and Text Beside Code.
- **Translatable texts:** `Umbfy.Forms.EmbedShow`, `EmbedNotice`, `EmbedOpen`, `CodeCopy`, `CodeCopied`.
- **Schema (additive):** four element types and three choice data types. See `docs/packages/StarterKit/EMBED-CODE.md`.

## 0.96.0

**Map & Location: a new block with an OpenStreetMap or Google map and the place's details. It can run as a full-width
banner, and it loads nothing from the map provider until the visitor asks.**

- **Six styles:** Map Beside Details (default), Map First, Map Banner (edge to edge, with the details on a card over the
  map), Map with Card, Map Above Details and Map Only.
- **Location fields:** name, address, coordinates (`lat, long`, validated), phone (`tel:` link), email (`mailto:` link),
  opening hours, and a Get directions button that opens the provider's route planner.
- **Settings:** provider (OpenStreetMap or Google Maps), zoom (Street to Region), map height (Short, Medium, Tall) and
  loading (Click to load, the default, or Load automatically).
- **Privacy:**
  - **Click to load:** the map iframe stays in an inert template until **Show map**, so no cookies or tracking before
    the visitor chooses. Before that, and without JavaScript, an **Open in …** link opens the place on the provider's
    site.
  - **New script:** `umbfy-embed.js` (shared with Safe Embed in 0.97).
- **Security:** the iframe address is built on the server from validated coordinates and the encoded address, for the
  two providers only. The iframe is sandboxed and has a title.
- **Translatable texts:** visitor texts are under Translation › Umbfy.Forms (`MapShow`, `MapNotice`, `MapOpenIn`,
  `MapDirections`, `MapOpeningHours`).
- **Schema (additive):**
  - Element types `umbfyMap` and `umbfyMapSettings`, in the Media block group.
  - Four choice data types: provider, zoom, height and loading.
- See `docs/packages/StarterKit/MAP-LOCATION.md`.

## 0.95.0

**Bottom Dock: a bar of the header's own menu entries fixed to the bottom of the screen, configured in Header
Design. It is not a second menu system.**

- **Where:** Header Design › Bottom dock. It works with the Header Styles and with custom headers (Header Layout).
- **Show on:** phones, phones and tablets, or all screens.
- **Menu entry:** in the dock (it opens the header's phone menu, and the header's own button steps aside), in both
  places, or in the header only.
- **Highlighted entry:** the header's first button, or Call with the site's phone number.
- **Look:** labels (icon and label, icons only or labels only), Bar or Floating shape, and Solid, Frosted Glass, Brand
  or Dark colours.
- **Scrolling:** optionally hides while scrolling down.
- **Entries:** menu entries ticked **Show in Bottom Dock**, at any depth, with an optional Short Label and Icon.
  Without ticks, the first top-level links show.
- **Page:** keeps room for the dock and lifts the cookie banner above it. Current page: `aria-current` plus a bar,
  not colour alone.
- **Menu script:** any number of menu toggles; focus returns to the one that opened the menu.
- **Icons:** Menu, Info, Grid, Shopping bag and Newspaper added.
- **Schema (additive):**
  - `showInDock` and `dockLabel` on Menu Item and Menu Link.
  - A Menu Item's `icon` is installed again (retired in 0.78).
  - New Header Design keys; headers without them render as before.
- See `docs/packages/StarterKit/BOTTOM-DOCK.md`.

## 0.94.0

**Text Section: four new styles and proper long-form typography. Plus a fix that brings back every component's Side by
Side style.**

- **Text Section:**
  - New **Reading Width**, **Heading Beside**, **Two Columns** and **Highlight Box** styles.
  - Clearer names: Standard, Centred.
- **Typography:** articles, Text Sections and other rich text share one set of long-form rules: headings, lists,
  quotes, rules, inline code, and tables that scroll on phones.
- **Fixed:**
  - **Side by Side** (`split`) fell back to the default style on Team, Process, Statistics, Logo Cloud, Icon List,
    Countdown, Video, CTA Banner and Testimonials. A Hero legacy alias rewrote it; the component's own style now
    always wins.
- **Header and footer:** a final check of all 16 starter sites found nothing to fix (phone and desktop: overflow,
  skip link, links, ids, burger drawer keyboard behaviour).
- **Schema:** unchanged. See `docs/packages/StarterKit/TEXT-SECTION.md`.

## 0.93.0

**Icon List, Countdown and Schedule: new styles, buttons, icon style, timer units and end behaviour, day headings
everywhere, and richer sessions.**

- **Icon List:**
  - New **Icon Grid**, **Divided Rows** and **Side by Side** styles; clearer names (List, Two Columns, Chips).
  - **Icon Style** setting (Plain, Circle, Square) as a visual picker.
  - **Grid Layout** (columns per device) and **Buttons**.
- **Countdown:**
  - New **Banner** and **Side by Side** styles; Stacked is now named Large Numbers.
  - **Units:** all, no seconds, days and hours, or days only.
  - **When It Ends:** show the message, hide the block, or show zeros.
  - **Buttons**, centred under a centred timer.
  - The end date is announced to screen readers, and the units list is a `timer`.
- **Schedule:**
  - Day headings in every style when there are several days (only By Day showed days before).
  - New **Timeline** style; By Day is now named Day Tabs.
  - Sessions get a **Tag**, a **Location** and a **Link**; section **Buttons**.
  - Correct heading levels for days and sessions.
- **Fixed:**
  - When a countdown ended with a message, the zeros stayed visible under it.
  - Tabs' Intro Text Style is back (Tabs has had a Description since 0.86).
- **Schema:** additive only.
  - 3 data types and 9 optional fields.
  - The stylesheet targets list modifiers instead of the section's variant class.
  - See `docs/packages/StarterKit/ICONLIST-COUNTDOWN-SCHEDULE.md`.

## 0.92.0

**Image Gallery and Video: a real lightbox, Mosaic, image shape and columns, video files from Media, and text with buttons
beside the video.**

- **Image Gallery:**
  - **Open in Lightbox** (was "Open Images Full Size", which only opened the file in a new tab):
    - Images open in an accessible modal with previous / next, arrow keys, swipe, captions and a counter.
    - Without JavaScript the link still opens a resized version.
  - New **Mosaic** style: large and small tiles in groups of five, the large tile switching sides.
  - The **Carousel** gets previous / next buttons.
  - Clearer names: Masonry, Featured First.
  - **Image Shape** setting (shared visual picker), **Grid Layout** (columns per device) and **Buttons**.
  - Two columns on phones instead of one long column.
  - Images use their real size, and a missing alt text is decorative.
- **Video:**
  - **Video files from Media** (.mp4 / .webm) in the native player: nothing downloads before play when a poster is set.
  - The **Video** field now uses a picker (file, YouTube or Vimeo). Links typed before 0.92 keep working, in the
    editor and on the site.
  - New **Text Beside** and **Video First** styles. **Description**, **Buttons** and Intro Text Style.
  - Clearer names: Full Width, Centred.
- **Fixed:**
  - A video without a heading had an empty player title.
  - The player is now named after the video's alt text, else the heading, else "Video" (also in Content + Media).
  - Content + Media shares the same players: a video file behind a poster no longer downloads before play.
- **Schema:** additive only.
  - One data type (UMBFY - Video Source) and four optional fields.
  - The Video link field moves to the new data type while it is still on the package's text box; stored values stay
    as they are.
  - See `docs/packages/StarterKit/GALLERY-VIDEO.md`.

## 0.91.0

**Team, Process, Case Studies and Page Listing: new styles, buttons, columns per device, and a far more capable Page
Listing.**

- **Team:** new **List** and **Side by Side** styles; clearer names (Round Photos).
  - **Photo Shape** setting (Square, Portrait, Round) as a visual picker.
  - **Social Links** per member, labelled by platform (LinkedIn, X, GitHub…) or the link's title.
  - Section **Buttons**; photos use their real size and a responsive `srcset`.
  - Photos without their own alt text are decorative (the name is beside them).
- **Process:**
  - Steps in a Row now draws the connecting line its description promised.
  - New **Zigzag Timeline** and **Side by Side** styles; Timeline has solid markers on a line.
  - Section **Buttons**; a step label shows above the title when the step has an icon.
- **Case Studies:**
  - New **Carousel** style (scrolls sideways, with previous / next buttons).
  - **Key Result** per project, highlighted.
  - Linked projects are clickable as a whole card; section **Buttons**; real image sizes.
- **Page Listing** (was "Related Content" in the catalogue):
  - New **List**, **Featured First** and **Titles Only** styles.
  - **Or Pick Pages** (hand-picked, in order) and an **Order** choice (automatic, newest, oldest, A–Z, page order).
  - **Hide Images / Dates / Excerpts** switches and **Buttons**.
  - The current page is never listed; dates are `<time>` elements.
- **Grid Layout** (columns per device) on all four.
- **Fixed:**
  - A link that cannot be resolved rendered as `href=""`; it now renders as text.
  - Team Featured First misplaced its text.
  - Linked names and titles turned link-blue.
- **Schema:** additive only. 4 data types and 12 optional fields; the Team and Case Studies Columns field uses the column
  picker. Content saved before 0.91 renders in the same style. See `docs/packages/StarterKit/TEAM-PROCESS-WORK-LISTING.md`.

## 0.90.0

**Contact Form and Newsletter Signup: translatable texts, a topic choice, required phone, contact details and a
thank-you page.**

- **Translatable texts:** every visitor-facing label and message has a Dictionary item under
  **Translation › Umbfy.Forms** (35 items, created in English on install; existing items are never changed).
  - Server messages follow the language the visitor saw (the page culture is posted with the form).
  - Browser validation messages are translated too, with no extra markup on untranslated sites.
- **Topic Options** (new field): one topic per line. Visitors must pick one from a list; it replaces the free-text
  Subject field. The server accepts only the listed topics.
- **Phone Number Is Required** (new field): makes the phone field required and shows it.
- **Contact Details** (new tab): email (mailto link), phone (tel link), address and opening hours beside the form,
  each with an icon. Address and hours keep their line breaks.
- **Thank-you Page** (new field on both forms): after a successful send, visitors go to this page, with or without
  JavaScript. The conversion event still fires first.
- **Select styling:** dropdowns in forms match the text fields, with a custom arrow and focus ring.
- **Schema:** additive only (seven optional fields, 35 Dictionary items). Forms without them render as before. See `docs/packages/StarterKit/FORMS.md`.

## 0.89.0

**Logo Cloud: seven styles including a pausable scrolling row, logo colour and size, columns and buttons.**

- **Styles** (ids unchanged; names say what each style is):
  - **Grid** (default), **Row**, **Bordered Grid** and **Faded** (was "Muted/Grayscale").
  - New **Scrolling Row:** a seamless loop with a Pause switch.
    - It stops on hover and focus, and stays still under reduced motion.
    - It runs the other way on right-to-left pages, and needs no script.
  - New **Tiles:** each logo on its own tile.
  - New **Side by Side:** heading, introduction and buttons beside the logos.
- **Logo Colour** (new setting): Greyscale (default, colour on hover), Full colour, or One colour (the text colour,
  white on dark backgrounds).
- **Logo Size** (new setting): Small, Medium (default) or Large.
- **Columns per device:** Grid Layout now works on Logo Cloud.
- **Buttons:** a new optional field under the logos (beside them in Side by Side).
- **Fixed: no layout shift.** Logos use their own width and height instead of a fixed 160 × 64 box.
- **Fixed: linked text brands.** A brand shown as text keeps its link, in the brand-name style.
- **Style picker:** every style has a description and its own thumbnail. Colour and size are visual pickers.

## 0.88.0

**Statistics: six styles, numbers in the page language, an optional count-up, columns per device and buttons.**

- **Styles** (ids unchanged; names say what each style is):
  - **Grid** (default), **Row** (was "Inline"), **Cards** and **Brand Band** (was "Highlighted").
  - New **Divided:** figures separated by thin lines; one column with lines between on phones.
  - New **Side by Side:** heading, introduction and buttons beside a two-column block of figures.
- **Numbers in the page language.** Grouping and decimals follow the language ("1,500", "1.500", "98,5"). Before,
  every language showed "1500".
- **Count Up** (new setting): numbers count up when they scroll into view.
  - They end on exactly the rendered text, and screen readers hear only the final figure.
  - Nothing moves under reduced motion; Display Text never counts.
- **Columns per device:** Grid Layout now works on Statistics (columns, gap and alignment per device).
- **Buttons:** a new optional field under the figures (beside them in Side by Side).
- **Style picker:** every style has a description and its own thumbnail.

## 0.87.0

**Easier editors: a heading you write in place, visual text styles, and Width & Alignment without surprises.**

### Heading editor

- **Write in place.** The eyebrow and heading text are always-visible fields at the top. Before, the text was
  inside a collapsed "Heading Settings" panel.
- **One row of choices** under the text: HTML tag, Size and Alignment.
- **More heading options** (collapsed, with a summary) holds the eyebrow position, decorative line and line width.
- **Alignment: a new Follow section choice.**
  - Follow section is the default: the heading takes the section's text alignment.
  - Left, Centre and Right are fixed. Left now stays left in a centred section; before, Left also meant "follow".
  - Stored as a new `align` value. Headings saved before 0.87 render exactly as before.
- **Labels.** Consistent ("Centre", "Size"); every choice row works with the arrow keys.

### Text styles (Heading Style, Intro / Body Text Style, Card Title Style)

- **No drop-down lists.**
  - The look is a grid of "Aa" tiles at their sizes.
  - The HTML element, weight, line height, letter spacing, font, capitals and per-device looks are pills.
- **Alignment as pictures.** A Follow section default, plus Left, Centre, Right and Justify.
- **Text colour.** "Automatic" (the default) and "Text" (the scheme's text colour) replace the two options both
  named like a default.

### Width & Alignment

- **Visual choices.** Width bars drawn to scale, text-alignment and vertical-alignment pictures, each with a
  Default that keeps the block's own design, and a summary such as "Wide width · Centre text".
- **Fixed: picking an alignment no longer fixes the width.** Before, it silently stored "Standard". Changes also
  keep a stored media position.
- **Fixed: the validation API accepts the widths the editor writes** (`default`, `full`).

### Buttons

- **Outline buttons show their border on websites again.** It was hidden by the site stylesheet since 0.11; see
  BUTTON-STYLE-PICKER.md. Other button styles are unchanged.

## 0.86.0

**Accordion / FAQ and Tabs: every style production-ready, FAQ structured data, tabs with images, icons and deep links.**

### Accordion / FAQ (was "FAQ Accordion")

- **Styles** (ids unchanged; names say what each style is):
  - **List** (default): the base style.
  - **Two Columns:** the items split into two fixed halves. Opening an item no longer moves questions between columns, as the CSS columns did.
  - **Cards:** the open card stands out.
  - **Minimal:** no lines or cards.
  - New **Side by Side:** heading, introduction and buttons in a sticky column beside the items.
  - New **Numbered:** 01, 02… before each question.
- **Toggle.** A plus that becomes a minus. It used to rotate into an "×".
- **Smooth opening** where the browser can animate it, with none under reduced motion.
- **Item icons:** a new optional Icon field before the question.
- **Buttons:** a new optional field under the items (beside them in Side by Side), e.g. "Contact support".
- **Mark Up as FAQ for Search Engines:** a new option that adds FAQPage structured data with the questions and answers. Only answered items are included, and the JSON is safe inside the page.
- Still no script: native disclosure widgets handle the keyboard, screen readers, printing and find-in-page.

### Tabs

- **Styles** (ids unchanged):
  - **Underline** (default) and **Side Tabs**.
  - New **Pills:** the active tab filled.
  - New **Boxed:** folder tabs joined to a framed panel.
  - New **Segmented:** a centred switch in a track.
- **Richer tabs:** a new optional Icon, Image (beside the content, under it on phones), Image Alt Text and Buttons per tab, and a Description under the heading.
- **Deep links:** a tab's new Anchor Id opens it from a link (`#billing`), on load and when the hash changes.
- **Find-in-page:** inactive panels are `hidden="until-found"`, so the browser's find-in-page searches them and opens their tab.
- **Keyboard:** arrow keys are reversed on right-to-left pages, and panels can take focus.
- **Phones:** a tab row that does not fit scrolls sideways instead of wrapping. Side Tabs become a row.
- **Tab list named:** it takes the heading as its accessible name.

### Both

- **Dark, brand and image sections:** lines, cards, tabs and frames follow the section's light text.
- **Style picker:** every style has a description and its own thumbnail.
- **SaaS kit:** the pricing page's billing FAQ is Side by Side, marked up as FAQ, with a "Contact sales" button. The product page's tabs are Pills with icons and a description.
- **Schema:** additive only (FAQ: Buttons, Mark Up as FAQ, item Icon; Tabs: Description, tab Icon, Image, Image Alt Text, Buttons, Anchor Id).
- **Overrides:** overridden `FaqAccordion` / `Tabs` views keep their markup. See `FAQ-ACCORDION.md` and `TABS.md`, "Upgrading to 0.86".

## 0.85.0

**Pricing: six styles, readable prices, a monthly / yearly switch and a real comparison table.**

- **Prices read like prices.** "USD 29" is now "$29", with the currency's symbol in the page language's number format ("29 €" on a German page). Whole amounts show no decimals. Currencies with a shared or unfamiliar sign say which ("CA$", "CHF 49"). The billing period sits small beside the amount instead of on its own line.
- **Monthly / yearly switch.** New optional **Yearly Price** and **Yearly Billing Period** on each plan. When any plan has a yearly price, a Monthly / Yearly switch appears above the plans, with optional labels, a "Save 20%" note and a choice to start on yearly. It is built from native radio buttons, so it works with the keyboard and without JavaScript. Plans without a yearly price (Free, Custom) show one price either way.
- **Comparison is a real table.** Plans are columns and every feature is a row, ticked or dashed per plan, built from the plans' own feature lines. "Storage: 10 GB" lines show their value. On phones the table scrolls sideways with the feature names pinned. Before, Comparison was the cards joined together.
- **New styles:**
  - **Single Plan:** one plan at full width, features in two columns beside a price box.
  - **Minimal:** no cards; columns divided by lines, the highlighted plan marked with an accent.
- **Existing styles, renamed for what they are (stored values unchanged):**
  - **Cards** (was Three Plans; the default): one column per plan, up to four in a row, and one or two plans centred.
  - **Spotlight** (was Two Plans): the highlighted plan stands raised on the brand colour.
  - **List** (was Compact): one plan per row, with name, features, price and button.
- **Plan markup:** a list of plans (`ul` / `li` instead of `div role="list"`). The badge is a pill above the name, filled in the primary colour on the highlighted plan. Features that are not included say so to screen readers; they used to be only struck through.
- **Dark, brand and image sections:** cards and the table are translucent, so the section's light text stays readable.
- **Style picker:** Cards first. Every style has a description and its own thumbnail.
- **SaaS kit:** the pricing page shows yearly prices (Growth €23 per user / month, billed yearly; "Save 20%").
- **Schema:** additive only. Six new optional fields. Existing content renders as before apart from the layouts above. See `docs/packages/StarterKit/PRICING-TABLE.md`.

## 0.84.0

**Testimonials: eight styles, correct quote markup, carousel buttons.**

- **The attribution reads properly.** Avatar, name and role used to land on separate lines with large gaps, with the name and role in the same weight. Now the avatar sits beside the name (bold) and the role and organisation (muted, on the line below). The company logo leads the card instead of squeezing the name.
- **Correct quote markup.** Each testimonial is a figure: the rating, then the quote in a blockquote that holds only the quoted words, then the attribution in a figcaption. Before, the rating and the attribution were inside the blockquote, as if they were part of the quote.
- **New styles:**
  - **Wall of Quotes:** cards of different heights packed in columns.
  - **Photo Spotlight:** a large photo of the person beside each quote, alternating sides.
  - **Minimal List:** an accent line beside each quote, without cards.
- **Existing styles:**
  - **Single Quote** is large and centred, with the attribution centred under it.
  - **Highlighted Quote** keeps a clean attribution on the brand colour.
  - **Featured Card** gets a large quote mark.
- **Carousel buttons.** The Carousel gets Previous / Next buttons that disable at the ends and hide when everything fits. It still scrolls by swipe, trackpad and keyboard, and without JavaScript. The script (`umbfy-carousel.js`) loads with the other page scripts.
- **Dark, brand and image sections:** the cards are translucent, so the section's light text stays readable.
- **Title Style on the name** may be any element (`p`, `h4`…); it now sits in valid markup.
- **Style picker:** Grid (the default) comes first. Every style has a description and its own thumbnail.
- No schema or content changes. Overridden `Testimonials/Default.cshtml` views keep their markup. See `docs/packages/StarterKit/TESTIMONIALS.md`.

## 0.83.0

**Content + Media: nine layouts, and video.**

- **The heading sits with its text.** On Image Left and Image Right the heading spanned both columns above the grid, leaving the text column with only the body, floating mid-height beside the image. It is now in the text column, and on Image Top it stays with its text under the image.
- **New styles:**
  - **Image Bottom:** text first, then a wide image.
  - **Split Screen — Image Right / Left:** the image fills one half of the section up to the screen edge, at full section height. On phones it opens the section edge to edge.
  - **Image Background:** the image covers the section behind a text card that follows Alignment.
- **Overlapping really overlaps.** A raised text card overlaps a large image; before, it was Image Right with a shadow. On phones the card rises over the bottom of the image.
- **Contained Media:** the frame is tinted from the text colour, so it also reads on dark sections.
- **Video.** A new optional Video field: a video file, YouTube or Vimeo, shown instead of the image in every style except Image Background.
  - Files play with controls (never autoplay).
  - YouTube and Vimeo sit behind a click-to-play poster and load only when played.
  - The poster is the video's own, else the Image, else the provider's cover.
- **Text cards** (Overlapping, Image Background) use the theme's surface colours, so they read over any image.
- **Media Width** sets the media's share on whichever side it is. Narrow used to make the media wider under Image Left.
- **Without media** every style is a text section at a readable width.
- **Style picker:** Image Right (the default) comes first. Every style has a description and its own thumbnail.
- **Video block: the play button shows again.** On a YouTube / Vimeo video with a poster, the poster image covered the play button, so only the picture showed. This also affected the Video block.
- **Upgrades:** the Video field is added; no content changes. Overridden `ContentMedia/Default.cshtml` views keep their markup. See `docs/packages/StarterKit/CONTENT-MEDIA.md`.

## 0.82.0

**Feature Grid: every style works as named.**

- **Featured First** really leads. Before, the first feature just took two columns with no emphasis, leaving a gap beside the second. Now it sits in a tinted panel with a larger icon and title. On desktops it is two columns wide, and two rows tall when the grid has three or more columns, with the other features packed around it. On phones it leads the list. The tint follows the text colour, so it reads on any background, and a first feature with its own background or Design keeps it.
- **Minimal List** is a compact list: a divider above each feature, a small icon on the title's line, and the text under the title. Before, it looked like Icon Top with smaller text.
- **Bordered Cards on a dark, brand or image section** were white cards holding the section's white text. They are now translucent with a light border.
- **Icons and badges on dark, brand and image sections** take the section's text colour. A brand-coloured icon vanished on a brand band, and badges showed light text on a light pill.
- **Icon Left / Minimal:** a feature without an icon no longer leaves an empty gutter.
- **Title Style wins.** Minimal forced its title size over an editor's Title Style. Now it only sizes titles that have none, as does Featured First.
- **Style picker:** every style has a description saying what it looks like. Bordered Cards, Minimal List and Featured First have their own thumbnails.
- No schema or content changes. See `docs/packages/StarterKit/FEATURE-GRID.md`.

## 0.81.0

**Call to Action: every style laid out properly.** The five CTA Banner styles shared one flat layout, so the image and buttons landed in the wrong places: a full-width image under every style, a third column in Horizontal, buttons outside the text column in Split, and a dark heading on a dark overlay in Full Background. Each style now has its own layout.

- **Centered.** Copy, then buttons, then the image at a contained width.
- **Horizontal / Compact.** One row: copy on the left, buttons on the right, wrapping under the copy on phones. These strips don't show the image (it stays in the field). Compact uses tighter spacing.
- **Split.** Copy and buttons beside the image once the band is wide enough, stacked on phones. Without an image it renders as Centered.
- **Full Background.** The image covers the band under a dark overlay, with light text. It is treated as decoration (hidden from screen readers). Without an image it is a taller plain band.
- **Alignment works.** Style › Alignment moves the heading, description, buttons and image together. Before, the buttons and heading box stayed centred whatever was chosen.
- **Spacing presets win.** Compact and Full Background no longer override the Spacing setting.
- **Buttons on the default brand band.** A Primary button was the same colour as the band, so only its label showed. It now takes the band's text colour, and an Outline button becomes a light outline, so the pair stays distinct. Buttons with their own Button Style keep it. This applies to the CTAs in the starter kits.
- **Inside a Section or Columns** the coloured band gets padding and rounded corners instead of text touching its edges.
- **New field: Image Alt Text.** Describes the image for screen readers; it overrides the media item's alt text. The Image field's help says which styles show it.
- **A CTA with only a description** now renders (before it needed a heading or buttons).
- **Style picker.** The cards show the CTA's own descriptions, including which styles show the image, and Horizontal has its own thumbnail. This works for every component: when a picker's styles match one component, it uses that component's wording instead of a blank description for shared style names such as "Compact".
- **Upgrades.** The field is added on upgrade; no content changes. Sites that override `CtaBanner/Default.cshtml` keep their markup. Custom CSS that targeted the old CTA markup should be checked. See `docs/packages/StarterKit/CTA-COMPONENTS.md`.

## 0.80.0

**Hero › Split with Form.** A new Hero style: the copy on one side and a Contact Form or Newsletter Signup on the other, in a raised card. It's for lead-generation and demo-request pages.

- **Same form blocks.** The form goes in the Hero's new **Form** field (Content tab). It is the same block as on a page, with its own fields, delivery (email, backoffice, newsletter provider), spam checks and thank-you message. Submissions land in the backoffice like any other form.
- **Readable on any background.** The card always uses the theme's surface colours, so the form reads on a dark or image Hero too. Inside the card, the form's own band, padding, and split or card style are left out.
- **Side by side only when there's room.** The card sits beside the copy when the Hero's content is wide enough. On tablets, phones and Narrow Heroes it stacks under the copy, and the supporting line stays with the copy.
- **Fallback.** Without a form, the style shows the Hero's media like a split Hero. A newsletter form with no newsletter set up is hidden from visitors, as on a page.
- **Upgrades.** The style and the field are added on upgrade. No existing Hero changes. Pages with a form in the Hero are never served from the output cache.
- **Upgrade time.** A site jumping straight from 0.77 or earlier also runs the 0.78 eyebrow migration in the same upgrade. On a large SQLite site that takes longer: about 11 minutes for 9,000 pages, while visitors get 503 until it's done.

## 0.79.0

**Hero › Product Showcase.** A new Hero style for product launches and SaaS home pages: eyebrow, heading, text, buttons and the supporting line centred at a readable width, then a wide screenshot, video or embed spanning the container in a soft frame. On phones the buttons stack and the shot follows the copy. Style › Text alignment still moves the copy to the start or end; the shot always spans. A Showcase hero without media is a centred text hero.

- The picker shows its own thumbnail (short copy above a wide shot).
- Upgrades add the style to the Hero's Style picker automatically; no existing hero changes.

## 0.78.0

**No unused fields left.** Every field the package still installed or kept is now read by the website; the rest are removed on upgrade, also where blocks hold a value for them.

- **Removed even when blocks hold a value** (nothing rendered them): Text Colour on every block and row, Intro Text Style on Tabs and Video (they have no introduction), the Hero's old Overlay field, Cards "Equal Height" and "Data Source", the Button's Colour Token, and Icon / Description on top-level menu items (they only show on the links inside a dropdown or mega menu, which keep them). The values stay in the stored block data, so nothing is lost; the field is just gone from the editor. The "UMBFY - Color Token Picker" data type goes with them.
- **Text Colour is no longer rendered.** On dark, brand and image backgrounds it was already ignored; on light backgrounds the values sites still held (white text from before 0.67) made the text unreadable. Text colours come from the background's colour scheme.
- **Hero: Heading Style and Intro Text Style are back.** The Hero always rendered them; they were hidden in schema v17 because they clashed with the Heading editor, which 0.77 resolved. The Hero now has the same Design tab as every headed block.
- **"Eyebrow (legacy)" is gone.** On Hero, Features, Text + Image, Call to Action and the other sections whose Heading has its own eyebrow, the old separate Eyebrow moves into the heading on upgrade (only where the heading has none, which is what the page showed), then the field and its emptied Advanced tab are removed. A plain-text heading becomes the Heading editor's value and keeps its old heading level. Pages with no unpublished changes are published again, so the live page is unchanged; while a page has unpublished changes the field stays (its live version still holds the eyebrow) and the step runs again on the next start, until those pages are published.
- A field on a document type (where removing it would delete stored values) is still kept while it holds values. There is none today.
- **Starter sites import their hero images and eyebrows again.** On a fresh install (and on sites where 0.78 removed the old fields) the starter kits' section eyebrows and hero images were skipped, because the kits still named the retired fields. The importer now puts an eyebrow (and an old heading level) into the Heading, and a hero image or video into the Media Source; sections that still have those fields keep them. Every starter kit now imports without warnings.

## 0.77.0

**Block settings: every short choice is a picture, every block has the same tabs in the same order.** Covers the settings of every block, of header and footer rows and items, and of the Image block. Nothing stored changes: the editors are swapped on the same data types and only package properties move between package tabs. Pages render exactly as before (no renderer, view or stylesheet change).

Editing:

- **Pictures instead of drop-downs** for Two Columns Column Widths, Text + Image Media Width, Contact Form and Newsletter Style, Header row Shape / Height / Bottom Edge, Footer row Column Widths / On Phones and Footer item Alignment. Each shows a Default tile with what an empty value renders (e.g. 50 / 50, Stacked, one column on phones).
- **One tab layout everywhere: Design, Layout, Responsive, Advanced.** The 21 blocks that take Background, Spacing and Visibility from the Block Chrome composition showed four tabs (Design, Appearance, Layout, Responsive) because the composition had its own "Appearance" tab; Background now sits in Design, Spacing in Layout. Header/footer rows and items and the Image block had "Appearance" / "Visibility" tabs; they follow the same layout (a row's Spacing and Width under Layout, Move into the Phone Menu under Responsive).
- **One order:** Style first, then Background, the text styles and Design & Motion; a block's own layout choices before Gap, Spacing and Width & Alignment. Contact Form and Newsletter listed Style fourth.
- **Labels above the visual editors** on every block (Contact Form, Newsletter, Section, Two and Three Columns, Search Results and header/footer rows had them squeezed to the side). "Responsive Settings" is "Visibility" everywhere; the Text block's whole-block style is "Body Text Style" (next to Heading and Intro Text Style); Design & Motion no longer repeats its intro.
- **Background is picked by sight.** The kind (Theme, Colour, Gradient, Image, None, Custom) is a row of tiles in the theme's colours; colour schemes are swatches with their contrast; a gradient takes a shape (straight or from the centre), one of eight direction arrows and two colour dots; image overlays take a colour swatch and a strength slider with named stops (Light, Medium, Strong). The overlay for a Hero's own photo or video only shows on the Hero (or where a value already uses it); it showed on every block.
- **Heading Style no longer competes with the Heading editor.** Content › Heading owns the tag, size, weight and alignment; Heading Style keeps the theme look (drawn as "Aa" tiles at each size), colour, font and spacing. Its HTML element, alignment, justify and weight are gone (the heading's weight is applied with priority, so Heading Style's weight never showed on section headings). A heading style that still holds one of those says so, with "Use the heading's own" to clear it; until cleared it applies as before.
- **Button Size and Icon Position** keep their chip pickers. A second installer step reset them to plain drop-downs on every upgrade, and Button Size to the old "sm / md / lg" list in between.

Unused properties: every property a new site gets is read by the renderer. Fields retired earlier (Text Colour, Intro Text Style on Tabs and Video, menu link icon and description) are still removed on upgrade when no content uses them; where a value is stored they stay, because the renderer still applies that value.

Upgrades: the schema installer no longer rewrites anything on a run with nothing to change (heading help text, Gallery "Open Images Full Size", Button Size / Icon Position and empty composed tabs went back and forth on every run).

## 0.76.0

**Cards: every choice is a picture, each card has its own style and shape, and every card type renders properly.** Covers Card Grid cards and the per-item settings of Feature Grid, Statistics, Testimonials and Pricing. Nothing stored changes: the editors are swapped on the same data types, and the new Item Design stores the same Component Design value. Kit sites change only inside card sections (44 of 216 pages; card text identical): card images now fill the card's width.

Editing:

- **Pictures instead of drop-downs.** Card type, image position, image shape, width and height are picked from small drawings, with a Default tile that says what empty means. Image shape uses the shared Aspect Ratio data type, so the Image block gets the same picker. Card Grid and Feature Grid Columns (1–6) are pictures too.
- **Card style per card (and per feature, statistic, quote and plan).** A dedicated Item Design: one-click looks (Theme, Flat, Outlined, Elevated, Tinted, Dark), then Corners (the card's shape), Shadow, Border, Panel, Padding and Hover, all drawn. The section designer's spacing, animation, parallax and overlap options are gone from single items, where they did nothing.
- **Clear Card Settings.** Tabs Card / Style / Text / Size with plain names and help; item lists show which item is which ("Card: Our services", "Plan: Pro") instead of "Card, Card, Card".
- The section-level Design & Motion editor draws its corners, shadow, border, panel, padding and hover choices too.
- Background: the overlay options for a Hero's own photo or video are folded away (they showed on every card).

Rendering:

- **Card structure:** image first, then the text in a body. The icon sat over the top-left of the image; it now sits under it.
- **Icon cards** show the icon in a soft tile instead of the image (they looked like Standard cards). **Image cards** drop the icon.
- **Image beside the text** (Horizontal type, Left / Right position, Horizontal and Image Side styles) is decided by the card's own width: beside the text from 28rem, on top when narrower. In a three-column grid the image was squeezed to a sliver and buttons wrapped.
- **Image behind the text:** a gradient in the card's scheme keeps text readable on any photo (a flat tint before).
- **Width / height in the grid:** smaller cards fill the gaps a wide or tall card leaves.
- **Features, statistics, testimonials and plans** now draw their own panel, shadow, corners and hover (Elevated on a feature showed nothing); a styled quote is one card instead of a card in a card; badges and linked titles stay readable on brand and dark items.

## 0.75.0

**Countdown: a real date picker, no invented timer, and a layout that holds on phones.** One schema change (below). Kit pages render as before (216 of 216 identical); a SaaS site imported from the kit shows the same countdown as before, now stored as a picked date.

- **Target date is a date, time and time zone picker** (Umbraco's Date Time with Time Zone editor, new data type "UMBFY - Countdown Date"). It was a free text box that took ISO text such as `2030-06-15T09:00:00Z`, which most editors would not type correctly. The property alias stays `targetDate`.
- **Upgrade:** existing text dates in Countdown blocks (any nesting, current and older block formats) are converted to the picker's value once, so the picker shows them. A page with nothing pending is published again (nothing visible changes); a page with unpublished changes is only saved, so no draft goes live. A value that is not a date is left for the editor to see. The renderer still reads typed ISO text, and the kit importer converts kit dates.
- **No target date, no timer.** A Countdown without a date counted down to "this time tomorrow", for ever. It now shows its heading and text only.
- **The heading is centred like the timer** (it sat at the start above a centred timer). Choosing start or end alignment moves the heading and the units together; end-aligned section headers in every component sit at the end (they stayed at the start of their box).
- **Phones:** the units sit two by two instead of wrapping 2 + 1 + 1; the Inline variant wraps whole units.
- **Minimal variant:** `14 : 35 : 22` separators, and the labels are kept for screen readers (they were removed, so a screen reader heard four bare numbers).

## 0.74.0

**Header Design: layout vs appearance, Frosted / Dark Glass, and predictable Floating scroll.** No silent migration of saved designs — `transparent` stays transparent; legacy `translucent` still means Frosted Glass.

- **Appearance is independent of Header Style and sticky.** Initial appearance: Transparent, Solid, Gradient, Frosted Glass (`glass` / legacy `translucent`), Dark Glass, Brand, Dark.
- **Scroll behaviour is explicit:** Keep same appearance, Change appearance (with Scrolled appearance), Solid on scroll (legacy), Elevate on scroll (shadow only), Hide while scrolling down. Transparent no longer solidifies via a forced `!important` when set to “no change”.
- **Floating / custom floating:** the outer header stays clear while scrolled; only the inner panel (or floating row) takes the scrolled surface — no unexpected full-width bar behind the pill (regression from the transparent scrolled rule).
- **Glass settings:** opacity, blur, saturation, border opacity and optional transition; `backdrop-filter` on `::before` with a stronger tint fallback when blur is unsupported.
- **Header Design editor:** appearance cards, glass sliders, and an inline preview (at top / scrolled, desktop / tablet / mobile, light / dark).
- Theme › Header palettes still drive bar, nav, sticky, logo, CTA and dropdown colours; Header Design instance choices win closer to the element.
- Docs: [HEADER-APPEARANCE.md](../../../docs/packages/StarterKit/HEADER-APPEARANCE.md).

## 0.73.0

**Logo Cloud: readable on every background, one row on phones, and section headings follow the section's alignment.** No schema change. Kit pages change only where a section is centred (77 of 216 pages: the heading and eyebrow are centred instead of left-aligned), on phones where a Logo Cloud uses Inline Row, and in the CTA banner heading and footer column titles (see below).

- **Section headings follow the section's text alignment** (every section component, not only Logo Cloud). A heading left at the editor's default ("start") in a centred section sat left-aligned inside a centred box. Centre / end chosen in the heading editor still win. The Hero uses the same shared rule.
- **Logos on dark, brand or image backgrounds turn white** (same treatment as header and footer logos); they were grey on dark and nearly invisible.
- **Inline Row on phones stays one row** and scrolls sideways (snapping per logo, faded edges); it stacked one logo per line.
- **Logos have a width cap as well as a height cap** (10rem × 3rem), so long wordmarks and square marks carry a similar weight.
- **Lead text on a custom background colour** uses the block's text colour; the theme's grey lead could fall below 3:1 on bright colours.
- QA lab: the QA logo shows its name (the wordmark's label was empty).

**Header over the hero, hero video and breadcrumbs** (reported on a Blank-kit site with a Floating header and a YouTube
background hero):

- **No page-coloured band above the hero under a transparent header.** A Component Design margin on the opening Hero
  pushed it down, so the header's light text sat on the page background (invisible links, a "gap" above the video).
  The first Hero under a transparent header now starts at the top.
- **Header text follows what is behind it.** Over a Card / Elevated hero the band behind the header is the page colour,
  so the header keeps its normal colours there (it turned white).
- **In-banner breadcrumbs** lie over the hero instead of pushing it down (a strip of page colour showed above it). On a
  page without a hero they show as a normal trail (they covered the page title). The current page in the Pills style
  keeps the button text colour (it was dark on the primary colour).
- **Video pause and unmute work on YouTube.** Commands went out with `args: ""`; the player applies arguments as an
  array, so pause / unmute did nothing while autoplay still played. The script now uses the IFrame API's own message
  format and keeps knocking until the player answers.
- **Start time from the link** (`youtu.be/…?t=76`, `&t=1m16s`, `?start=76`, Vimeo `#t=30s`) carries into the embed, and
  a looping video returns there rather than to 0:00. `youtube.com/embed/…`, `/shorts/…` and `/live/…` links are accepted.
- YouTube's own play / skip controls no longer appear on hover (the player ignores the pointer; our buttons control it).
- **Video controls sit bottom-right** of a full-bleed hero, clear of the header (they collided with its button).
- **The hero eyebrow reads on a video / photo / dark hero** (it took the primary colour, e.g. navy on dark video).
- **CTA banner headings are centred** with the rest of the banner (92 kit pages; they sat left in a centred box).
- **Footer column titles are readable** (they are headings, and the site heading colour won: dark on the dark footer).

## 0.72.0

**Hero: video without the provider's controls, readable on every background, and every alignment and layout option works.** No schema change. Kit pages render as before except centred heroes, whose eyebrow and two-line headings are now centred too (31 of 216 pages; 3 pages show a visible change).

Video:

- **YouTube / Vimeo never show their own play button, title or "more videos" screen.** The player stays hidden behind the poster until it is actually playing (the script listens to the player), and again while paused. Without JavaScript the player shows as before. Background and inline embeds now show the poster image (they had none).
- **Pause / play button** beside unmute (WCAG 2.2.2: video that starts by itself can be stopped). Unmuting a paused video starts it.
- **Reduced motion:** visitors who ask their device for less motion see the poster; they can still press play.
- The player crops to cover the hero at any width, also inside Card / Elevated heroes (the cover maths assumed the window width and, inside a card, mixed up width and height).
- **Video and YouTube / Vimeo media on Centred and Minimal heroes** collapsed to nothing; they now show at up to 56rem wide (16:9 until the video loads).
- YouTube embeds turn off annotations, keyboard shortcuts and the fullscreen button.

Readability:

- **Colour schemes paint the hero.** The hero's own tinted band (and Minimal's transparent one) was painted over the chosen scheme, so Brand / Dark heroes had light text on a light band. A scheme now beats a component's default surface everywhere; on Card / Elevated heroes it paints the card.
- **Copy sits above the overlay in every variant.** The Video variant with a photo (and Style background images on other variants) drew the dim layer over the heading.
- **A Style background image gets the default overlay** (as content media already did), so the light copy never sits on a light photo. Set the overlay's opacity to 0 for none.
- **Primary buttons on the Brand scheme** use the scheme's text colour (they were brand-on-brand); buttons with their own Button Style keep it.
- Background images no longer repeat (Contain showed the picture several times).

Layout:

- **Style › Text alignment works on the Hero** (the hero printed an alignment class without any CSS, and ignored the setting). The variant's alignment stays the default.
- The heading and eyebrow follow the hero's alignment unless chosen otherwise in the heading editor (a wrapped heading in a centred hero was left-aligned).
- **Overlap › Previous on the first block** of a page is ignored: there is nothing above it to overlap (the hero slid under the breadcrumb and header).

Tooling: `tools/starterkit-qa/hero-video-youtube.mjs` and `hero-video-vimeo.mjs` check the video behaviour against fake players that speak the providers' protocols.

Known, not changed here: on a page shorter than the window the footer stays at the bottom, so the page background shows between the last block and the footer.

## 0.71.0

**Theme Designer: visual choices instead of drop-downs, and every header and footer colour works.** No schema change; theme values are stored in the same format, so existing themes open and render as before (216 kit pages give identical HTML and 42 screenshots are pixel-identical to 0.70).

Header and footer colours now work (Theme › Header / Footer):

- **Backgrounds picked as a colour scheme paint the scheme's background.** Before, the Dropdown, Sticky, Bottom bar and Newsletter backgrounds were painted with the scheme's *text* colour.
- A scheme picked for a surface (bar, dropdown, sticky bar, footer, bottom bar, newsletter box) also sets its readable text colour, unless you choose a text colour.
- **Dropdown background and text** reach the menu panels (they changed nothing before). Dropdown links take the panel's text colour instead of the header link colour, so light links on a dark bar no longer vanish on a white panel.
- **Sticky colours** apply to every sticky header once the page scrolls (before: only to a header transparent over the hero).
- **Logo colour** (Original / White / Black), **Header button** (restyles Primary header buttons; a button set to another look keeps it), **Newsletter background** and **Newsletter button** now apply; they were saved but never rendered.
- A light footer background keeps the logo in its own colours, turns a light "Logo for Dark Backgrounds" dark and uses a matching divider.
- Text fields offer the theme's colours (text, headings, links, main, accent, light text…) or any hex colour, besides older scheme values, which keep working.
- A Header, Menu or Footer node's own colours still win over the theme.
- **Security:** header and footer colour values are validated strictly (scheme id, `color.*` token or hex); before, any value starting with `color.` or `#` was written into the theme CSS.

Theme Designer:

- **Header and footer as clickable mock-ups:** pick the bar, links, dropdown, sticky bar or button (header) and background, text, links, bottom bar or newsletter (footer); the mock-up shows the result. Replaces 20 drop-downs.
- **Colour swatches** show each scheme with its text and readability (AA); **custom colours** are one click away.
- **Button styles:** Kind, Shape, Size, Letters and Weight are tiles that draw the button; the colour scheme is a swatch grid. Previews follow the theme's default button shape.
- **Text styles:** "Based on" is the type scale drawn at size; Background is None / Colour scheme / **Gradient** with From, To and an **angle** (stored before, never editable).
- **Fonts:** a searchable list where each font is drawn in itself (filters: No download, Sans, Serif, Display); pairings now show their real fonts. Only the sample glyphs are loaded from Google Fonts, when Fonts is opened.
- **Sliders with labelled stops** for text size, exact logo height (stops are the size presets) and the custom large shadow (with a live tile).
- **Auto** colour fields show the colour Auto gives in this theme (before: a made-up grey).
- Motion tiles move on hover; breakpoints show a ruler; logo name and heading capitals are picture tiles.
- Every single choice is a radio group: one tab stop, arrow keys move and select.
- One name per thing: Colour schemes, Text styles, Button styles, Page & surfaces, Header colours, Footer colours; UK spelling. The default button shape and capitals live only under Corners & buttons.
- Reusable controls (`shared/visual-controls.ts`, `shared/chrome-preview.ts`, `shared/button-look.ts`) for the other design editors.

API: the Theme Designer preview also returns `colors` (theme colours offered to text fields) and `auto` (what each Auto colour field resolves to).

## 0.70.0

**Every field does what it says.** A QA component lab (every page block, each variant, item and setting changed one at a time, 4,100 pages, rendered and diffed) found fields that changed nothing. Each one is now wired up, or retired where it cannot mean anything. Pages that don't use these fields render as before.

Upgrades:

- **Schema upgrades run on every release again.** The schema stamp now includes the package version. Before, only two constants counted and neither had changed since 0.67.0, so **sites already on 0.67+ never ran the 0.68 and 0.69 schema steps**: per-component Style pickers, retired Content / Section Style Pickers and Color Token Picker. They run once on this upgrade. Every step is idempotent.
- Sites upgraded before the Block Chrome composition were missing **Spacing on Cards and Text + Image**. Missing Background / Spacing / Visibility fields are now added where they are absent.

Now working:

- **Button tracking.** A button's Tracking Settings (event name) and Interaction Id are sent as a click event to the site's analytics once the visitor consents: GA4 (`gtag` event), GTM (`dataLayer` event), Matomo (`trackEvent`), Plausible (custom event). An event name no longer needs an Interaction Id to be emitted.
- **Heading editor on Contact Form, Newsletter and Search Results.** The heading's element (h1–h6, p), eyebrow, line, weight and alignment now apply; plain headings keep their markup. **Hero** accepts "p" as the heading element.
- **Intro Text Style** on Contact Form, Newsletter and Text + Image (the body). **Page Listing** now applies Heading Style, Intro Text Style and the heading options.
- **Text → Text Style:** weight, line height, letter spacing, font, capitals, colour and justify (only size and alignment applied before).
- **Pricing → Buttons** (the section's own buttons) render under the plans.
- **Icon List** items use their own settings (background, title / text style, border, hover), like Features.
- **Gap → Custom** sets the gap (Cards, Features, Team, Case Studies, columns). Team and Case Studies gap presets now reach their lists.
- **Cards:** image shape **21:9** works. The **Image Top** style insets a rounded image inside the card (Standard bleeds to the edges); it rendered the same as Standard before. **Card Type → Image** now leads with a taller (4:3) picture and no icon; a per-card Image Shape still wins.
- **FAQ → Allow Multiple Open** shows "on" by default, matching what the page already did (the field showed off while the FAQ allowed several open).
- **Process → Icon** uses the icon picker (it was a text box; stored icon keys keep working).

Retired (deleted on upgrade only where no content holds a value): **Intro Text Style on Tabs and Video**. Neither block has an introduction, so it styled nothing.

Tooling: the QA component lab is in `tools/starterkit-qa` (schema dump, kit generator, importer, diff and classifier) to re-run after component changes.

## 0.69.0

**One theme model.** One theme source, one button model, one section-colour model, and no shared variant data types. No schema stamp change; upgrades lose no data (retired data types are deleted only when unused; the old theme tables are left in place). Websites with a Theme node render byte-identically to 0.68 apart from the dropped unused CSS rules below (verified on 216 pages and 42 screenshots).

Theme source:

- **Theme nodes are the only way to design a website.** The theme store was retired: `IThemeManagementService` / `IThemeStore` (NPoco + in-memory), revisions, draft / publish / archive, site-scope activations, import / export, the mutation gate, the asset publisher, manifests, rollback / recovery, draft previews and their cache refresher.
- A page without a Theme node uses the **built-in theme** its website picks under **Fallback Style** (Neutral, Studio, Launch, Harbor, Advisor), via the new read-only `IBuiltInThemes`, compiled inline. This is what 0.68 rendered too, except where the store still held a stylesheet published by an older compiler: such a site now gets the current CSS (component contracts use `padding-block`, colour-scheme variables are present). On the test database this changed one site's phone layout height; with the stale file removed 0.68 renders that site byte-identically to 0.69.
- **API** (`/umbraco/management/api/v1/umbfy/starter-kit/themes`): `GET /` stays, a read-only list of the built-in themes whose permissions now report read-only. Removed: `GET /{themeId}` (detail + colour preview), `POST /{themeId}/draft`, `POST /{themeId}/publish`, `POST /activate`, and the public `/assets/umbfy/previews/{previewId}/{file}` route.
- The `CreateStarterKitThemeTables` migration step is kept as a no-op so its key stays in the migration plan; the `umbfyStarterKitTheme*` tables are not read and not dropped.

Buttons:

- `ButtonStylePreset.Variants` is the single list of built-in variants (`primary`, `secondary`, `outline`, `ghost`, `text`, `destructive`); the Button Group model, the value validator and `ButtonStyleCatalog.BuiltIn` read it instead of their own copies.
- The per-theme `ButtonPresets` override was removed from `ThemeConfiguration` / `EffectiveTheme` (no theme set it); the compiler emits the same preset CSS, byte for byte. Theme button looks come from the recipe's Button Style registry.
- The registry no longer emits the `.umbfy-button--{id}` alias (nothing rendered that class); buttons use `.umbfy-btn.umbfy-btn--{id}`.

Sections:

- **Colour schemes are the only section colour model.** Retired: Section Styles (recipe `sections`, `SectionStyleCatalog`, the Theme Designer panel), the **Section Style Picker** and **Content Style Picker** editors and data types, and the unused `.umbfy-section--*` / `.umbfy-content--*` rules. No page used them. Old recipes with a `sections` object still load; it is dropped on the next save. Content Styles stay for typography. Theme Designer group 08 is now "Shape & Motion". The property editor catalogue lists 27 editors.

Schema:

- **Every component's Style (variant) field has its own picker data type** (e.g. "UMBFY - Hero Variant"). The shared Component Variant / Hero Variant data types are no longer created on install, so the installer stops rewriting them on every start (no schema churn on restart).

Tests: fixed the Umbraco 17 compatibility test project (it still referenced the retired store and pinned a stale editor count).

Deferred to the front-end redesign (they change pixels): deriving `umbfy-on-dark` from the scheme instead of a fixed list, scheme-aware card panels inside dark sections, converting the semantic backgrounds to schemes, "inherit" using the theme's Default Button, editable built-in buttons, the Outline border, and moving websites without a Theme node onto one.

## 0.68.0

**Clean-up and theme-engine fixes.** No schema stamp change; upgrades are additive (one retired data type, deleted only when unused).

Fixes:

- **Per-site themes.** A website now uses the theme activated for its own scope (`site:root:{key}`), falling back to the default site's activation. Before, every website rendered the Default scope's theme and stylesheet.
- **Custom JavaScript** (Theme Designer → Advanced) is published as a hashed file (`/assets/umbfy/themes/umbfy-theme.{hash}.js`, `defer`, with SRI) when the server sets `UMBFY:StarterKit:AllowThemeScripts: true`. Off by default. The sanitiser no longer drops scripts that contain `<` or `>` (e.g. `=>`).
- **Custom CSS**: the child combinator `>` is kept (it was silently stripped, so `.nav > a` became `.nav  a`); `url()` to another website or with a scheme (`https:`, `//`, `data:`) rejects the block.
- **Subresource Integrity** on theme stylesheets (`integrity` + `crossorigin="anonymous"`); the theme asset endpoint sends `Access-Control-Allow-Origin: *` so a CDN on another origin keeps working.
- **Legacy Text Colour** (retired in 0.67) no longer overrides automatic contrast on dark, brand or image backgrounds; on light backgrounds it still applies, so those pages look the same.
- **Responsive images** use Umbraco's `IImageUrlGenerator`, so `srcset` URLs are HMAC-signed when `Umbraco:CMS:Imaging:HMACSecretKey` is set (they returned 400 before).
- **Block Grid fallback views** for `GetBlockGridHtmlAsync()` now exist for every page block (8 were missing: Case Study, Contact Form, Countdown, Newsletter, Process, Schedule, Search Results, Team).
- **Property editor catalogue** (`/property-editors/catalog`) lists all 29 editors the backoffice registers (was 14).

Removed (no stored content; nothing in the package called them):

- `IComponentRenderer` / `ComponentRenderer`, `IBlockGridIntegrationBoundary` / `BlockGridComponentMapper`, `IPageComposition`, `IPageTemplate`, `ICorporateStarterKitContract`, `StarterKitPackageIds`, `ComponentDescriptor`, `HeadingRenderModel`, `SectionContainerRenderModel` / `ColumnsRenderModel` / `SectionContainerSettings` / `ColumnsSettings` / `ColumnLayoutPreset`, `IFoundationMarkupRenderer.RenderSectionContainer` / `RenderColumns`, `IFoundationComponentRenderer.BuildHeaderAsync` / `BuildFooterAsync` / `ColumnsGridTemplate`, `StyleRegistry.EnsureSequential`, `ComponentSchemaAliases.SectionSettings` / `NavigationSettings`, client `MAX_BUTTON_STYLES` / `MAX_TEXT_STYLES`.
- Views `Partials/Umbfy/Components/Header/*`, `Footer/*` and `Partials/Umbfy/Shared/_Heading`, `_Buttons`: never looked up (`UmbfyHeaderAsync` / `UmbfyFooterAsync` render in code). **If your site overrode one of these paths, the override was already ignored**; customise the header and footer with the Header / Footer Builder or the theme instead.
- The hard-coded block list of the page Block Grid installer (the grid is reconciled from `BlockGridLayout` on every install).

Retired: the **Color Token Picker** data type (its only field, `umbfyButton.colorToken`, was retired earlier). Deleted on upgrade only when no property uses it; its backoffice editor stays registered for one release for sites that keep it.

Known, not changed here: Outline buttons still show no border (the 0.33 cascade is kept on purpose; showing it changes every kit and belongs in the front-end redesign).

## 0.67.1

**Transparent header without floating + hero lead contrast.**

- Theme Designer **Bar background → Transparent (over hero)** now enables real overlay (not only a clear in-flow bar over the page cream).
- Non-floating transparent headers force a clear bar until scroll (same as floating).
- Hero lead/description: TipTap dark inline colours no longer win on dark / image / video heroes.
- Header light-text `:has()` uses `:first-of-type` so in-banner breadcrumbs do not break it.

## 0.67.0

**Text contrast + transparent/floating header fixes; Text Colour retired from element setup.** Schema `starter-kit-site-builder-v30`.

- **Text Colour** removed from component / section / header-row Appearance. Dark tokens, brand schemes, custom dark hex colours, gradients and background images flip copy via `umbfy-on-dark` (no Accent Foreground footgun).
- Headings on dark / image / Hero background variants remap `--umbfy-color-text-heading` so title and lead stay readable.
- **Transparent header** light text/logo now applies over any dark opening Hero (on-dark, image, brand schemes) — not only `variant-background`.
- **Floating + transparent**: pill bar stays clear over the Hero (overrides solid/dark Header Design backgrounds until scroll).

## 0.66.0

**Layout alignment chips + section vertical centre.**

- **Width & Alignment** (Layout Picker): visual **Left / Centre / Right** text chips and **Top / Centre / Bottom / Stretch** vertical chips (replaces missing alignment UI that left only a width control).
- Front-end: section `contentAlignment` emits `umbfy-valign-*` (was a broken `umbfy-justify-*`); sections centre content vertically; columns keep row `align-items`.
- **Vertical Alignment** on Two/Three Columns and Footer rows: Dropdown Chip Picker (Top / Centre / Bottom / Stretch) instead of a plain dropdown.
- Theme Designer: section headings also get **Right** (was Left / Centred only).

## 0.65.0

**Theme Designer UX Phase E — measure & harden.**

- Telemetry: Theme Designer emits `umbfy:theme-designer` events (mode, section, checklist dismiss/complete, preview device) for host analytics — no phone-home.
- Accessibility: `ThemeAccessibilityAuditTests` — every preset body/heading AA; Custom CSS sanitisation leaves contrast gate intact.
- Docs: `theme-engine/THEME-DESIGNER-PHASE-E.md` — usability protocol (5 editors), CleanHost screenshot checklist, telemetry subscribe guide.
- Human sessions + Editor Guide image attach remain operational follow-ups after CleanHost install.

## 0.64.0

**Theme Designer UX Phase D (+ Phase E docs kickoff) — type library depth & developer escape hatch.**

- Fonts: **Font library** summary (Headings / Body) above pairings.
- Borders & shadows (All settings): **Custom large shadow** (X/Y/Blur/Opacity → `shadow.large` override).
- Developer: **Custom CSS** (sanitised, appended to ExtraCss) and **Custom JS** (stored on the recipe; CSP-aware publish wiring).
- Editor Guide + UX plan DoD updated; Phase E left: CleanHost screenshots, usability tests, telemetry, a11y audit.

## 0.63.0

**Theme Designer UX Phase C — Chrome & placement.**

- Header / Footer Styles: plain-language groups (look, menus, sticky; bottom bar & newsletter) with Inherit defaults and pointers to Navigation layout designers.
- Background Editor: shared **3×3 image focus pad** + Fit chips (cover/contain) instead of a position dropdown.

## 0.62.0

**Theme Designer UX Phase B — styles you can see.**

- Button / Content / Section libraries use **look cards** with live specimens; button looks show **Normal + Hover** twins.
- Button Style Picker: Theme Default card grid + Normal/Hover preview (names first; ids secondary).
- Soften registry copy (“looks” / “colour packs”); technical ids stay as badges only.

## 0.61.0

**Theme Designer UX Phase A — trust & Essentials.** Schema unchanged (`starter-kit-component-schema-v17`).

- **Live preview:** page URLs are same-origin (relative path + client host rewrite) so AbsoluteUrl foreign domains no longer blank the iframe.
- **Essentials mode:** focused Start → Brand → Fonts → Size & space → Corners & buttons; style libraries and developer tools stay under All settings.
- **First-run checklist** on Essentials until a starting look / brand colour / fonts are chosen.
- **Font pairing cards** with heading/body specimens (not pill-only).
- **Designs hub gallery:** Themes workspace view on `umbfyDesignsFolder` — colour strips, filter, Create Theme, Use as site theme, plain how-to.
- Docs: `theme-engine/THEME-DESIGNER-UX-PLAN.md` (phased product plan).

## 0.60.0

**Theme Engine (THEME-R02 … R09) on the 0.59.0 starter-kit line.** Schema remains `starter-kit-component-schema-v17`.

- Theme Designer left-nav: **01. General → 10. Advanced**, including Header Styles, Footer Styles, Content / Button / Section style registries.
- **Schema version 3:** `ThemeRecipe` registries `text` / `buttons` / `sections` with monotonic `nextId`; `Normalize()` upgrades older recipes and injects Default styles.
- **Sequential style IDs:** `umbfy-cN`, `umbfy-btn-N`, `umbfy-sN` (soft max 48 per registry). Defaults `umbfy-content-default`, `umbfy-button-default`, `umbfy-section-default` are non-deletable. Legacy slug customs are retained for content compatibility.
- **Chrome palettes (R06):** `RecipeHeaderAppearance` / `RecipeFooterAppearance` emit `--umbfy-header-*` / `--umbfy-footer-*` via ExtraCss; layout stays in Header/Footer designers.
- **Property editors:** Content / Button / Section Style Pickers with inherit/preset, Theme Default cards, and stable style-id storage. Design palette API exposes `sectionStyles`.
- **CSS:** `umbfy-site.css` remains the published layout chrome; optional `css/core/` modules document the R08 split. Theme ExtraCss publishes to content-hashed `themes/` assets under `/assets/umbfy/`.
- Docs: `docs/packages/StarterKit/theme-engine/` — audit, target IA, and completed R03–R09 programme docs.

## 0.59.0

**Hero unmute corner + Design field cleanup.** Schema `starter-kit-component-schema-v17`.

- **Unmute** is always in the **top-right corner** (full-bleed and floating Card); background video ignores pointer events so native controls never cover the button.
- **Removed from Hero Settings:** Text Colour (`textToken`), Heading Style, Intro Text Style — they overlapped Content › Heading Editor and Background contrast, and were unused / confusing. Other components keep those Design fields.

## 0.58.0

**Hero floating panel video + height presets.** Schema `starter-kit-component-schema-v16`.

- **Card / Elevated / Inverted + video/image:** the floating panel no longer paints an opaque Card fill over media; video shows inside the panel with a dark fallback under loading media.
- **Unmute** sits top-right of the panel (no longer over the primary CTA).
- **Layout › Height:** Small / Medium / Large / Fit to viewport (`UMBFY - Hero Height`) — sizes the floating panel when panel-surface, otherwise the full section band.
- **Cleanup:** retires unused Hero Settings `overlay` (overlay strength lives on Style → Background); drops unused Advanced `textToken` / `overlay` props from `EnsureHero` (Text Colour remains on Design via SiteBuilder).

## 0.57.0

**Hero Design tab: text styles + panel media.**

- **Intro Text Style** now applies to Rich Text / TipTap descriptions (Look, alignment, colour).
- **Heading Style** Look sizes are no longer crushed by Hero default/`weight` `!important` font-size rules.
- **Text Colour** and description colour inherit correctly on panel looks (Card / Elevated / Inverted).
- **Design & Motion panel** (Card / Elevated / Inverted, not full-width): background colour / image / video paint the floating panel; the band uses the page background. Plain or Width = Full keeps the full-section band.

## 0.56.0

**Component Playground preview styles.**

- Playground iframes no longer re-emit theme component contracts after `umbfy-site.css` (that crushed Hero padding to `space-6`).
- Theme compiler writes `padding-block` for component presets; Hero default padding token is `space-20` to match site chrome.
- Preview documents set `data-umbfy-theme`, load tokens before site CSS, and post natural height so the playground iframe is not clipped.

## 0.55.0

**SK-NEXT-02 Theme Designer 2.0 information architecture.**

- Left-nav regrouped into ten groups (Global colours, Typography, Containers & layout, Spacing & sizing, Buttons & links, Borders & shadows, Backgrounds & gradients, Responsive breakpoints, Animations & transitions, Advanced settings) plus Get started.
- New **Page & surfaces** panel (page background + dark sections) and **Breakpoints** panel with Compact / Standard / Wide presets.
- Optional recipe `breakpoints.preset` (null inherits design-system defaults); `ThemeRecipeBuilder` applies the scale to theme tokens.
- Docs: `THEME-DESIGNER.md` updated from stale accordion description to left-nav IA 2.0.

## 0.54.0

**SK-NEXT-01 Component Catalog / Playground.**

- Backoffice dashboard **Content → Component Playground**: searchable catalogue by Layout / Content / Media / Navigation / Interactive / Forms / Integrations / Commerce.
- Management API `umbfy/starter-kit/components` (catalog, detail, HTML preview).
- `IComponentPlayground` maps registry components plus utility/planned entries; preview reuses `IComponentLibraryDocument` sample markup (not a Visual Editor).
- Audit deliverables under `docs/packages/StarterKit/sk-next/`.

## 0.53.0

**Theme colours: heading + hover; transparent floating headers.**

- **Theme Designer › Colours**: optional **Headings** colour (`color.text.heading`), **Main colour hover** (`color.primary-hover`), and **Link hover** (`color.text.link-hover`). Unset values still derive automatically.
- Site CSS applies `--umbfy-color-text-heading` to `h1`–`h6` (schemes and dark sections remap it with text).
- **Header**: transparent + floating no longer paints a solid pill background before scroll (preset and custom floating rows).

## 0.52.0

**Hero background video autoplay + unmute + Style overlay.**

- **Background** and **Video Background** heroes play file / YouTube / Vimeo media as a full-bleed muted autoplay loop (no longer freeze on a poster image when YouTube/Vimeo is set).
- CSS fix: background heroes no longer force every child to `position: relative` (that collapsed the video layer and stretched Unmute full-width).
- Unmute is an icon-only control (`data-umbfy-hero-sound`); `umbfy-hero-video.js` wires HTML5, YouTube, and Vimeo.
- **Style → Background** overlay strength applies to Style images and to Hero Content photo/video (default ~45% when unset).

## 0.51.0

**TipTap Rich Text for component Body.** Schema `starter-kit-component-schema-v15`.

- **`UMBFY - Rich Text`** always uses TipTap (`Umb.PropertyEditorUi.Tiptap`). Upgrades no longer
  inherit TinyMCE from the site’s default Rich Text data type.
- **Body fields** on Text Section and Content + Media (plus Hero description, FAQ answers, tab
  content, article body, footer text) are repointed to that TipTap data type when they still use
  TextArea / Description.
- Existing content aliases are unchanged; plain text remains editable after the upgrade.

## 0.50.0

**Shared heading / button markup (composition).** Schema unchanged (`starter-kit-component-schema-v14`).

- **`HeadingMarkup`**: one HTML path for `umbfyBlockHeading` (title, eyebrow position/align, weight,
  decorative line) used by Hero, Text Section and every marketing section intro.
- **Eyebrow on front**: FAQ, testimonials, statistics and other blocks that only had the Heading
  composition (no legacy eyebrow string) now render the composition eyebrow on the site.
- **Shared Razor partials**: `Views/Partials/Umbfy/Shared/_Heading.cshtml` and `_Buttons.cshtml` —
  override once to customise every block heading / CTA.
- **CSS**: heading weight and line chrome apply to `.umbfy-section-heading` and
  `.umbfy-text-section__heading`, not only Hero.

## 0.49.0

**Theme logo style + favicon; card markup.** Schema `starter-kit-component-schema-v14`.

- **Theme Designer › Layout › Logo**: size presets (Small / Medium / Large / Extra large), optional custom
  height (20–120px in Advanced), and “Show site name beside the logo”. Emits `--umbfy-logo-height`.
- **Logo CSS fix**: `.umbfy-site img { height: auto }` no longer overrides brand logos (specificity +
  `max-height` / `object-fit`), so oversized SVGs/PNGs stay at the theme height.
- **Site name fallback**: when Company › Logo is empty, the header/footer show Site Name; with a logo,
  the theme can show the name beside it.
- **Favicon**: Site Settings › Company › Favicon (ICO/PNG/SVG). When empty, the generated initials icon
  is still used.
- **Card / Feature Grid markup**: layout grids use `<div>` / `<article>` instead of `<ul>` / `<li>`
  (same approach as pricing plans). Navigation and real lists keep `ul`/`li`.

## 0.48.0

**Element compositions + full-width appearance editors.** Schema `starter-kit-component-schema-v13`.

- **Compositions** (element types): `umbfyBlockHeading` (`heading`), `umbfyBlockActions` (`buttons`),
  `umbfyBlockChrome` (`background`, `spacing`, `responsive`). Marketing blocks opt in; Hero keeps its
  own variant data type. Property **aliases are unchanged** — existing content JSON keeps working.
- **Upgrade path**: local duplicates are removed and saved before `AddContentType` (avoids
  `InvalidCompositionException` for duplicate `heading` / `buttons` / chrome aliases).
- **Full width**: Appearance / responsive / Heading / Buttons / Background (and related visual PEs) use
  Umbraco **label on top** so editors fill the panel width. Upgrades flip existing properties.
- Block Grid data type sets `maxPropertyWidth` to `100%`.

## 0.47.1

**Block label UFM fix.** Schema `starter-kit-component-schema-v12`.

- Heading Editor block labels used `${heading?.text || …}` / `typeof`, which Heximal (Umbraco UFM)
  cannot parse — labels rendered empty (`Text: ` with no title).
- Labels now use `${heading.text || 'Untitled'}` so Hero / Text / CTA / etc. show the heading again.

## 0.47.0

**SK-UX-HEADING-01 — Compact Heading Editor.** Schema `starter-kit-component-schema-v11` (additive labels).

- **One accordion**: live preview on top; a single **Heading Settings** disclosure with summary
  (`H2 · Large · Below heading`). Accordion open/closed is UI-only.
- **HTML tag** chips: H1–H6 and P (semantics independent of typography size).
- **Typography**: Small / Medium / Large / **Display** (`weight` `s`|`m`|`l`|`d`).
- **Eyebrow**: Top / Bottom / **None**; decorative line Above/Below heading or eyebrow.
- **Line width**: Short / Medium / Long (40 / 80 / 120px via `--umbfy-heading-line-*` tokens);
  short rules never stretch full width. Line width UI only when a line is enabled.
- **Alignment** applies to heading, eyebrow and line together.
- **Block labels**: UFM for Plain.Json headings (refined in 0.47.1).
- Backward compatible: unknown values degrade; existing JSON keys unchanged; `lineWidth` optional.

## 0.46.0

**Media Source uses the media picker.**

- Image and Video file open Umbraco’s media picker (`mediaKey`) instead of a URL text box.
- YouTube / Vimeo poster is a media picker (`posterKey`); when empty, YouTube uses the public
  cover (`i.ytimg.com`). Vimeo has no stable public cover without their API — pick a poster there.
- Hero embeds with a poster/cover use click-to-play (player loads on press), matching marketing video.

## 0.45.0

**Heading UX polish + visual button dropdowns.** Schema `starter-kit-component-schema-v10` (additive).

- **Heading Editor**: editable preview (eyebrow + title) on top; settings underneath. Heading level is a
  dropdown; weight / eyebrow position / line use clear chips.
- **Eyebrow field removed** from Content on Hero, Feature/Card Grid, Content+Media, CTA, Team, Process,
  Countdown, Schedule, Case Study — use Heading’s eyebrow. Legacy textbox stays on Advanced.
- **Button Size / Shape / Icon Position**: DropDown.Flexible with visual checkbox/chip cards
  (`DropdownChipPicker`) instead of native dropdowns.

## 0.44.0

**Hero Heading + typed Media.** Schema `starter-kit-component-schema-v9` (additive).

- **Heading Editor**: eyebrow lives inside the Heading value (no separate Content field on Hero).
  Tag row (h1–h6/p) on top; weight S/M/L; eyebrow Top/Bottom + Left/Center/Right; decorative line on
  title or eyebrow. Editable title in the preview; small `Preview · <h5>` caption under it.
- **Media Source** PE: Image / Video file / YouTube / Vimeo cards with the fields each kind needs.
  Hero Content uses one media item — **not a slider**. Legacy media / video URL / eyebrow stay on Advanced
  for existing content.
- Front-end: heading chrome classes + YouTube/Vimeo iframe embed in the Hero media slot.

## 0.43.0

**Marketing / breadcrumb toggle pickers.** Schema `starter-kit-site-builder-v29`.

- **Newsletter**: visual provider cards for every integrated tool; API key (and other) fields appear
  on selection; click again to clear. Credentials stay on the content value (from 0.42).
- **Analytics**: clearing a selected provider now persists (empty value is `undefined`, not `[]`).
- **Breadcrumb Style**: checkbox-style cards; clearing falls back to Simple.
- **Breadcrumb Placement**: new visual picker for After header / In banner / After banner / Before
  footer; clearing falls back to After header.

## 0.42.0

**Newsletter credentials in the backoffice.** Editors pick Mailchimp / Brevo / HubSpot / Klaviyo / Kit /
ActiveCampaign / MailerLite / Webhook on Website Settings › Marketing, enter the API key (and any
extra fields), then load lists — no `UMBFY:StarterKit:Marketing:Connections` appsettings required.
Named appsettings connections remain as an optional fallback. Retries re-read Website Settings when
credentials are stored on content.

## 0.41.0

**Visual dropdown replacements** (Privacy & Analytics, breadcrumbs). Schema
`starter-kit-site-builder-v28` (reconciles data-type UIs and Analytics options).

- **Analytics Provider Picker**: toggleable cards (GA4 / GTM / Plausible / Matomo) with monograms and
  consent / cookieless badges — no “None” card; empty value means analytics off (click again to clear).
- **Breadcrumb Style Picker**: sketched Simple / Pills / Underline cards on Website settings.
- **Package must include App_Plugins 0.41**: schema points those data types at the new PE UIs. Hosts
  still on 0.39/0.40 static assets show “property editor UI could not be found” until the 0.41 package
  (DLL + App_Plugins) is restored/rebuilt. `umbraco-package.json` version bumped to 0.41.0.

## 0.40.0

**Theme / Component Designer polish** (follow-up to 0.39 validation).

- **Readability** details collapse under Colours (open only when checks fail); green AA banner stays in the header.
- **Advanced Colours** sub-tabs: Brand · Schemes · Buttons · Text styles.
- **Simple/Advanced** preference remembered in the browser.
- **Component Style looks**: Plain / Card / Elevated / Inverted (+ Customise for fine-tune rows).
- Choice tiles no longer repeat a catalog value that only duplicates Default (e.g. Default · None beside None).

## 0.39.0

**Theme Designer & Component Designer clarity** (Simple mode that stays simple).

- **Theme Designer Simple**: brand colours, fonts, type size/weight, spacing, corners/buttons/shadows, layout
  and motion intensity. Colour schemes, button / text style libraries, per-element shape overrides, motion
  fine-tune, font hosting and token import stay in **Advanced**. Wider panel, softer groups, clearer mode toggle.
- **Component Designer**: Style opens by default; Animation timing appears only after an entrance is chosen;
  overlap amount / phone behaviour appear only with a position; Hover / Depth / Position merge into **Effects**.

## 0.38.0

SK-08.15 **Content tab simplification**. Schema `starter-kit-component-schema-v8` (additive).

- **Heading Editor everywhere**: Section headings (Hero, Text, Feature Grid, CTA, Team, Process, … plus
  Contact / Newsletter / Search) use the Heading Editor (title + h1–h6/p). Upgrades repoint TextBox → Heading;
  plain-string values keep working.
- **Buttons on Content**: Button Group sits under heading/description on the Content tab for Text Section,
  Feature Grid, Card Grid, Content + Media, CTA Banner, Hero and Pricing Plans (no more Items-tab hop for CTAs).
  Feature/card list Items stay on Items.
- Renderers read `HeadingValue` so JSON headings and legacy strings both render; heading tag feeds Heading Style.

## 0.37.0

SK-08.14 **Editor & theme polish**. Schema `starter-kit-component-schema-v5` /
`starter-kit-site-builder-v24` (additive).

- **Floating header + hero**: Floating (and Overlay) headers go transparent over an opening Hero so the
  in-flow band no longer leaves an empty gap; the pill/bar stays solid and readable.
- **Theme text styles**: Theme Designer can define named heading/paragraph styles (type role, weight, optional
  colour-scheme or gradient background). Editors pick them on Typography settings (`text-style.{id}`).
- **Typography colour**: Absolute `color.text.*` token list removed from the picker; replaced with
  scheme-relative roles (Follows background / Muted / Link / Brand). Legacy tokens still render.
- **Visual alignment**: Left / Centre / Right chips with graphic icons on the Typography picker.
- **Heading Editor**: New property editor (title + h1–h6/p tags). Hero uses it; description is Rich Text
  (TipTap); buttons moved to the Content tab; legacy heading level / text colour retired to Advanced.
- **Page Layout visual picker**: Dropdown replaced with sketched layout cards (same stored labels).
- **Breadcrumbs**: Stronger styling; site settings for placement (after header / in banner / after banner /
  before footer) and style (simple / pills / underline); optional common page notice on every page.
- Layout tab labels clarify common page chrome (header / footer / theme).

## 0.36.0

SK-08.13 (slices 2–5) **Statistics, Testimonials and Pricing plan Design settings**, plus field labels and
Blank kit polish. Schema `starter-kit-site-builder-v23` (additive).

- New settings elements **Statistic Settings**, **Testimonial Settings** and **Plan Settings** (same Design
  pattern as Feature Settings): background, title/text style, border/shadow/hover, desktop width.
- Statistic items gain **Icon**; testimonial items gain **Company Logo**. Renderers apply per-item appearance;
  empty settings keep today's markup.
- Content field review: clearer names and help text on Feature / Card / Statistic / Testimonial / Pricing /
  Logo / FAQ / Tab / Gallery / Video items.
- Blueprint Expand shorthands for kits: `icon`→`iconKey`, testimonial `name`/`organisation`, logo `name`,
  plan `period`/`currency`, FAQ `open`, tab `body`, video `url` (also applied on Block Grid content).
- Blank Component library kit: canonical field names, statistic icons, pricing feature arrays, descriptions.

## 0.35.0

SK-08.13 (slice 1) **Feature item design settings**. Each Feature Grid / Icon List item can carry its own
background scheme, title/text style, Design & Motion and desktop width — the same pattern Card Grid gained in
0.34. Empty settings keep today's markup. Schema `starter-kit-site-builder-v22` (additive).

- New element **Feature Settings** (`umbfyFeatureItemSettings`) wired as Block List settings on Feature Items.
- Feature Grid renderer applies per-item classes/style and typography; site CSS styles scheme / border / span on
  `.umbfy-feature-grid__item`.
- Remaining SK-08.13 (Statistics, Testimonials, Pricing plan item settings; kit field polish) still open.

## 0.34.0

SK-08.12 **Shared design editors and component styling**. Editors style blocks, cards and buttons with the
theme's own choices (colour schemes, text presets, button styles) instead of raw values, and every choice
previews in the theme of the page being edited. Existing pages render exactly as before until someone changes a
setting.

- **Colour schemes** in every theme: 12 built-in (page, surface, soft, muted, light, brand, brand secondary,
  accent, dark, success, warning, error) plus up to 8 custom ones in the Theme Designer. Each brings readable
  text, muted text, link, border and hover colours, raised automatically to WCAG 2.2 AA (4.5:1 text, 3:1
  borders) and shown with its verdict ([THEME-COLOR-PALETTE.md](../../../docs/packages/StarterKit/THEME-COLOR-PALETTE.md)).
- **Typography Picker** separates semantics from looks: Heading Style / Text Style / Card Title Style pick the
  HTML element and a theme preset (Display XL … Eyebrow) per device, with weight, line height, letter spacing,
  font and case. A "Display XL" `h2` stays an `h2`.
- **Background Picker**: colour scheme, gradient between two schemes, or image with focal position, phone image
  and a scheme-coloured overlay.
- **Button styles**: up to 6 per theme (Theme Designer), offered in every Button Style Picker; new built-in
  **Destructive** style and **Full width on phones**.
- **Card Settings** per card in a Card Grid: card type, background, title/text style, border/shadow/hover (incl.
  dashed), image position and shape, width/height in the grid. Cards gained Icon and Buttons; the Card Grid
  gained Eyebrow and Buttons.
- **Grid Layout** (Card and Feature Grid): columns, gap and alignment per device.
- **Section overlap**: a block's content can rise into the previous section, reach into the next or float as a
  raised panel; small/medium/large, optionally off on phones. Backgrounds stay in place and the neighbour makes
  room, so nothing is covered.
- **Unified settings tabs** on every component: Design, Layout, Responsive, Advanced; validated **CSS Class**
  field (Advanced).
- **Component field review**: video shape, social platform and plan currency are choices (new **Choice**
  editor, stored as text, so existing values stay); bounded numbers (columns 1–6, rating 1–5, items 1–24,
  results 1–50, open tab 1–20); clearer names and help text. Currency allow-list extended (INR, NZD, SGD, AED,
  HKD, ZAR, BRL, MXN).
- **Design palette API** (`umbfy/starter-kit/design/palette`): the schemes, button styles and text presets of the
  page's theme, including websites on a built-in brand theme.
- **Upgrade (automatic, additive)**: new data types and the Card Settings element are created, settings tabs are
  rearranged, free-text/number fields re-pointed only when still on the package's original data type; aliases and
  keys unchanged; schema `starter-kit-site-builder-v21`. Theme stylesheets get a new hash (colour scheme
  variables added; nothing removed). Test host: 216/216 kit pages identical HTML apart from the added theme
  rules, 36/36 kit screenshots pixel-identical ([SK-08-12-VALIDATION.md](../../../docs/packages/StarterKit/SK-08-12-VALIDATION.md)).

## 0.33.0

SK-08.11 **Global Defaults removed: each website's Site Settings are complete on their own**. A website's Home
picks its Site Settings and every page follows them. A page differs only where an editor picks another Theme,
Header or Footer on its Layout tab (that page and the pages below it).

- **No Global Defaults node or document type.** Global Configuration holds one Site Settings node per website,
  each with its Navigation and Designs folders. Nothing is shared between websites; start a new website from
  another with **Clone a website** or a kit.
- **New settings are ready to use:** Site Settings created for a new Home get their own **Website header** and
  **Website footer** nodes, already picked. Kit import reuses them instead of adding duplicates.
- **Upgrade (automatic, once, after the 0.32 header/footer step):**
  - every field a website left empty takes Global Defaults' value: live from live, and an unpublished Global
    change stays an unpublished edit on the website. Switches and domains were never inherited and are not copied;
  - Header, Footer, Menu and Theme nodes of Global Defaults that a website still uses (its settings, Home or any
    page's Layout tab) are copied into its Navigation (themes into Designs), with the menus they use, and every
    reference points at the copy;
  - only when every website succeeded, Global Defaults and its document type are deleted. Otherwise nothing is
    deleted, pages keep rendering as before, and the step retries on the next start.
  - Test host: 243/243 pages identical before and after; pending drafts unchanged apart from the carried-over
    unpublished Global value.
- Upgrade changes that keep live and unpublished versions apart now also keep the unpublished side on documents
  that had no pending edits (no extra version when nothing differs).
- Picker messages no longer mention Global Defaults once it is gone. Upgrade status (Starter Sites dashboard)
  reports the step; schema `starter-kit-site-builder-v20`.

## 0.32.0

SK-08.10 **One place to design a header or footer**. Before, the full header and footer editors were repeated on
Global Defaults, on every website's settings and on every Header/Footer node, which was confusing.

- **Headers, footers and menus are designed only on their nodes in Navigation.** Site Settings and Global Defaults
  keep one field each: **Website Header** (Header & Menu tab) and **Website Footer** (Footer tab). Company details
  (logo, contact, social profiles) stay on the settings and are used by every header and footer.
- **Upgrade (automatic, once):** each website's header and footer become its **Website header** and **Website
  footer** nodes in its Navigation, with the values that rendered (the website's own, Global Defaults' where it had
  none). Live and unpublished values move separately. Websites that only inherited keep using Global Defaults'
  new nodes. Then the duplicate fields (25) are removed from the settings types. Until every website is done,
  nothing is removed and pages keep rendering from the settings. Test host: 243/243 pages identical.
- **Menu Design only on Menus.** The website's Menu Design moves onto the Menu its header uses (a shared Global
  menu is copied first). A **Menu without entries** is the automatic menu, so automatic menus can carry a design.
- Fallbacks follow the nodes: a Header without a Menu uses the website header's menu, a Footer with an empty
  Copyright uses the website footer's.
- **Kits:** every imported website gets its own Website header and footer nodes (kit JSON unchanged: the Home's
  header/footer values are moved into the nodes on import). Cloning a website copies them with its settings.
- **Simple Menu Links** (settings) is removed when no website uses it; otherwise it stays until replaced by a Menu.
- Website Header and Website Footer are checked like the other pickers: a website can pick its own nodes or
  Global Defaults', not another website's.
- Upgrade status (Starter Sites dashboard) reports the step; schema `starter-kit-site-builder-v19`.

## 0.31.0

SK-08.9 **Header Search, Language Switcher, Search Results, and a document type clean-up**.

- **Header Search** block (Header Builder): a search box, or a search button that opens one, sending visitors to
  the page you pick under **Search Results Page**. Without a results page it renders nothing. In the phone menu it
  is always an open, full-width box.
- **Header Language Switcher** block: the current page in every language of the website (an untranslated page
  links to that language's home), plus **Other Websites** links for languages that are separate websites. Shows
  codes (EN) or the languages' own names (Deutsch), side by side or as a dropdown. The current language has
  `aria-current`; every link has `lang` and `hreflang`.
- **Search Results** page block: search box, result count (a `role="status"` line), results with title and meta
  description, Previous/Next pages. It searches Umbraco's External index (published content only), only the
  website the page belongs to, and leaves out pages with **Hide From Search Engines**. The visitor's text is
  passed as plain terms (never Lucene syntax), at most 100 characters; pages with this block are never
  output-cached.
- **Layout Preview** shows Search and Languages blocks.
- **Document type clean-up** (existing installs are tidied on upgrade, nothing an agency renamed is touched):
  - New folders under 03 Components: **Layout** (Section, Two/Three Columns, Spacer), **Forms** (Contact Form,
    Newsletter Signup) and **Header & Footer Builder** (all header and footer rows and blocks).
  - Settings and item element types lose the "UMBFY " prefix ("Hero Settings", "Button", "Menu Item", …), only
    when the name is still the one the package gave.
  - Four data types no property used are removed when still unused: Component Variant, Hero Variant (the old
    generic one), Alignment and Section Appearance. The per-block Style picker that Umbraco had named
    "UMBFY - Hero Variant (1)" because of the clash gets its plain name back.
- Schema `starter-kit-site-builder-v18`, additive: element types `umbfyHeaderSearch`, `umbfyHeaderLanguages`,
  `umbfySearchResults` (+ settings), three dropdown data types, three folders. Kit short names `headerSearch`,
  `headerLanguages`, `searchResults`.
- Extensibility: `ISiteSearch` (default `ExamineSiteSearch`) can be replaced, e.g. with a hosted search service;
  the views `HeaderSearch`, `HeaderLanguages` and `SearchResults` can be overridden like every block view.

## 0.30.0

SK-08.8 **Website Header / Footer and Layout Preview**.

- **Website Header** and **Website Footer** (first field on Site Settings › Header & Menu and › Footer, also on
  Global Defaults) pick a Header or Footer node from Navigation for every page of the website. Before, a Header or
  Footer you built was only used on pages that picked it, so the website kept showing the header and footer from
  its settings (or Global Defaults). Order: the page's own Header/Footer → Website Header/Footer (site, then
  Global Defaults) → the settings' own header/footer fields. Empty pickers change nothing.
- **Layout Preview** above **Custom Header Layout** and **Custom Footer Layout**: a live, read-only sketch of the
  rows with a placeholder for each block (Logo, Menu, Buttons, Links with their titles, …), floating, dark and
  compact rows, column widths, hidden blocks, and a **Phone** view showing what stays in the bar and what moves
  into the phone menu. Blocks a site added itself appear as "Custom block". It stores nothing.
- Schema `starter-kit-site-builder-v17`, additive: two picker properties, two preview data types (Plain JSON,
  never written) and their properties. The Custom Layouts move one place down so the preview sits right above
  them (new `ReconcileSortOrder` flag, used only for properties the package placed itself).

## 0.29.0

SK-08.7 **Header Builder**: build a header from rows of blocks instead of a fixed Header Style. See
`docs/packages/StarterKit/HEADER-BUILDER.md`.

- **Custom Header Layout** (`headerLayout`, Block Grid **UMBFY - Header Layout**) on Site Settings › Header & Menu,
  Global Defaults and every Header node. When it has a row it replaces the Header Style; empty means nothing
  changes.
  - **Header Row**: start, centre and end zones (a centred block stays exactly in the middle).
    - Shape: standard or **floating** (an inset rounded bar with a shadow, over the page).
    - Height (standard / compact / tall), bottom edge (none / line / shadow).
    - The section design editors: background, text colour, spacing, width, visibility.
  - **Blocks**: Logo, Menu (dropdowns and mega menus; empty = the website's menu), Buttons, Links, Contact
    Details, Social Links, Text (plain or badge, optional link). Each has **Move into the Phone Menu** and
    visibility settings.
  - **Phones**: the first Menu is the main navigation and opens the phone menu; blocks moved into the phone menu
    follow it in block order. Header Design's look, scrolling (sticky, transparent, hide on scroll) and phone
    options apply; its logo/menu/button positions stay with the Header Styles.
- **Start from this style**: Header Design › Build it yourself turns the current Header Style into rows (the
  utility bar becomes a compact top row; Floating a floating row; Centered and Centered Logo use the centre
  zone), saved as a draft. Never overwrites without **Replace**; checks Update permission.
  - API: `POST …/umbfy/starter-kit/header-builder/{key}/start-from-style`.
  - The Header and Footer Designers share one "Build it yourself" panel (`umbfy-sk-layout-builder-panel`).
- The **SaaS kit** ships a custom header: an announcement bar and a floating main bar with the mega menu. Kits
  can use `headerLayout` with short block names (`headerRow`, `headerLogo`, `headerMenu`, …).
- **Extensible:** view folders `HeaderRow` (per shape), `HeaderLogo`, `HeaderMenu`, … can be overridden with
  Razor; agencies can add their own header blocks (search, language switcher) and put them in the phone menu.
- The site JavaScript and CSS accept the main navigation inside a header block (`.umbfy-header-menu > .umbfy-nav`)
  with unchanged specificity; Header Style markup and rendering are unchanged.
- **Schema `starter-kit-site-builder-v16`**: additive only (new element types, data types, one property); keys in
  the `a1000001-6667-…` range.

## 0.28.0

SK-08.6 **Footer Builder**: build a footer from rows of blocks instead of a fixed Footer Style. See
`docs/packages/StarterKit/FOOTER-BUILDER.md`.

- **Custom Footer Layout** (`footerLayout`, Block Grid **UMBFY - Footer Layout**) on Site Settings › Footer,
  Global Defaults and every Footer node. When it has a row it replaces the Footer Style; empty means nothing
  changes.
  - **Footer Row**: up to four columns (empty ones are left out).
    - Column widths: equal, wide first/middle/last.
    - Vertical alignment, gap, phone layout (stack / two / centre), divider line.
    - The section design editors: background, text colour, spacing, width, visibility.
    - Light rows in a dark footer (and the other way round) switch text and logo colours automatically.
  - **Blocks**: Logo & Tagline, Links (pick a Menu or add links; list or inline), Contact Details (list or large),
    Social Links (outline / filled / text), Text (standard or statement), Buttons, Image, Newsletter, Copyright &
    Legal Links. Each has alignment and visibility settings.
  - Footer Design still sets the base look (background, shape, headings, social style, logo colours).
- **Start from this style**: Footer Design › Build it yourself turns the current Footer Style and its content into
  rows, saved as a draft.
  - Agency gets a statement row, Campaign a brand-coloured call to action, Minimal one row.
  - It never overwrites an existing layout without **Replace**, and it checks the editor's Update permission.
  - API: `POST …/umbfy/starter-kit/footer-builder/{key}/start-from-style`.
- The **Agency kit** ships a custom footer. Kits can use `footerLayout` with short block names (`footerRow`,
  `footerBrand`, …).
- Newsletter signups placed in a custom footer submit like the footer's Newsletter Signup.
- **Extensible:**
  - Each block has a view folder (`FooterRow`, `FooterBrand`, …) that a site can override with Razor.
  - Agencies can add their own blocks to the Footer Layout. Reconciling package grids on upgrade now keeps blocks
    a site allowed in a package block's areas (page grid too).
- **Schema `starter-kit-site-builder-v15`**: additive only (new element types, one data type, one property); keys in
  the `a1000001-6666-…` range.

## 0.27.0

**Core close-out**: the remaining audit items (SITE-3, UI-3, TEST-3) and the last stale "deferred" docs.

- **Footer logo colours (SITE-3):**
  - New **Company › Logo for Dark Backgrounds** (`logoInverse`, optional): dark and brand-coloured footers show it
    instead of turning the logo white, so the brand mark keeps its colour.
  - New **Footer Design › Logo on dark backgrounds**: Automatic (the logo for dark backgrounds if there is one,
    otherwise white, as before), Its own colours, or White.
  - Every kit ships a light version of its logo. Existing websites have none, so their footers are unchanged.
  - Schema `starter-kit-site-builder-v14`: the upgrade adds the field and nothing else.
- **Navigation catalogue entry (UI-3):** the mega menu shipped in 0.14/0.20, but the component catalogue still called the
  variant "Contract for future mega-menu content" and pointed at an element type that was never installed
  (`umbfyNavigationSettings`). It now points at the Menu type (`umbfyMenu`) and describes the shipped mega menu.
- **Docs:** COMPONENT-FRAMEWORK, BLOCK-GRID-INTEGRATION and TEXT-SECTION no longer list shipped work (marketing
  catalogue, mega menu, analytics, layout blocks) as deferred; NAVIGATION and FOUNDATION-COMPONENTS show the
  real aliases.
- **Audit screenshots (TEST-3):**
  - `scripts/sk-audit-screenshots.mjs` maps hostnames with Chromium `--host-resolver-rules`: no `/etc/hosts`
    entry and no `Host` header.
  - It imports each kit through the dashboard's own controls, so no Management API token is needed.
  - It captures each new website's home, its menu pages and the phone home. It fails on a failed import, a
    non-200 page or two identical homes.
  - Credentials come from `UMBFY_BO_USER` / `UMBFY_BO_PASSWORD` (the password is no longer in the script).

## 0.26.0

**Audit close-out**: the P0/P1 items of the 2026-10-11 tip audit (`docs/packages/StarterKit/AUDIT-TASKS-2026-10-11.md`).

- **Docs (P0):**
  - Status banners now show the real version and phases (they still said 0.13.0 / SK-08.1).
  - The roadmap separates what shipped (by version) from what's next. The colliding IDs are resolved: the old
    "SK-09 theme preview" and "SK-10 install hardening" plans shipped under SK-08.3–08.4 and SK-10.
  - CLEAN-VALIDATION no longer lists shipped work as pending.
  - Unknown hostnames are documented: a host no website claims shows the first root in the tree. The Starter
    Sites domain field says so.
- **Kit polish:**
  - Feature Grid icons and badges now follow centred or right-aligned text (they stayed at the start).
  - The audit's "washed-out icon" and "pricing teaser without plans" were entrance animations captured mid-way
    by a full-page screenshot that never scrolled. The motion runtime now shows everything at once to
    automated browsers (`navigator.webdriver`): screenshot, audit and preview tools see the whole page. Real
    visitors are unaffected. Tests opt back in with `window.umbfyMotionInAutomation = true`.
- **Accessibility (axe-core, WCAG 2.2 A/AA, every kit home and contact page, desktop and phone):** 0 violations
  after fixing:
  - Lead text and statistic descriptions on brand/dark sections were dimmed to 85–90% opacity: 4.17:1 on orange
    brands. They are now full strength, as is the same pattern in the brand footer CTA, the banner newsletter
    and the highlighted testimonial.
  - Breadcrumbs used the muted text colour (4.43:1 on the Neutral theme's page background); they now use the
    secondary text colour.
  - Skip link, hidden mobile menu, Escape-to-close and focus return verified on 16 sites.
- **Backoffice gallery** (`scripts/sk-backoffice-gallery.mjs`): opens every UMBFY editor in the real backoffice
  on an imported kit (designers, block settings, nested items) and screenshots each. It fails if one doesn't
  render or the browser logs an error. Replaces the "browser automation pending" release gate in TESTING.md.

## 0.25.0

SK-10 **Schema audit**: every field the package installs now has an effect, unused fields and element types
are removed, and administrators can see and run the upgrade. See `docs/packages/StarterKit/SCHEMA-AUDIT.md`.

- **Removed** (only when they hold no content; keys never reused):
  - the unreachable SK-06 element types `umbfyHeaderSettings`, `umbfyFooterSettings`, `umbfyColumnsSettings`
    and `umbfySiteSettings`;
  - Card Grid › Data Source, Button › Color Token, Card Grid Settings › Equal Height, and Description/Icon on
    top-level Menu Items.
- **Now rendered:** testimonial rating and avatar, pricing plan description, card and icon-list badges, Call to
  Action media, gallery full-size links ("Open Images Full Size"), and the video poster (click to load the player).
- **Now styled:** 32 variants that had no CSS (FAQ, Testimonials, Statistics, Logo Cloud, Pricing, Gallery, Icon
  List, Tabs, CTA, Card/Feature Grid, Video, Related), every Text Style role, every Gap option, and Media Width "Full".
- **Installation tab** (Content › Starter Sites, administrators):
  - shows whether the content structure matches the package, and why it may not (automatic upgrades off,
    load-balanced front-end, failed run);
  - **Run upgrade now** reruns it. `GET/POST starter-sites/schema-status[/upgrade]`, admin-only;
  - `IStarterKitSchemaUpgrader` for code.
- Schema `starter-kit-site-builder-v13`. Header, Footer and Columns component descriptors now point at the types that render them.
- **Validation (real Umbraco 18 host, 17 sites, 243 pages):**
  - 189 pages byte-identical; 54 differ only by the newly shown ratings, avatars and pricing descriptions;
  - 42/42 choices change the computed layout;
  - 678 page loads without overflow;
  - 0.24 → 0.25 upgrade (automatic and from the tab) removes exactly the unused items;
  - editors get 403.

## 0.24.0

SK-08.5 **Site provisioning**: launch client websites from an existing one, with their own domains and
editors. See `docs/packages/StarterKit/SITE-PROVISIONING.md`.

- **Clone a website** (Starter Sites dashboard, administrators):
  - Copies a site's pages and its own settings, including Navigation (menus, headers, footers) and Designs (themes).
  - Every reference in the copy is re-pointed to the copies: settings link, pickers, page links, links in blocks.
  - Publishes what was published.
  - Assigns domains, primary domain and staging domains.
  - Images and Global Defaults stay shared; the original is not changed.
- **Editor groups:** "{Site} Editors" can be created when creating or cloning a site.
  - Content and Media only, starting at the site's Home (and its media folder for kits), with Umbraco's Editors permissions.
  - Site configuration stays with administrators.
- **API:** `GET sites` and `POST sites/clone`, both admin-only, plus `createEditorGroup` on create;
  `ISiteProvisioningService` for code.
- **Validation (real Umbraco 18 host):**
  - Cloned CampCo: 19 nodes, 0 references back to the original, 86 re-pointed, 11/11 pages 200 on the new domain.
  - A real user in the new editor group sees and publishes only that site; another site's page returns 403.
  - Provisioning endpoints return 403 to editors; invalid or used domains are refused before anything is created.
  - Existing sites are unchanged: 216/216 pages byte-identical.

## 0.23.0

SK-08.4.7 **Production validation**, plus a clearer **Global Configuration** for editors and a per-page
**Page Layout**. See `docs/packages/StarterKit/GLOBAL-CONFIGURATION.md` and `PRODUCTION-VALIDATION.md`.

- **Global Configuration** (was "Website Settings"):
  - Each website's settings, and Global Defaults, have a **Navigation** folder (menus, headers, footers)
    and a **Designs** folder (themes). **Create** in each folder only offers what belongs there.
  - Folders are created automatically and can't be deleted or duplicated.
  - Ownership checks still allow picks from the same site or Global Defaults only.
- **Settings tabs reorganised:** Company (name, logo, contact details, social profiles), Website, Design
  (Theme + Fallback Style), Header & Menu, Footer, Domains, Marketing, Privacy & Analytics.
  - Home's settings picker sits on its **Configuration** tab.
  - Page tabs read Content, Layout, Navigation, SEO.
  - The pre-0.15 theme selector is relabelled **Fallback Style**, so there is only one "Theme" field.
- **Page Layout** (Layout tab on pages, articles and Home): Default, Narrow, Wide, Full width, Landing page
  (full width, no breadcrumbs).
  - Only the section width token changes; header, footer and sections with their own width are untouched.
  - Default adds no class.
- **Upgrade safety:**
  - While a start changes the schema, requests get 503 + `Retry-After` ("Updating" page; static files still served).
  - This prevents an Umbraco deadlock between a document type save and a page request building the
    content type cache. It hung SQLite sites that received traffic during an upgrade.
- **Fix:** long Statistics values ("99.95%") shrink to fit their column instead of overflowing on tablets.
- **Upgrade:**
  - Automatic, schema site-builder v12.
  - Existing menus, headers, footers and themes are moved into the folders, keeping their keys and
    published state.
  - All 216 pages of 15 sites upgraded from 0.22.0 render byte-identical HTML.
  - A 0.15.0 database upgrades cleanly.
- **Validated:**
  - 30/30 browser acceptance steps on a real backoffice.
  - 15/15 server-side security checks.
  - Performance and layout sweep: 285 page loads, one theme stylesheet each, no horizontal overflow, CLS ≤ 0.092.
  - Clean installs on Umbraco 17 and 18.

## 0.22.0

SK-08.4.6 **Component Design & Motion**: per-component styling, entrance animations and hover effects
from safe presets, on top of the existing appearance fields. See `docs/packages/StarterKit/COMPONENT-MOTION.md`.

- **Design & Motion tab** (new) on Section, Two/Three Columns and the 18 marketing components, edited with the **Component Designer**:
  - **Style:** panel preset (card, outlined, elevated, tinted, dark), border, corners, shadow.
  - **Spacing:** margin, density, column gap.
  - **Animation:** fade, slide up, slide left, slide right, grow, items one by one; speed, delay, feel, trigger (scroll or page load).
  - **Hover:** lift, grow, border highlight, deeper shadow, tint.
  - Not added to spacers and single images. Values are validated; timing without an animation is dropped.
- **Motion runtime** (`umbfy-motion.js`, ~2.6 KB):
  - Loaded in `<head>` only on pages with an animated block.
  - Uses IntersectionObserver and animates opacity and transform only, with no layout change.
  - Content is never hidden without JavaScript, with reduced motion, when printing, or when a keyboard user focuses inside it.
  - Horizontal slides never cause sideways scrolling.
- **Kits:** SaaS and Agency home pages use a few tasteful animations, hovers and a card panel.
- **Upgrade:**
  - Automatic, schema site-builder v11.
  - Existing components and sites are unchanged (no new classes, no script).
  - Computed styles of 7 starter sites are identical to 0.21.0: 6,476 elements plus 77 in opened menus, 0 differences.

## 0.21.0

SK-08.4.5 **Dynamic footer layouts**: visibly different footers from the same footer content, and a
cleaner Theme Designer. See `docs/packages/StarterKit/FOOTER-STYLES.md`.

- **Footer Styles:**
  - New: **Corporate** (logo, columns, contact, social, legal bar), **Agency** (large call-to-action statement, prominent email and phone), **Minimal** (copyright and essential links), **Product** (columns with an optional newsletter signup) and **Campaign** (brand-coloured call to action, compact legal information).
  - Simple, Multi-column, Centered and Compact are unchanged.
- **Footer Design** (new property on Website Settings › Footer and on Footer nodes), edited with the new **Footer Designer**:
  - Columns per row, column gap, width, vertical spacing.
  - Background (dark, light, soft grey, brand colour), link contrast, divider, top edge, shape (rounded or floating card), column titles.
  - Call-to-action appearance (band, card, brand band, big statement), social link style, phone stacking.
  - Values are validated and can't carry CSS.
- **Newsletter Signup in the footer:**
  - Reuses the SK-09 Newsletter Signup block.
  - It renders only when the website's (or the block's) newsletter list points to a working connection; otherwise it is left out (never a fake form).
  - The subscribe endpoint accepts footer signups only from the page's own site settings.
- **Theme Designer:**
  - The sections are now an accordion, one open at a time.
  - Collapsed rows summarise their current values, with Changed and 🔒 badges; the open section's header stays visible.
  - Fields are grouped into titled cards, and choices without a picture are compact pills.
  - The Header, Menu and Footer designers share the same accordion look and summaries.
- **Picker:** schematic thumbnails for the new footer layouts.
- **Kits:** Agency → Agency footer with a call to action and public contact details (example data); SaaS → Product footer; Consultant → Corporate footer; every kit's "Minimal footer" → the Minimal layout.
- **Upgrade:**
  - Automatic, schema site-builder v10. Footers without choices compute identically.
  - Checked on 7 starter sites against 0.20.0: 6,476 elements plus 77 in opened menus, 0 differences. The four original styles with a call-to-action band are also identical.

## 0.20.0

SK-08.4.4 **Mega menu and dropdown styles**: configurable menu presentation on the same menu
infrastructure. A structured product mega menu (SaaS kit) and a minimalist service dropdown (Agency kit)
now render from the same menus. See `docs/packages/StarterKit/MENU-STYLES.md`.

- **Menu Design** (new property on Website Settings › Header & Menu and on Menu nodes), edited with the new **Menu Designer**:
  - **Styles:** Compact, Spacious, Rounded, Bordered, Floating, Minimal.
  - **Options:** width, padding, space between entries, background (light, soft grey, brand colour, dark), border, corners, shadow, icon spacing, hover, current page, opening animation.
  - Inherits from the theme; a Menu node's design replaces the website's. Values are validated and can't carry CSS.
- **Structured mega menus:**
  - Per entry: 2, 3 or 4 columns; aligned to the page or full width.
  - Featured panel with title, text, optional image and a button.
  - Dropdown links can be **Category Headings** that group the links after them.
- **Performance:** the featured image loads on first open, never in the phone menu; `<noscript>` fallback.
- **Rendering:**
  - Choices become `umbfy-menu--*` / `umbfy-mega--*` classes that set `--umbfy-menu-*` variables.
  - Menus without choices render byte-identically.
- **Editor:** the Header Designer and Menu Designer share one choice-designer base.
- **Kits:**
  - SaaS: the *Product* mega menu gains headings, two columns and a "Book a demo" featured panel, with the Floating style.
  - Agency: Minimal style.
- **Upgrade:**
  - Automatic, schema site-builder v9.
  - Computed styles of 7 starter sites are unchanged against 0.19.0: 6,476 elements, plus 77 elements in opened dropdowns, 0 differences.

## 0.19.0

SK-08.4.3 **Dynamic header and navigation**: very different headers from the same menu and page data.
See `docs/packages/StarterKit/HEADER-STYLES.md`.

- **Header Styles:**
  - New: **Floating** (a rounded bar floating below the top of the window, with a shadow) and **Overlay** (transparent over the opening Hero, solid after scrolling, solid on pages without a Hero).
  - Standard is now described as Classic.
  - **Minimal** now shows up to four menu entries on desktop. The menu button stays for the rest, and only one focused button is shown.
  - Landing is unchanged.
- **Header Design** (new property on Website Settings › Header & Menu and on Header nodes), edited with the new **Header Designer**:
  - **Layout:** logo in the middle (menu split into balanced halves around it), menu alignment, button position, width.
  - **Size and spacing:** height, padding, menu gap.
  - **Look:** background (solid, frosted, transparent, brand colour, dark), border position and width, corners, shadow, offset.
  - **Behaviour:** hide while scrolling down, solid or shadow after scrolling, and the phone menu as a side drawer, full screen or a panel under the header.
  - Every option starts on *Default*; values are validated and can't carry CSS.
- **Rendering:**
  - One navigation implementation for every style. Choices become classes that set `--umbfy-header-*` CSS variables.
  - The structure changes only where needed: the split menu, the overflow menu button, and the non-modal phone panel.
- **Accessibility:**
  - The menu button reads "Close menu" while open.
  - The modal phone menus keep the focus trap, Escape and focus return; the panel under the header is a non-modal region.
  - Hide-on-scroll never hides a header that has keyboard focus or an open menu.
  - The phone menu closes when the window grows to desktop.
- **Upgrade:**
  - Automatic, schema site-builder v8. Headers without choices render byte-identically.
  - Computed styles of 7 starter sites are unchanged against 0.18.0 (6,476 elements × 34 properties, 0 differences).

## 0.18.0

SK-08.4.2 **Theme Designer 2.0**: every design token from 0.17 can now be set visually, with a live
preview of the site's own pages. See `docs/packages/StarterKit/THEME-DESIGNER.md` § 6.

- **New panels:**
  - **Spacing:** overall whitespace, section padding, on phones, card padding, grid gap, page gutters; Advanced adds stacked blocks and small spacing.
  - **Motion:** intensity presets (None, Calm, Balanced, Lively), transition speed, feel, hover, and a "Try it" card.
- **Expanded panels:**
  - **Text:** heading line spacing and letter spacing; body text weight, letter spacing and paragraph rhythm, grouped into Headings and Body text.
  - **Borders & shapes** (was "Shapes & buttons"): subtle and pill corners; separate shapes for cards (including leaf), images and form fields; card shadow. Advanced adds border width, menu shape and shadow, and header shadow.
  - **Layout:** full-width content, default section width, section heading alignment.
- **Inheritance in the UI:**
  - Every optional choice has a **Default** tile that says what it inherits.
  - **Reset to defaults** clears a whole section.
  - Choices are stored only when made, so untouched themes keep compiling to the same CSS.
- **New design tokens** (schema 2, additive): `body.weight`, `section.width`, and `section-header.align`/`.margin`.
  - `umbfy-site.css` reads them with the previous values as fallback.
  - Sections and CTA banners with their own alignment keep it.
  - A light body weight also loads weight 300 from Google Fonts.
- **Locks:** Spacing is covered by the *Layout & spacing* lock, and Motion by its own lock. The server refuses tampered changes to any of the new fields.
- **Accessibility:** labelled tile groups with `aria-pressed`, visuals hidden from screen readers, visible focus, and a motion demo that respects reduced motion.
- **Compatibility:**
  - Golden CSS hashes are unchanged.
  - Computed styles on 7 starter sites are identical to 0.17.0: 6,476 elements × 34 properties, 0 differences.

## 0.17.0

SK-08.4.1 **Design tokens**, the first phase of the Advanced Design & Layout Engine. Global design choices
now reach every component that plays a role. See `docs/packages/StarterKit/ADVANCED-DESIGN-SYSTEM.md`.

- **28 semantic tokens** (`SemanticTokens`) covering:
  - spacing: section space, mobile factor, stack, card padding and gaps, columns;
  - borders and per-element corners: cards, images, inputs, dropdowns, header;
  - shadows: card, card hover, dropdown, header;
  - typography rhythm: heading line height and tracking, body tracking, paragraph and heading space;
  - motion: hover, menu, reveal, easing, hover lift.

  See `GLOBAL-STYLE-TOKENS.md`.
- **`umbfy-site.css` reads semantic tokens** as `var(--umbfy-<token>, <previous value>)`.
  - Cards, testimonials, pricing, form and newsletter cards, grids, images, inputs, dropdowns, the header and headings follow one setting each.
  - Heading tracking is zero-specificity, so component tracking (for example footer titles) still wins.
- **Theme recipe schema 2** (additive; `null` = inherit):
  - **New sections:**
    - `spacing`: unit, section, mobile, gutter, card padding, gap, rhythm.
    - `motion`: speed, easing, hover lift.
  - **New fields:**
    - `type`: heading line height, heading and body tracking, paragraph spacing.
    - `shape`: per-element corners (cards, images, inputs, dropdowns), border width, card, dropdown and header shadows.
  - **New values:** `subtle` and `pill` corners, `leaf` shapes, `fluid` width.
  - **New lock:** `motion`. The `layout` lock also covers spacing.
- **Validation:**
  - Semantic token values are checked by kind and range: durations ≤ 2s, bounded `cubic-bezier()`, em tracking, 1–4 corner lengths, safe shadows.
  - Values that could escape a declaration are refused.
  - Advanced token overrides accept semantic ids.
- **Reduced motion:** semantic durations collapse with the scale durations.
- **Compatibility:**
  - Schema 1 recipes compile to byte-identical CSS (12 golden hashes).
  - The new stylesheet produces identical computed styles on 7 starter sites (6,476 elements, 0 differences).
  - No database migration. See `THEME-MIGRATION.md`.

## 0.16.0

SK-09 **Marketing integrations**: newsletter and CRM tools, consent-gated marketing pixels, and campaign
attribution. See `docs/packages/StarterKit/MARKETING.md`.

- **Connections in configuration** (`UMBFY:StarterKit:Marketing:Connections`):
  - Supported tools: Mailchimp, Brevo, HubSpot (Forms API), Klaviyo, Kit (ConvertKit), ActiveCampaign, MailerLite, and an HMAC-signed **webhook** for Zapier, Make, n8n or your own CRM.
  - API keys never appear in content, the browser or the logs.
  - Configuration changes apply without a restart.
- **Website Settings › Marketing › Newsletter:**
  - Pick a connection and choose from its lists, read live from the tool.
  - Double opt-in where the tool supports it, plus tags.
  - Inherited from Global Defaults.
- **Newsletter Signup block** (stacked, inline, card or banner):
  - Optional name fields, consent checkbox, and per-block list override.
  - Hidden from visitors until a list is configured.
  - No antiforgery token, so pages stay output-cacheable. Protection comes from the honeypot, a signed timing token, a rate limit and double opt-in.
- **Contact forms:** optional "Also send me the newsletter" checkbox. The enquiry never depends on it.
- **Consent records and retries:**
  - Every signup is stored with the consent text, time, page and campaign tags.
  - Failed deliveries are retried every 10 minutes, for up to 3 days.
  - Permanent refusals are rejected and not retried; Mailchimp re-confirms people who unsubscribed earlier.
- **Marketing pixels:**
  - Meta, Google Ads, LinkedIn Insight and TikTok load after marketing consent; Microsoft Clarity and Hotjar after analytics consent. None load in preview or on staging domains.
  - Invalid IDs are switched off and explained in preview.
- **Conversions:** successful forms dispatch `umbfy:conversion`, sent on as Google `generate_lead`, Meta `Lead`, TikTok `SubmitForm` and Plausible `Lead`.
- **UTM attribution:** utm_* and click ids go with every form and signup. They are remembered across pages only after analytics or marketing consent.
- **Starter sites:** blog and news pages get a newsletter signup, and contact forms get the newsletter checkbox.
- **Upgrade (automatic):**
  - Schema moves to site-builder v7, with a new `umbfyStarterKitNewsletterSignup` table.
  - Verified on seven sites upgraded from 0.13: HTML, sitemaps and robots.txt are identical.

## 0.15.0

SK-08.3 **Theme Designer and themes per page**. A website's look is a **Theme** under its Website Settings.
Editors design it visually while their own pages update next to it. See `docs/packages/StarterKit/THEME-DESIGNER.md`.

- **Theme nodes** (`umbfyTheme`) under Site Settings or Global Defaults:
  - Pick one in **Website › Theme**. The former theme selector becomes **Built-in Theme**, used when no Theme is picked.
  - Pages and articles get **Layout › Theme** to use another Theme on a page and the pages below it, for example a campaign.
- **Theme Designer** (the Theme's **Design** property):
  - **Start** from seven looks, or take the brand colours from the site's logo.
  - Plain-language choices with visual tiles: **Colours**, **Fonts** (pairings, ~35 Google fonts, system fonts), **Text**, **Shapes & buttons**, **Layout**, and **Dark mode** that follows the visitor's device.
  - **Live preview of the site's own pages**: desktop, tablet and phone, page picker, **Compare with saved**. Changes apply instantly, without reloading the page.
  - **Simple / Advanced** modes. Advanced adds an uploaded font (`.woff2` from the Media library), exact design-token overrides, and **Copy theme / Import** to reuse a design on another website.
- **Readability built in (WCAG AA):**
  - Derived colours always pass, and every pair of text and background is checked.
  - **Fix** applies a readable colour with some headroom.
  - Publishing is blocked when body text, or text on dark sections, is hard to read. The message names the colour to use.
- **Locks:**
  - Administrators can lock parts of a Theme, for example colours and fonts.
  - Other users see them read-only, and the server refuses changes to locked parts, even from a modified client.
  - A Theme in use cannot be deleted.
- **Fonts:**
  - **Load from Google**, with preconnect hints.
  - Or **Host on this website**: fonts are copied once and served from `/assets/umbfy/fonts/` with immutable caching, so visitors' browsers never contact Google.
- **Delivery:**
  - Each Theme compiles once into a hashed, immutable CSS file, scoped to `[data-umbfy-theme]`, so page Themes don't affect the rest of the site.
  - The file is rebuilt on any server that lacks it, and publishing a change produces a new file, so no cache purge is needed.
  - Theme previews are never output-cached, never indexed, and run without the cookie banner or analytics.
- **Component CSS:** buttons and headings read three new optional tokens: `--umbfy-button-radius`, `--umbfy-button-text-transform` and `--umbfy-heading-text-transform`. Without them they look as before.
- **Starter sites:** every new site gets "{Site} theme", built from the kit's look and picked as the site's Theme, so it can be designed straight away.
- **Upgrade (automatic):**
  - Schema moves to site-builder v6. Nothing is moved: existing sites keep their built-in theme until a Theme is picked.
  - Verified on seven sites upgraded from 0.13: HTML, sitemaps and robots.txt are identical.

## 0.14.0

SK-08.2 **Menus, headers and footers**. Websites can keep several menus, headers and footers, and any page
can switch to another header or footer. See `docs/packages/StarterKit/MENUS-HEADERS-FOOTERS.md`.

- **Menu nodes** under Website Settings (site or Global Defaults):
  - Entries can have a link or none (the entry then only opens its dropdown).
  - **Dropdown Links** can have a description and icon.
  - A **Show as Mega Menu** switch shows the links as a full-width panel in columns.
  - Pick the menu in **Header & Menu › Menu**. Without one, the simple links or the automatic page menu are used as before.
- **Header and Footer nodes**, and a **Layout** tab on pages and articles to use another header or footer on a page and the pages below it.
- **Header:**
  - New **Landing** style: logo and buttons, no menu.
  - **Transparent Header** over an opening Hero. It turns solid on scroll and uses light text over image Heroes.
  - **Utility Bar**: phone, email and a utility menu above the header.
- **Footer:** **Call to Action** band, **Legal Links** next to the copyright, and switches for contact details and social links.
- **Accessible dropdowns:**
  - Disclosure buttons with `aria-expanded`.
  - Keyboard: Escape closes and returns focus. Focus leaving a dropdown closes it.
  - Touch, and hover with a grace period. Clicking outside closes a dropdown.
  - The mobile drawer uses an accordion, opens on the current page's branch and keeps focus inside.
  - Without JavaScript, dropdowns still open on hover and focus.
- **Safety:** picks are checked on save. A menu, header or footer must be the right type and belong to the same website or to Global Defaults. The message names the website it belongs to.
- **Starter sites:**
  - Every kit creates a **Landing page header**, a **Minimal footer** and **Legal Links**.
  - The SaaS kit gets a **Main menu** with a Product mega menu.
  - Blueprints accept a `settings` list (menus, headers, footers) and `$settings:<ref>` references. Validation covers both.
- **Backoffice:** menu entries show their own label in the list.
- **Upgrade (automatic):**
  - Schema moves to site-builder v5. Nothing is moved.
  - Markup changes: dropdown parents get a toggle button, and the copyright moves into a `.umbfy-footer__bottom` row.
  - Verified on seven 0.13 sites: sitemaps and robots.txt identical, pages differ only by those two changes.
  - Also verified upgrading from 0.12 straight to 0.14.

## 0.13.1

- **Starter Sites dashboard shows the real reason when a site cannot be created.** Before, any refusal showed "Check the site name and host name", which hid the actual problem (for example a domain already used by another site, an unknown theme, or a schema error).
- **The importer repairs a missing Website Settings schema.** If the 0.13 document types or the Home → Website Settings picker are missing (for example after an interrupted upgrade), creating a site now installs them first instead of failing.
- Dashboard texts now point to Website Settings for the theme, logo and Notification Email.

## 0.13.0

SK-08.1 **Website Settings and multi-domain**: the foundation for running many websites, each with several
domains, from one installation. See `docs/packages/StarterKit/WEBSITE-SETTINGS.md`.

- **Website Settings tree:** site configuration now lives in **Content › Website Settings**, next to the sites, with one **Site Settings** node per website and one **Global Defaults** node.
  - Values resolve Site Settings → Home (sites not yet upgraded) → Global Defaults.
  - Switches are taken from the site's own settings.
  - Developers get the typed `IUmbfySiteSettingsService` / `UmbfySiteSettings`.
- **Automatic for editors:**
  - A new Home gets its own Site Settings.
  - The Starter Sites importer writes kit configuration to the site's settings.
  - Website Settings stays after the sites in the tree, so `/` never resolves to it.
  - Settings that sites use, Global Defaults and the root cannot be deleted or unpublished. Errors name the site.
- **Domains:**
  - A **Primary Domain** drives canonical, Open Graph, sitemap and robots URLs, and other domains of the site get a **301** to it. GET/HEAD only. Never on preview, test hosts, or domains assigned below Home (campaigns).
  - **Test & Staging Domains** (per site, plus `UMBFY:StarterKit:Hosting:NonProductionHosts`, with defaults for localhost, `*.azurewebsites.net` and `*.umbraco.io`) get noindex (meta and `X-Robots-Tag`), `Disallow: /` in robots.txt, and no analytics.
- **Contact details** (email, phone, address, opening hours): shown as a footer column and as `Organization` / `LocalBusiness` JSON-LD on the home page.
- **Output cache per site:** a page publish evicts only its own site. Settings, structural, media and theme changes evict everything. Eviction uses only in-memory navigation, so it cannot wait on database locks during a refresh.
- **Fixes:**
  - `og:image` and `Html.UmbfyAbsoluteUrl` were relative on Linux (`/media/…` parsed as `file://`).
  - The Page Not Found picker used the multi-picker UI and threw in the backoffice (`e?.map is not a function`). It now uses the document picker.
  - New document types get their tabs in definition order.
  - The binary-compatibility test now checks parameter types, so it catches `GetById(Guid)`-style overloads that exist only in 17.
- **Upgrade (automatic):**
  - Schema moves to site-builder v4.
  - Each existing site gets Site Settings copied from Home's **published** values, so the live site is unchanged. Unpublished Home edits are kept as a settings draft.
  - Moved properties are removed from Home once every site is linked. A site with unpublished Home edits finishes on a later start after it is published.
  - Verified page-by-page on seven 0.12 sites.

## 0.12.0

SK-07.7 **Privacy, analytics and performance**. See `docs/packages/StarterKit/STARTER-SITES.md` § 6–7.

- **Cookie consent:** an accessible banner with **Accept all** and **Reject all** given equal weight, plus a **Customise** panel (Analytics, Marketing). A **Cookie settings** link is added to the footer automatically, and links to `#cookie-settings` reopen the banner. The choice is kept for about six months in the first-party cookie `umbfy_consent`. Developers can gate their own scripts with `<script type="text/plain" data-umbfy-consent="…">`, the `umbfy:consent` event or `window.umbfyConsent`.
- **Analytics without code:** a new **Home › Privacy & Analytics** tab supports Google Analytics 4, Google Tag Manager, Plausible and Matomo.
  - Google uses Consent Mode v2 in basic mode: nothing is requested before consent.
  - Plausible is cookieless and loads without a banner.
  - IDs and server addresses are validated on the server. An invalid value switches analytics off, and preview explains why.
  - Preview never tracks editors.
  - Starter sites link the banner to their Privacy page.
- **Output caching:** anonymous GET/HEAD views of UMBFY pages are output-cached and vary by host and query.
  - Never cached: preview, signed-in members, `Authorization` requests, responses that set cookies, 404s, and pages containing a contact form.
  - Evicted on every server when content, media, domains, document types, data types, dictionary items or theme assets change.
  - Configured under `UMBFY:StarterKit:OutputCache` (`Enabled`, `DurationSeconds`, `UseMiddleware`, `BypassCookies`).
- **Upgrade:** the schema moves to site-builder v3, which adds the Privacy & Analytics properties and the "UMBFY - Analytics Provider" data type. Existing content is unchanged, and analytics stays off until it is configured. If your `Program.cs` already calls `app.UseOutputCache()`, set `OutputCache:UseMiddleware` to `false`.

## 0.11.0

SK-07.6 **Starter Sites** — a complete, ready-to-edit website in one click. See `docs/packages/StarterKit/STARTER-SITES.md`.

- **Five starter sites:** Agency & Studio (18 pages), SaaS & Product (12), Local Business (15), Consultant & Professional Services (15) and Blank (6). Each has real copy, header buttons, footer columns, social links, legal pages, a 404 page, articles and a working contact form.
- **Four brand themes:** Studio, Launch, Harbor and Advisor, all tested for WCAG AA contrast. They use system font stacks only.
- **Themed media:** the logo, illustrations, avatars, client wordmarks and article covers are SVGs generated in the chosen theme's colours.
- **Importer:** blueprints are JSON. Values are converted to each property editor's stored format, including Block Grid areas, Block Lists, links, media, rich text, dates and style values. Each import runs in one transaction, publishes every page and can assign a domain. The importer is reachable from the Management API (admins only) and from the new **Content › Starter Sites** dashboard, which shows live themed previews.
- **Contact Form block:** stacked, split and card styles; optional phone, company, subject and consent fields; works with and without JavaScript. Submissions are protected by antiforgery, a honeypot, a signed timing token and a rate limit. They are stored in a new table (`umbfyStarterKitFormSubmission`), shown in the dashboard with CSV export, and emailed. The recipient is always resolved on the server.
- **Article document type:** date, author, summary, header image and rich-text body. Articles get a reading-time estimate, Open Graph `article` tags and JSON-LD, and Page Listing sorts them newest first.
- **Site essentials:**
  - per-site `/sitemap.xml` and `/robots.txt`
  - a per-site **Page Not Found** page returned with HTTP 404
  - responsive `srcset` for raster media
  - a generated favicon
  - **Width & Alignment** on every component
- **Fixes:**
  - Page Listing dropped its background, spacing and anchor.
  - On dark backgrounds with an explicit text colour, statistics and accents stayed in the brand colour and became unreadable.
  - Logos were invisible on the dark footer.
- **Umbraco 17/18:** `IEmailSender.SendAsync` has no overload common to both versions, so it is now bound at runtime. The binary-compatibility test caught this. `UpdateDate` is read in a version-safe way.
- **Upgrade:** a package migration adds the submissions table, and the schema (site-builder v2) adds the new types and properties without removing anything.

## 0.10.0

SK-07.5 **Site Builder** — published content now renders as a complete website. See `docs/packages/StarterKit/SITE-BUILDER.md` and `EDITOR-GUIDE.md`.

- **Rendering pipeline:** published Block Grid / Block List content → typed component models → overridable Razor views (`~/Views/Partials/Umbfy/Components/{Folder}/{Variant|Default}.cshtml`) with C# markup fallback. Mappers for Hero, Text, all SK-07 marketing components and the new layout blocks; extensible via `IUmbfyBlockMapper`. Errors are isolated per block, with editor-friendly notes in preview only.
- **Site structure:** `Home (Website)` and `Page` document types with SEO and Navigation compositions; route-hijacked controllers (no template records); master layout with SEO/Open Graph, breadcrumbs (+ JSON-LD), automatic or manual main menu, header buttons, footer link columns, social links and `{year}` copyright. Multi-site: each Home node has its own theme and settings.
- **Layout blocks:** Section, Two Columns (5 ratios, reverse on mobile), Three Columns, Image, Spacer. Block Grid reconfigured for editors: grouped catalogue, readable labels, fixed full-width blocks, column areas that only accept content blocks.
- **Theme-agnostic front end:** `umbfy-site.css` (tokens only, mobile-first, accessible) and a 43-icon set (`umbfy-icons.css`). Theme CSS falls back to compiled inline tokens when no stylesheet is published. Dark/brand backgrounds switch text to the inverse colour automatically.
- **Editor UX:** visual **Style** picker per component (replaces a generic dropdown whose values matched no component), searchable **Icon Picker**, **Visibility** editor (device switches instead of free-text JSON), Background editor uses the media library (was a GUID text box), friendly block names/descriptions/icons and settings labels, Text Colour + Anchor Id + Hide This Block on every component, Pricing plans get one-feature-per-line features and buttons. New installs no longer show legacy free-text JSON/URL fields.
- **Reliability:** schema provisioning moved from a background polling service to `UmbracoApplicationStartedNotification`, runs only on the scheduling/single server and only when the schema stamp changes. Demo document types are opt-in (`InstallDemoDocumentTypes`); `AutoInstallComponentSchema` now defaults to `true`.
- **Fixes:** CSS minifier stripped required whitespace in `calc()`/`clamp()` (`2.5vw+1rem`), invalidating every responsive type token; Hero variant dropdown values did not match registered variants; button sizes `sm/md/lg` were ignored; duplicate tab/FAQ ids across blocks; empty `<h2>` headings; CSS injection via video aspect ratio and hero background URL; `javascript:` URLs survived rich-text sanitising; duplicate `Umbfy.StarterKit.Entrypoint` registration in the backoffice; schema validator reported two data types that are never provisioned; mobile drawer did not close on backdrop/link click.
- **Umbraco 17/18 binary compatibility:** avoid `IPublishedContent` members that moved in 18; new test verifies every Umbraco member the compiled package references exists at runtime (run on both channels).
- **Upgrade note:** republish themes after upgrading so published theme CSS is regenerated with the minifier fix.

## 0.9.0

- Production Umbraco schema architecture (schema installer v4): Document Type / Data Type folder trees under `UMBFY Starter Kit`; reusable native Data Types (Media Picker, Multi URL Picker, Block List collections, Dropdown variants, True/False, Integer/Decimal, Rich Text); UMBFY appearance editors (Color Token, Background, Typography, Spacing, Layout, Responsive, Button Style, Tracking); Button Group as Block List; Hero/Text Section/SK-07 marketing Element Types with Content/Items/Appearance/Responsive/Advanced tabs; non-destructive legacy field preservation (`buttonsJson`/`itemsJson`/`mediaUrl`) with structured replacements; schema validator; additive property upgrade on existing installs.

## 0.8.0

- SK-07: Content & marketing components — Feature Grid, Card Grid, Content+Media, CTA Banner, FAQ Accordion, Testimonials, Statistics, Logo Cloud, Pricing Table, Image Gallery, Icon List, Related Content, Video Embed (allow-listed), Tabs; reusable item models; marketing markup renderer; schema installer v3 with native Media/URL/RTE/Toggle fallbacks; `umbfy-tabs.js`; CleanHost marketing smoke.

## 0.7.1

- Fix: Block Grid demo data type now sets `EditorUiAlias` (`Umb.PropertyEditorUi.BlockGrid`) on create and repairs empty UI aliases on package-owned instances so authenticated document-workspace editing can load the Block Grid property editor UI.

## 0.7.0

- SK-06: Foundation & global components — Header, Navigation (incl. mobile drawer JS), Footer, Branding, Hero (5 variants), Section Container, Columns, Button Group (limits/shapes/alignment), Social Links, Breadcrumbs; site-scoped `ISiteConfigurationStore`; schema installer v2 (`umbfyHero`, site settings, SK-06 demo page); theme/CSS integration preserved.

## 0.6.1

- SK-05 hotfix: Block Grid data type provisioning falls back to `PropertyEditorCollection` when clean hosts have no existing Block Grid template data type.

## 0.6.0

- SK-05: Component Framework — extended `IComponentDescriptor`/registry/catalog/variants, content/settings separation, Block Grid Element Type provisioning (`umbfyTextSection` + settings), typed rendering context, Razor + markup Text Section vertical slice, AppearanceResolver + SK-04 stylesheet integration, Button Group + Link + tracking metadata contracts, safe HTML/a11y rendering, idempotent schema installer. Schema family `umbfy.starterkit.component-schema/1`.

## 0.5.0

- SK-04: production CSS asset pipeline — theme CSS compiler (scoped `--umbfy-*` tokens, button/component presets), deterministic minification, content-addressed immutable assets, versioned manifests, local storage with path safety, atomic prepare/activate publishing coordinated with Theme Engine, draft preview isolation, HTTP Cache-Control/ETag delivery, CDN base URL resolution, Umbraco distributed cache refresher, rollback/recovery, diagnostics. Schema `umbfy.starterkit.theme-asset-manifest/1`.

## 0.4.0

- SK-03: production property editors (theme, color, typography, spacing, layout, background, responsive, section appearance, button style, tracking), secured backoffice theme Management API, granular `IThemeMutationGate` with `BackofficeThemeMutationGate` as the production default (no permissive production path), property value schema `umbfy.starterkit.property-editor-value/1`.

## 0.3.0

- SK-02: production Theme Engine — multi-theme registry (built-in vs managed), parent-child inheritance with provenance, NPoco persistence + package migrations, site-scoped activation, draft/publish/archive revisions, optimistic concurrency, safe rollback, JSON import/export, light/dark/system color-scheme policy, component + button style presets, effective-theme caching/invalidation, interaction-tracking extension contracts. Package schema `umbfy.starterkit.theme/1`.

## 0.2.0

- SK-01: production design system — semantic colors (light/dark), typography roles, spacing/container/layout tokens, responsive overrides, radius/shadow/motion, appearance resolution, presets, deterministic namespaced CSS generation. Schema `design-tokens/1` remains additive/backward compatible with SK-00 documents.

## 0.1.0

- SK-00 foundation: design tokens, theme engine, component registry, composer registration, and packaging.
- SK-00.1: clean Umbraco baseline and isolated CMS validation hosts.
