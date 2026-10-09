# Foundation Components (SK-06)

Production-ready global and section components built on the SK-05 Component Framework.

**Package version:** `0.7.1`  
**Schema installer:** `starter-kit-component-schema-v2` / `umbfy.starterkit.component-schema/2`

## Status

**Implemented.** Extends the single `IComponentRegistry` — no competing registries, renderers, or theme systems.

## Components

| Component | Id | Content alias | Settings alias | Scope |
| --- | --- | --- | --- | --- |
| Header | `umbfy.component.header` | `umbfyHeaderSettings` | `umbfyHeaderSettings` | Site (global) |
| Navigation | `umbfy.component.navigation` | `umbfyNavigationSettings` | `umbfyNavigationSettings` | Site |
| Footer | `umbfy.component.footer` | `umbfyFooterSettings` | `umbfyFooterSettings` | Site |
| Branding | `umbfy.component.branding` | `umbfyBranding` | `umbfyBranding` | Site |
| Hero | `umbfy.component.hero` | `umbfyHero` | `umbfyHeroSettings` | Block Grid |
| Section Container | `umbfy.component.section-container` | `umbfySectionSettings` | `umbfySectionSettings` | Layout |
| Columns | `umbfy.component.columns` | `umbfyColumnsSettings` | `umbfyColumnsSettings` | Layout |
| Button Group | `umbfy.component.button-group` | `umbfyButtonGroup` | `umbfySectionSettings` | Block / nested |
| Social Links | `umbfy.component.social-links` | `umbfySocialLink` | `umbfySocialLink` | Site / nested |
| Breadcrumbs | `umbfy.component.breadcrumbs` | `umbfyBreadcrumbs` | `umbfyBreadcrumbs` | Page |
| Text Section | `umbfy.component.text-section` | `umbfyTextSection` | `umbfyTextSectionSettings` | Block Grid (SK-05) |

## Architecture

```text
Site Scope → ISiteConfigurationStore → Header / Footer / Branding / Social
Published Page → Block Grid → Hero / Text Section / Columns / Button Group
→ Component Registry → Variant → AppearanceResolver → Theme CSS → Markup / Razor
```

Global Header and Footer are **not** forced into every page's Block Grid. They resolve from site-scoped configuration (`ISiteConfigurationStore` / `ISiteConfigurationResolver`). SK-08 expands Document Type ownership; CleanHost uses `InMemorySiteConfigurationStore` with demo content.

## Key types

| Contract | Role |
| --- | --- |
| `IFoundationComponentRenderer` | Builds Header/Footer/Hero render models |
| `IFoundationMarkupRenderer` | Deterministic HTML for tests and CMS smoke |
| `INavigationResolver` | Nested nav, active state, depth/safety validation |
| `ISocialLinkResolver` | Platform links with safe `rel`/`target` |
| `IBreadcrumbBuilder` | Hierarchy trail + optional BreadcrumbList JSON-LD |
| `ButtonGroupAppearance` | Min/max items, alignment, gap, mobile stack |
| `FoundationComponentRegistration` | Registers all SK-05 + SK-06 descriptors |

## Theme & assets

Appearance precedence: Core Defaults → Active Theme → Component Preset → Variant → Section Override → Responsive Override.

CSS dependencies use SK-04 manifests (`theme-css`, `component:hero`, `component:button-group`, etc.). Mobile navigation ships as `umbfy-mobile-nav.js` (vanilla, no framework).

## Validation smoke

- Unit: `FoundationComponentsTests`
- CMS: `/__umbfy/validation/foundation-components/smoke`
- Demo document type: `umbfySk06DemoPage`

## Related docs

[GLOBAL-COMPONENTS.md](./GLOBAL-COMPONENTS.md) · [HEADER.md](./HEADER.md) · [NAVIGATION.md](./NAVIGATION.md) · [MOBILE-NAVIGATION.md](./MOBILE-NAVIGATION.md) · [FOOTER.md](./FOOTER.md) · [HERO.md](./HERO.md) · [BUTTON-GROUP.md](./BUTTON-GROUP.md) · [SOCIAL-LINKS.md](./SOCIAL-LINKS.md) · [BREADCRUMBS.md](./BREADCRUMBS.md) · [SECTION-LAYOUT.md](./SECTION-LAYOUT.md) · [COMPONENT-RESPONSIVE.md](./COMPONENT-RESPONSIVE.md) · [COMPONENT-ACCESSIBILITY.md](./COMPONENT-ACCESSIBILITY.md)
