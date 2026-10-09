# Footer

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.footer` |
| Settings alias | `umbfyFooterSettings` |
| Purpose | Site-scoped footer with brand, link groups, social, legal, copyright |
| Scope | Site-scoped (not Block Grid) |

## Content

- Logo / brand text fallback
- Short description (optional)
- Editor-managed link groups (`FooterLinkGroup`)
- Social links
- Contact text
- Legal links / copyright
- Optional footer CTA

## Variants

| Id | Description |
| --- | --- |
| `simple` | Single column |
| `multi-column` | Link groups in columns (default) |
| `centered` | Centered stack |
| `compact` | Condensed legal bar |

## Appearance

Background / text tokens, container width, spacing, responsive stacking. Theme-driven; no hardcoded company details.

## Defaults

`FooterConfiguration.CreateDefault()` — `multi-column` with Product / Company demo groups.

## Accessibility

`<footer>` landmark, accessible link text, social links with `noopener noreferrer` when opening new tabs.

## Example

`BuildFooterAsync` + `FoundationMarkupRenderer.RenderFooter`.
