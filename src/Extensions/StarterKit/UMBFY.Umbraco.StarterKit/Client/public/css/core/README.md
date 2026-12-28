# Core layout CSS (THEME-R08)

Theme-agnostic structural styles. Runtime sites still load the bundled
`umbfy-site.css` (copied from `Client/public/umbfy-site.css`) as the layout
chrome entry. That file already uses design tokens (`var(--umbfy-*)`) with
neutral fallbacks — no brand colours are hard-coded.

Generated theme CSS (tokens, Content/Button/Section styles, Header/Footer
palettes) is published under the asset pipeline `themes/` prefix with a
content hash — see `docs/packages/StarterKit/theme-engine/theme-css-generation.md`.

| File | Role |
| --- | --- |
| `reset.css` | Box model, body/site base, focus, headings |
| `layout.css` | Containers, widths, section header scaffolding |
| `grid.css` | Grid / columns helpers |
| `component-layouts.css` | Header, footer, button structure (structure only) |
| `index.css` | Imports the four modules (optional alternate entry) |

Do not put named theme colours or preset fills in these files — those belong
in compiled theme ExtraCss / token CSS.
