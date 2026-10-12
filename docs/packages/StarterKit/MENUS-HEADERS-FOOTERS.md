# Menus, headers and footers (0.14.0)

> **0.23.0:** menus, headers and footers live in each site's **Navigation** folder
> (Global Configuration › site › Navigation; Global Defaults › Navigation for shared ones). Ownership rules
> are unchanged. See [GLOBAL-CONFIGURATION.md](./GLOBAL-CONFIGURATION.md).

SK-08.2 builds on [Website Settings](./WEBSITE-SETTINGS.md). Each website can keep **Menus**, **Headers**
and **Footers** under its settings. Any page can switch to another header or footer, and that choice
also applies to the pages below it.

- Editors: [EDITOR-GUIDE.md](./EDITOR-GUIDE.md) § 6.
- Rendering and markup: [NAVIGATION.md](./NAVIGATION.md), [HEADER.md](./HEADER.md), [FOOTER.md](./FOOTER.md).

---

## 1. Content structure

```
Website Settings
├─ 🌍 Global Defaults
│   └─ Footer "Campaign footer"           shared: any site may pick it
└─ ⚙ Acme                                 Site Settings
    ├─ ☰ Main menu            umbfyMenu    dropdowns and mega menus
    ├─ ☰ Top links            umbfyMenu    used by the utility bar
    ├─ ▭ Landing page header  umbfyHeader  logo and one button, no menu
    └─ ▭ Minimal footer       umbfyFooter  copyright and legal links only
```

| Type | Alias | Allowed under | Properties |
| --- | --- | --- | --- |
| Menu | `umbfyMenu` | Site Settings, Global Defaults | `menuItems`: block list of **Menu Item** (`umbfyMenuItem`) |
| Header | `umbfyHeader` | Site Settings, Global Defaults | `headerVariant`, `stickyHeader`, `transparentHeader`, `menu`, `headerButtons`, `utilityBar`, `utilityMenu` |
| Footer | `umbfyFooter` | Site Settings, Global Defaults | `footerVariant`, `footerCtaHeading`, `footerCtaText`, `footerCtaButtons`, `footerColumns`, `legalLinks`, `showContact`, `showSocialLinks`, `copyright` |
| Layout (composition) | `umbfyLayoutComposition` | Page, Article | `pageHeader`, `pageFooter` (**Layout** tab) |

A **Menu Item** has a label, an optional link, **Dropdown Links** (`umbfyMenuSubItem`: label, link,
description, icon), a **Show as Mega Menu** switch, a description and an icon. An entry without a link
is a heading that only opens its dropdown.

The site's own **Header & Menu** and **Footer** tabs (on Site Settings and Global Defaults) have the same
properties. They define the default header and footer. Header and Footer nodes are alternatives that pages
switch to, or that the whole website uses: **Website Header** and **Website Footer** (0.30.0, first field on
those tabs) pick a Header or Footer node for every page.

## 2. Which header, footer and menu a page gets

```
Header:  page › Layout › Header  →  nearest ancestor with one  →  Website Header (site, then Global Defaults)  →  the site's Header & Menu tab
Footer:  page › Layout › Footer  →  nearest ancestor with one  →  Website Footer (site, then Global Defaults)  →  the site's Footer tab
Menu:    the header's Menu  →  the site's Menu  →  "Simple Menu Links"  →  automatic (visible pages below Home, 2 levels)
```

- A Header or Footer node is complete in itself: its values are not mixed with the site's default header,
  except that a Header without a **Menu** keeps the site's menu. Brand (logo, site name), contact details and
  social links always come from the site's settings.
- An empty **Copyright** on a Footer node uses the site's copyright.
- A **Menu** node replaces the automatic menu, so new pages are not added to it automatically. Leave
  **Menu** empty to keep the automatic menu.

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
- the node must belong to **the same website's settings or to Global Defaults**. Global Defaults may only
  use nodes under Global Defaults.

The editor gets a clear message, for example: *The header "Landing page header" belongs to the settings of
"Orion". Choose a header from this website's settings (Nimbus) or from Global Defaults.* A deleted node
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
