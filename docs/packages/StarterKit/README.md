# UMBFY Starter Kit — documentation

Reusable website-building platform for Umbraco. The official UMBFY company website will consume this package later from a separate repository via versioned NuGet packages.

**Package:** `0.106.0`. What shipped when: [CHANGELOG](../../../src/Extensions/StarterKit/CHANGELOG.md); phases: [roadmap](#roadmap). Latest end-to-end QA: [QA-REPORT-0.99.0-E2E-FULL-VALIDATION.md](./QA-REPORT-0.99.0-E2E-FULL-VALIDATION.md). MCP setup: [BACKOFFICE-MCP.md](./BACKOFFICE-MCP.md).

**V1 release programme (epic [#430](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues/430)):** scope freeze, component acceptance matrix and the binding migration contract live in [SK-R01-AUDIT-MATRIX.md](./SK-R01-AUDIT-MATRIX.md). Read it before changing theme persistence, headings, section styles or component schema.

The editor-side contract these milestones build against is
[VISUAL-EDITOR-CONTRACT.md](VISUAL-EDITOR-CONTRACT.md) (ADR-0021), alongside
[NATIVE-THEME-PERSISTENCE.md](NATIVE-THEME-PERSISTENCE.md) (ADR-0020) for where theme values live.
[DESIGN-RESOLUTION.md](DESIGN-RESOLUTION.md) (ADR-0022) states which level of the design system wins, per
property; it is the single precedence model.

**Start here:** [GETTING-STARTED.md](./GETTING-STARTED.md) (setup checklist and Help) · [STARTER-SITES.md](./STARTER-SITES.md) (one-click websites) · [GLOBAL-CONFIGURATION.md](./GLOBAL-CONFIGURATION.md) (settings, navigation, designs) · [WEBSITE-SETTINGS.md](./WEBSITE-SETTINGS.md) (multi-site, domains) · [MULTILINGUAL.md](./MULTILINGUAL.md) (languages) · [SITE-BUILDER.md](./SITE-BUILDER.md) (developers) · [EDITOR-GUIDE.md](./EDITOR-GUIDE.md) (content editors)

## Product purpose

UMBFY Starter Kit provides:

- Typed design-system contracts (tokens, typography, spacing, layout, breakpoints)
- Theme registration and resolution
- A reusable component registry
- Installation / schema-ownership boundaries
- Backoffice package loading for future Design Studio work

It is installable independently of any UMBFY marketing site.

## Architecture

Logical modules live in one packable RCL (`UMBFY.Umbraco.StarterKit`):

| Module | Role | SK-00 status |
| --- | --- | --- |
| Core | Options, schema versions, DI identity | Implemented |
| DesignSystem | Semantic tokens, presets, appearance resolution, validation, serialization | **SK-01 implemented** |
| ThemeEngine | Registry, inheritance, built-in themes (`IBuiltInThemes`); Theme nodes design websites | **SK-02 implemented**; store, activation, versioning, import/export retired in 0.69 |
| PropertyEditors | Lit PE UIs + value contracts + validation | **SK-03 implemented** |
| Backoffice / Api | Secured theme Management API + mutation gate | **SK-03 implemented** |
| Components | Registry, Text Section, foundation library (Header/Nav/Footer/Hero/Columns/Button Group/Social/Breadcrumbs) | **SK-05/SK-06 implemented** |
| PageBuilder | Block Grid Element Types + site-scoped globals | **SK-05/SK-06** |
| SiteBuilder | Published content → HTML, Home/Page/Article types, layout blocks, contact forms, sitemap/robots/404, site context, page controllers | **SK-07.6 implemented** |
| StarterSites | Blueprint catalogue, editor-aware value converter, themed SVG media, importer, Management API | **SK-07.6 implemented** |
| AssetPipeline | CSS compile/minify/hash, immutable storage, manifests, publish, preview, CDN/cache, rollback | **SK-04 implemented** |
| Installation | Manifest + schema ownership | Implemented |
| Backoffice | Registration strategy | Entrypoint boundary only |
| StarterKits | Corporate/Pro/Enterprise package ids | Contracts / ids only |

### Package boundaries

- NuGet id: `UMBFY.Umbraco.StarterKit`
- Planned later (not scaffolded yet): `.Corporate`, `.Pro`, `.Enterprise`
- Depends on `UMBFY.Umbraco.Shared` (`[1.1.0,2.0.0)`) and registers via `AddUmbfyPackage<T>()`
- Must not depend on `UMBFY.Umbraco.Web`, `UMBFY.Umbraco.Core`, Hub, or other extensions
- Must not embed UMBFY company website content

### Folder structure

```text
src/Extensions/StarterKit/
  UMBFY.Umbraco.StarterKit/     # packable RCL + Client
  tests/
  docs/
  README.md
  CHANGELOG.md
  umbraco-marketplace.json
docs/packages/StarterKit/       # contributor documentation
```

## Setup and build

```powershell
npm ci
dotnet restore
dotnet build src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/UMBFY.Umbraco.StarterKit.csproj -c Release
.\scripts\Pack-Extension.ps1 -Name Shared
.\scripts\Pack-Extension.ps1 -Name StarterKit
.\scripts\Validate-Package.ps1 -Name StarterKit
.\scripts\Validate-StarterKit-CleanInstall.ps1
```

Every gate that has to pass before publishing, its command and its last recorded result: [RELEASE-GATES.md](./RELEASE-GATES.md).

## Clean CMS validation (SK-00.1)

Isolated vanilla + NuGet CMS install against fresh SQLite databases (Umbraco 17 and 18). See [CLEAN-VALIDATION.md](./CLEAN-VALIDATION.md).

```powershell
$env:UMBFY_SK001_ADMIN_PASSWORD = '…'
.\scripts\Validate-StarterKitCmsInstall.ps1 -UmbracoMajor Both
```

## Design token model

- Schema: `umbfy.starterkit.design-tokens/1` (SK-01 additive; SK-00 JSON remains valid)
- Stable ids in `DesignTokenIds`
- Neutral light/dark via `DesignPresets` / `DesignTokens.CreateNeutralDefaults()`
- Validation via `DesignTokenValidator` (hex/rgba, clamp typography, shadows, breakpoints)
- Appearance merge via `AppearanceResolver`
- Deterministic JSON via `DesignTokenSerializer`
- CSS via `ICssGenerator.GenerateFromDesignTokens`
- Docs: [DESIGN-SYSTEM.md](./DESIGN-SYSTEM.md), [TOKENS.md](./TOKENS.md), [TYPOGRAPHY.md](./TYPOGRAPHY.md), [RESPONSIVE.md](./RESPONSIVE.md), [STYLING-INHERITANCE.md](./STYLING-INHERITANCE.md), [CSS-GENERATION.md](./CSS-GENERATION.md)

## Theme Engine (SK-02)

- **One theme source (0.69):** websites are designed with **Theme** nodes (Theme Designer), compiled to hashed `themes/*.css`. A page without one uses the built-in theme its website picks under **Fallback Style** (`IBuiltInThemes`: Neutral + four brand themes, read-only, compiled inline)
- Built-in themes register via `IThemeRegistry` and resolve via `IThemeInheritanceResolver`
- Neutral theme id: `umbfy.theme.neutral`
- Visual Theme Designer, Theme nodes and themes per page (SK-08.3): [THEME-DESIGNER.md](./THEME-DESIGNER.md)
- Newsletter/CRM integrations, consent-gated marketing pixels, UTM attribution (SK-09): [MARKETING.md](./MARKETING.md)
- Header styles and Header Design (SK-08.4.3): [HEADER-STYLES.md](./HEADER-STYLES.md)
- Menu Design and structured mega menus (SK-08.4.4): [MENU-STYLES.md](./MENU-STYLES.md)
- Hiding the intro and outro fields when their switches are off (#435): [PROPERTY-RULES.md](./PROPERTY-RULES.md)
- Footer layouts and Footer Design (SK-08.4.5): [FOOTER-STYLES.md](./FOOTER-STYLES.md)
- Component Design & Motion (SK-08.4.6): [COMPONENT-MOTION.md](./COMPONENT-MOTION.md)
- Global Configuration, Page Layout and production validation (SK-08.4.7): [GLOBAL-CONFIGURATION.md](./GLOBAL-CONFIGURATION.md), [PRODUCTION-VALIDATION.md](./PRODUCTION-VALIDATION.md)
- Site provisioning: clone a website, domains, editor groups (SK-08.5): [SITE-PROVISIONING.md](./SITE-PROVISIONING.md)
- Schema audit, removed and now-working fields, upgrade status (SK-10): [SCHEMA-AUDIT.md](./SCHEMA-AUDIT.md)
- Advanced Design & Layout Engine (SK-08.4): [ADVANCED-DESIGN-SYSTEM.md](./ADVANCED-DESIGN-SYSTEM.md), semantic tokens [GLOBAL-STYLE-TOKENS.md](./GLOBAL-STYLE-TOKENS.md), recipe schema 2 [THEME-MIGRATION.md](./THEME-MIGRATION.md)
- Docs: [THEME-ENGINE.md](./THEME-ENGINE.md), [THEME-INHERITANCE.md](./THEME-INHERITANCE.md), [BUTTON-STYLE-PRESETS.md](./BUTTON-STYLE-PRESETS.md). History (retired in 0.69): [THEME-PERSISTENCE.md](./THEME-PERSISTENCE.md), [THEME-ACTIVATION.md](./THEME-ACTIVATION.md), [THEME-VERSIONING.md](./THEME-VERSIONING.md), [THEME-IMPORT-EXPORT.md](./THEME-IMPORT-EXPORT.md), [THEME-CACHING.md](./THEME-CACHING.md)

## Component contract

- `IComponentDescriptor` + `IComponentRegistry` (single registry)
- SK-05: `umbfy.component.text-section`
- SK-06: Header, Navigation, Footer, Branding, Hero, Section, Columns, Button Group, Social Links, Breadcrumbs
- Docs: [FOUNDATION-COMPONENTS.md](./FOUNDATION-COMPONENTS.md), [MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md), [HERO.md](./HERO.md), [BUTTON-GROUP.md](./BUTTON-GROUP.md)
- Parked for v2: [ROADMAP-V2.md](./ROADMAP-V2.md) (Hero ideas and follow-ups)

## Installation approach

1. Pack `UMBFY.Umbraco.StarterKit`
2. Install the nupkg into a clean consumer host (see clean-install script)
3. Umbraco discovers `StarterKitComposer` and loads App_Plugins
4. The backoffice shows the UMBFY login screen and header logo: the Starter Kit turns on the Hub's branding
   (`UMBFY:Hub:Branding:Enabled`) as the lowest-priority configuration value. A site sets the key to `false` to keep
   Umbraco's own, or sets `Umbraco:CMS:Content` images for a client's logo (see the Hub README).

## Version compatibility

| Channel | Host pin | Package range |
| --- | --- | --- |
| 17 | 17.9.0 | `[17.0.0,19.0.0)` |
| 18 | 18.4.0 (default) | `[17.0.0,19.0.0)` |

Use repository `-p:UmbracoChannel=17|18` for host validation. The host pins are
`Umbraco17HostVersion` / `Umbraco18HostVersion` in `Directory.Build.props`.

### Security prerequisite for a site (V1 issue #268)

A site built on this package needs **one** line of its own, in the site project:

```xml
<PackageReference Include="Microsoft.Bcl.Cryptography" Version="10.0.16" />
```

Umbraco 17.9.0 and 18.4.0 both resolve `Microsoft.Bcl.Cryptography` 10.0.2, which carries a high-severity
advisory ([GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg)). The pin above clears it; the
validation host already carries it. It is **not** declared by the package, because a transitive pin in a library
is forced on every consumer, including sites on an Umbraco version where it does not apply — a host chooses its
own framework servicing level (ADR-0003 keeps the package's range wide on purpose).

Although the package's range starts at 17.0.0, a secure install wants a **current patch**. Measured on a plain
consumer project that references only the four `Umbraco.Cms.*` packages (see
[RELEASE-GATES.md](./RELEASE-GATES.md) for the method and the full result):

| Umbraco | Vulnerable transitive packages |
| --- | --- |
| 17.0.0 | 5 |
| 17.5.0 | 3 |
| 17.9.0 | 1 (`Microsoft.Bcl.Cryptography`) |
| 18.4.0 | 1 (`Microsoft.Bcl.Cryptography`) |

None of them is a dependency this package declares, and that is checked rather than asserted:
`scripts/Validate-StarterKitAdvisories.ps1` restores a vanilla consumer and one with the packed Starter Kit at
each pinned host version and fails if installing the package adds any advisory, or if the pin above stops
clearing this one. It runs in the self-hosted QA workflow and writes
`artifacts/starter-kit/advisories/<runId>.json`.

## Testing

```powershell
dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests
dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.ArchitectureTests
dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Umbraco17.Tests
.\scripts\Pack-Extension.ps1 -Name StarterKit
.\scripts\Validate-Package.ps1 -Name StarterKit
.\scripts\Validate-StarterKit-CleanInstall.ps1 -UmbracoMajor Both
```

## Roadmap

IDs follow the CHANGELOG. Earlier versions of this table reused SK-08, SK-09 and SK-10 for plans that later
shipped under other names; those plans are listed under their new IDs below.

### Shipped

| Phase | Version | Focus |
| --- | --- | --- |
| SK-00 – SK-00.1 | 0.1 | Foundation, architecture, clean Umbraco baseline and isolated validation |
| SK-01 – SK-04 | 0.2 – 0.5 | Design system, theme engine, property editors, CSS and asset pipeline |
| SK-05 – SK-07 | 0.6 – 0.8 | Component framework and Block Grid, global and foundation components, content and marketing components |
| SK-07.5 – SK-07.6 | 0.9 – 0.12 | Site Builder (rendering, page types, layout blocks, site CSS) and Starter Sites (5 kits, importer, dashboard) |
| SK-08.1 | 0.13 | Website Settings, multi-site and domains |
| SK-08.2 | 0.14 | Menus, headers, footers, mega menus |
| SK-08.3 | 0.15 | Theme Designer, themes as content |
| SK-09 | 0.16 | Marketing: newsletter/CRM providers, consent-gated pixels, UTM |
| SK-08.4.1 – SK-08.4.6 | 0.17 – 0.22 | Advanced design engine: tokens, header, menu, footer and component designers, motion |
| SK-08.4.7 | 0.23 | Global Configuration, Page Layout, production validation |
| SK-08.5 | 0.24 | Site provisioning: clone, domains, editor groups |
| SK-10 | 0.25 | Install/upgrade hardening: schema audit, unused fields removed, upgrade status and **Run upgrade now** |
| Audit close-out | 0.26 | 2026-10-11 audit P0/P1: docs, kit polish, accessibility pass, backoffice gallery automation ([AUDIT-TASKS](./AUDIT-TASKS-2026-10-11.md)) |
| Core close-out | 0.27 | Footer logo for dark backgrounds, Navigation catalogue entry, stale docs, unattended audit screenshots |
| SK-08.6 | 0.28 | Footer Builder: footers built from rows of blocks, "Start from this style" ([FOOTER-BUILDER.md](./FOOTER-BUILDER.md)) |
| SK-08.7 | 0.29 | Header Builder: headers built from rows with start/centre/end zones, floating bars, phone menu from the blocks ([HEADER-BUILDER.md](./HEADER-BUILDER.md)) |
| SK-08.8 | 0.30 | Website Header / Footer pickers (a Navigation node for every page) and a live Layout Preview above the Custom Layouts |
| SK-08.9 | 0.31 | Header Search and Language Switcher blocks, Search Results page block, document type clean-up (folders, plain names, unused data types removed) |
| SK-08.10 | 0.32 | One place to design headers and footers: Header/Footer nodes only, settings keep the Website Header/Footer pickers; automatic upgrade |
| SK-08.11 | 0.33 | Global Defaults removed: each website's Site Settings are complete (Home picks them, pages override on the Layout tab); automatic upgrade |
| SK-08.12 | 0.34 | Shared design editors: colour schemes with automatic AA text, typography semantics vs looks, background/button/card/grid editors, section overlap, unified settings tabs, component field review ([PROPERTY-EDITORS.md](./PROPERTY-EDITORS.md#shared-design-editor-framework-0340-sk-0812)) |
| SK-08.13.1 | 0.35 | Feature item Design settings (per-item scheme, typography, Design & Motion, span) |
| SK-08.13 | 0.36 | Statistics / Testimonials / Pricing plan item Design settings; catalogue field labels; Blank kit Expand polish ([QA-REPORT-0.36.0-COMPONENT-LIBRARY.md](./QA-REPORT-0.36.0-COMPONENT-LIBRARY.md)) |
| Theme Designer | 0.37 – 0.69 | Designs gallery, Theme Designer 2.0, one theme model ([THEME-DESIGNER.md](./THEME-DESIGNER.md)) |
| V1 component pass | 0.70 – 0.98 | Every block production-ready, one at a time (Hero 0.72–0.80 … Text Section 0.94), Bottom Dock 0.95, Map & Location 0.96, Safe Embed / Code Block 0.97, kit refresh 0.98 |
| V1 platform | 0.99 – 0.103 | Licensing plans 0.99, Instagram Feed 0.100, HTML Embed 0.101, sitemaps and structured data 0.102, Getting Started checklist and Help 0.103 ([GETTING-STARTED.md](./GETTING-STARTED.md)) |

### V1 release checklist

Tracked as GitHub issues labelled `starter-kit` + `v1`. "Built" means the feature exists in the package; an issue
closes only with the release-candidate evidence it asks for (both Umbraco channels).

| Issue | Item | State |
| --- | --- | --- |
| #267 | First-run setup and Help guide | Built in 0.103 (Getting Started dashboard) |
| #270 | Header burger menu and mobile Bottom Dock | Built (mobile navigation, 0.95 Bottom Dock); browser evidence on Umbraco 17.9 and 18.4 (RELEASE-GATES §21) |
| #271 | Maps and locations | Built (0.96 Map & Location); browser evidence on Umbraco 17.9 and 18.4 (RELEASE-GATES §21) |
| #272 | Safe Embed and approved widgets | Built (0.97 Safe Embed, 0.101 HTML Embed, ADR-0017); browser evidence on Umbraco 17.9 and 18.4 (RELEASE-GATES §21) |
| #265 | Release-candidate audit and component acceptance matrix | 0.106.0 RC: every Accepted design (159) found in the browser on Umbraco 17.9 and 18.4, gallery of 161 pictures (RELEASE-GATES §25). Open until you review the gallery |
| #266 | Fresh NuGet install and upgrade regression, Umbraco 17/18 | Evidence complete locally on 17.9 and 18.4: a fresh install with Shared/Hub from nuget.org, first and second website, publish, restart (RELEASE-GATES §23); upgrade 0.104 → 0.105 with real content (gate 10). Open until CI runs it |
| #268 | Security, accessibility, SEO and performance gates | Gates added in #512 (versioned asset URLs, anti-spam, first paint; RELEASE-GATES §24). Open until CI runs them |
| #269 | NuGet and Marketplace release preparation | Package checks pass on `develop` 0.106.0, dependencies resolve from nuget.org, no source maps shipped (FIRST-PUBLICATION, "Starter Kit"). Bumped to 0.106.0; waits on your publish |
| #273 | UMBFY website pilot on the packaged kit | Open |

### Next

| ID | Focus | Status |
| --- | --- | --- |
| SK-08.14 | Core polish: Privacy/Terms short URLs, Theme vs Fallback Style clarity (done: Related Content kit sample; Header Search seeded in the SaaS kit; legal links verified, pages live at `/privacy-policy/` and `/terms-of-use/`) | Next |
| SK-08-CORP | Corporate Starter Kit package (`UMBFY.Umbraco.StarterKit.Corporate`; contract exists) | Planned |
| SK-11 | Pro package boundaries | Planned |
| SK-12 | Enterprise package boundaries | Planned |
| SK-13 | Marketplace / NuGet.org readiness | Planned |
| SK-14 – SK-15 | Production hardening, release acceptance | Planned |
| SK-UX-1 | Design Studio / Component Explorer | Deferred |
| SK-UX-2 | Analytics dispatch runtime (consent-gated) | Not started |

"Theme preview & variants" (the old SK-09 plan) shipped across SK-08.3 – SK-08.4: Theme Designer previews, and
variants for every component. "Installation / upgrade hardening" (the old SK-10 plan) shipped in 0.23 (upgrade
gate) and 0.25 (schema audit and upgrade status). Nothing from it remains open.
