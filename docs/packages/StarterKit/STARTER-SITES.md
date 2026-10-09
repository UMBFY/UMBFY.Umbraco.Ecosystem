# Starter Sites (0.11.0)

Starter sites turn an empty Umbraco install into a **complete, ready-to-edit website in one click**.
Each one creates every page, block, image, the header, footer, legal pages, a 404 page and a working
contact form — themed, published and fully editable. Everything is ordinary Umbraco content afterwards.

- Editors: see [EDITOR-GUIDE.md](./EDITOR-GUIDE.md) § 1.
- Rendering, themes and extension points: see [SITE-BUILDER.md](./SITE-BUILDER.md).

---

## 1. What ships

| Kit | For | Pages | Default theme |
| --- | --- | --- | --- |
| **Blank Website** | Bespoke builds | Home, About, Contact, Privacy, Terms, 404 | Neutral |
| **Agency & Studio** | Agencies, studios, freelancers | Home, About, Services (+3), Work (+3 case studies), Insights (+3 articles), Contact, legal, 404 | Studio |
| **SaaS & Product** | Software, apps, start-ups | Home, Features, Pricing, Customers, Blog (+3), Contact sales, legal, 404 | Launch |
| **Local Business** | Clinics, salons, trades | Home, Treatments (+3), Team, Prices, News (+3), Contact & booking, legal, 404 | Harbor |
| **Consultant & Professional Services** | Advisors, accountants, law firms | Home, About, Services (+3), Case studies, Insights (+3), Contact, legal, 404 | Advisor |

Any kit works with any theme. Four brand themes ship alongside Neutral:

| Theme | Character |
| --- | --- |
| `umbfy.theme.studio` | Editorial serif headlines, ink surfaces, confident orange |
| `umbfy.theme.launch` | Indigo/violet, generous rounded cards, geometric type |
| `umbfy.theme.harbor` | Warm cream surfaces, deep teal and amber, humanist type |
| `umbfy.theme.advisor` | Navy and gold, classic serif, restrained radius |

All themes use system font stacks (no third-party font loading, no GDPR surprises) and are tested for
WCAG AA contrast: body text, links, button text and inverse text (`StarterSitesTests.BrandTheme_IsValid_AndReadable`).

Images are **SVG illustrations generated from templates in the chosen theme's colours** (logo with the
site's initials, hero art, avatars, client wordmarks, article covers), so a new site looks finished
immediately and nothing needs licensing. Replace them with real photography in the Media section.

## 2. Creating a site

**Backoffice:** Content › *Starter Sites* dashboard › choose kit › choose theme › site name (and optional
domain) › *Create website*. Only administrators can create sites; any Content user can read form
submissions.

**API** (Management API, admin only):

```http
POST /umbraco/management/api/v1/umbfy/starter-kit/starter-sites
{ "kitId": "agency", "themeId": "umbfy.theme.studio", "siteName": "Acme Studio", "hostname": "www.acme.com" }
```

**Code:**

```csharp
StarterSiteImportResult result = await importer.ImportAsync(
    new StarterSiteImportRequest("saas", "umbfy.theme.launch", "Orbit", "orbit.example.com"), userId);
```

What happens (one database transaction):

1. The Starter Kit schema is installed if it is missing.
2. A media folder named after the site is created with the themed SVGs.
3. The page tree is created, then every value and block is converted to the target property editor's
   stored format, then pages are published parent-first.
4. The Home node gets the chosen theme; the optional host name is assigned (with the default language).

Each import creates a **new, independent site** — nothing existing is changed, so it is safe to run on a
live installation and ideal for multi-site setups (one Home node per domain).

The result lists `warnings` for anything that was skipped (e.g. a block type a site has removed). An
import of the shipped kits on a clean install produces no warnings.

## 3. Blueprint format

Kits are JSON files embedded in the package (`StarterSites/Kits/*.json`), with SVG templates in
`StarterSites/Media/*.svg`. Values are written in a compact, editor-neutral form and converted by
`BlueprintValueConverter` according to the target property editor:

```json
{
  "id": "agency",
  "name": "Agency & Studio",
  "tagline": "For creative agencies, studios and freelancers.",
  "category": "Agencies & studios",
  "defaultTheme": "umbfy.theme.studio",
  "siteName": "Northwind Studio",
  "preview": "preview-agency.svg",
  "features": ["Services", "Case studies", "Blog", "Contact form"],
  "media": [
    { "ref": "logo", "template": "logo.svg", "name": "Logo" },
    { "ref": "client-1", "template": "wordmark.svg", "name": "Client logo", "vars": { "label": "Northwind" } }
  ],
  "home": {
    "name": "Home",
    "values": {
      "logo": "$media:logo",
      "notFoundPage": "$page:not-found",
      "headerButtons": [ { "label": "Start a project", "page": "contact" } ],
      "copyright": "© {year} {{siteName}}"
    },
    "blocks": [
      { "type": "hero", "heading": "We build websites", "media": "$media:hero",
        "buttons": [ { "label": "Contact", "page": "contact", "style": "outline" } ],
        "settings": { "variant": "split-left" } },
      { "type": "twoColumns", "settings": { "ratio": "33-67" },
        "areas": { "left": [ { "type": "text", "heading": "Left" } ], "right": [ { "type": "image", "image": "$media:hero" } ] } }
    ],
    "children": [
      { "ref": "contact", "name": "Contact", "blocks": [ { "type": "contactForm", "heading": "Say hello" } ] },
      { "use": "privacy" }
    ]
  }
}
```

