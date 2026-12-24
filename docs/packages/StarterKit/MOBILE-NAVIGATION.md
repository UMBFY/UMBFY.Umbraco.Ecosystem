# Mobile Navigation

Vanilla JavaScript drawer for Header primary navigation. No SPA framework.

## Asset

- Script: `Client/public/umbfy-mobile-nav.js` → App_Plugins
- Markup hooks: `data-umbfy-nav-toggle`, `data-umbfy-mobile-nav` / `umbfy-mobile-nav`

## Behavior

- Open / close toggle
- Nested navigation retained in drawer
- Escape key closes
- Dropdowns become an accordion (the branch of the current page starts open); focus stays inside the open drawer
- Focus returns to toggle on close
- Scroll-lock while open (where appropriate)
- Layouts (Header Design, 0.19): side drawer and full screen are modal dialogs; "under the header" is a
  non-modal region (no focus trap or scroll lock; a click outside closes it)
- The toggle's hidden label switches between "Open menu" and "Close menu"
- Growing to the desktop layout closes the menu
- ARIA expanded / controls on toggle
- Works with multiple components on the page (event delegation / isolated selectors)

## Responsive

Activated by CSS breakpoint classes from the theme / Header layout. Desktop horizontal nav remains available at larger viewports.

## Accessibility

- Accessible menu labels
- Keyboard operable
- Visible focus
- Does not trap focus incorrectly after close

## Testing

Unit markup asserts toggle hooks. Browser verification covers open/close and Escape. Authenticated backoffice Block Grid editing is a separate release gate (Hero); mobile nav is frontend-only.

### Automated acceptance (#270)

`tests/qa/suites/18-phone-menu.spec.mjs` runs at 390 x 844 on Umbraco 18 and 17 and proves the behaviour a
markup test cannot:

- the burger reports `aria-expanded` and `aria-controls`, and the panel it names is a `role="dialog"`
  `aria-modal="true"` drawer;
- Tab wraps inside the open drawer in both directions, so focus never reaches the page behind it;
- `html.umbfy-nav-open` holds the page still while the drawer is open;
- Escape closes the drawer and focus returns to the control that opened it — the header button or the dock's
  Menu entry, whichever it was;
- a submenu inside the drawer is a disclosure (`aria-expanded`, children hidden until asked for);
- the bottom dock, turned on by writing `headerDesign` through the management API and put back afterwards,
  renders its `aria-label`, takes its entries from the website's own menu (never a second set), keeps each
  label inside its own column at 390px, reserves room below the page with `--umbfy-dock-reserve`, and drives
  the one `#umbfy-mobile-nav` panel from both toggles;
- a dock set to `phone` is not on screen at 1440px.

Fixed while proving it: five dock entries at 390px overlapped, because the dock button kept its min-content
width. `.umbfy-dock__link` now carries `min-width: 0; max-width: 100%`, so a long entry name is cut with an
ellipsis in its own column (measured: 16px of overlap before, none after). The suite measures the labels'
boxes, so the regression cannot come back unnoticed.
