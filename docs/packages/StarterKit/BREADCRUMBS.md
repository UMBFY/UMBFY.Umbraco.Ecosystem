# Breadcrumbs

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.breadcrumbs` |
| Alias | `umbfyBreadcrumbs` |
| Purpose | Minimal trail from published content hierarchy |

## Source

Published content ancestors from site root, with optional excluded ancestors. Localized names and URLs when culture-aware content is available.

## Behavior

- Correct order root → current
- Current page indicated (`aria-current="page"`); no self-link on current
- Hidden / inaccessible ancestors omitted
- Global visibility policy configurable by host

## Structured data

Optional safe BreadcrumbList JSON-LD via `IBreadcrumbBuilder` (`includeStructuredData: true`). No arbitrary editor-authored JSON-LD.

## Accessibility

Navigation landmark (`<nav aria-label="Breadcrumb">`), ordered list semantics.
