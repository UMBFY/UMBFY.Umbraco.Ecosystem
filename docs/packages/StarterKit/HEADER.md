# Header

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.header` |
| Configured on | Header nodes (Global Configuration › Navigation), picked by Site Settings › Header & Menu › Website Header (0.32.0). The SK-06 `umbfyHeaderSettings` element was never used and is removed in 0.25.0 |
| Category | Navigation and global |
| Purpose | Site chrome: brand, primary nav, CTA, mobile toggle |
| Scope | Site-scoped (not Block Grid) |

## Features

- Primary / alternate logo via `BrandIdentity`
- Primary navigation with active / ancestor state
- Optional header CTA button group
- Sticky and transparent options
- Theme background and text tokens
- Mobile navigation trigger (`data-umbfy-nav-toggle`)

## Variants

| Id | Description |
| --- | --- |
| `standard` | Classic: logo left, nav right, CTA |
| `floating` | Floating rounded bar with shadow (0.19) |
| `centered` | Centered navigation |
| `split` | Split layout (logo centred) |
| `minimal` | Compact, up to four entries, one button |
| `overlay` | Transparent over the opening Hero (0.19) |
| `landing` | Logo and buttons only |

Site headers are configured on Website Settings and Header nodes; see [HEADER-STYLES.md](./HEADER-STYLES.md)
for styles and the Header Design options.

## Settings

- Header Style (variant), Sticky, Transparent Over Hero, Menu, Header Buttons, Top Bar
- Header Design (0.19, refined 0.74): width, height, padding, logo and menu position, menu gap, button position,
  initial / scrolled appearance (including Frosted and Dark Glass), border, radius, shadow, offset,
  scroll behaviour, phone menu layout — see [HEADER-APPEARANCE.md](./HEADER-APPEARANCE.md)

## Defaults

`HeaderConfiguration.CreateDefault()` — `standard`, sticky, CTA visible.

## Theme integration

Uses active theme CSS scope attribute and design tokens. No hardcoded Corporate colors.

## Responsive

Collapses navigation into mobile drawer below breakpoint; toggle remains keyboard-accessible.

## Accessibility

- Landmark `<header>`
- Accessible mobile toggle label
- Focusable nav links; no empty nonfunctional buttons
- Visible focus; RTL adds `rtl` class using logical CSS where possible

## Example

CleanHost demo via `IFoundationComponentRenderer.BuildHeaderAsync` and `/__umbfy/validation/foundation-components/smoke`.
