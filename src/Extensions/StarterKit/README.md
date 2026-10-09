# UMBFY Starter Kit for Umbraco

Reusable website-building foundation for Umbraco: design tokens, theme engine contracts, component registry, and package installation boundaries.

**Status:** SK-00 foundation + SK-00.1 clean baseline validation (not yet published to NuGet.org)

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

## What SK-00 includes

- Design token models with validation and deterministic JSON serialization
- Theme registry / resolver with a neutral test theme
- Component registry with a minimal text-section demonstration component
- Umbraco composer DI registration and backoffice package entrypoint boundary
- Installation manifest / schema ownership contracts

## What SK-00 does not include

- Official UMBFY company website
- Corporate / Pro / Enterprise starter kit packages
- Full component catalog, Design Studio UI, CSS compiler, or theme preview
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
