# UMBFY Starter Kit — quick start

A complete website foundation for Umbraco: document types, 40+ Block Grid components, a theme engine, header and
footer builders, SEO and sitemaps. The package renders everything — you write no templates, controllers or CSS.

> **Pre-release (`0.106.0`).** Not yet published to nuget.org; five of nine V1 checklist items are still open
> (release audit, fresh-install regression, security/accessibility/SEO gates, website pilot). Fine for building and
> evaluating; not yet a "hand it to a client" release.

| | |
| --- | --- |
| NuGet | `UMBFY.Umbraco.StarterKit` |
| Umbraco | 17.x and 18.x (`[17.0.0,19.0.0)`) |
| Backoffice | **Content → Getting Started**, **Content → Starter Sites**, **Content → Global Configuration** |

## 1. Install

```bash
dotnet add package UMBFY.Umbraco.StarterKit
```

Start the site. The schema — document types, element types, blocks, data types, pickers — installs **automatically**.
No Node.js; the package ships compiled assets.

### The NU1903 warning you will see, and the one line that clears it

Restoring any Umbraco 17.9.0 or 18.4.0 site — with or without this package — reports:

```
warning NU1903: Package 'Microsoft.Bcl.Cryptography' 10.0.2 has a known high severity vulnerability,
https://github.com/advisories/GHSA-jhxf-6qff-p2jg
```

It arrives through Umbraco's own dependency graph, and Umbraco has no patch release that moves past it yet. This
package adds no advisory of its own — `scripts/Validate-StarterKitAdvisories.ps1` measures exactly that on both
channels by restoring a vanilla site and a site with the Starter Kit and comparing them.

Clear it in your site project with one line:

```xml
<PackageReference Include="Microsoft.Bcl.Cryptography" Version="10.0.16" />
```

`10.0.16` is the first patched version (10.0.15 is still reported), it stays inside the same patch band Umbraco
already resolves, and with it a restore comes out with no vulnerable packages at all on Umbraco 17 and 18. Remove
the line once an Umbraco release resolves 10.0.16 or newer by itself.

Do **not** change the `Umbraco.Cms` version range to chase this: the advisory is not fixed by a version of Umbraco
that exists today, and the Starter Kit supports `[17.0.0,19.0.0)` deliberately.

## 2. The fastest route: a whole site in one click

**Content → Starter Sites**, pick a kit (Agency, SaaS, Local Business, Consultant or Blank) and a theme, then
**Create website**. You get a complete, published site — pages, navigation, header, footer, blocks, sitemap and
robots.txt — in seconds. Then edit it like any Umbraco site.

## 3. The manual route

1. **Content → Getting Started** lists what the site still needs — branding, look, menu, header and footer, home
   page, domain, publish — and opens the right editor for each step. Work down the list.
2. Create a **Home (Website)** node at the root and publish it. Its settings node is created for you under
   **Content → Global Configuration → *your site***: set the site name and logo on the **Company** tab and publish.
3. Add **Page** nodes beneath it and build each one with *Add section or block*.

## 4. Theming

**Theme Designer** gives you colours, type and spacing as semantic design tokens, with a live preview. Themes are
per-site, so one installation can host several sites that look nothing alike. Every component ships variants, so
you change the look without touching CSS.

## 5. Already have your own templates?

Use the pieces without adopting the whole kit:

```razor
@using UMBFY.Umbraco.StarterKit.SiteBuilder
@await Html.UmbfyHeadAsync()
@await Html.UmbfyBlocksAsync(Model, "myBlockGrid")
```

`UmbfyHeadAsync` emits the theme stylesheet, SEO tags and structured data; `UmbfyBlocksAsync` renders a Block Grid
property with the kit's components. Razor views are overridable, so you can replace any component's markup.

## Common problems

| Symptom | Cause |
| --- | --- |
| Home will not publish on a fresh install | **Known issue:** with Content Guard also installed, Publish Guard can cancel the first Home publish while its index is still building (`IndexUnhealthy`). Wait for Content Health to read **Ready**, then publish again. |
| Getting Started still lists a completed step | It reflects live content. Re-check after publishing the node it refers to. |
| Components look unstyled | The theme stylesheet is not on the page. With your own templates, call `Html.UmbfyHeadAsync()`. |
| Instagram feed is empty on one server | State is in the site database, but tokens are encrypted: every node must share the same DataProtection key ring. |

## Next

- Editors: [EDITOR-GUIDE.md](EDITOR-GUIDE.md)
- Developers: [SITE-BUILDER.md](SITE-BUILDER.md)
- Starter sites: [STARTER-SITES.md](STARTER-SITES.md)
- Themes: [THEME-DESIGNER.md](THEME-DESIGNER.md)
- Multi-site and domains: [WEBSITE-SETTINGS.md](WEBSITE-SETTINGS.md)
- Licensing and plans: [LICENSING.md](LICENSING.md)
- Full guide and roadmap: [README.md](README.md)
