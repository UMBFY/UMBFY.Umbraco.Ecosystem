# Editor guide — building pages with the UMBFY Starter Kit

This guide is for the people who write and update the website. No code is needed.

## 1. Create the website (once)

1. In **Content**, click **+** next to "Content" and choose **Home (Website)**.
2. On the **Website** tab enter the **Site Name** and pick a **Logo** (SVG or PNG).
3. Optional: choose a **Theme** (colours and fonts). Leave it on *Inherit* to use the default.
4. Click **Save and publish**.

Everything you add below Home becomes part of this website. To run a second website, create another
**Home (Website)** at the root — it gets its own logo, menu, footer and theme.

## 2. Add pages

Click **+** next to Home (or any page) and choose **Page**. Pages appear in the main menu automatically,
in the order they appear in the tree (drag to reorder).

| You want to… | Do this |
| --- | --- |
| Hide a page from the menu but keep it online | Page → **Navigation** tab → **Hide From Menu** |
| Use a shorter name in the menu | Page → **Navigation** → **Menu Title** |
| Control the menu yourself | Home → **Header & Menu** → **Main Menu** (leave empty for automatic) |
| Improve how the page looks in Google / social media | Page → **SEO** tab (title, description, sharing image) |

## 3. Build a page from blocks

Open a page and click **Add section or block** under *Page Content*. Blocks are grouped:

| Group | Blocks | Use it for |
| --- | --- | --- |
| Layout | Section, Two Columns, Three Columns, Spacer | Backgrounds and putting blocks side by side |
| Heroes | Hero | The big banner at the top of a page |
| Content | Text, Text + Image, Image, FAQ, Tabs | Everyday content |
| Features & Lists | Features, Icon List, Cards, Page Listing | Services, benefits, latest news |
| Social Proof | Testimonials, Statistics, Logos | Building trust |
| Conversion | Call to Action, Pricing | Getting visitors to act |
| Media | Gallery, Video | Images and YouTube/Vimeo |

Tips:

- **Start with a Hero.** Pages without one automatically show the page name as a title.
- **Side by side:** add *Two Columns* (or *Three Columns*), then add blocks inside each column.
  Columns stack on phones. Use *Right column first on mobile* when the right column holds an image.
- **Coloured band:** add a *Section*, give it a Background, and put blocks inside it.
- **Latest news / blog:** add *Page Listing* and pick the parent page (e.g. "Insights"). Its pages
  are listed automatically with their *Sharing Image* and *Description* (SEO tab).

Each block has two parts: **Content** (what it says) and **Settings** (how it looks — the cog icon).

## 4. Make it look right (Settings)

| Setting | What it does |
| --- | --- |
| **Style** | Pick the card that looks closest to what you want (e.g. *Split — Text Left*, *Bordered*). |
| **Background** | *Theme colour* (recommended), a custom colour, or an image from the media library. Text turns light automatically on dark backgrounds. |
| **Spacing** | How much space above and below the block. |
| **Width & Alignment** | Narrow / wide content and left / centred text. |
| **Visibility** | Show or hide the block on phones, tablets and desktops. |
| **Anchor Id** (Advanced) | Link straight to the block, e.g. `pricing` → `yoursite.com/page#pricing`. |
| **Hide This Block** (Advanced) | Temporarily remove the block from the website without deleting it. |

## 5. Buttons, icons and links

- **Buttons:** pick a page, a URL or a file, then choose the button style (primary, outline …).
- **Icons:** click *Choose icon*, search ("phone", "fast", "secure") and pick one.
- **Links** that open another website should be set to open in a new tab.

## 6. Header and footer (Home node)

| Tab | Fields |
| --- | --- |
| Website | Site Name, Logo, Logo Description, Theme, Show Breadcrumbs |
| Header & Menu | Header Style, Sticky Header, Main Menu, Header Buttons (e.g. "Contact us") |
| Footer | Footer Style, Footer Link Columns, Social Links, Copyright (`{year}` = current year) |

## 7. Preview before publishing

Use **Save and preview**. In preview the site shows yellow notes for anything that will not appear on
the live site (for example an empty block, or a block you hid) — these notes are never shown to visitors.

## 8. Good practice

- Always fill in **Alternative Text** for images that carry meaning.
- Keep page titles under ~60 characters and descriptions under ~155 characters.
- Prefer theme colours over custom colours so the site stays consistent when the theme changes.
- Only use testimonials and logos you have permission to publish.
