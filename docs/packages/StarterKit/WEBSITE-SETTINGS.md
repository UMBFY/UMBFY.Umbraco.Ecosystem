# Website Settings and multi-domain (0.13.0)

> **0.23.0:** the tree is now called **Global Configuration**. Each site's settings hold **Navigation**
> (menus, headers, footers) and **Designs** (themes) folders, and the tabs read Company, Website, Design,
> Header & Menu, Footer, Domains, Marketing, Privacy & Analytics. Aliases and keys below are unchanged.
> See [GLOBAL-CONFIGURATION.md](./GLOBAL-CONFIGURATION.md).
>
> **0.33.0 (SK-08.11):** Global Defaults is gone. Each website's Site Settings are complete on their own; see
> § 2 and [§ 9 Upgrading from 0.32 or earlier](#9-upgrading-from-032-or-earlier).

SK-08.1 separates **configuration** from **content**. Pages live under each site's **Home**; everything
that configures a site (logo, contact details, domains, header, footer, theme, analytics) lives in a
**Website Settings** tree next to the sites. One Umbraco installation can run many websites, each with
several domains.

- Editors: [EDITOR-GUIDE.md](./EDITOR-GUIDE.md) § 1, 6 and 8.
- Menus, headers and footers (08.2, 0.14.0): [MENUS-HEADERS-FOOTERS.md](./MENUS-HEADERS-FOOTERS.md).
- Theme Designer and themes per page (08.3, 0.15.0): [THEME-DESIGNER.md](./THEME-DESIGNER.md).
- Newsletter, CRM tools and marketing pixels (SK-09, 0.16.0): [MARKETING.md](./MARKETING.md).
- Semantic design tokens and Theme recipe schema 2 (SK-08.4.1, 0.17.0): [GLOBAL-STYLE-TOKENS.md](./GLOBAL-STYLE-TOKENS.md).
- Next SK-08 phases build on this tree: 08.4 Advanced Design & Layout Engine ([ADVANCED-DESIGN-SYSTEM.md](./ADVANCED-DESIGN-SYSTEM.md)) ·
  08.5 site provisioning: clone a site with its settings, domains and an editor group ([SITE-PROVISIONING.md](./SITE-PROVISIONING.md), 0.24.0).

---

## 1. Content structure

```
Content
├─ 🏠 Acme                    Home (umbfyHome)          acme.com, www.acme.com, staging.acme.com
│   ├─ About, Services, …     Page / Article
├─ 🏠 Northwind               Home                      northwind.com
└─ ⚙ Website Settings         umbfyWebsiteSettings      not a page: no URL, not in menus or sitemaps
    ├─ ⚙ Acme                 umbfySiteConfig           "Site Settings" of Acme
    └─ ⚙ Northwind            umbfySiteConfig
```

| Type | Alias | Notes |
| --- | --- | --- |
| Website Settings | `umbfyWebsiteSettings` | Allowed at the root; holds one Site Settings node per website. Created with a fixed key (`a1000001-0c0c-…-0001`). Always sorted after the websites so `/` never resolves to it. |
| Site Settings | `umbfySiteConfig` | One per website. Created automatically for every new Home and by the Starter Sites importer, with its own **Website header** and **Website footer** nodes in Navigation, already picked (0.33.0). |
| Site Configuration | `umbfySiteConfiguration` | Composition used by Site Settings. |
| Home | `umbfyHome` | Now holds only its page content, SEO and the **Website Settings** picker (`siteSettings`). |

Site Settings tabs: **Website** (site name, logo, theme, breadcrumbs, 404 page, notification email) ·
**Contact** (email, phone, address, opening hours) · **Domains** (primary domain, redirect, test &
staging domains) · **Header & Menu** · **Footer** · **Privacy & Analytics**.

## 2. Where a value comes from

The website's **Home** picks its Site Settings (Home › Configuration). Every page of that website follows
those settings; a page differs only where an editor picks another Theme, Header, Footer or page style on its
**Layout** tab, and that pick applies to the page and the pages below it
([EDITOR-GUIDE.md](./EDITOR-GUIDE.md#how-a-websites-look-is-decided)).

```
Site Settings  →  Home (sites not yet upgraded to 0.13)
```

- Site Settings are complete on their own: nothing is shared with, or inherited from, another website.
- An **empty** value falls through to Home only for sites whose settings still live there (before 0.13).
- **Switches** apply exactly as the editor sees them on the site's own settings.
- **Domains** belong to exactly one site.

```csharp
public class MyController(IUmbfySiteSettingsService settings) : Controller
{
    public async Task<IActionResult> Index()
    {
        UmbfySiteSettings site = await settings.ForPageAsync(CurrentPage);
        string name = site.SiteName;
        string? phone = site.Contact.Phone;
        string canonical = site.Domains.Absolute("/about/", "https://fallback");
        string? copyright = site.Values.Text(SiteBuilderAliases.Copyright);   // any property, with fallback
        ...
    }
}
```

In views, `(await Html.UmbfySiteAsync()).Settings` gives the same object; it is resolved once per request.

## 3. Domains

Assign every hostname of a site to its Home (**Culture and Hostnames**), then configure **Site Settings ›
Domains**:

| Setting | Effect |
| --- | --- |
| **Primary Domain** (`https://www.acme.com`) | Canonical URLs, Open Graph URLs, the sitemap and robots.txt always use it. Validated on save (a domain only, no path). |
| **Redirect Other Domains** (on by default) | Visitors on any *other* domain assigned to the Home (`acme.com`) get a **301** to the same path and query on the primary domain. |
| **Test & Staging Domains** | One per line, `*.example.com` allowed. On these hosts: `<meta name="robots" content="noindex">`, `X-Robots-Tag: noindex`, robots.txt `Disallow: /`, analytics off, never redirected. |

A redirect only happens when **all** of these hold: GET/HEAD request, not preview, not a test/staging host,
the host is one of the Home's own domains, and it is not already the primary domain. Domains assigned to
a node *below* Home (for example a campaign on `spring.acme.com`) are never redirected and their URLs
are left alone.

### Hostnames that no website claims

Umbraco routes a request to the Home whose domain matches the request's host. When **no** Home claims the host
(bare `localhost`, a new demo hostname not yet added, a server IP), Umbraco serves the **first published root
node** in the content tree, whichever website that is. This is standard Umbraco behaviour, not a Starter Kit
setting.

What this means in practice:

- **Multi-site demos and staging:** give every website its own hostname (Culture and Hostnames, or the
  *Domain* field when creating a Starter Site), and browse by that hostname. Opening `localhost` shows the
  first website in the tree, which can look like "the wrong kit".
- **Production:** assign every public hostname. A hostname that reaches the server but belongs to no website
  shows the first site. Block unknown hosts at the proxy or load balancer if that must not happen.
- **Order matters:** drag the website that should answer unknown hosts to the top of the content tree.
- Starter Sites created without a domain are only reachable through that fallback (if they are first) or
  their preview, until a domain is added.

Installation-wide test hosts (`appsettings.json`):

```json
{
  "UMBFY": {
    "StarterKit": {
      "Hosting": {
        "NonProductionHosts": [ "*.acme-staging.net" ],
        "IncludeDefaultNonProductionHosts": true
      }
    }
  }
}
```

The defaults are `localhost`, `127.0.0.1`, `*.azurewebsites.net` and `*.umbraco.io`. Set
`IncludeDefaultNonProductionHosts` to `false` to remove them, for example if a live site is served from
`*.azurewebsites.net`.

## 4. Contact details

**Site Settings › Contact** feeds:

- a **Contact** column in the footer (address, `tel:` and `mailto:` links, opening hours);
- schema.org JSON-LD on every page (0.102: part of the page's linked graph, see [SEO.md](./SEO.md)):
  `Organization`, or `LocalBusiness` when an address or opening hours are set, with `name`, `url` (primary
  domain), `logo`, `email`, `telephone`, `address` and `sameAs` (social links). Opening hours are free text for
  editors, so they are shown on the page but not emitted as structured data.

## 5. Output cache per site

Cached pages are tagged with their site (`umbfy-site:{homeKey}`):

| Change | Evicted |
| --- | --- |
| A page (or Home) of one site is published or unpublished | That site's pages |
| Website Settings or Site Settings | Every UMBFY page |
| Publish with descendants, move, delete | Every UMBFY page |
| Media, domains, document or data types, dictionary, theme assets | Every UMBFY page |

Eviction runs inside Umbraco's cache refresh on every server. It only reads Umbraco's in-memory navigation
structure: loading content there could wait on a database lock held by the operation being refreshed.

## 6. Safety

- A new Home gets its own Site Settings (named after the site) and a message tells the editor where.
- **Website Settings** cannot be deleted or unpublished, and only one can exist.
- Site Settings that a website uses cannot be deleted or unpublished. The message names the site.
- An invalid primary domain is rejected with a clear message.
- **Copying** a Home also copies its link, so both sites share one settings node (useful for language
  versions of one brand). To give the copy its own settings, duplicate the settings node and pick it on
  the copy's Configuration tab. Or use **Starter Sites › Clone a website** (0.24.0), which copies the settings,
  Navigation and Designs too and re-points every reference ([SITE-PROVISIONING.md](./SITE-PROVISIONING.md)).

## 7. Upgrading from 0.12

Automatic, on the first start of 0.13 on the scheduling server:

1. The schema moves to **site-builder v4**, which adds the new types, the composition and the Home picker.
2. For each site, a Site Settings node is created and the 21 settings that used to be on Home are copied
   from Home's **published** version. The settings are published, and Home is republished with only the
   link added, so **the live site does not change**.
3. If a Home has **unpublished edits**, they become an unpublished draft of the new settings, and Home's
   link is saved as a draft. The site stays live on its published values. The upgrade finishes on a later
   start, after that Home has been published (the log says which site).
4. Once every site is linked, the moved properties are removed from Home and the upgrade is marked
   complete (`UMBFY.StarterKit.WebsiteSettings` key/value).

Verified on Umbraco 18 with seven sites built on 0.12: the HTML of every page, 404, sitemap and robots.txt
was identical before and after the upgrade, apart from the new JSON-LD block, the `og:image` fix below,
and `lastmod` of each republished home page.

Also fixed in 0.13: `og:image` and `Html.UmbfyAbsoluteUrl` produced a relative URL on Linux, because
`/media/x.svg` parses as an absolute `file://` URI there.

## 8. Umbraco 17 / 18 notes

- `IContentService.GetById(Guid)` and `IContent.Published` / `Edited` moved to base interfaces in 18. The
  package maps keys through `IIdKeyMap` and reads the flags by name (`PublishedContentCompat`).
- The binary-compatibility test now compares parameter **types** as well as counts, so an overload that
  exists only in 17 (such as `GetById(Guid)` vs `GetById(int)`) is caught.

## 9. Upgrading from 0.32 or earlier

0.33.0 (SK-08.11) removes the **Global Defaults** node (`umbfyGlobalSettings`) automatically, once, at startup
(after the 0.32 header/footer step; marked complete by the `UMBFY.StarterKit.GlobalDefaultsRemoved` key/value):

1. Every field a website left empty and used to inherit from Global Defaults is copied into that website's
   Site Settings: the live value from Global Defaults' published version, the unpublished value from its draft
   (a change that was only in Global Defaults' draft becomes a pending, unpublished edit on the website).
   Switches were never inherited and are not copied; domains (Primary Domain, Redirect, Staging Domains) are
   never copied.
2. Header, Footer, Menu and Theme nodes under Global Defaults that a website still uses (its settings, Home or
   any page, for example a page's Layout-tab Footer) are copied into that website's Navigation (themes into
   Designs), published if the original was, with the menus they use. Every reference points at the copy.
3. Only when every website succeeded are the Global Defaults node and then its document type deleted. If a
   website fails (or a Home has no Site Settings), nothing is deleted, pages keep rendering exactly as before
   (Global Defaults still fills empty values while it exists), and the step retries on the next start. The
   upgrade status on the Starter Sites dashboard says what to fix.

Schema: `starter-kit-site-builder-v20`. Verified on the test host: 243/243 pages byte-identical before and after.
