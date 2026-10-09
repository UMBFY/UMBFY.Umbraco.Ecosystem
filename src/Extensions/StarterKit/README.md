# UMBFY Starter Kit for Umbraco

Reusable website-building foundation for Umbraco: design tokens, theme engine contracts, component registry, and package installation boundaries.

**Status:** SK-00 / SK-00.1 / SK-01 design system / SK-02 Theme Engine (not yet published to NuGet.org)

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

## What is included (through SK-02)

- Semantic design tokens (color, typography, spacing, containers, responsive, radius, shadow, motion)
- Neutral light/dark + spacing presets with validation and deterministic JSON serialization
- Appearance resolution (component / section / responsive precedence)
- Namespaced CSS custom-property generation (`--umbfy-*`)
- Theme Engine: registry, inheritance, DB persistence, site activation, draft/publish, revision history, rollback, import/export, caching
- Component + button style presets; interaction-tracking extension contracts
- Component registry with a minimal text-section demonstration component
- Umbraco composer DI registration and backoffice package entrypoint boundary
- Installation manifest / schema ownership contracts
- Clean Umbraco 17/18 CMS validation hosts

## What is not included yet

- Official UMBFY company website
- Corporate / Pro / Enterprise starter kit packages
- Full component catalog or Design Studio UI (SK-03+)
- Button Group property editor / analytics dispatch
- Asset CDN publishing (SK-04)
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

## Support / Feedback

- Issues: https://github.com/UMBFY/UMBFY-Packages/issues
- License: MIT
