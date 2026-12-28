# Component Accessibility

Mandatory coverage for SK-06 foundation components.

## Checklist

| Area | Expectation |
| --- | --- |
| Keyboard | All interactive controls operable |
| Focus | Visible indicator; manage drawer focus |
| Menus | Accessible toggle labels, Escape closes |
| Buttons vs links | Anchors for navigation; `<button>` for actions |
| Images | Meaningful alt; skip empty logo placeholders |
| Headings | Contextual levels (Hero not forced H1) |
| Zoom | Layout remains usable |
| Reduced motion | Respect `prefers-reduced-motion` in motion CSS |
| Contrast | Theme tokens must meet theme-defined contrast |
| Touch targets | Adequate size on mobile toggle / buttons |
| Landmarks | `header`, `footer`, `nav`, breadcrumb `nav` |

## Implementation notes

- Mobile nav: ARIA expanded/controls; no inline event handlers
- Social: accessible labels; safe external `rel`
- Breadcrumbs: `aria-current="page"`
- Tracking: inert metadata only — no injected third-party scripts
- Encoding: Razor / markup renderer encode untrusted text

## Validation

Unit markup assertions + browser keyboard/mobile checks. ARIA attributes alone are not claimed as certification.
