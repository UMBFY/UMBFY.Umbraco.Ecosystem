# UMBFY Starter Kit for Umbraco

Reusable website-building foundation for Umbraco: design tokens, theme engine, property editors, CSS asset pipeline, component registry, and foundation / global components.

**Status:** SK-00 → SK-06 foundation components (package `0.7.1`; not yet published to NuGet.org)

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

## What is included (through SK-06)

- Semantic design tokens and Theme Engine (SK-01/SK-02)
- Lit property editors for styling configuration (SK-03)
- Production CSS asset pipeline (SK-04)
- Component Framework + Text Section Block Grid slice (SK-05)
- Foundation library: Header, Navigation (mobile drawer), Footer, Branding, Hero (5 variants), Section Container, Columns, Button / Button Group, Social Links, Breadcrumbs (SK-06)
- Site-scoped configuration contract for Header/Footer
- Clean Umbraco 17/18 CMS validation hosts

## What is not included yet

- Official UMBFY company website
- Corporate / Pro / Enterprise starter kit packages
- Full marketing component catalogue / Design Studio dashboard
- Analytics dispatch runtime (tracking metadata only)
- NuGet.org publishing

## Configuration

```json
{
  "UMBFY": {
    "StarterKit": {
      "ActiveThemeId": "umbfy.theme.neutral",
      "RegisterBuiltInDefaults": true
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

See [CLEAN-VALIDATION.md](../../docs/packages/StarterKit/CLEAN-VALIDATION.md).

## Documentation

Contributor docs: [docs/packages/StarterKit](../../docs/packages/StarterKit/README.md)

SK-06: [FOUNDATION-COMPONENTS.md](../../docs/packages/StarterKit/FOUNDATION-COMPONENTS.md)

## Support / Feedback

- Issues: https://github.com/UMBFY/UMBFY-Packages/issues
- License: MIT
