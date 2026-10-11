# UMBFY Starter Kit — documentation

Reusable website-building platform for Umbraco. The official UMBFY company website will consume this package later from a separate repository via versioned NuGet packages.

**Phase:** SK-00 → SK-08.1 Website Settings & multi-domain (`0.13.0`)

**Start here:** [STARTER-SITES.md](./STARTER-SITES.md) (one-click websites) · [WEBSITE-SETTINGS.md](./WEBSITE-SETTINGS.md) (multi-site, domains) · [SITE-BUILDER.md](./SITE-BUILDER.md) (developers) · [EDITOR-GUIDE.md](./EDITOR-GUIDE.md) (content editors)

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
| ThemeEngine | Registry, inheritance, persistence, activation, versioning, import/export, caching | **SK-02 implemented** |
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
- Depends on `UMBFY.Umbraco.Shared` (`[1.0.0,2.0.0)`) and registers via `AddUmbfyPackage<T>()`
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

- Register via `IThemeRegistry` (built-in) / `UpsertManaged` + `IThemeStore` (persisted)
- Resolve via `IThemeResolver` / `IThemeInheritanceResolver` / `IThemeManagementService`
- Neutral theme id: `umbfy.theme.neutral`
- Visual Theme Designer, Theme nodes and themes per page (SK-08.3): [THEME-DESIGNER.md](./THEME-DESIGNER.md)
- Newsletter/CRM integrations, consent-gated marketing pixels, UTM attribution (SK-09): [MARKETING.md](./MARKETING.md)
- Header styles and Header Design (SK-08.4.3): [HEADER-STYLES.md](./HEADER-STYLES.md)
- Menu Design and structured mega menus (SK-08.4.4): [MENU-STYLES.md](./MENU-STYLES.md)
- Footer layouts and Footer Design (SK-08.4.5): [FOOTER-STYLES.md](./FOOTER-STYLES.md)
- Component Design & Motion (SK-08.4.6): [COMPONENT-MOTION.md](./COMPONENT-MOTION.md)
- Global Configuration, Page Layout and production validation (SK-08.4.7): [GLOBAL-CONFIGURATION.md](./GLOBAL-CONFIGURATION.md), [PRODUCTION-VALIDATION.md](./PRODUCTION-VALIDATION.md)
- Site provisioning: clone a website, domains, editor groups (SK-08.5): [SITE-PROVISIONING.md](./SITE-PROVISIONING.md)
- Schema audit, removed and now-working fields, upgrade status (SK-10): [SCHEMA-AUDIT.md](./SCHEMA-AUDIT.md)
- Advanced Design & Layout Engine (SK-08.4): [ADVANCED-DESIGN-SYSTEM.md](./ADVANCED-DESIGN-SYSTEM.md), semantic tokens [GLOBAL-STYLE-TOKENS.md](./GLOBAL-STYLE-TOKENS.md), recipe schema 2 [THEME-MIGRATION.md](./THEME-MIGRATION.md)
- Docs: [THEME-ENGINE.md](./THEME-ENGINE.md), [THEME-INHERITANCE.md](./THEME-INHERITANCE.md), [THEME-PERSISTENCE.md](./THEME-PERSISTENCE.md), [THEME-ACTIVATION.md](./THEME-ACTIVATION.md), [THEME-VERSIONING.md](./THEME-VERSIONING.md), [THEME-IMPORT-EXPORT.md](./THEME-IMPORT-EXPORT.md), [BUTTON-STYLE-PRESETS.md](./BUTTON-STYLE-PRESETS.md), [THEME-CACHING.md](./THEME-CACHING.md)

## Component contract

- `IComponentDescriptor` + `IComponentRegistry` (single registry)
- SK-05: `umbfy.component.text-section`
- SK-06: Header, Navigation, Footer, Branding, Hero, Section, Columns, Button Group, Social Links, Breadcrumbs
- Docs: [FOUNDATION-COMPONENTS.md](./FOUNDATION-COMPONENTS.md), [MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md), [HERO.md](./HERO.md), [BUTTON-GROUP.md](./BUTTON-GROUP.md)

## Installation approach

1. Pack `UMBFY.Umbraco.StarterKit`
2. Install the nupkg into a clean consumer host (see clean-install script)
3. Umbraco discovers `StarterKitComposer` and loads App_Plugins

## Version compatibility

| Channel | Host pin | Package range |
| --- | --- | --- |
| 17 | 17.6.2 | `[17.0.0,19.0.0)` |
| 18 | 18.1.1 (default) | `[17.0.0,19.0.0)` |

Use repository `-p:UmbracoChannel=17|18` for host validation.

## Testing

```powershell
dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests
dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.ArchitectureTests
dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Umbraco17.Tests
.\scripts\Pack-Extension.ps1 -Name StarterKit
.\scripts\Validate-Package.ps1 -Name StarterKit
.\scripts\Validate-StarterKit-CleanInstall.ps1 -UmbracoMajor Both
```

## Development phases SK-00 through SK-15

| Phase | Focus | Status |
| --- | --- | --- |
| SK-00 | Foundation, architecture, project setup | **Implemented** |
| SK-00.1 | Clean Umbraco baseline & isolated validation | **Implemented** |
| SK-01 | Design System Foundation | **Implemented** |
| SK-02 | Theme Engine | **Implemented** |
| SK-03 | Property editors | **Implemented** |
| SK-04 | CSS & asset pipeline | **Implemented** |
| SK-05 | Component Framework, Block Grid & rendering | **Implemented** |
| SK-06 | Global components & foundation library | **Implemented** |
| SK-07 | Content & marketing components | **Implemented** |
| SK-07.5 | Site Builder: rendering pipeline, page types, layout blocks, site CSS, editor pickers | **Implemented** |
| SK-07.6 | Starter Sites: 5 complete kits, 4 brand themes, importer + dashboard, contact forms, articles, sitemap/robots/404, responsive images | **Implemented** |
| SK-08 | Corporate Starter Kit package | Planned |
| SK-09 | Theme preview & variants | Planned |
| SK-10 | Installation / upgrade hardening | Planned |
| SK-11 | Pro package boundaries | Planned |
| SK-12 | Enterprise package boundaries | Planned |
| SK-13 | Marketplace / docs readiness | Planned |
| SK-14 | Production hardening | Planned |
| SK-15 | Release acceptance | Planned |

Phases after SK-00 are design intent only until implemented.
