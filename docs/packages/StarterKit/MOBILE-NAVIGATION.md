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
