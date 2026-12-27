# Starter Sites (0.11.0, updated 0.98.0)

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

### What each kit shows (0.98.0)

Every kit uses the blocks that fit its visitors, so a new site starts with a real example of each and editors can
copy one instead of starting from nothing:

| Kit | Blocks added in 0.98.0 |
| --- | --- |
| **Local Business** | Map & Location on Home (Text Beside Map) and as the Contact & booking banner; Team (cards) on Our team; Process ("Your first visit") on Treatments; a **bottom dock** on phones and tablets with a **Call** button in the middle and the menu in the dock (the site's phone number is set). |
| **SaaS & Product** | Code Block (Text Beside Code, a JavaScript API sample with line numbers) on Features; Case Studies on Customers. Home already had Countdown, Process and Schedule. |
| **Agency & Studio** | Map & Location (Map Beside Text) on Contact. Team, Process and Case Studies were already in. |
| **Consultant** | Team (the partners) on About, Case Studies (alternating) on Case studies, Process ("How we work") on Services, Map & Location (stacked) on Contact. |
| **Blank Website** | The Component library page shows every block, now including Team, Process, Case Studies, Countdown, Schedule, Map & Location, Safe Embed and Code Block. |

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

### Page composition rules (0.105)

Every themed kit (all but Blank) keeps four rules, held by `StarterSiteLayoutRulesTests`:

- **Rhythm:** never more than three sections in a row on the plain page background; a tinted, dark or brand band
  breaks a longer run. A hero starts a new run.
- **No twin bands:** two neighbouring sections never share the same tinted background.
- **A next step:** every page ends with a call to action, a contact form or a newsletter signup. Contact, legal and
  404 pages are exempt.
- **One ask per page:** a newsletter signup is never followed by a banner asking for the same email.

0.105 fixed what the rules found: SaaS Home ran six plain sections (its launch agenda now sits with its countdown
and How it works is tinted), Agency Home ran four, SaaS Blog asked for the email twice (it now ends with the trial),
and Local Business Prices and Consultant Services and Case studies ended without a next step. These change new
sites only; an installed site's pages are never rewritten.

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
4. The site's **Website Settings** get the chosen theme and every configuration value of the kit (logo,
   menu, footer, 404 page …); the optional host name is assigned to Home (with the default language).

Each import creates a **new, independent site** — nothing existing is changed, so it is safe to run on a
live installation and ideal for multi-site setups (one Home node per domain).

