# Editor guide — building pages with the UMBFY Starter Kit

This guide is for the people who write and update the website. No code is needed.

## 1. Create the website (once)

**Fastest: start from a ready-made site.** Go to **Content › Starter Sites** (the tab above the content
area) and:

1. Pick a starting point — *Agency*, *SaaS*, *Local Business*, *Consultant* or *Blank*. Each one comes with
   all its pages, texts, images, menu, footer and a contact form.
2. Pick a theme (colours and fonts). The preview updates as you click.
3. Type your site name. Leave *Domain* empty while you build the site.
4. Click **Create website**, then **Open in Content**.

Then replace the logo (**Global Configuration › your site › Company › Logo**), the images and the texts —
everything is a normal page you can edit. Set **Global Configuration › your site › Website › Form Notification
Email** so contact form messages reach you.

**Or build it yourself:**

1. In **Content**, click **+** next to "Content" and choose **Home (Website)**. Give it the site's name.
2. Click **Save and publish**. The site's own settings, with their **Navigation** and **Designs** folders and a ready-to-use
   **Website header** and **Website footer**, are created automatically (you see a message), under **Content › Global Configuration**.
3. Open those settings: enter the **Site Name**, pick a **Logo** (SVG or PNG) and optionally a **Theme**,
   then **Save and publish**.

Everything you add below Home becomes part of this website. To run a second website, create another
**Home (Website)** at the root — it gets its own settings, so its own logo, menu, footer and theme.

To start a new website from an existing one, use **Content › Starter Sites › Clone a website**
(administrators). The copy gets its own pages, settings, menus and themes, its own domains and,
optionally, a "{Site} Editors" group whose users can only edit that website. See
[SITE-PROVISIONING.md](./SITE-PROVISIONING.md).

Administrators can check that the content structure matches the installed package under
**UMBFY › Starter Kit › Installation**. If it doesn't, the page says why and offers **Run upgrade now**.
See [SCHEMA-AUDIT.md](./SCHEMA-AUDIT.md).

## 2. Add pages

Click **+** next to Home (or any page) and choose **Page** — or **Article** for blog posts and news
(date, author, summary, header image and text). Pages appear in the main menu automatically,
in the order they appear in the tree (drag to reorder).

| You want to… | Do this |
| --- | --- |
| Hide a page from the menu but keep it online | Page → **Navigation** tab → **Hide From Menu** |
| Use a shorter name in the menu | Page → **Navigation** → **Menu Title** |
| Control the menu yourself | Global Configuration → your site → **Navigation** → **Website header** → **Menu** (leave empty for automatic) |
| Improve how the page looks in Google / social media | Page → **SEO** tab (title, description, sharing image) |

## 3. Build a page from blocks

Open a page and click **Add section or block** under *Page Content*. Each block has a picture of how it is laid out,
and the blocks are grouped:

| Group | Blocks | Use it for |
| --- | --- | --- |
| Layout | Section, Two Columns, Three Columns, Spacer | Backgrounds and putting blocks side by side |
| Heroes | Hero | The big banner at the top of a page |
| Content | Text, Text + Image, Image, FAQ, Tabs | Everyday content |
| Features & Lists | Features, Icon List, Cards, Page Listing | Services, benefits, latest news |
| Social Proof | Testimonials, Statistics, Logos | Building trust |
| Conversion | Call to Action, Pricing, Contact Form | Getting visitors to act |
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
| **Visibility** (Responsive) | Show or hide the block on phones, tablets and desktops. |
| **Hide This Block** (Responsive) | Temporarily remove the block from every screen without deleting it. |
| **Anchor Id** (Advanced) | Link straight to the block, e.g. `pricing` → `yoursite.com/page#pricing`. |

The **Advanced** tab holds only what a developer needs: the anchor id and an extra CSS class.

## 5. Buttons, icons and links

- **Buttons:** pick a page, a URL or a file, then choose the button style (primary, outline …).
- **Icons:** click *Choose icon*, search ("phone", "fast", "secure") and pick one.
- **Links** that open another website should be set to open in a new tab.

## 6. Global Configuration: company details, navigation and design

Everything that configures a website lives in **Content › Global Configuration**, next to your websites
(0.23: [GLOBAL-CONFIGURATION.md](./GLOBAL-CONFIGURATION.md)):

