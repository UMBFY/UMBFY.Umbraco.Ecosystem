# Header

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.header` |
| Settings alias | `umbfyHeaderSettings` |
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
| `standard` | Logo left, nav center/right, CTA |
| `centered` | Centered navigation |
| `split` | Split layout |
| `minimal` | Compact chrome |

## Settings

- Variant, logo size, header height preset
- Container width, background / text tokens
- Sticky, transparent, CTA visibility
- Alignment / spacing via appearance inheritance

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
