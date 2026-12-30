# UMBFY Starter Kit 1.0.0-rc.5

V1 release candidate of the UMBFY Starter Kit for Umbraco CMS 17.x and 18.x: a complete website from the
backoffice — schema, theme, blocks, header, footer, SEO — with no templates, controllers or CSS to write.

## What's new since 1.0.0-rc.4

rc.5 fixes what hand checks of the theme, section style, header, footer and menu designers found, and a
first-install race that CI caught.

**First install**
- A new site could lose a section's **Description** (seen on Card Grid): a later installer step saved an
  out-of-date copy of the section and dropped the field, so the starter content's descriptions were skipped. The
  installer no longer saves such a copy; it repeats the run with fresh copies. Sites already installed are not
  affected.

**Dark mode and dark headers**
- **Dark mode** kept the phone page margins (24px) on desktops and showed the dark logo on the dark header bar.
  Visitors whose device is set to dark saw the narrow margins even on themes without dark mode. The dark CSS now
  carries only what dark mode changes, and a theme without dark mode has none (its CSS is about half the size).
- A **Dark or Dark Glass header**, and Scrolled Appearance Dark, now show the **Logo for Dark Backgrounds** (Site
  Settings › Company), or the logo in white when there is none.

**Layout and colours**
- **Header Design › Logo › Centre** no longer puts the logo over a menu entry: the menu split moves until the logo
  sits in the gap, and the header collapses when nothing fits.
- **Design & Motion › Look › Inverted** on a block with its own background or section style is readable
  (Testimonials, Schedule, Tabs).
- **Grid Layout** with only a desktop value puts at most four columns on a tablet (six ran past a 768px screen).
- A **Brand colour footer** with a Custom Footer Layout shows its primary button again.
- **Theme › Sections** previews a section without a colour scheme in the site's own colours.

Full details: [CHANGELOG.md](../CHANGELOG.md).

**Visible on existing sites.** Every site's theme CSS changes: on desktops the page margins of visitors whose device
is set to dark return to the theme's own; on a theme without dark mode the dark blocks are gone. Other changes show
only where an editor chose those options: a Dark header shows the light logo, a Centre logo header can split its
menu differently, a tablet with six desktop columns shows four.

## Requirements

- Umbraco CMS `[17.0.0,19.0.0)`.
- `UMBFY.Umbraco.Shared` `[1.2.0,2.0.0)` and `UMBFY.Umbraco.Hub` `[1.1.1,2.0.0)`, installed with the package
  (both already on nuget.org; unchanged since rc.3).

## Upgrade

Install `1.0.0-rc.5` over rc.4 or any earlier version and start the site. The schema upgrade is additive (fixed
keys, nothing deleted) and runs once at startup: it updates the help text of Logo for Dark Backgrounds and adds
nothing else. The **Starter Kit Installation** dashboard in Settings shows its status and can run it again.

## Publish

Owner's action. Tag `StarterKit/v1.0.0-rc.5` on `main` ([RELEASING.md](../../../../docs/publishing/RELEASING.md));
Shared 1.2.0 and Hub 1.1.1 are already public, so nothing else goes first.
