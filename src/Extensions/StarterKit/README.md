# UMBFY Starter Kit for Umbraco

Reusable website-building foundation for Umbraco: design tokens, theme engine, property editors, CSS asset pipeline, component registry, and foundation / global components.

**Status:** package `1.0.0-rc.6`, the last V1 release candidate (see [CHANGELOG.md](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/src/Extensions/StarterKit/CHANGELOG.md) for what shipped when): site builder, starter sites, Theme Designer, header/footer builders, 40+ Block Grid components each production-ready (0.70–0.102), licensing plans, Instagram, HTML/Safe Embed, Map & Location, sitemaps and structured data, and a **Getting Started** checklist and Help guide (0.103). Pre-releases on NuGet.org since 2026-12-28 (rc.4 on 2026-12-30). Roadmap: [docs](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/docs/packages/StarterKit/README.md#roadmap). MCP: [BACKOFFICE-MCP.md](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/docs/packages/StarterKit/BACKOFFICE-MCP.md).

**Issues / feedback:** https://github.com/UMBFY/UMBFY-Packages/issues

## Supported Umbraco versions

- Umbraco CMS **17.x**
- Umbraco CMS **18.x**

NuGet dependency range: `[17.0.0,19.0.0)`.

## Install (local / CI feed)

```bash
dotnet add package UMBFY.Umbraco.StarterKit
```

Consumers do not need Node.js. The package ships compiled App_Plugins assets.

## Quick start — a working website in minutes

1. Install the package and start the site. The schema (document types, blocks, pickers) installs automatically.
   **Content › Getting Started** then lists what each website still needs (branding, look, menu, header and footer,
   home page, domain, publish) and opens the right editor for each step.
2. In the backoffice create a **Home (Website)** node at the root and publish it. Its settings are created
   automatically (Content › Global Configuration › your site): set the site name and logo on the Company tab, publish.
   Or skip steps 2–3: **Content › Starter Sites** creates a complete website from a kit in one click.
3. Add **Page** nodes below it and build them from blocks (*Add section or block*).

The package renders everything — header, menu, blocks, footer, SEO and theme. No templates, controllers or CSS to write.
Then open **Content › Starter Sites**, pick a kit and a theme and click **Create website** — a complete,
published site in seconds.

Editors: [EDITOR-GUIDE.md](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/docs/packages/StarterKit/EDITOR-GUIDE.md) · Developers: [SITE-BUILDER.md](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/docs/packages/StarterKit/SITE-BUILDER.md) · Starter sites: [STARTER-SITES.md](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/docs/packages/StarterKit/STARTER-SITES.md) · Multi-site & domains: [WEBSITE-SETTINGS.md](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/docs/packages/StarterKit/WEBSITE-SETTINGS.md).

Already have templates? Use the components anywhere:

```razor
@using UMBFY.Umbraco.StarterKit.SiteBuilder
@await Html.UmbfyHeadAsync()
@await Html.UmbfyBlocksAsync(Model, "myBlockGrid")
```

## What is included

- Semantic design tokens and Theme Engine (SK-01/SK-02)
- Lit property editors for styling configuration (SK-03)
- Production CSS asset pipeline (SK-04)
- Component Framework + Text Section Block Grid slice (SK-05)
- Foundation library: Header, Navigation (mobile drawer), Footer, Branding, Hero (5 variants), Section Container, Columns, Button / Button Group, Social Links, Breadcrumbs (SK-06)
- Site-scoped configuration contract for Header/Footer
- Marketing components: Features, Cards, Text + Image, Call to Action, FAQ, Testimonials, Statistics, Logos, Pricing, Gallery, Icon List, Page Listing, Video, Tabs (SK-07)
- **Starter Sites (SK-07.6):** five complete kits (Agency, SaaS, Local Business, Consultant, Blank), four brand themes, one-click import from a backoffice dashboard, Contact Form block (stored + emailed, spam-protected), Article pages, per-site sitemap.xml / robots.txt / 404, responsive images
- **Site Builder (SK-07.5):** Home/Page document types, layout blocks (Section, Two/Three Columns, Image, Spacer), published-content rendering with overridable Razor views, theme-agnostic site stylesheet + icon set, visual Style / Icon / Visibility pickers, multi-site themes, SEO and navigation
- Clean Umbraco 17/18 CMS validation hosts

## What is not included yet

- Official UMBFY company website
- Corporate / Pro / Enterprise starter kit packages (patterns, blueprints, sample content)
- Design Studio dashboard
- Analytics dispatch runtime (tracking metadata only)
- NuGet.org publishing

## Configuration

```json
{
  "UMBFY": {
    "StarterKit": {
      "ActiveThemeId": "umbfy.theme.neutral",
      "RegisterBuiltInDefaults": true,
      "AutoInstallComponentSchema": true,
      "InstallDemoDocumentTypes": false
    }
  }
}
```

## Clean validation (SK-00.1)

```powershell
.\scripts\Pack-Extension.ps1 -Name Shared
.\scripts\Pack-Extension.ps1 -Name StarterKit
.\scripts\Validate-StarterKitCmsInstall.ps1 -UmbracoMajor Both
```

See [CLEAN-VALIDATION.md](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/docs/packages/StarterKit/CLEAN-VALIDATION.md).

## Documentation

Contributor docs: [docs/packages/StarterKit](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/docs/packages/StarterKit/README.md)

SK-06: [FOUNDATION-COMPONENTS.md](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/docs/packages/StarterKit/FOUNDATION-COMPONENTS.md)

## Support / Feedback

- Issues: https://github.com/UMBFY/UMBFY-Packages/issues
- Licence: [UMBFY Commercial Software Licence](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/LICENSE-COMMERCIAL.txt). The Basics are free on any number of production sites, including client work; the other features need a licence key. You may always read, debug and extend the source, and anything you build with it is yours. The one thing the licence does not permit is removing the licence check and redistributing that build.
