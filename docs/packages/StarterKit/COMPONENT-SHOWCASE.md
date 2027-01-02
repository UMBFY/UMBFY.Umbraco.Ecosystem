# Component Showcase — architecture

A complete, theme-aware demonstration of every registered component and of the global design system,
built from the registry rather than from a hand-kept inventory, and editable with the same native
Umbraco editors a customer uses. Written before implementation (V1, Phase 2).

## Decisions

**It is a starter-site blueprint subtree, not a second mechanism.** Showcase pages are ordinary
`umbfyPage` documents with ordinary Block Grid content, produced as `BlueprintPage` nodes and imported by
the existing `StarterSiteImporter`. No new document type, no static HTML library, no second renderer. A
customer can open any example, read its settings and rebuild it on a page of their own.

**It is generated.** `ShowcaseBlueprintBuilder` walks `IComponentRegistry.GetAll()` and, per descriptor,
its `Category`, `SupportedVariants`, `DefaultVariantId`, `Capabilities`, `ContentElementAlias` and
`SettingsElementAlias`. A component added to the registry appears in the showcase with no further work;
a variant added to a descriptor appears on that component's page. Nothing is listed twice and nothing
drifts, which is the failure mode of a hand-written catalogue.

**It follows the site's theme.** Pages carry no colours or CSS of their own. The design-system pages read
the derived `design` snapshot (ADR-0020) — palette, typography roles, section styles, button styles,
spacing — so a change on the theme's native tabs changes the showcase on the next render. No theme CSS is
copied.

**It is owned, per site.** Every generated node takes a deterministic key: `GUIDv5(showcase-namespace,
siteKey + ":" + nodeId)`. A site-scoped record `UMBFY.StarterKit.Showcase.<siteKey>` holds the generator
version and the keys it created. That makes install idempotent, lets a later release add new variant
blocks without touching an edited page, and lets removal delete exactly what was created and nothing else.

**It stays out of the public site.** Every showcase page sets `noIndex`, which the existing
`UmbfySitemap` already honours (`UmbfySitemap.cs:86`) and which emits `noindex, nofollow`. `noindex` is not
access control: the showcase root is also offered for Umbraco public access protection at install time, and
the docs say plainly which of the two does what.

**Chrome is demonstrated in isolation.** Header, Navigation, Footer, Branding, Social Links and Breadcrumbs
are site chrome; a content page cannot hold three competing headers. Each is shown on its own preview page
that renders the real chrome for a named configuration. The matrix's three "not a block" components are
documented, not faked.

## Shape

```
Showcase (index, noIndex)
├── Design system
│   ├── Colours and schemes · Typography and semantic headings · Fonts
│   ├── Buttons and states · Section styles · Spacing · Containers and grids
│   ├── Borders, shadows, radius · Gradients · Backgrounds and motion · Icons
│   └── Intro and Outro
└── Components  (one page per registered component, grouped by its registry category)
    ├── navigation · heroes · content · layout · cta · features · cards · media
    └── …any category a new descriptor introduces
```

Each component page shows: the default variant first and labelled as the default, then **every** registered
variant in its own section headed with the variant's name so a customer can reproduce it; the settings that
apply to that component; an empty/optional-content state where the component supports one; and realistic
copy. Images come from `SvgTemplates`, which are packaged, theme-coloured and offline — no external
service, no lorem ipsum, no broken image.

## Every option of every component

`UMBFY:StarterKit:Showcase:AllOptions` (default `false`) adds pages under each component's page, one labelled example
per option, for checking a theme or a release:

| Page | Shows |
| --- | --- |
| Backgrounds and looks | The 12 built-in colour schemes, gradients, colours, photo, video and transparent; each panel look on a page, light, dark, brand, gradient, photo and video background |
| Settings and motion | The component's own settings, then alignment, width, padding, border, corners, shadow, hover, position and animation, one value at a time |
| Pictures and video (Hero) | Every media style with a picture, a video file, YouTube and Vimeo |
| Controls and automatic change (Hero Slider) | Every style with each kind of controls, and changing by itself |

About 60 extra pages (four to six minutes to install on SQLite), so it is off on customers' sites. Turn it on and use
**Install Component Showcase** again: only missing pages are added. Options are shown one at a time, not in every
combination. Section styles are not included: they belong to a theme and are on the design system's own page.
`ShowcaseOptionPages` holds the list; `motion.webm` is the package's own clip.

## Lifecycle

| Path | Behaviour |
| --- | --- |
| Create a website from a starter site | "Include Component Showcase", on by default, generated with the chosen theme |
| Package installed into an existing website | Nothing is created. An explicit **Install Component Showcase** action on the Help dashboard |
| Re-install | Idempotent by key: missing nodes are added, existing nodes are left as the customer edited them |
| New release with new variants | Only the missing variant blocks are added; edited pages are not rewritten |
| Remove | Deletes only the keys in that site's ownership record. With Content Guard installed, the dashboard shows the links to the showcase and confirms them (Safe Delete); a Block policy stops it, with Content Guard's reason |
| Multiple sites | Each site has its own showcase and its own record, generated under its own theme |
| Restart | Content, so it survives by construction; covered by the clean-host restart pass |

