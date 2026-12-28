# Global Components

Site-scoped UI shared across pages: Header, primary Navigation, Footer, Brand Identity, Social Links, and optional site CTA.

## Ownership

| Concern | Owner |
| --- | --- |
| Runtime contract | `SiteConfiguration` |
| Persistence (SK-06) | `ISiteConfigurationStore` (CleanHost: in-memory demo) |
| Persistence (SK-08) | Umbraco Document Types under Global Configuration (`umbfyWebsiteSettings`) |
| Theme | Active theme for site scope |
| Permissions | Umbraco content/settings authorization (no unrestricted view paths) |

Do **not** duplicate Header/Footer into every page Block Grid. Editors configure once per site.

## Resolution

```text
Site Scope Id
→ ISiteConfigurationResolver
→ Brand + PrimaryNavigation + Header + Footer + SocialLinks + DefaultCta
→ IFoundationComponentRenderer
→ Razor / FoundationMarkupRenderer
```

## Minimum site configuration fields

- Site identifier / name
- Logo / alternate logo / text fallback
- Primary navigation root items
- Header configuration (variant, sticky, CTA visibility)
- Footer configuration (variant, link groups, copyright)
- Social link collection
- Optional default CTA button group
- Theme reference

## Multi-site

`SiteConfiguration.SiteScopeId` keys configuration per site. Theme activation remains site-scoped via Theme Engine (`ThemeSiteScope`).

## Migration

Schema installer v2 provisions Element Type aliases and a minimal `umbfySk06DemoPage` structure (the SK-06 `umbfySiteSettings` element is removed in 0.25.0). Installation is idempotent, collision-aware, and does not overwrite customer-customized Document Types with matching aliases when ownership is tracked.

## Out of scope (SK-08)

Full enterprise Site Settings document library, multi-language site trees, and Design Studio site chrome.