| Write | For | Becomes |
| --- | --- | --- |
| `"$media:hero"` or `["$media:a", "$media:b"]` | Media pickers | Media Picker 3 items |
| `"$page:contact"` | Content pickers | Document UDI |
| `{ "label": "…", "page": "contact" }` / `{ "label": "…", "url": "https://…", "newTab": true }` | URL pickers | Multi URL Picker links (document or external) |
| `"<p>…</p>"` | Rich text | `{ markup, blocks }` |
| `"split-left"` | Dropdowns / Style pickers | Stored dropdown value |
| `{ "kind": "semantic", "colorTokenId": "color.primary" }` | UMBFY appearance editors | Value with `schemaVersion` + `mode` added |
| `"$date:-14"` | Date pickers | Today minus 14 days (blogs always look current) |
| `[ { "type": "…", … } ]` | Block Grid / Block List | Full block value (layout, contentData, settingsData, expose, areas) |
| `{{siteName}}` in any text | Everywhere | The site name chosen at import |

Block `type` accepts the short names `hero, text, textImage, features, iconList, cards, listing,
testimonials, stats, logos, cta, pricing, faq, tabs, gallery, video, section, twoColumns, threeColumns,
image, spacer, contactForm` or any element type alias. Block List items may omit `type` when the list
allows one element type. Two shorthands keep kits short: buttons (`label`, `page|url`, `style`, `size`,
`icon`) and social links (`platform`, `url`).

Pages: `type` is `page` (default), `article` or (for the root) `home`. `{ "use": "privacy" }` pulls in a
shared page from `_shared.json` (privacy, terms, not-found); any keys next to `use` override it.

SVG templates use `{{primary}}`, `{{accent}}`, `{{secondary}}`, `{{page}}`, `{{surface}}`, `{{surface2}}`,
`{{muted}}`, `{{inverse}}`, `{{text}}`, `{{textMuted}}`, `{{onPrimary}}`, `{{siteName}}`, `{{initials}}`
and any `vars` of the media item. Values are XML-escaped.

### Adding a kit

1. Add `StarterSites/Kits/{id}.json` (and any new SVG templates) — they are embedded automatically.
2. Run the tests: `StarterSitesTests` validates every kit (references, block types, page properties,
   essential pages, templates render to well-formed SVG).
3. Import it on a scratch site and check `warnings` is empty.

Kits from other packages: register your own `IStarterSiteCatalog` (e.g. reading from a database, the Hub
or a SaaS catalogue). The importer only depends on the interface.

## 4. Site essentials added in 0.11.0

| Feature | How it works |
| --- | --- |
| **Article** document type (`umbfyArticle`) | Publish date, author, summary, header image, rich text body and optional blocks. Rendered by `~/Views/Umbfy/Article.cshtml` with reading time, Open Graph `article` tags and schema.org `Article` JSON-LD. Page Listing shows articles newest first with their date. |
| **Contact Form** block (`umbfyContactForm`) | Stacked / split / card styles; optional phone, company, subject and consent fields. Submissions are validated server-side, **stored** (Starter Sites › Form submissions, CSV export) and **emailed** to the form's address, else the Home page *Notification Email*, else `UMBFY:StarterKit:Forms:DefaultRecipient`. |
| **Per-site 404** | Home › Website › *Page Not Found*. Returned with HTTP 404. Falls back to Umbraco's own configured 404. |
| **`/sitemap.xml`** | Per site (resolved from the request host), all published pages except *Hide From Search Engines*, with `lastmod`. |
| **`/robots.txt`** | Per UMBFY site, points at the sitemap and disallows `/umbraco/`. A physical `wwwroot/robots.txt` still wins. |
| **Responsive images** | Raster media gets `srcset`/`sizes` via Umbraco's ImageSharp (`?width=`); SVG and external images are left alone. |
| **Favicon** | Generated from the site's initials and the theme colour; add your own `<link rel="icon">` to override. |
| **Universal "Width & Alignment"** | Every component's Settings now has it (centre a FAQ, narrow a logo row…). |

### Contact form security

- ASP.NET Core antiforgery token (cookie + form field) — forged posts get HTTP 400.
- Honeypot field and a signed "rendered at" token (Data Protection) bound to the page and block:
  instant or tampered submissions are silently accepted and **not** stored or sent.
- Per-visitor rate limit (default 5 per 10 minutes).
- The recipient is read from **published content on the server**; nothing posted by the browser can
  change where a submission is delivered. Addresses are validated (no display names, no header injection).
- Email bodies are HTML-encoded; CSV exports neutralise spreadsheet formulas.
- Works without JavaScript (post + redirect); with JavaScript it validates inline and submits in place.

Configuration:

```json
{
  "UMBFY": {
    "StarterKit": {
      "EnableSiteEssentials": true,
      "Forms": {
        "DefaultRecipient": "hello@example.com",
        "FromAddress": null,
        "StoreSubmissions": true,
        "MinimumFillSeconds": 3,
        "MaxSubmissionsPerWindow": 5,
        "RateLimitWindowMinutes": 10
      }
    }
  }
}
```

Email uses Umbraco's `IEmailSender` and `Umbraco:CMS:Global:Smtp` (the `From` address there is used
unless `Forms:FromAddress` is set). Without SMTP, submissions are still stored and the dashboard shows
"Saved — email not configured".

## 5. Umbraco 17 / 18 notes

- `IEmailSender.SendAsync` has no common overload between 17 (2/3 parameters) and 18 (4 parameters); the
  package binds it at runtime (`EmailSenderCompat`). Found by the binary-compatibility test.
- `UpdateDate` moved interfaces in 18; the sitemap reads it through `PublishedContentCompat.UpdateDate`.
- Values inside blocks are written in the **stored** format (what the backoffice saves after
  `FromEditor`), so imported content round-trips through the backoffice unchanged (verified: open,
  save and publish an imported page → identical HTML).
