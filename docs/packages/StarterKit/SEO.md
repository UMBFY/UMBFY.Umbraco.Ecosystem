# Sitemaps and structured data (0.102)

Three things search engines and visitors read, driven by one set of page rules:

| What | Where | For |
| --- | --- | --- |
| **XML sitemap** | `/sitemap.xml` (per site, from the request host) | Search engines |
| **Site Map block** (`umbfySiteMap`) | Any page, e.g. a "Site map" page linked from the footer | Visitors (an HTML sitemap) |
| **Structured data** | One `application/ld+json` `@graph` in every page's `<head>` | Search engines (schema.org) |

Code: `SiteBuilder/Seo/` (`UmbfySitemap`, `UmbfyStructuredDataGraph`, `UmbfyExtraStructuredData`,
`StructuredDataSaveValidator`), `SiteBuilder/Web/SiteEssentials.cs` (endpoints), `Components/Marketing/SiteMapLayout.cs`
and `MarketingMarkupRenderer.RenderSiteMap` (block). Tests: `Sk102SeoTests`.

## Which pages are listed

`IUmbfySitemap` decides for both sitemaps, so they cannot drift apart. A page is listed when it is:

- **a page**: a document with the SEO fields (Home, Page, Article and agency types that compose `umbfySeoComposition`)
  or with its own template. Site Settings, menus, headers, footers and folders are never listed, but their children
  are walked;
- **published**, with a URL;
- **not "Hide From Search Engines"** (`noIndex`): left out of both (search engines must not be sent to it, and such
  pages are usually utility pages like a thank-you page);
- **not hidden from that sitemap**: SEO tab › **Hide From XML Sitemap** (`hideFromXmlSitemap`) or **Hide From Site
  Map Page** (`hideFromHtmlSitemap`). Each switch affects only its own sitemap;
- **not the site's "Page Not Found" page** (it answers with a 404);
- **not member-only**: a page under Umbraco Public Access is left out with its whole branch. If the rules cannot be
  read, nothing is listed rather than risk listing protected pages;
- **covered by the licence**: page types the plan does not include (articles without Blog & articles) are left out
  with their branch.

A hidden page's sub-pages are still listed, one level up. Order is the content tree's order.

## XML sitemap

- Absolute URLs on the site's **primary domain** (Site Settings › Domains), `lastmod` from the page's update date.
- At most 50,000 URLs (the protocol's per-file limit).
- Cached per site in memory for up to an hour and dropped on every server when content, domains, document types or
  public access change (`UmbfySitemapCacheHandler`, from Umbraco's cache refreshers). Preview is never cached.
- `robots.txt` advertises it, except on staging hosts, which disallow everything.

## Site Map block

| Field | Alias | Notes |
| --- | --- | --- |
| Heading, Description | `heading`, `description` | Shared Block Heading composition. The heading also labels the `<nav>`. |
| Start Page | `startPage` | List the pages below this page. Empty: the whole website (below Home). |
| Levels | `depth` | 1–4 or All levels (default 3). Hidden pages do not count as a level. |
| Show Page Descriptions | `showDescriptions` | Each page's search description under its link. |
| Buttons | `buttons` | Under the list. |

Styles: **Nested List** (`tree`, default), **Sections in Columns** (`sections`: each top-level page heads a column),
**Inline Links** (`inline`: each level as a row of links). Markup: `<nav aria-label="…">` with nested `<ul>` per level
(`umbfy-site-map__list--level-N`), plain links, no JavaScript. Empty live: hidden; in preview: a note says why.

It is a **Basic** feature (`umbfy.component.site-map`): every plan, and no plan, has it. Importer types `siteMap` /
`sitemap`. The Blank kit has a **Site map** page and an example in the component library.

## Structured data

One linked graph per page, built from the page, its site settings and the breadcrumb trail only (never a third party):

| Node | `@id` | Contents |
| --- | --- | --- |
| `Organization` / `LocalBusiness` | `{origin}/#organization` | Name, URL, logo, email, phone, address, `sameAs` (social profiles). LocalBusiness when there is an address or opening hours. |
| `WebSite` | `{origin}/#website` | Name, URL, language, publisher → organisation; a `SearchAction` when **Site Settings › Website › Search Results Page** is set. |
| `WebPage` (or the chosen type) | `{url}#webpage` | Name, description, URL, language, primary image, dates, `isPartOf` → website, `breadcrumb`; on Home `about` → organisation. |
| `BreadcrumbList` | `{url}#breadcrumb` | The trail the site shows (Site Settings › Show Breadcrumbs and the page's layout). |
| `Article` | `{url}#article` | Article pages: headline (≤110 chars), description, image, dates, author (or the organisation), publisher. |
| Extra | the editor's | Objects from the page's **Extra Structured Data** field. |

- **Page Type for Search Engines** (`structuredDataType`): Automatic (WebPage), About, Contact, Collection, Item,
  Profile, Search results, Checkout. FAQPage is not offered: the FAQ block's "Mark Up as FAQ" adds it, and two FAQPage
  items on a page are an error.
- **Extra Structured Data** (`structuredData`, TextArea): JSON-LD for what the page is about (Event, Product, Course…).
  An object, a list of objects or an `@graph`; a pasted `<script type="application/ld+json">` element is unwrapped.
  Every object needs an `@type`; at most 20,000 characters. Checked on save (the save is refused with the reason) and
  again when rendering (invalid data is dropped). The JSON is parsed and re-serialised, never echoed, and `<` is
  escaped, so nothing can close the script element.
- **Site Settings › Website › Structured Data** (`enableStructuredData`, on by default): turn off when another SEO
  package writes its own.
- Since 0.102 the Breadcrumbs trail and the Article view no longer write their own JSON-LD; the head graph holds both.
  A copy of `Views/Umbfy/Article.cshtml` made before 0.102 that still calls `article.StructuredData(...)` should drop
  that line to avoid a second Article.

## Upgrade

Additive (ADR-0011): new properties on the SEO composition and the site configuration composition, two new data types
(`UMBFY - Page Type for Search Engines` `a1000001-5555-4000-8000-000000000046`, `UMBFY - Site Map Depth` `…047`), the
Site Map element pair (`a1000001-0007-4000-8000-00000000004e` / `…04f`). Existing pages keep their current sitemap
behaviour until an editor sets a switch; the head graph replaces the home page's Organization script.
