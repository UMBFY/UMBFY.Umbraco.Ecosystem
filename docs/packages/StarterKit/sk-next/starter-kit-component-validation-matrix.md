# Component Validation Matrix (SK-NEXT baseline)

**Baseline QA:** 0.37.0 CleanHost library — 30 components / 122 variants (see `QA-REPORT-0.37.0-COMPONENT-LIBRARY.md`).  
**This cycle (SK-NEXT-01):** catalogue/playground automation only — not a full re-run of every variant in CleanHost.

| Component | Variants | FE library | Unit/integration | Playground entry | Notes |
| --- | --- | --- | --- | --- | --- |
| Header | 8 | Yes | Header* tests | Yes (site-scoped note) | |
| Navigation | 5 | Yes | Navigation* | Yes (site-scoped) | |
| Footer | 9 | Yes | Footer* | Yes (site-scoped) | |
| Branding | 1 | Yes | Foundation | Yes (site-scoped) | |
| Hero | 7 | Yes | Foundation / schema | Yes + preview | Video sample often empty without media |
| Section Container | 1 | Yes | Site Builder | Yes (site-scoped) | |
| Columns | 6 | Yes | Site Builder | Yes (site-scoped) | |
| Button Group | 2 | Yes | Foundation | Yes (site-scoped) | |
| Social Links | 1 | Yes | Foundation | Yes (site-scoped) | |
| Breadcrumbs | 1 | Yes | Foundation | Yes (site-scoped) | |
| Text Section | 2 | Yes | Framework | Yes + preview | |
| Feature Grid | 5 | Yes | Marketing | Yes + preview | |
| Card Grid | 6 | Yes | Marketing | Yes + preview | |
| Content + Media | 5 | Yes | Marketing | Yes + preview | |
| CTA Banner | 5 | Yes | Marketing | Yes + preview | |
| FAQ | 4 | Yes | Marketing | Yes + preview | |
| Testimonials | 5 | Yes | Marketing | Yes + preview | |
| Statistics | 4 | Yes | Marketing | Yes + preview | |
| Logo Cloud | 4 | Yes | Marketing | Yes + preview | |
| Pricing | 4 | Yes | Marketing | Yes + preview (Commerce) | |
| Image Gallery | 4 | Yes | Marketing | Yes + preview | |
| Icon List | 4 | Yes | Marketing | Yes + preview | |
| Related Content | 2 | Yes | Marketing | Yes + preview | Kit may pass obsolete `items` |
| Video Embed | 2 | Yes | Marketing allow-list | Yes + preview | |
| Tabs | 2 | Yes | Marketing | Yes + preview | |
| Team | 5 | Yes | Marketing | Yes + preview | |
| Process | 5 | Yes | Marketing | Yes + preview | |
| Countdown | 4 | Yes | Marketing | Yes + preview | |
| Schedule | 4 | Yes | Marketing | Yes + preview | |
| Case Studies | 5 | Yes | Marketing | Yes + preview | |
| Contact Form | — | Kit | StarterSites / forms | Utility entry | Unregistered |
| Newsletter | — | Kit | Newsletter* | Utility entry | Unregistered |
| Image / Spacer | — | Site Builder | SiteBuilderTests | Utility entries | Unregistered |
| Maps | — | — | — | Planned entry | SK-NEXT-03 |

**Do not mark CleanHost 17/18 revalidation as passed for this PR** — not executed in SK-NEXT-01.
