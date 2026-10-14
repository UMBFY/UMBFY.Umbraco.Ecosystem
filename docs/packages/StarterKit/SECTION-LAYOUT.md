# Section Layout (Container & Columns)

## Section Container

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.section-container` |
| Settings alias | `umbfySectionSettings` |
| Purpose | Reusable section wrapper |

### Settings

Background, container width, vertical/horizontal spacing, text/vertical alignment, optional anchor ID, optional border/radius/shadow, responsive behavior — via SK-03 section appearance contracts (no second serializer).

### Nesting

Bounded nesting only; unbounded recursive layouts are rejected by validation rules.

## Columns

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.columns` |
| Settings alias | `umbfyTwoColumnsSettings` / `umbfyThreeColumnsSettings` (the SK-06 `umbfyColumnsSettings` element was never used and is removed in 0.25.0) |
| Purpose | Responsive multi-column layout |

### Layouts

| Variant id | Grid template |
| --- | --- |
| `one` | `1fr` |
| `two-equal` | `1fr 1fr` (default) |
| `thirty-seventy` | `3fr 7fr` |
| `seventy-thirty` | `7fr 3fr` |
| `three-equal` | `1fr 1fr 1fr` |
| `four-equal` | `1fr 1fr 1fr 1fr` |

### Settings

Column gap, vertical/horizontal alignment, mobile stacking order, responsive visibility, container width. CSS Grid/Flexbox classes — not large per-instance inline styles.

### Block Grid

Integrates with Umbraco Block Grid areas where provisioned. Child restrictions follow schema installer configuration.
