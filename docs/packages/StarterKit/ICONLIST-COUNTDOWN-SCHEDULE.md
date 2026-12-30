# Icon List, Countdown and Schedule (0.93)

| Component | Content alias | Settings alias | Layout rule | Styles (ids unchanged) |
| --- | --- | --- | --- | --- |
| Icon List | `umbfyIconList` (items: shared Feature items) | `umbfyIconListSettings` | `IconListLayout` | vertical, two-column, inline, checklist, grid, divided, split |
| Countdown | `umbfyCountdown` | `umbfyCountdownSettings` | `CountdownLayout` | stacked, inline, cards, minimal, banner, split |
| Schedule | `umbfySchedule` (items `umbfyScheduleSession`) | `umbfyScheduleSettings` | `ScheduleLayout` | list, days, cards, compact, timeline |

All three render through `IMarketingMarkupRenderer` and now take **Buttons**.

- **Schema:** changes are additive, and content saved before 0.93 renders in the same style.
- **Selectors:** the stylesheet targets list modifiers (`umbfy-icon-list--grid`, `umbfy-countdown--banner`,
  `umbfy-schedule__list--timeline`) instead of the section's variant class. A style named by its display name
  therefore looks the same.

Accordion (FAQ) and Tabs were finished in 0.86. The only Tabs change here is the fix below.

## Icon List

| Style | Name | What it does |
| --- | --- | --- |
| `vertical` | List (default) | One item per row, icon beside the text. |
| `two-column` | Two Columns | Two columns (one on phones). |
| `inline` | Chips | Short items as rounded chips; descriptions hidden. |
| `checklist` | Checklist | A green tick instead of the item's icon. |
| `grid` | Icon Grid *(new)* | Icon above a centred title and text, in columns (3 by default). |
| `divided` | Divided Rows *(new)* | One item per row with a line between rows. |
| `split` | Side by Side *(new)* | Heading, introduction and buttons beside the items (sticky on desktops). |

New:

- **Icon Style** (settings, visual picker): Plain (default), Circle or Square, which puts the icon in a tinted shape.
  Checklist and Chips keep their own look.
  - The icon now sits in a `span.umbfy-icon-list__icon` wrapper. Icons are CSS masks painted in `currentColor`, so the
    tint has to be on the wrapper.
- **Grid Layout** (columns per device) for Two Columns and Icon Grid.
- **Buttons**.

Items are the shared Feature items (icon, title with optional link, badge, description). Their element type is
unchanged, so Feature Grid is unaffected.

## Countdown

| Style | Name | What it does |
| --- | --- | --- |
| `stacked` | Large Numbers (default) | Big numbers with labels underneath; heading and buttons centred. |
| `inline` | Inline | Smaller numbers with the label beside each. |
| `cards` | Cards | Each unit on a card. |
| `minimal` | Minimal | Numbers separated by colons; labels kept for screen readers. |
| `banner` | Banner *(new)* | One tinted strip: heading, description and buttons left, compact timer right (stacked on phones). |
| `split` | Side by Side *(new)* | Heading, description and buttons beside a large timer on cards. |

New fields:

- **Units:**
  - The choices are **Days to seconds** (default), **Days to minutes**, **Days and hours** and **Days only**
    (stored as `all`, `no-seconds`, `days-hours`, `days`).
  - The largest unit shown holds all the time above it (Days only: 12 days).
  - Every unit rounds down. While time is left the timer never reads all zeros: the smallest unit then shows 1 (the
    last day reads 1 day).
  - The server (`CountdownLayout.Split`) and `umbfy-countdown.js` use the same rule.
- **When It Ends:**

  | Choice | Result |
  | --- | --- |
  | Show the Expired message (default) | The message replaces the timer; with no message, zeros show. |
  | Hide the block | The script hides the section at the end; after that the block is not rendered at all. |
  | Show zeros | The timer stays on zeros. |

- **Buttons:** centred under the centred styles unless the section is aligned Start / End, and beside the timer in
  Banner and Side by Side.

Accessibility: the units list has `role="timer"`, which is not announced on every tick. A visually hidden "Ends
*date* UTC" line, with a `<time datetime>`, gives the end moment.

Fixed: when the timer ended with a message, the zeros stayed visible under it. The list's own `display` beat the
`hidden` attribute.

## Schedule

| Style | Name | What it does |
| --- | --- | --- |
| `list` | List (default) | Time beside each session. |
| `days` | Day Tabs (was "By Day") | One day at a time, with a tab per day (`umbfy-tabs.js`; arrow keys move between tabs). A single day shows no tabs. |
| `cards` | Cards | Each session on a card. |
| `compact` | Compact | Dense timetable without descriptions. |
| `timeline` | Timeline *(new)* | Sessions on a vertical line with a marker each; the time above the title. |

- **Days:**
  - In List, Cards, Compact and Timeline, sessions are grouped under a heading per **Day** when there is more than
    one day. Before 0.93 only By Day showed days at all.
  - Days keep the order they first appear in; names compare ignoring case and outer spaces.
- **Heading levels:** day headings are one level below the section heading, and session titles one level further
  (one level below the section when there are no day headings).
- **Day Tabs:** the tab list is labelled by the section heading, and each panel can take keyboard focus.
- **New session fields:** **Tag** (track or type, shown as a badge), **Location** and **Link** (the title links to it).
- **New section field:** **Buttons**.
- **Time:** stays free text ("9:30 – 10:30"). It is no longer wrapped in a `<time>` element, which needs a
  machine-readable value.

## Tabs (fix)

Tabs has rendered a **Description** under its heading since 0.86. Its **Intro Text Style** setting, retired in 0.70
when Tabs had no introduction, is installed again; Video got the same fix in 0.92. No headed block is left without
it.
