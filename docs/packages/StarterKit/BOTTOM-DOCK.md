# Bottom Dock (0.95)

A bar fixed to the bottom of the screen with the site's most-used links. Visitors can reach them with a thumb on phones.

It is part of the header, not a second menu system:

- **Settings:** Header Design › **Bottom dock**, on the Header node (or the site's header).
- **Entries:** the header's own main menu.
- **Menu entry:** opens the header's phone menu (`#umbfy-mobile-nav`).

Both the Header Styles and custom headers (Header Layout) get it. A custom header's main menu is its first Menu block.

## Settings (Header Design › Bottom dock)

| Setting | Choices | Default |
| --- | --- | --- |
| Show the dock on | Off, Phones (< 48rem), Phones & tablets (< 64rem, wherever the menu button shows), All screens | Off |
| Menu button | **In the dock**: a Menu entry opens the header's menu, and the header's own button is hidden where the dock shows. **Dock and header**. **Header only**: no Menu entry. | In the dock |
| Most menu entries | 3, 4, 5 (the Menu and highlighted entries come on top) | 4 |
| Highlighted entry | None. **Header button**: the header's first button. **Call**: the site's phone number (Site Settings › Contact). Shown as a filled pill in the middle. | None |
| Labels | Icon and label, Icons only (the label stays for screen readers), Labels only | Icon and label |
| Shape | Bar along the edge, Floating panel (inset and rounded) | Bar |
| Colours | Solid, Frosted Glass, Brand colour, Dark (theme tokens) | Solid |
| Hide while scrolling down | Slides away going down and comes back going up, near the top, at the end of the page, while the menu is open, or while keyboard focus is in it. | Off |

Every value is a fixed choice, validated on the server (`HeaderDesign.Normalize`). An unknown value falls back to the default.

## Which entries show

Each Menu Item and Menu Link has a new **Bottom Dock** tab:

- **Show in Bottom Dock:** puts the entry in the dock.
- **Short Label:** optional, e.g. "Shop" for "Our Products".
- **Icon** (Menu Item): shown in the dock. Menu Links keep their existing Icon field.

Rules:

1. **Ticked entries:** the dock shows the ticked entries at any depth, in menu order. A link inside a dropdown can go in the dock too.
2. **No ticked entries:** it shows the first top-level entries that have a link.
3. **Limit:** never more than **Most menu entries**.
4. **Duplicates:** an entry that links to the same page as the highlighted button is left out.
5. **Missing icons:** an entry without an icon gets one from words in its label. For example, Contact gets an envelope, Shop a bag, Blog / News a newspaper, Pricing a dollar sign and Book / Events a calendar. The home page link gets a house; anything else gets a plain link icon.

The current page has `aria-current="page"`. The current page or section is marked with both colour and a bar, so it never relies on colour alone.

## Behaviour

- **Markup:** `<nav class="umbfy-dock …" aria-label="Quick links" data-umbfy-dock>` comes straight after `</header>`. A header hidden on scroll therefore never moves the dock.
- **Menu:** the dock's Menu entry is a second toggle for the same phone menu (`umbfy-mobile-nav.js`).
  - Both toggles report `aria-expanded`.
  - Esc closes the menu, and focus returns to the toggle that opened it.
  - Growing to a desktop width closes the menu only when no toggle is left on screen.
- **Space:** while the dock shows, the page keeps room for it at the bottom (`--umbfy-dock-offset`), and the cookie banner sits above it. It also respects the phone's safe area.
- **Stacking:** the dock sits below the header's stacking level, so the phone menu covers it.
- **Without JavaScript:** the dock's Menu entry is hidden and the header keeps its own button.
- **Print:** the dock is not printed.
- **Landing pages:** pages that hide the navigation show no dock.

## New icons

Menu, Info, Grid, Shopping bag and Newspaper are added to the icon set (Icon Picker and `umbfy-icons.css`).

## Schema (additive)

- **`showInDock` (True/False) and `dockLabel` (text):** added to Menu Item and Menu Link, in a Bottom Dock tab.
- **Menu Item `icon`:** installed again in that tab. 0.78 had retired it because the top bar never showed it; the dock does.
- **Header Design JSON:** new keys `dock`, `dockStyle`, `dockBackground`, `dockLabels`, `dockMenu`, `dockAction`, `dockItems`, `dockHideOnScroll`. Headers saved before 0.95 have none of them and render exactly as before.

## Verified

Checked on the test host (Harbor Physio), with the Header Style and with a custom Header Layout:

- **Every combination:** Bar, Floating with Frosted Glass and Header button, Brand with Icons only and Call, Dark on All screens with Labels only and Menu in both places, and Header only.
- **Screen sizes:** at phone, tablet and desktop, the dock shows and hides exactly at its breakpoints, and the header's button steps aside when it should.
- **Menu:** opens, Esc closes it, and focus returns to the dock.
- **Layout:** the footer clears the dock at the end of the page, and nothing overflows sideways.
- **Hide while scrolling down:** hides going down and comes back going up.
- **Regression:** the header and footer check across all 16 starter sites (with no dock) is unchanged.
