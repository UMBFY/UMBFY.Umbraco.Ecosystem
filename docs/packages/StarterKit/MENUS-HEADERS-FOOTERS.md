# Menus, headers and footers (0.14.0)

> **0.23.0:** menus, headers and footers live in each site's **Navigation** folder
> (Global Configuration › site › Navigation). Ownership rules are unchanged. See
> [GLOBAL-CONFIGURATION.md](./GLOBAL-CONFIGURATION.md).
>
> **0.33.0 (SK-08.11):** Global Defaults is gone; nothing is shared between websites. Each website's settings
> pick their own Website Header and Website Footer. See [§ 9](#9-upgrading-from-032-or-earlier-global-defaults-removed-0330).

SK-08.2 builds on [Website Settings](./WEBSITE-SETTINGS.md). Each website can keep **Menus**, **Headers**
and **Footers** under its settings. Any page can switch to another header or footer, and that choice
also applies to the pages below it.

- Editors: [EDITOR-GUIDE.md](./EDITOR-GUIDE.md) § 6.
- Rendering and markup: [NAVIGATION.md](./NAVIGATION.md), [HEADER.md](./HEADER.md), [FOOTER.md](./FOOTER.md).

---

## 1. Content structure

```
Website Settings
└─ ⚙ Acme                                 Site Settings
    ├─ ☰ Main menu            umbfyMenu    dropdowns and mega menus
    ├─ ▭ Website header       umbfyHeader  picked as Website Header
    ├─ ▭ Website footer       umbfyFooter  picked as Website Footer
    ├─ ☰ Top links            umbfyMenu    used by the utility bar
    ├─ ▭ Landing page header  umbfyHeader  logo and one button, no menu
    └─ ▭ Minimal footer       umbfyFooter  copyright and legal links only
```

| Type | Alias | Allowed under | Properties |
| --- | --- | --- | --- |
| Menu | `umbfyMenu` | Navigation (of a website) | `menuItems`: block list of **Menu Item** (`umbfyMenuItem`); `menuDesign` |
| Header | `umbfyHeader` | Navigation | `headerVariant`, `stickyHeader`, `transparentHeader`, `menu`, `headerButtons`, `utilityBar`, `utilityMenu`, `headerDesign`, `headerLayout` |
| Footer | `umbfyFooter` | Navigation | `footerVariant`, `footerCtaHeading`, `footerCtaText`, `footerCtaButtons`, `footerColumns`, `legalLinks`, `showContact`, `showSocialLinks`, `copyright`, `footerNewsletter`, `footerDesign`, `footerLayout` |
| Layout (composition) | `umbfyLayoutComposition` | Page, Article | `pageHeader`, `pageFooter` (**Layout** tab) |

A **Menu Item** has a label, an optional link, **Dropdown Links** (`umbfyMenuSubItem`: label, link,
description, icon), a **Show as Mega Menu** switch, a description and an icon. An entry without a link
is a heading that only opens its dropdown.

**One place to design a header or footer (0.32.0).** Headers, footers and menus are designed only on their
nodes in **Navigation**. A website's settings only *pick* them: **Header & Menu › Website
Header** and **Footer › Website Footer**. Every website has a **Website header** and a **Website footer** node in its
own Navigation (new Site Settings get them on creation; kit import reuses them); a page can switch to another Header or Footer on its **Layout** tab. Brand (logo, site name),
contact details and social profiles stay on the settings (**Company** tab): every header and footer uses them.

Before 0.32.0 the settings carried the full header and footer fields too. The upgrade moves them (see § 7).

## 2. Which header, footer and menu a page gets

```
Header:  page › Layout › Header  →  nearest ancestor with one  →  Website Header (the website's settings, picked on Home)  →  built-in default
Footer:  page › Layout › Footer  →  nearest ancestor with one  →  Website Footer (the website's settings, picked on Home)  →  built-in default
Menu:    the header's Menu  →  the website header's Menu  →  automatic (visible pages below Home, 2 levels)
```

- A Header or Footer node is complete in itself, except that a Header without a **Menu** uses the website
  header's menu, and a Footer with an empty **Copyright** uses the website footer's.
- A **Menu** node with entries replaces the automatic menu, so new pages are not added to it automatically.
  A Menu **without entries** is the automatic menu with that Menu's **Menu Design**; leave **Menu** empty for the
  automatic menu with the theme's look.
- **Menu Design** lives on the Menu only. A Menu picked by a header block without a design of its own uses the
  design of the header's main menu.

## 3. Header options

Header styles (Classic, Floating, Centered, Split, Minimal, Overlay, Landing) and the **Header Design**
options (0.19.0) are described in [HEADER-STYLES.md](./HEADER-STYLES.md); dropdown and mega menu styling
(**Menu Design**) and mega menu layouts (0.20.0) in [MENU-STYLES.md](./MENU-STYLES.md).

| Option | Effect |
| --- | --- |
| Header Style **Landing** | Logo and buttons only, no menu or mobile drawer. On phones only the last button is shown. For campaign and landing pages. |
| **Transparent Header** | Overlays the opening Hero and turns solid once the page scrolls. Ignored on pages that do not start with a Hero. Over a **Background image** Hero the text turns light. The breadcrumb bar is hidden on those pages. |
| **Utility Bar** | A thin bar above the header with the site's phone and email (from **Contact**) and the links of the **Utility Menu** (one level; hidden on phones, but included in the mobile drawer). |
| **Mega Menu** (per menu entry) | A wide panel with the entry's links in columns, with their icons and descriptions. Its **Mega Menu** tab sets 2–4 columns, full width and a featured panel; **Category Heading** links group the links below them. |

## 4. Footer options

Footer layouts (Corporate, Agency, Minimal, Product, Campaign) and the **Footer Design** options (0.21.0)
are described in [FOOTER-STYLES.md](./FOOTER-STYLES.md).

- **Call to Action**: heading, text and buttons in a band at the top of the footer.
- **Legal Links** (privacy, terms, cookies): shown next to the copyright in the bottom row.
- **Show Contact Details** and **Show Social Links**: switch off for a minimal footer.

## 5. Accessibility and behaviour

Dropdowns use the disclosure pattern: each entry with a dropdown has a `<button aria-expanded
aria-controls>`. A link with a dropdown keeps its link and gets a separate toggle button next to it.

| Input | Behaviour |
| --- | --- |
| Mouse (hover devices) | Hover opens, leaving closes after 200 ms; a click on a hover-opened button keeps it open |
| Keyboard | Enter/Space toggles; Tab moves into the dropdown; **Escape** closes it and returns focus to its button; focus leaving the entry closes it |
| Touch | Tap toggles; tapping outside closes |
| Mobile drawer | Dropdowns become an accordion; the branch of the current page starts open; focus stays inside the open drawer; Escape closes the drawer; the toggle reads "Close menu" while open (0.19) |
| No JavaScript | Dropdowns open on hover and keyboard focus (`:focus-within`). The phone menu needs JavaScript. |

`prefers-reduced-motion` turns transitions off. The current page gets `aria-current="page"`.

## 6. Safety

When a page, Header, Footer or settings node is saved, its picks are checked:

- the type must match: a Menu for **Menu** and **Utility Menu**, a Header for **Header**, a Footer for **Footer**;
- the node must belong to **the same website's settings**.

The editor gets a clear message, for example: *The header "Landing page header" belongs to the settings of
"Orion". Choose a header from this website's settings (Nimbus).* A deleted node
that is still picked is ignored when rendering (the site's default is used).

## 7. Starter kits

Every kit now creates, under the new site's settings:

- **Landing page header**: the Landing style with the kit's main button;
- **Minimal footer**: compact, legal links only, no contact or social links;
- **Legal Links** (Privacy policy, Terms of use) in the default footer. The "Legal" footer column is dropped because it would repeat them.

The **SaaS & Product** kit also gets a **Main menu** with a **Product** mega menu (Features, Pricing, Customers, with icons and descriptions) and a **Resources** dropdown.

Blueprint format (kit authors):

```jsonc
{
  "settings": [
    { "ref": "main-menu", "type": "menu", "name": "Main menu", "values": { "menuItems": [
      { "label": "Product", "megaMenu": true, "children": [
        { "label": "Features", "page": "features", "icon": "zap", "description": "…" } ] },
      { "label": "Pricing", "page": "pricing" } ] } },
    { "ref": "landing-header", "type": "header", "name": "Landing page header",
      "values": { "headerVariant": "landing", "headerButtons": [ { "label": "Start", "page": "contact" } ] } }
  ],
  "home": { "values": { "menu": "$settings:main-menu" } },
  // on any page: "values": { "pageHeader": "$settings:landing-header" }
}
```

`$settings:<ref>` works in any tree-picker value (Menu, Header and Footer pickers). The validator reports
duplicate refs, unknown types and unknown `$settings:` / `$page:` references.

## 8. Upgrading from 0.13

Automatic (schema **site-builder v5**). It adds the new types, data types and the Layout tab, and adds the
**Landing** header style. Nothing is moved, and sites render as before. Two markup changes apply to every site:

- dropdown parents get a toggle button (`.umbfy-nav__toggle`) next to their link;
- the copyright now sits in a `.umbfy-footer__bottom` row (with the legal links).

Custom CSS targeting `.umbfy-footer__copyright` keeps working.

Verified on Umbraco 18 with the seven 0.13 sites: sitemaps and robots.txt identical; pages differ only by
the two changes above. Upgrades from 0.12 straight to 0.14 also work (both migrations run).

## 7. Upgrade to 0.32.0: headers and footers move into nodes

On the first start, once per installation (Global Defaults first, then each website):

1. If the settings show their own header (no Website Header picked), a **Website header** node is created in their
   **Navigation** with the values that rendered: the website's own, and Global Defaults' where it had none.
   Switches (Sticky, Transparent, Top Bar, Show Contact, Show Social Links) are the website's own. **Website Header**
   is set. The same for the footer (**Website footer**, **Website Footer**).
2. A website that only inherited Global Defaults gets no node: it keeps using Global Defaults' new header.
3. **Menu Design** on the settings moves onto the Menu the website header uses (a shared Menu is copied into the
   website's Navigation first). With an automatic menu, a **Main menu** without entries carries the design.
   A picked header without a Menu gets the menu it used from the settings.
4. Live and unpublished values move separately: the live version of a node only gets what was live; unpublished
   edits on the settings become unpublished edits on the node.
5. Only when every website is done are the fields removed from Site Settings and Global Defaults (Simple Menu
   Links stays while a website still uses it). Until then pages keep rendering from the settings, and the step
   runs again on the next start. Settings › Starter Sites › Upgrade status shows it.

Test host: 26 settings, 57 nodes created, 243/243 pages identical before and after.

## 9. Upgrading from 0.32 or earlier: Global Defaults removed (0.33.0)

On the first start of 0.33.0, after the 0.32 step above: Header, Footer and Menu nodes under Global Defaults that a
website still uses (its settings, Home or any page, for example a page's Layout-tab Footer) are copied into that
website's **Navigation**, published if the original was, together with the menus they use, and every reference
points at the copy. Only when every website succeeded is Global Defaults deleted; until then pages render as
before and the step retries on the next start. Full steps: [WEBSITE-SETTINGS.md § 9](./WEBSITE-SETTINGS.md#9-upgrading-from-032-or-earlier).

Test host: 243/243 pages byte-identical before and after.