**Give each site a domain.** A hostname that no website claims (bare `localhost`, a typo, a domain not yet
assigned) shows the first website in the content tree, so a new kit can look "missing" or appear to be a
different kit. See [WEBSITE-SETTINGS.md › Hostnames that no website claims](./WEBSITE-SETTINGS.md#hostnames-that-no-website-claims).

**Screenshots and audits:** automated browsers (`navigator.webdriver`) see every section immediately; the
entrance animations only run for real visitors. Without that, a full-page capture that never scrolls would show
animated sections (for example the SaaS home's pricing plans) as empty.

The result lists `warnings` for anything that was skipped (e.g. a block type a site has removed). An
import of the shipped kits on a clean install produces no warnings.

**First boot (0.104), for automated provisioning:** a new installation can create its website on its first start,
with no backoffice click. Set it in `appsettings.json` (or environment variables, `UMBFY__StarterKit__FirstBoot__Kit`):

```json
{
  "UMBFY": {
    "StarterKit": {
      "FirstBoot": { "Kit": "agency", "Theme": "umbfy.theme.studio", "SiteName": "Acme", "Hostname": "www.acme.com" }
    }
  }
}
```

- Runs after the schema upgrade, behind the same start-up gate (requests get 503 until it is done), on the scheduling or
  single server only, as the Umbraco super user.
- **Once per database:** the result is stored (`UMBFY.StarterKit.FirstBootSite`). It never runs again, also not after
  the website is deleted, and never when a Home (Website) already exists, so leaving the setting in place is safe and
  adding it to an existing installation creates nothing.
- Same licence rules as the dashboard: a kit or look the plan does not include is not created. `Blank` is always
  included; development hosts include everything.
- `Theme`, `SiteName` and `Hostname` are optional (the kit's look and name; no domain).
- An unknown kit, a missing licence or a failed import is logged as an error and retried on the next start.

## 3. Blueprint format

Kits are JSON files embedded in the package (`StarterSites/Kits/*.json`), with SVG templates in
`StarterSites/Media/*.svg` and real photos in `StarterSites/Media/*.webp` (0.105).

**Photos (0.105).** A media entry whose template ends in `.webp` (or `.jpg`) is a bundled photo: it is installed as
an Umbraco **Image** as it is, while an `.svg` template is recoloured to the theme and installed as a vector graphic.
Heroes, article covers, case studies and the workspace image use photos; logos, avatars, the team illustration and
the product screen stay SVG. Every photo is CC0, shows no identifiable person, and is recorded with its source in
`StarterSites/Media/PHOTOS.md`; tests fail if one is missing from that record, is not a WebP, is over 150KB, or
appears twice in one kit. Values are written in a compact, editor-neutral form and converted by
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
| `{{siteName}}` in any text | Everywhere, also plain-text headings (fixed in 0.98.0) | The site name chosen at import |
| `"headerDesign": { "dock": "tablet", "dockAction": "phone" }` on Home | Header Design | Moved to the website's header node with the other header fields; see [BOTTOM-DOCK.md](./BOTTOM-DOCK.md) |

Block `type` accepts the short names `hero, text, textImage, features, iconList, cards, listing,
testimonials, stats, logos, cta, pricing, faq, tabs, gallery, video, team, process, countdown,
schedule, caseStudy, map, embed, code, section, twoColumns, threeColumns, image, spacer, contactForm,
newsletter, searchResults` or any element type alias. Block List items may omit `type` when the list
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
| **Article** document type (`umbfyArticle`) | Publish date, author, summary, header image, rich text body and optional blocks. Rendered by `~/Views/Umbfy/Article.cshtml` with reading time, Open Graph `article` tags and schema.org `Article` JSON-LD (0.102: in the page's graph in the head). Page Listing shows articles newest first with their date. |
| **Contact Form** block (`umbfyContactForm`) | Stacked / split / card styles; optional phone, company, subject and consent fields. Submissions are validated server-side, **stored** (UMBFY › Starter Kit › Form submissions, CSV export) and **emailed** to the form's address, else the Home page *Notification Email*, else `UMBFY:StarterKit:Forms:DefaultRecipient`. |
| **Per-site 404** | Website Settings › *Page Not Found*. Returned with HTTP 404. Falls back to Umbraco's own configured 404. |
| **`/sitemap.xml`** | Per site (resolved from the request host), published pages except *Hide From Search Engines* / *Hide From XML Sitemap*, the 404 page and member-only pages, with `lastmod`; cached per site (0.102, [SEO.md](./SEO.md)). |
| **`/robots.txt`** | Per UMBFY site, points at the sitemap and disallows `/umbraco/`. A physical `wwwroot/robots.txt` still wins. |
| **Responsive images** | Raster media gets `srcset`/`sizes` via Umbraco's ImageSharp (`?width=`); SVG and external images are left alone. |
| **Favicon** | Site Settings › Company › Favicon (ICO, PNG or SVG). When empty, a generated icon uses the site initials and theme colour. |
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

## 6. Cookie consent and analytics (0.12.0)

Editors set it up on **Website Settings › Privacy & Analytics** (each website has its own) — no code, no tag manager needed.

| Property | Notes |
| --- | --- |
| **Analytics** | Visual **Analytics Provider Picker**: Google Analytics 4, Google Tag Manager, Plausible (cookieless) or Matomo. Leave none selected to keep analytics off. |
| **Analytics ID** | `G-…`, `GTM-…`, the Plausible domain(s), or the Matomo site ID. Validated on the server: an invalid value switches analytics **off** and preview shows why. |
| **Analytics Server** | Matomo URL, or a self-hosted Plausible. `https://` only (`http://` only for localhost). |
| **Always Show Cookie Banner** | The banner appears automatically for GA4, GTM and Matomo. Switch this on for cookies you add yourself. |
| **Cookie Banner Text** / **Cookie Policy Link** | Defaults are provided; starter sites link to their Privacy page. |

How it behaves:

- **Nothing that sets cookies loads before consent.** Google uses Consent Mode v2 in *basic* mode:
  `gtag.js`/`gtm.js` are only requested after the visitor accepts, with consent defaults set to
  `denied` first and then updated (analytics → `analytics_storage`; marketing → `ad_storage`,
  `ad_user_data`, `ad_personalization`).
- **Accept all** and **Reject all** are equally prominent; **Customise** offers Analytics and Marketing.
  The decision is stored for ~6 months in the first-party cookie `umbfy_consent`.
- A **Cookie settings** link is added to the footer automatically; any link to `#cookie-settings`
  also reopens the banner. Withdrawing consent reloads the page so Google stops; Matomo opts out live. The known
  first-party cookies of the refused category are deleted (`_ga*`, `_gid`, `_gcl_*`, `_pk_*`, `_fbp`, `_clck`,
  `_hj*`, `_ttp`, …). Cookies on the provider's own domain cannot be deleted by a website.
- **Texts:** every banner text is a dictionary item (`Umbfy.Forms.Cookie…`, seeded in the default language).
  Order: **Cookie Banner Text** on the website, then the dictionary in the page's language, then English.
- **YouTube and Vimeo** on a website that shows the banner: a hero video keeps its address in
  `data-umbfy-consent-src` until the visitor allows Marketing or presses play; a Video block starts as a play
  button. The provider's cover image is left out, so pick a poster. Websites without the banner are unchanged.
- **Plausible** is cookieless, so it loads straight away and needs no banner.
- **Preview never tracks** editors.
- The server HTML is identical for every visitor (the choice is applied in the browser by
  `umbfy-consent.js`), so pages stay cacheable.

Developers can gate their own scripts on the same consent:

```html
<script type="text/plain" data-umbfy-consent="marketing" src="https://widget.example.com/chat.js"></script>
<script>
  window.addEventListener("umbfy:consent", (e) => { if (e.detail.analytics) { /* … */ } });
  // window.umbfyConsent.get() → { analytics, marketing }; window.umbfyConsent.open()
</script>
```

Custom layouts: add `@await Html.UmbfyConsentAsync()` before `</body>` (the packaged layout already does).

## 7. Output caching (0.12.0)

Pages rendered by the UMBFY page controllers (Home, Page, Article) are cached with ASP.NET Core output
caching. A cache hit skips content lookup, block mapping and Razor entirely.

- **Only** anonymous `GET`/`HEAD` requests with a `200` response that sets no cookies. Never cached:
  preview, signed-in members (`.AspNetCore.Identity.*` cookie or an authenticated user), requests with
  an `Authorization` header, 404 pages, and **pages containing a contact form** (antiforgery tokens are
  per visitor).
- Varies by host name and every query-string key (multi-site safe).
- **Evicted on every server** whenever content, media, domains, document types, data types,
  dictionary items or theme assets change (Umbraco cache-refresher notifications), so publishing is
  visible immediately. `DurationSeconds` is only the upper bound.
- Other endpoints in the site (your controllers, the Management API, the backoffice) are untouched.

```json
{
  "UMBFY": {
    "StarterKit": {
      "OutputCache": {
        "Enabled": true,
        "DurationSeconds": 600,
        "UseMiddleware": true,
        "BypassCookies": [ "cart_" ]
      }
    }
  }
}
```

- `UseMiddleware: false` if your `Program.cs` already calls `app.UseOutputCache()` — the UMBFY policy is
  registered as a base policy either way.
- `BypassCookies`: cookie-name prefixes that make a request personal (e.g. a basket).
- Custom templates for UMBFY document types are cached too. If yours personalises per visitor, call
  `UmbfyOutputCachePolicy.DoNotStore(Context)` in the view, or add the cookie to `BypassCookies`.
- The cache is in memory per server. To share it, register a distributed `IOutputCacheStore`
  (e.g. `AddStackExchangeRedisOutputCache`); eviction by tag works the same.