```
Global Configuration
├─ your site                the website's settings (tabs below)
│   ├─ Navigation           menus (main menu, top bar menu), headers and footers
│   └─ Designs              themes (colours, fonts, buttons, spacing)
└─ another site             its own settings, Navigation and Designs
```

- The website's Home page points to its settings (Home › **Configuration** › Website Configuration).
- Each website's settings are complete on their own: nothing is shared between websites. To start a website
  from another one, use **Starter Sites › Clone a website** or import a kit.

| Tab | Fields |
| --- | --- |
| Company | Site Name, Logo, Logo Description, Logo for Dark Backgrounds, Email, Phone, Address, Opening Hours, Social Profiles: shown in the header and footer and to search engines |
| Website | Show Breadcrumbs, Page Not Found, Form Notification Email |
| Design | Theme (from Designs); Fallback Style, only used while no Theme is chosen |
| Header & Menu | **Website Header**: which Header (from Navigation) the website uses. The header itself is edited on that node: Header Style, Sticky Header, Transparent Over Hero, Menu, Header Buttons, Top Bar, Header Design, Custom Header Layout |
| Footer | **Website Footer**: which Footer the website uses. The footer is edited on that node: Footer Style, Call to Action, Link Columns, Legal Links, Contact and Social Links, Copyright (`{year}` = current year), Newsletter Signup, Footer Design, Custom Footer Layout |
| Domains | Primary Domain, Redirect Other Domains, Test & Staging Domains (see below) |
| Marketing | Newsletter list and marketing pixels (§ 9) |
| Privacy & Analytics | Analytics tool, cookie banner (§ 9) |

**On a page**, the **Layout** tab sets **Page Layout** (Default, Narrow, Wide, Full width or Landing page)
for that page, turns **Show Page Title Banner** and **Show Breadcrumbs** off for that page, and can switch
**Header**, **Footer** and **Theme** for the page and the pages below it. Both switches are on unless you turn
them off; the title banner only ever appears on a page that does not open with a Hero.

### How a website's look is decided

For each page, the first of these that is set wins:

1. **The page's Layout tab:** a **Theme**, **Header** or **Footer** picked on this page, or on the nearest page
   above it that picks one; it applies to that page and the pages below it. (**Page Layout** on the same tab
   applies to that page only.)
2. **The website's Site Settings** (the ones picked on Home › Configuration): Theme, Website Header, Website
   Footer and every other setting. All pages of the website follow them.

There is no third, shared level: each website's settings hold everything the website needs.