Developer-registered layouts (#438) are discoverable through the same registry walk; a demonstration is
produced only when the developer registers a demo fixture for it, and the absence is reported rather than
guessed at.

## Installing on SQLite

SQLite allows one writer. The install creates and publishes forty-odd pages in one scope, so on a SQLite
development host it fails at the end — "the site database was locked by something else writing to it" —
when another connection is busy, such as the backoffice open in a second tab. The pages it had already
written stay on the website, so the failure reports how many are standing: run the install again, which is
idempotent and finishes what is missing, or remove the showcase to clear them. Removal itself is quick (44
pages in about four seconds) and is unaffected. Production hosts run SQL Server, where this does not arise.

## What this must never do

Create or publish content on a package install; change an existing site's navigation; overwrite a page a
customer has edited; appear in a production sitemap; depend on a third party at render time (ADR-0015);
duplicate the rendering pipeline, the theme CSS or the component inventory.

## Acceptance

Every registered component and every built-in variant appears, with an explicit result per case — covered,
not applicable, or not testable, each with a reason. The count is checked against the registry in a test, so
a new component fails the build until it is accounted for. Browser evidence per category at 1440 / 768 / 390,
and theme-change propagation proven by editing a theme value and re-rendering a showcase page.

## Implementation (0.104)

| Piece | Where |
| --- | --- |
| Plan (pages, media, acceptance cases) | `StarterSites/Showcase/ShowcaseBlueprintBuilder.cs` |
| Design-system pages | `StarterSites/Showcase/ShowcaseDesignSystemPages.cs` |
| Install / status / remove | `StarterSites/Showcase/ShowcaseInstaller.cs` |
| HTTP | `starter-sites/{homeKey}/showcase` — `GET` status, `POST` install, `DELETE` remove (admin for the writes) |
| Create-a-site option | `StarterSiteImportRequestModel.IncludeComponentShowcase`, default **true**; the wizard's checkbox is checked |
| Existing site | Getting Started dashboard → the website's card → **Install Component Showcase** |
| Ownership record | `IKeyValueService`, key `UMBFY.StarterKit.Showcase.<homeKey:N>` |

Two rules carry the whole installer: it records every node it creates against the site, and it never writes to a
node it did not create. So a second install adds only what is missing, an editor's changes to a demonstration page
survive it, and removal deletes exactly the recorded nodes.

### Design-system pages

`Design system` holds one child per topic — Colours and schemes, Typography, Buttons, Sections and spacing,
Backgrounds and motion, Intro and outro. Each is generated from the catalogue the theme itself is built from
(`DesignTokenIds`, `TypographyRoles`, `ButtonStyleCatalog`, `SpacingPreset`), and carries no CSS of its own: a
colour band is a real Section Container whose background is a *semantic token*, a button is a real button in a CTA
block. `ShowcaseDesignSystemTests` asserts the pages against those catalogues (and that no literal colour appears),
so editing the theme on its native tabs changes these pages at the next render, with nothing to regenerate.

## Verified on a real site (Umbraco 18 validation host, 2026-12-20)

Against the QA Blank website, through the Management API and then in Chromium:

| Check | Result |
| --- | --- |
| Install into an existing site | 44 pages, 14 images, **no warnings** |
| Install again | 0 created, nothing rewritten (answers without opening a write transaction) |
| Remove | 44 pages removed; status back to not installed; site's own 7 pages untouched |
| Front end | every showcase and design-system page 200, `noindex, nofollow`, no console errors |
| Sitemap | still the site's own 7 URLs; no showcase page listed |

### Defects this found and fixed

1. **Pages published by the package answered 404.** `IContentService.Publish` does not write the routing
   table `IDocumentUrlService` owns, so a page published that way is unreachable until a full URL rebuild —
   the first-boot site only works because that rebuild runs while the table is still empty. Every creator of
   routable pages now registers its segments: the showcase installer, `StarterSiteImporter` (any site created
   after first boot) and `SiteProvisioningService` (every cloned site).
2. **Dark bands rendered dark headings.** A nested block carries `data-umbfy-theme`, which re-declares the
   theme's token values and cancelled the `.umbfy-on-dark` flip of its parent, so any block inside a dark,
   brand or image section had unreadable headings. `umbfy-site.css` now re-applies the flip to descendants
   that paint no surface of their own.
3. Smaller: text copy written to a property the text component does not have, item headings under the wrong
   alias, and a second install contending with the first one's cache work.
