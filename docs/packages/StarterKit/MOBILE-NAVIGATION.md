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