> **Upgrading from 0.32 or earlier:** the former **Global Defaults** node is removed automatically. Every value a
> website used from it, and every header, footer, menu or theme it used from there, is copied into that
> website's own settings first, so pages look exactly as before. See
> [WEBSITE-SETTINGS.md § 9](./WEBSITE-SETTINGS.md#9-upgrading-from-032-or-earlier).

**Domains**, when a site goes live:

1. On the Home page, open **Culture and Hostnames** and add every address of the site, e.g. `acme.com`
   and `www.acme.com` (and your test address, e.g. `staging.acme.com`).
2. In its settings › **Domains**, set **Primary Domain** to the address visitors should see, e.g.
   `https://www.acme.com`. Visitors who use another address are sent there automatically.
3. List test addresses under **Test & Staging Domains**: they stay hidden from Google and are never tracked.

Settings that a site uses cannot be deleted by accident; the message tells you which site uses them. The
Navigation and Designs folders cannot be deleted either: delete the items inside them instead.

### The look of the header

Pick a **Header Style**: *Standard* (classic), *Floating* (a rounded bar with a shadow), *Centered*,
*Split*, *Minimal*, *Overlay* (see-through over the opening Hero), or *Landing* (no menu).

Then fine-tune it under **Header Design**. Every choice starts on *Default*, which keeps the style as
designed:

- **Layout:** logo in the middle, menu position, where the buttons go, width.
- **Size & spacing:** height, padding, space between menu items.
- **Look:** background (solid, frosted, brand colour, dark), border, corners, shadow.
- **Scrolling:** hide while scrolling down, solid or shadow after scrolling.
- **Phones:** side drawer, full screen, or a panel under the header.

**Reset all to default** undoes your choices.

### Menus with dropdowns and mega menus

By default the menu shows your pages automatically (the pages below Home, two levels deep; untick
**Hide from Navigation** on a page's Navigation tab to hide it). For full control:

1. In **Global Configuration › your site › Navigation**, choose **Create** › **Menu** and name it "Main menu".
2. Add an entry per menu item: a **Label** and a **Link**. Add **Dropdown Links** to give it a dropdown.
   Leave **Link** empty for an entry that only opens its dropdown (e.g. "Services").
3. Switch on **Show as Mega Menu** for a wide panel; give its dropdown links a **Description** and an **Icon**.
   - To group the links, add a dropdown link with only a Label (e.g. "Platform") and switch on **Category Heading**.
     The links after it, up to the next heading, appear under it.
   - On the entry's **Mega Menu** tab, choose the number of **Columns**, **Full width**, and a featured panel
     (**Featured Title**, **Text**, **Image** and a **Link** for its button). The image only loads when the menu opens.
4. Open your site's **Navigation › Website header**, pick the menu under **Menu** and publish.

A menu you build yourself does not add new pages automatically: add them to the menu when you create them.

### The look of dropdowns and mega menus

Open the **Menu** (Navigation) and its **Design** tab › **Menu Design**, and pick a **Style**: *Compact*, *Spacious*,
*Rounded*, *Bordered*, *Floating* or *Minimal*. Then fine-tune the width, padding, background, border,
corners, shadow, hover and opening animation. Every choice starts on *Default*, which follows your theme.
Using the automatic menu? Create a Menu without entries (it still lists your pages), give it a design and pick it
on the header.

### Make a section stand out, or animate it

Open a block's **Settings** (the gear icon) and go to **Design & Motion**:

- **Style:** turn the content into a card, an outlined box, a tinted or dark panel, and pick its border,
  corners and shadow.
- **Spacing:** space above and below, inside the cards, and between columns.
- **Animation:** how the block appears.
  - Choose Fade in, Slide up/left/right, Grow, or *Items one by one* (cards, plans or logos appear in turn).
  - Set its speed, delay and feel, and whether it starts when scrolled into view or as the page opens.
- **Hover:** what cards and items do under the mouse (lift, grow, highlight, shadow, tint).

Animations only play once, are skipped for visitors who prefer reduced motion, and never hide content
from search engines, keyboard users or visitors without JavaScript. Use them sparingly: one or two
animated sections per page usually look best.

### The look of the footer

Pick a **Footer Style**:
- **Corporate:** logo, links, contact details and a legal bar.
- **Agency:** a big call-to-action statement with your email and phone.
- **Minimal:** copyright and a few links.
- **Product:** link columns with an optional newsletter signup.
- **Campaign:** a strong call to action and compact legal links, for landing pages.

The same footer content is used by every style, so you can switch freely.

Then fine-tune it under **Footer Design**: columns, spacing, width, background (dark, light, soft grey,
brand colour), lines, shape (e.g. a floating card), column titles, call to action, social links, and how
columns stack on phones. Every choice starts on *Default*.

To add a newsletter signup, open **Newsletter Signup** on the Footer tab and add one. It only appears on
the website once a newsletter list is chosen under your site's settings › **Marketing**.

**Build it yourself.** For full control, fill in **Custom Footer Layout** on your **Website footer** (Navigation): rows of blocks (logo,
links, contact details, social links, text, buttons, image, newsletter, copyright) with their own background and
spacing. It replaces the Footer Style while it has a row. To start from what you have, use **Footer Design › Build a
custom footer from this style**: it copies the current footer into rows as a draft. See
[FOOTER-BUILDER.md](./FOOTER-BUILDER.md).

The header works the same way: **Custom Header Layout** on your **Website header** (Navigation) builds the header from rows
with start, centre and end zones (logo, menu, buttons, links, contact details, social links, an announcement).
Make a row **Floating** for a rounded bar over the page, or **Compact** for a top bar. On phones, the first menu
becomes the menu button and the blocks marked **Move into the Phone Menu** appear inside it. **Header Design › Build
a custom header from this style** copies the current header into rows as a draft. See
[HEADER-BUILDER.md](./HEADER-BUILDER.md).

### A different header or footer on some pages

Landing pages and campaigns often need a header without the menu, or a smaller footer. Every new
starter site already has a **Landing page header** and a **Minimal footer** in its **Navigation** folder.

1. Create (or edit) a **Header** or **Footer** in your site's **Navigation** folder. For example, Header Style **Landing**
   shows only your logo and buttons.
2. Open the page, go to its **Layout** tab and pick it under **Header** or **Footer**. Sub-pages use it too.

**Where the header and footer live.** Every website has a **Website header** and a **Website footer** in its
**Navigation** folder: open them to change the header and footer of every page. Your site's Settings only say which
ones the website uses (**Header & Menu › Website Header**, **Footer › Website Footer**); switch them to use another
Header or Footer from Navigation. A page's own choice on its **Layout** tab still wins.

**See the layout while you build it.** Above **Custom Header Layout** and **Custom Footer Layout**, the **Layout
Preview** sketches the rows: a placeholder for each block where it sits, floating rows rounded, dark rows dark.
Switch it to **Phone** to see what stays in the bar and what moves into the phone menu. It updates as you edit.

You can only pick headers, footers, menus and themes of the same website.

**Other header and footer options:** **Transparent Header** lets the header float over the Hero at the top
of the page. **Utility Bar** adds a thin bar above the header with your phone number, email and a few extra
links. The footer's **Call to Action** adds a band with a heading and buttons. **Legal Links** appear next to
the copyright.

### Change the look: colours, fonts and buttons

Every new starter site has a **Theme** in its **Designs** folder (for example "Acme theme"). Open the
**Designs** folder for a **Themes** gallery (colour strips, create, set as site theme), or open a Theme
to design while you see your own pages change next to it.

1. Stay on **Essentials** for everyday work (starting look → brand colours → fonts → size & space →
   corners). A short checklist guides the first run. Choose **All settings** for style libraries,
   header/footer colours, and developer tools.
2. **Start:** pick a look (Clean, Studio, Launch, Harbor, Advisor, Bold or Minimal), or let the designer
   take your brand colours from your logo.
3. **Brand colours** and **Page feel:** main colour, optional accent, light/warm/cool backgrounds.
   Leave *Auto* where you can.
4. **Fonts:** pick a pairing card (with a live specimen), or assign headings and body separately.
5. **Size & space** / **Corners & buttons:** site width, whitespace, soft or sharp corners, button shape.
6. Check the preview on **Desktop**, **Tablet** and **Phone**. **Compare with saved** shows the live
   version. Then **Save and publish**, and set the theme under Settings › Design (or **Use as site theme**
   on the Designs gallery).

**All settings** adds colour packs, Content / Button / Section **looks** (with live samples), header and
footer colours, motion, breakpoints, and developer **Custom CSS** / **Custom JS**.

- **Custom CSS** loads only on pages that use the theme. `url()` must point at this website (e.g. `/media/…`);
  a link to another website rejects the whole block.
- **Custom JS** is saved with the theme but only runs on the website when the server setting
  `UMBFY:StarterKit:AllowThemeScripts` is `true` (off by default, because anyone who can edit a Theme could
  otherwise run script on every page). It is served as its own file, so a `script-src 'self'` CSP keeps working.

**"Some text is hard to read"** means visitors may struggle with these colours. Click **Fix**. You can't
publish a theme where body text or dark-section text fails contrast checks.

**A different look on some pages:** create another Theme, then on the page's **Layout** tab pick it under
**Theme**. Use **Copy theme** / **Import** to reuse a design on another website.

**🔒 Locked:** administrators can lock brand colours and fonts so they stay as agreed.

## 7. Contact forms and messages

- Add a **Contact Form** block to any page. Choose which fields to ask for (phone, company, subject) and
  an optional consent checkbox with a link to your privacy policy.
- Messages are emailed to the form's **Send Submissions To** address, or else to the site's
  **Form Notification Email** (your site's settings › Website).
- Every message is also saved: **UMBFY › Starter Kit › Form submissions** (with CSV export) — even
  if email is not set up yet.
- Spam protection is built in; there is nothing to configure.

### Websites in more than one language

Words you did not type yourself, such as "Open menu", "Search", "Next" or "min read", are in
**Translation › Umbfy.Forms**. Add your languages there once; an empty translation shows the English text. Many of them
are only heard by visitors who use a screen reader, so do translate them.

## 8. Page not found, search engines and sharing

- **Site search:** add a page called e.g. "Search" with a **Search Results** block (tick **Hide From Search
  Engines** and **Hide in navigation** on it), then add a **Search** block to your Custom Header Layout and pick
  that page. Visitors search only your website; pages hidden from search engines are left out.

- **Global Configuration › your site › Website › Page Not Found** picks the page visitors see for broken links.
- A sitemap (`/sitemap.xml`) and `robots.txt` are created automatically. Pages with **Hide From Search
  Engines** are left out. To leave a page out of only the sitemap, tick **Hide From XML Sitemap** on its SEO tab.
- **Site map for visitors:** add a **Site Map** block to a page (the Blank kit has a "Site map" page). It lists the
  website's pages; tick **Hide From Site Map Page** on a page's SEO tab to leave it out.
- **Structured data** (what search engines read about your company and pages) is added automatically. On the SEO tab,
  **Page Type for Search Engines** says what kind of page it is (About, Contact, …), and **Extra Structured Data**
  takes JSON-LD for an event, product or course; it is checked when you save. Set **Website › Search Results Page** so
  search engines can offer a search box for your site.
- The **Sharing Image** (SEO tab) is used on social media and in page listings; articles use their header
  image when no sharing image is set.

## 9. Cookies and analytics

Open **Global Configuration › your site › Privacy & Analytics** (each website has its own):

1. Toggle your **Analytics** tool on the card grid (click again to clear — leave none selected for off).
   Paste its **Analytics ID** (the hint under the cards shows the format). Matomo also needs its
   **Analytics Server** address.
2. Publish. For Google Analytics, Tag Manager and Matomo a cookie banner now appears for visitors, and
   nothing is tracked until they click **Accept**. Plausible needs no banner.
3. Optional: change the **Cookie Banner Text** and **Cookie Policy Link**, or switch on **Always Show
   Cookie Banner** if you have added other cookies (a chat widget, embedded videos…).

   On a website in several languages, leave **Cookie Banner Text** empty: the banner then uses the texts in
   **Translation › Umbfy.Forms** (`Cookie…`), one per language. A text typed here shows in every language.
4. On a website with the banner, a YouTube or Vimeo video loads only after the visitor allows **Marketing** or
   presses play. Give such a video its own **poster image**: YouTube's cover image is not used there, because
   loading it already contacts Google.

Visitors can change their mind with the **Cookie settings** link in the footer; the cookies of the tools they
no longer allow are then removed. If the ID is wrong,
analytics stays off and **Save and preview** shows a yellow note explaining why. You are never tracked
while previewing.

Published changes appear immediately — the site caches pages for speed and clears that cache on every
publish.

### Newsletter and marketing tools

**Collect newsletter signups.** Choose the tool and enter its API key in the backoffice (no appsettings):

1. Open **Global Configuration › your site › Marketing › Newsletter**. Toggle a tool (Mailchimp, Brevo,
   HubSpot, Klaviyo, Kit, ActiveCampaign, MailerLite, or Webhook), paste the **API key** (and any extra
   fields the card asks for), then **Load lists** and pick one. Leave **Send a confirmation email first**
   on when the tool supports it — recommended in the EU.
2. Add a **Newsletter Signup** block to any page (in **Conversion**). Choose a style: stacked, inline
   (email and button on one line), card or banner. Fill in a consent text, e.g. "Yes, send me the
   newsletter. I can unsubscribe at any time."
3. Want a campaign page to fill another list? Open the block's **Delivery** tab and choose a different list.

Until a list is chosen, the block is hidden from visitors, and **Save and preview** shows why.
Contact forms can offer the newsletter too: fill in **Newsletter Checkbox Text** on the form's **Fields** tab.

Every signup is kept as proof of consent: what the visitor agreed to, when, and on which page. If your
newsletter tool is briefly unavailable, signups are sent again automatically.

**Campaign links:** links with `utm_campaign=…` (from ads, emails or social posts) are recorded with each
signup and enquiry, so you can see which campaign brought someone in.

**Marketing pixels:** on the same **Marketing** tab, paste your Meta (Facebook) Pixel, Google Ads, LinkedIn
Insight or TikTok ID for advertising, or a Microsoft Clarity or Hotjar ID for heatmaps. They load only
after a visitor accepts cookies, and never while you preview. A wrong ID is switched off, and the preview
says why.

## 10. Preview before publishing

Use **Save and preview**. In preview the site shows yellow notes for anything that will not appear on
the live site (for example an empty block, or a block you hid) — these notes are never shown to visitors.

## 11. Good practice

- Always fill in **Alternative Text** for images that carry meaning.
- Keep page titles under ~60 characters and descriptions under ~155 characters.
- Prefer theme colours over custom colours so the site stays consistent when the theme changes.
- Only use testimonials and logos you have permission to publish.
