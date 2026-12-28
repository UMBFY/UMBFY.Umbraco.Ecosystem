# Global Configuration and page layouts (0.23.0, SK-08.4.7)

0.23.0 reorganises the settings tree so an editor can find everything in one predictable place.
Aliases, keys and the resolution rules from [WEBSITE-SETTINGS.md](./WEBSITE-SETTINGS.md),
[MENUS-HEADERS-FOOTERS.md](./MENUS-HEADERS-FOOTERS.md) and [THEME-DESIGNER.md](./THEME-DESIGNER.md) are unchanged.
Only names, tabs and folders change.

> **0.33.0 (SK-08.11):** Global Configuration holds only one Site Settings node per website. The former
> **Global Defaults** node and its document type are removed by an automatic upgrade; see
> [Upgrading from 0.32 or earlier](#upgrading-from-032-or-earlier).

## 1. Content structure

```
Content
├─ 🏠 CampCo                         Home      Content · Configuration · Layout · SEO
│   ├─ Features, Pricing, …          Page      Content · Layout · Navigation · SEO
└─ ⚙ Global Configuration            (was "Website Settings")
    └─ ⚙ CampCo                      Site Settings: the website's settings (tabs below)
        ├─ 🧭 Navigation             umbfyNavigationFolder
        │   ├─ ☰ Main menu           Menu (also the top bar menu: Header › Top Bar Menu)
        │   ├─ ▭ Website header      Header (picked as Website Header)
        │   ├─ ▭ Landing page header Header
        │   ├─ ▭ Website footer      Footer (picked as Website Footer)
        │   └─ ▭ Minimal footer      Footer
        └─ 🎨 Designs                umbfyDesignsFolder
            └─ 🖌 CampCo theme        Theme (Theme Designer)
```

| Node | Alias (unchanged) | What it holds |
| --- | --- | --- |
| Global Configuration | `umbfyWebsiteSettings` | One per installation; not a page. Holds one Site Settings node per website. |
| Site Settings | `umbfySiteConfig` | The settings of one website, in tabs. |
| Navigation | `umbfyNavigationFolder` (new) | Menus, headers and footers. **Create** offers only those three. |
| Designs | `umbfyDesignsFolder` (new) | Themes. **Create** offers only Theme. |

- Every Site Settings node has exactly one Navigation and one Designs folder:
  - created with the site, by the Starter Sites importer, and when a Site Settings node is saved or published;
  - new Site Settings (a new Home or the importer) also get their own **Website header** and **Website footer**
    in Navigation, picked as Website Header / Website Footer. Kit import reuses them instead of adding duplicates;
  - a second folder of the same kind is refused.
- The folders cannot be deleted or unpublished. Delete the items inside them instead.
- A website may use menus, headers, footers and themes only from its own folders. A pick from another website
  is refused on save, naming both sites. Ownership is worked out from the settings node above the folder.
- Nothing is shared between websites. To start a new website from an existing one, use **Starter Sites › Clone
  a website** ([SITE-PROVISIONING.md](./SITE-PROVISIONING.md)) or import a kit.

## 2. Settings tabs

| Tab | Fields |
| --- | --- |
| **Company** | Site Name, Logo, Logo Description, Logo for Dark Backgrounds, Email, Phone, Address, Opening Hours, Social Profiles |
| **Website** | Show Breadcrumbs, Page Not Found, Form Notification Email |
| **Design** | Theme (from Designs), Fallback Style (only used while no Theme is chosen) |
| **Header & Menu** | **Website Header**: the Header node (Navigation) used on every page of the website ([MENUS-HEADERS-FOOTERS.md](./MENUS-HEADERS-FOOTERS.md)) |
| **Footer** | Default footer: style, columns, call to action, legal links, newsletter, Footer Design, Custom Footer Layout ([FOOTER-BUILDER.md](./FOOTER-BUILDER.md)) |
| **Domains** | Primary domain, redirect, test and staging domains |
| **Marketing** | Newsletter list and marketing pixels |
| **Privacy & Analytics** | Analytics tool and cookie banner |

Contact details moved from a separate **Contact** tab to **Company**, together with the social profiles,
because the footer and the search-engine data use them as one company identity. The two theme fields
moved from **Website** to **Design**. The old built-in theme selector is now labelled **Fallback Style**,
so editors no longer see two fields both called "Theme".

**Home › Configuration** holds the **Website Configuration** picker: which settings this website uses. Every
page of the website follows them, unless a page picks another Theme, Header or Footer on its **Layout** tab
(that page and the pages below it).

## 3. Page Layout (`pageLayout`)

Every page, article and Home has **Layout › Page Layout**. It sets the width of the page's sections;
the header and footer keep the site's width.

| Choice | Effect on `<main>` | Section width (desktop) |
| --- | --- | --- |
| Default | no class (unchanged markup) | the theme's section width |
| Narrow (reading width) | `umbfy-layout--narrow` | `--umbfy-container-default` (64rem) |
| Wide | `umbfy-layout--wide` | `--umbfy-container-extra-wide` (90rem) |
| Full width | `umbfy-layout--full` | 100%, page gutters kept |
| Landing page | `umbfy-layout--landing` | 100%, and no breadcrumb bar |

- Only `--umbfy-section-width` changes. A section or block that chooses its own width keeps it.
- It applies to the page itself, not the pages below it. Header, Footer and Theme on the same tab still
  apply to the pages below.
- On phones and tablets the layouts look the same; the content is already full width there.
- A site that copied `Views/Umbfy/Layout.cshtml` before 0.23 keeps working. To get the class, use
  `class="@site.MainClass"` on `<main>`. The Landing breadcrumb rule works either way.

### Page chrome (`showPageBanner`, `showPageBreadcrumbs`)

Two switches on the same tab, both on unless turned off, each applying to that page only:

| Switch | What it governs |
| --- | --- |
| Show Page Title Banner | The band carrying the page's title, under the breadcrumbs. It only appears when the page does not open with a Hero, which brings its own title. |
| Show Breadcrumbs | The trail back to the home page. |

- Both are drawn by the Default-On Toggle, so a page saved before they existed stores nothing and renders as it
  always did.
- The website's **Show Breadcrumbs** (Site Settings › Website) still wins: off for the site is off everywhere.
  So is the **Landing page** layout, which has never shown breadcrumbs.
- Turning the banner off on a page with no Hero keeps the page's `h1` for search engines and screen readers,
  out of sight. A page without one is a defect, not a layout choice.
- A site that copied `Views/Umbfy/Page.cshtml` keeps its own banner rule. To follow the switch, use
  `@if (Model.UmbfyShowsPageBanner())` in place of `@if (!Model.UmbfyStartsWithHero())`.

## 4. Upgrade (automatic)

On the first start of 0.23.0 (schema site-builder v12), the scheduling server:

1. renames the root "Website Settings" to "Global Configuration" (only if it still has that name);
2. creates Navigation and Designs under every Site Settings and Global Defaults node;
3. moves existing menus, headers and footers into Navigation, and themes into Designs. A move keeps the key
   and the published state, so every picker, page and URL keeps working;
4. regroups the settings tabs and relabels a few fields. Values are not touched.

The organise step runs once (key `UMBFY.StarterKit.ConfigurationFolders`). A node that cannot be moved is
logged and retried on the next start.

**Requests during an upgrade:**

- While a start changes the schema, front-end and backoffice requests get **503** with `Retry-After: 10`
  and a small "Updating" page. Static files are still served. This usually takes 5–20 seconds.
- This avoids a race inside Umbraco: a document type save and a page request that is building the
  published content type cache can wait on each other. On SQLite they wait forever.
- Normal restarts with nothing to upgrade never close the gate. It reopens after at most 5 minutes in any case.

**Verified:**

- All 216 pages of 15 starter sites upgraded from 0.22.0 render byte-identical HTML.
- A 0.15.0 database upgrades and serves all 103 pages.

The full acceptance report is in [PRODUCTION-VALIDATION.md](./PRODUCTION-VALIDATION.md).

## Upgrading from 0.32 or earlier

On the first start of 0.33.0 (schema `starter-kit-site-builder-v20`, after the 0.32 header/footer step), the
**Global Defaults** node is retired once (key `UMBFY.StarterKit.GlobalDefaultsRemoved`):

1. every field a website left empty and inherited from Global Defaults is copied into its Site Settings (live
   from live, an unpublished Global change stays an unpublished edit on the website; switches and domains are
   not copied);
2. Global Defaults' Header, Footer, Menu and Theme nodes that a website still uses (settings, Home or any page's
   Layout tab) are copied into that website's Navigation or Designs, and every reference points at the copy;
3. only when every website succeeded are Global Defaults and its document type deleted. Otherwise nothing is
   deleted, pages render as before and the step retries on the next start; the Starter Sites dashboard upgrade
   status gives advice.

Details: [WEBSITE-SETTINGS.md § 9](./WEBSITE-SETTINGS.md#9-upgrading-from-032-or-earlier).
