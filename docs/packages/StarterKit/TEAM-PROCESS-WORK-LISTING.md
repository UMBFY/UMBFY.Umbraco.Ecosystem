# Team, Process, Case Studies and Page Listing (0.91)

| Component | Content alias | Settings alias | Layout rule | Styles (ids unchanged) |
| --- | --- | --- | --- | --- |
| Team | `umbfyTeam` (items `umbfyTeamMember`) | `umbfyTeamSettings` | `TeamLayout` | grid, cards, featured, compact, circle, list, split |
| Process | `umbfyProcess` (items `umbfyStepItem`) | `umbfyProcessSettings` | `ProcessLayout` | numbered, horizontal, vertical, cards, icons, alternating, split |
| Case Studies | `umbfyCaseStudy` (items `umbfyCaseStudyItem`) | `umbfyCaseStudySettings` | `CaseStudyLayout` | grid, featured, alternating, compact, overlay, carousel |
| Page Listing | `umbfyRelatedContent` | `umbfyRelatedContentSettings` | `PageListingLayout` | standard, compact, list, featured, minimal |

All four render through `IMarketingMarkupRenderer` (the Razor partials only call it), need no script (the Case Studies
carousel uses the shared `umbfy-carousel.js` for its buttons) and support **Grid Layout** (columns, gap and alignment per
device) in their settings. Schema changes are additive; content saved before 0.91 renders in the same style.

## Team

| Style | Name | What it does |
| --- | --- | --- |
| `grid` | Grid (default) | Photo above name and role, in even columns. |
| `cards` | Cards | Each member on a card. |
| `featured` | Featured First | First member across the row, photo beside the bio (from tablets). |
| `compact` | Compact | Small photos, more per row, no bio. |
| `circle` | Round Photos | Round portraits above centred names. |
| `list` | List *(new)* | One member per row, photo beside the text; two columns on wide screens. |
| `split` | Side by Side *(new)* | Heading, introduction and buttons beside the members; after them on phones. |

New fields:

- **Buttons** (content), e.g. "Join the team".
- **Photo Shape** (settings, visual picker): Square (default), Portrait (4:5) or Round. Round Photos is always round.
- **Social Links** (member, up to 6). LinkedIn, X/Twitter, GitHub, Instagram, Facebook, YouTube, Bluesky, Dribbble and
  Behance are recognised from the address and labelled with their name. Email (`mailto:`), phone (`tel:`) and other sites
  show the link's own title (or "Email" / "Phone" / "Website"). Each link's accessible name is "*Member*: *Label*";
  unsafe links are dropped.

Photos use the image's real width and height and responsive `srcset`. A photo without its own alt text gets `alt=""`
(the name is right beside it) instead of repeating the name. Content's **Columns** now uses the column picker.

## Process

| Style | Name | What it does |
| --- | --- | --- |
| `numbered` | Numbered List (default) | Steps under each other with their number. |
| `horizontal` | Steps in a Row | Side by side joined by a line on desktops (up to 6 per row); two per row on tablets, one on phones. *(The line is new: the old description promised connectors that were never drawn.)* |
| `vertical` | Timeline | Steps on a vertical line with solid markers. |
| `cards` | Cards | Each step on a card, in columns. |
| `icons` | Icons | Icon tiles above each step, in columns. |
| `alternating` | Zigzag Timeline *(new)* | Steps alternate either side of a centre line; one line on the left on phones. |
| `split` | Side by Side *(new)* | Heading, introduction and buttons beside the steps. |

A step's icon replaces its number in the marker. A **Step Label** (e.g. "Week 1") replaces the number, or is shown above
the title when the step has an icon. New: **Buttons** (content), e.g. "Book a call". The list stays an `<ol>`, so screen
readers announce the step numbers.

## Case Studies

| Style | Name | What it does |
| --- | --- | --- |
| `grid` | Grid (default) | Project cards in even columns. |
| `featured` | Featured First | First project across the row, image beside the text. |
| `alternating` | Alternating Rows | One project per row, the image switching sides. |
| `compact` | Compact | Smaller tiles without the summary. |
| `overlay` | Text on Image | Category, title, client and result in white on a dark fade over the image. |
| `carousel` | Carousel *(new)* | A row that scrolls sideways (swipe, trackpad, keyboard); previous/next buttons appear with JavaScript. |

New:

- **Key Result** (project), e.g. "+42% online bookings", shown highlighted.
- **Buttons** (content), e.g. "See all our work".
- A project with a **Link** is clickable as a whole card (one link, on the title; the focus ring goes round the card).
- Images use their real size and responsive `srcset`.

## Page Listing

| Style | Name | What it does |
| --- | --- | --- |
| `standard` | Cards (default) | A card per page: image, date, title, excerpt. |
| `compact` | Compact Cards | Smaller cards with a short image. |
| `list` | List *(new)* | One page per row, a small image beside the date, title and excerpt. |
| `featured` | Featured First *(new)* | First page large (two rows on desktops), the rest beside and below it. |
| `minimal` | Titles Only *(new)* | Titles with dates, no images: sidebars and archives. |

Which pages:

- **List Pages Below** (`content`): the visible pages under a page (pages hidden from navigation, such as the 404 page,
  are skipped). When it has none, the page itself is listed.
- **Or Pick Pages** (`pages`, new): up to 24 hand-picked pages, shown in the picked order. When set, List Pages Below is
  ignored.
- The **current page is never listed**, so a listing on an article shows the other articles.
- **Order** (`sortOrder`, new): Automatic (default; newest first when every page has a date, else page order; picked
  pages keep their order), Newest first, Oldest first, Title (A–Z) or Page order. Pages without a date come after dated
  ones.
- **Number of Pages** (`maxItems`, 1–24, default 6).

Display: **Hide Images**, **Hide Dates**, **Hide Excerpts** (new switches; Titles Only never shows images) and
**Buttons** (new), e.g. "All news" linking to the news page. Dates are `<time datetime>` in the page's language.
The page title is the link (the whole card or row is clickable). The excerpt is the page's Article Excerpt, else
its Meta Description; the image is the Article Image, else the Social Image.

Caching: a publish anywhere in the site refreshes its cached pages, so listings show new pages straight away.
Hand-picked pages from **another** website refresh when that site publishes.

## Fixes in 0.91

- Featured First (Team) put the name, role and bio in the wrong grid cells. Members now have a body wrapper.
- Links that cannot be resolved (no label, unsafe scheme) rendered as `href=""`. Now they render as plain text
  (shared helper; affects every component using linked titles).
- Linked member names and project titles no longer turn link-blue; they keep the text colour and underline on hover,
  like card titles.
