# Page layout in the UMBFY section

Every page in the UMBFY section looks the same, whichever package it comes from. Packages do not share code for this
(ADR-0005), so each keeps its own small copy of these rules.

| Part | Rule |
| --- | --- |
| Width | `max-width: 80rem`, in the middle, `padding: var(--uui-size-space-6)`, `gap: var(--uui-size-space-5)` between rows |
| Background | the section's own (`--uui-color-background`); content stands in `uui-box` |
| Title | one `h1` in `--uui-type-h3-size`, with the same words as the link in the side navigation |
| Description | one line, `--uui-color-text-alt`, at most `48rem` wide |
| Actions | on the right of the title; at most one `look="primary"`, no `color`, except `danger` for deleting. Other buttons on the background are `outline` (`secondary` cannot be seen there), inside a box `secondary` |
| Figures | a tile with a small label, a large number and an optional detail; border `--uui-color-divider-standalone`, no icon |
| A page inside a page | the title and description change, with **Back** as the action |
| Brand | none: no logo, package version, "Powered by" or "UMBFY …" in titles. The logo stands once, above the side navigation |

UMBFY is named where it matters who is meant: what is sent to UMBFY, and the UMBFY account.

Where the rules are: Hub `ui/page.ts` and `ui/umbfy-hub-header.element.ts`, Content Studio `ui/page.ts`, Environment Manager
`ui/shared-styles.ts` and `ui/page-header.element.ts`, Content Guard `ui/umbfy-package-header.element.ts`, Property Rules
`dashboards/overview.element.ts`. The Starter Kit's tabs in Content follow the same rules.
