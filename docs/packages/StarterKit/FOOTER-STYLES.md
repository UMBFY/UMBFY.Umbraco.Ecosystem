# Footer layouts and Footer Design (0.21.0, SK-08.4.5)

Footers are configured on **Footer** nodes in a website's **Navigation** folder; the website uses the one picked
under Settings › Footer › **Website Footer** (0.32.0), and a page can pick another on its Layout tab.

- **Footer Style** picks a layout.
- **Footer Design** fine-tunes it.
- **Custom Footer Layout** (0.28.0) builds the footer from rows of blocks instead; see [FOOTER-BUILDER.md](./FOOTER-BUILDER.md).

All layouts render from the same footer content (link columns, contact details, social links, legal
links, call to action), so switching layouts never means re-entering content.

## 1. Footer Styles (layouts)

The four original styles (Simple, Multi-column, Centered, Compact) are unchanged. They show every part,
exactly as before. Five layouts are new:

| Style (id) | Shows | Look |
| --- | --- | --- |
| Corporate (`corporate`) | Logo, link columns, contact column, social links, legal bar | Brand column beside the links; the copyright and legal links sit in a tinted bar |
| Agency (`agency`) | The call to action as a large statement, a prominent email and phone, service links (columns), social links | Big display type; the statement replaces the call-to-action band |
| Minimal (`minimal`) | Copyright and essential links | One quiet row. Essential links are the legal links, or the first link column when there are none (up to 5) |
| Product (`product`) | Logo, link columns (products, documentation, support), optional newsletter signup, social links | Brand beside the columns; the signup is a panel under them |
| Campaign (`campaign`) | Call to action, logo, compact legal information (up to 3 legal links) | Conversion-focused: the call to action is a brand-coloured band; no columns or social links to leak visitors |

Contact details: Agency shows email and phone as large links. Minimal and Campaign leave contact details
out. The others show the contact column when **Show Contact Details** is on.

## 2. Footer Design (`footerDesign`)

The value is a small JSON object of choices, edited with the **Footer Designer** (`Umbraco.Plain.Json`).

- Unknown options and values are dropped on read (`FooterDesign.Parse`).
- Every option starts on **Default**, which keeps the style as designed.
- A Footer node's design replaces the website's, like the rest of a Footer node.

| Option | Choices | Effect |
| --- | --- | --- |
| `columns` | `2`, `3`, `4`, `5` | Link columns per row on desktop (Default: as many as fit) |
| `columnGap` | `tight`, `standard`, `loose` | Space between columns |
| `width` | `standard`, `wide`, `full` | Content width: 64 rem, 80 rem (default) or the full window |
| `spacing` | `compact`, `standard`, `spacious` | Space above and below: 2 / 3 / 5 rem |
| `background` | `dark`, `light`, `subtle`, `brand` | Dark is the theme's inverse surface (default). Light and Soft grey show the logo in its own colours. On Brand, the primary button inverts |
| `logo` | `original`, `white` | The logo on dark and brand footers. Default: the **Logo for Dark Backgrounds** (Company tab) if the site has one, otherwise the logo turned white. Its own colours keeps the main logo as is; White always turns it white |
| `text` | `soft`, `standard`, `strong` | Link and column-title contrast |
| `divider` | `none`, `line`, `thick`, `dashed` | Line above the copyright |
| `border` | `none`, `line`, `accent` | Top edge of the footer (accent = brand colour) |
| `shape` | `square`, `rounded`, `floating` | Edge to edge, rounded top corners, or an inset floating card |
| `headings` | `caps`, `plain`, `large` | Column titles: small capitals (default), plain, or large |
| `cta` | `band`, `card`, `brand`, `inline` | The call to action as a light band, a card, a brand-coloured band, or a big statement inside the footer (Agency's default) |
| `social` | `outline`, `filled`, `text` | Social link style |
| `stacking` | `stack`, `two`, `center` | Link columns on phones: one per row, two per row, or stacked and centred |

## 3. Newsletter signup

**Newsletter Signup** (`footerNewsletter`) holds one SK-09 Newsletter Signup block. It has the same
fields as the block on pages: heading, intro, name fields, consent, messages, and optionally its own list.

- **It only renders when it works.** The form appears when the website's list (Website Settings ›
  Marketing) or the block's own list points to a connection configured on the server. Otherwise it is
  left out entirely: never a fake form. In preview, editors see why.
- It is shown in every style except Minimal, Campaign and Compact.
- It posts to the same endpoint, with the same spam protection: signed timing token, honeypot, rate limit
  and the provider's double opt-in.
- The form also sends the key of the node holding it (`_source`). The server accepts it only when that
  node is the page's own Website Settings or Global Defaults, or a Footer node under them, so a post can't
  borrow another site's list.

## 4. How it renders

- `FoundationMarkupRenderer.RenderFooter` renders one footer. `FooterLayouts` decides which parts a
  layout shows. The markup of the four original styles is unchanged.
- Footer Design adds `umbfy-footer--{option}-{value}` classes, only for choices that were made.
- Those classes set `--umbfy-footer-*` variables: `bg`, `fg`, `py`, `gap`, `cols`, `divider`,
  `logo-filter`, `link-opacity`, and the `heading-*` variables.
- The base footer rules read these variables, falling back to their previous values.
- Footers without choices compute identically: verified against 0.20.0 on 7 starter sites, and for the
  four original styles with a call to action.

## 5. Accessibility

- One `<footer>` landmark per page. Link columns are `<nav>` regions named by their titles; the legal
  links are a `<nav>` named "Legal" (or after the column used for Minimal's essential links).
- Contact details use `<address>`, `mailto:` and `tel:` links.
- Every link is reachable with Tab and shows a focus ring.
- The newsletter form keeps its labels, error messages and live status region.
- Light backgrounds switch the text to the theme's primary text colour. On the brand background, the
  primary button inverts so it stays visible.
