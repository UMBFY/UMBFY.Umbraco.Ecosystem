# Schema audit: every field does something (0.25.0, SK-10)

0.25.0 checks every field the package installs (474 properties on 79 content types) against the code
that renders it.

- Nothing an editor can fill in is ignored any more.
- Fields and element types that nothing used are removed.
- Choices that changed nothing (variants, text styles, gaps) now have a visible effect.

Upgrades are automatic. Administrators can check them, and run them again, under
**Content › Starter Sites › Installation** (§ 4).

## 1. Removed (nothing used them)

| What | Where it was | Why it goes |
| --- | --- | --- |
| `umbfyHeaderSettings`, `umbfyFooterSettings`, `umbfyColumnsSettings` | Element types (SK-06) | Never offered in a Block Grid, picker or composition. Headers and footers are configured on Header/Footer nodes and in Site Settings; columns use Two/Three Columns |
| `umbfySiteSettings` | Element type (SK-06) | Replaced by Site Settings (`umbfySiteConfig`) in 0.13 |
| Card Grid › **Data Source** | `umbfyCardGrid.dataSource` | Never read; cards come from **Items** |
| Button › **Color Token** | `umbfyButton.colorToken` | Never rendered. The button's **Style** (primary, secondary, outline, …) sets its colours |
| Card Grid Settings › **Equal Height** | `umbfyCardGridSettings.equalHeight` | Cards in a row always share its height, so the switch changed nothing |
| Menu Item › **Description**, **Icon** | `umbfyMenuItem` (top-level entries) | Only shown for links inside a dropdown or mega menu. **Menu Sub Item** keeps both, and there they show |

**Safe removal** (`StarterKitSchemaRetirement`):

- An element type is removed only when nothing references it:
  - it is not used as a composition and has no content;
  - no data type configuration mentions its key;
  - no stored value mentions its key.
- A field is removed only when it holds no value. For document types this is checked in the property data.
  For element types the stored Block List/Grid JSON is parsed, and only blocks of that element type count.
- Anything still in use is kept. It is listed as `retire-kept:…` in the upgrade notes and checked again on
  the next upgrade.
- Keys and aliases are never reused.

## 2. Fields that were read but never shown, now shown

| Component | Field | Now |
| --- | --- | --- |
| Testimonials | **Rating** (1–5) | Stars above the quote, announced as "Rated 4 out of 5" |
| Testimonials | **Avatar** | Round photo next to the name |
| Pricing | Plan **Description** | Under the price |
| Card Grid | Card **Badge** | Above the card's eyebrow and title |
| Icon List | Item **Badge** | Next to the title (it already showed in Feature Grid) |
| Call to Action | **Media** | Below the buttons. With **Split**, beside the text; with **Full Background**, behind it with a dark overlay |
| Image Gallery | **Open in Lightbox** (0.92; was "Open Images Full Size", before that "Enable Lightbox") | A click shows the image in an accessible modal (`umbfy-lightbox.js`); without JavaScript the link opens a resized version |
| Video | **Poster** | Shown with a play button. The player (YouTube/Vimeo) loads only when the visitor presses play. No script, no third-party request before that |

Existing sites change only where these fields hold content. On the 17 validation sites (243 pages):

- 189 pages are byte-identical;
- the other 54 differ only by the testimonial stars and avatars and the pricing descriptions that the
  kits had always stored.

## 3. Choices that changed nothing, now working

Every option listed here emitted a CSS class with no style rule. Each now has one.

| Component | Variant(s) now styled |
| --- | --- |
| Feature Grid | Minimal |
| Card Grid | Featured (first card spans 2 × 2) |
| Related Content | Compact |
| Call to Action | Split, Full Background |
| FAQ | List, Two Columns, Cards, Minimal, Side by Side, Numbered (0.86) |
| Testimonials | Single, Highlighted, Featured Card, Carousel (scroll-snap row, keyboard-focusable) |
| Statistics | Inline, Cards, Highlighted |
| Logo Cloud | Static Grid, Inline Row (one row from tablets up), Bordered, Muted |
| Pricing | Cards, Spotlight, Comparison Table, List, Single Plan, Minimal (0.85) |
| Image Gallery | Masonry, Featured, Carousel |
| Icon List | Vertical, Two Column, Inline (chips), Checklist (✓ markers) |
| Video | Contained |
| Tabs | Underline, Side Tabs, Pills, Boxed, Segmented (0.86) |

**Other fixes:**

- **Text Style (Typography):** Heading 1–6, Body, Caption, Label and Button now set the text size. Before,
  only Display XL/L and Body Large/Small did.
- **Gap:** Comfortable and Extra Spacious now work on Feature and Card Grids. Every gap option now also
  applies to Testimonials, Statistics, Pricing, Gallery and Icon List.
- **Content + Media › Media Width "Full":** the media takes the whole row.

All 42 choices were verified in Chromium: the computed layout differs from the component's default. Across
678 page loads (226 pages × desktop, tablet, phone) there was no horizontal overflow, and CLS stayed ≤ 0.036.

## 4. Upgrading, and "my content structure didn't change"

On the first start of 0.25.0 (schema `starter-kit-site-builder-v13`), the scheduling server:

- adds what is new and relabels a field;
- removes what § 1 lists (if unused);
- re-checks the Navigation and Designs folders.

Requests get 503 + `Retry-After` for the few seconds this takes, as in 0.23.

**Content › Starter Sites › Installation** (administrators only) shows:

- the package version and the stored structure version;
- whether Global Configuration is organised;
- the server role, and whether automatic upgrades are on;
- the last upgrade, with its notes.

| The tab says | Cause | Fix |
| --- | --- | --- |
| "from an earlier version (…v12)" + "Automatic upgrades are switched off" | `UMBFY:StarterKit:AutoInstallComponentSchema` is `false` | Press **Run upgrade now** after each package update, or turn the setting back on |
| "This server is a load-balanced front-end (Subscriber)" | Schema changes only run on the scheduling server | Open the backoffice on the scheduling server and run it there |
| "The last upgrade did not finish" + notes | An error during the upgrade (details in the log) | Fix the cause and press **Run upgrade now** |
| Package version older than expected | The site still runs an older package | Update the NuGet package and restart |

**Run upgrade now** (`POST …/starter-sites/schema-status/upgrade`):

- Runs the full upgrade again: schema, removal, the website settings move and folder organisation.
  Every step is idempotent.
- The site answers 503 for its duration: 1–4 s on the validation database.
- Editors get 403 on both endpoints and don't see the tab.

**Validated:**

- A 0.24 database started with automatic upgrades off. The tab reported "v12" and why it had not been
  upgraded. One click upgraded it to v13 in 3.4 s and removed the four element types. The site answered
  503 for those seconds and 200 afterwards.
- The automatic upgrade of the same database: 503 for about 3 s, then every page served.
