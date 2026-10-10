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

Then replace the logo (**Website Settings › your site › Website › Logo**), the images and the texts —
everything is a normal page you can edit. Set **Website Settings › your site › Website › Notification
Email** so contact form messages reach you.

**Or build it yourself:**

1. In **Content**, click **+** next to "Content" and choose **Home (Website)**. Give it the site's name.
2. Click **Save and publish**. The site's own **Website Settings** are created automatically (you see a
   message), under **Content › Website Settings**.
3. Open those settings: enter the **Site Name**, pick a **Logo** (SVG or PNG) and optionally a **Theme**,
   then **Save and publish**.

Everything you add below Home becomes part of this website. To run a second website, create another
**Home (Website)** at the root — it gets its own settings, so its own logo, menu, footer and theme.

## 2. Add pages

Click **+** next to Home (or any page) and choose **Page** — or **Article** for blog posts and news
(date, author, summary, header image and text). Pages appear in the main menu automatically,
in the order they appear in the tree (drag to reorder).

| You want to… | Do this |
| --- | --- |
| Hide a page from the menu but keep it online | Page → **Navigation** tab → **Hide From Menu** |
| Use a shorter name in the menu | Page → **Navigation** → **Menu Title** |
| Control the menu yourself | Website Settings → your site → **Header & Menu** → **Main Menu** (leave empty for automatic) |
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
| **Visibility** | Show or hide the block on phones, tablets and desktops. |
| **Anchor Id** (Advanced) | Link straight to the block, e.g. `pricing` → `yoursite.com/page#pricing`. |
| **Hide This Block** (Advanced) | Temporarily remove the block from the website without deleting it. |

## 5. Buttons, icons and links

- **Buttons:** pick a page, a URL or a file, then choose the button style (primary, outline …).
- **Icons:** click *Choose icon*, search ("phone", "fast", "secure") and pick one.
- **Links** that open another website should be set to open in a new tab.

## 6. Website Settings: logo, contact details, domains, header and footer

Everything that configures a website lives in **Content › Website Settings**, next to your websites:

- **one settings node per website** (named after the site). The website's Home page points to it
  (Home › **Website** tab);
- **Global Defaults**: values every website uses when its own settings leave them empty, for example
  your agency's analytics or a default footer text.

| Tab | Fields |
| --- | --- |
| Website | Site Name, Logo, Logo Description, Theme, Show Breadcrumbs, Page Not Found, Notification Email |
| Contact | Email, Phone, Address, Opening Hours: shown in the footer and to search engines |
| Domains | Primary Domain, Redirect Other Domains, Test & Staging Domains (see below) |
| Header & Menu | Header Style, Sticky Header, Main Menu, Header Buttons (e.g. "Contact us") |
| Footer | Footer Style, Footer Link Columns, Social Links, Copyright (`{year}` = current year) |
| Privacy & Analytics | Analytics tool, cookie banner (§ 9) |

**Domains**, when a site goes live:

1. On the Home page, open **Culture and Hostnames** and add every address of the site, e.g. `acme.com`
   and `www.acme.com` (and your test address, e.g. `staging.acme.com`).
2. In its Website Settings › **Domains**, set **Primary Domain** to the address visitors should see, e.g.
   `https://www.acme.com`. Visitors who use another address are sent there automatically.
3. List test addresses under **Test & Staging Domains**: they stay hidden from Google and are never tracked.

Website Settings that a site uses cannot be deleted by accident; the message tells you which site uses them.

## 7. Contact forms and messages

- Add a **Contact Form** block to any page. Choose which fields to ask for (phone, company, subject) and
  an optional consent checkbox with a link to your privacy policy.
- Messages are emailed to the form's **Send Submissions To** address, or else to the site's
  **Notification Email** (Website Settings › Website).
- Every message is also saved: **Content › Starter Sites › Form submissions** (with CSV export) — even
  if email is not set up yet.
- Spam protection is built in; there is nothing to configure.

## 8. Page not found, search engines and sharing

- **Website Settings › your site › Website › Page Not Found** picks the page visitors see for broken links.
- A sitemap (`/sitemap.xml`) and `robots.txt` are created automatically. Pages with **Hide From Search
  Engines** are left out.
- The **Sharing Image** (SEO tab) is used on social media and in page listings; articles use their header
  image when no sharing image is set.

## 9. Cookies and analytics

Open **Website Settings › your site › Privacy & Analytics** (or Global Defaults, for every site):

1. Pick your **Analytics** tool and paste its **Analytics ID** (the help text shows the format).
   Matomo also needs its **Analytics Server** address.
2. Publish. For Google Analytics, Tag Manager and Matomo a cookie banner now appears for visitors, and
   nothing is tracked until they click **Accept**. Plausible needs no banner.
3. Optional: change the **Cookie Banner Text** and **Cookie Policy Link**, or switch on **Always Show
   Cookie Banner** if you have added other cookies (a chat widget, embedded videos…).

Visitors can change their mind with the **Cookie settings** link in the footer. If the ID is wrong,
analytics stays off and **Save and preview** shows a yellow note explaining why. You are never tracked
while previewing.

Published changes appear immediately — the site caches pages for speed and clears that cache on every
publish.

## 10. Preview before publishing

Use **Save and preview**. In preview the site shows yellow notes for anything that will not appear on
the live site (for example an empty block, or a block you hid) — these notes are never shown to visitors.

## 11. Good practice

- Always fill in **Alternative Text** for images that carry meaning.
- Keep page titles under ~60 characters and descriptions under ~155 characters.
- Prefer theme colours over custom colours so the site stays consistent when the theme changes.
- Only use testimonials and logos you have permission to publish.
