# Navigation

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.navigation` |
| Content / settings | `umbfyMenu` (Menu node in the Navigation folder, or Site Settings › Header & Menu) |
| Purpose | Reusable nav model + renderer for Header, Footer groups, and mobile drawer |

## Model

- `NavigationItem` — label, `UmbfyLinkInput`, optional children, visibility, icon
- `ResolvedNavigation` / `ResolvedNavigationItem` — validated tree with active flags
- `INavigationResolver` — depth cap, unsafe scheme rejection, empty label drop

## Supported link types

Internal, external, and nested items via existing `UmbfyLink` contracts. Prefer content references over absolute URLs for internal destinations.

## Display variants

| Variant | Status |
| --- | --- |
| Horizontal | Implemented |
| Dropdown / nested | Implemented: disclosure buttons (`aria-expanded`), keyboard, touch and hover |
| Mega menu | Implemented (Menu nodes, 0.14.0, see [MENUS-HEADERS-FOOTERS.md](./MENUS-HEADERS-FOOTERS.md)) |
| Vertical | Implemented (footer / mobile) |
| Mobile drawer | Implemented (see [MOBILE-NAVIGATION.md](./MOBILE-NAVIGATION.md)) |

## Validation

- Circular / excessive depth truncated (`maxDepth`)
- Empty labels dropped
- Unsafe URI schemes (`javascript:`, etc.) rejected
- Unpublished destinations do not emit broken anchors

## Multilingual

Culture-aware published URLs and names via Umbraco published content APIs when wired to content trees. Do not mix unrelated site cultures.

## Accessibility

Semantic lists, current-page indication (`aria-current`), disclosure buttons for dropdowns, Escape to close, focus return. See [MENUS-HEADERS-FOOTERS.md](./MENUS-HEADERS-FOOTERS.md) § 5.
