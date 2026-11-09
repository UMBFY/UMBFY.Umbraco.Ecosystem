# Starter Kit architecture notes (SK-00)

## Key decisions

1. **Single packable RCL** — logical modules are namespaces/folders inside `UMBFY.Umbraco.StarterKit`, matching other ecosystem extensions.
2. **No website project** — UMBFY.Website is explicitly out of scope; validation uses the existing host plus a clean NuGet consumer.
3. **Neutral theme only** — no hardcoded UMBFY company brand palette in the generic design system.
4. **Contracts before features** — PageBuilder, PropertyEditors, Corporate package, inheritance/preview/rollback are documented interfaces without fake implementations.
5. **Existing packaging scripts** — `Pack-Extension.ps1` / `Validate-Package.ps1` treat `StarterKit` like other extensions (Client build required).
6. **Shared dependency** — follows the ecosystem rule that every installable extension depends on `UMBFY.Umbraco.Shared` (`[1.1.0,2.0.0)`) and registers via `AddUmbfyPackage<T>()`.

## Existing infrastructure reused

- Directory.Build.props Umbraco 17/18 channel pins and package version range override
- Razor Class Library + Vite App_Plugins packaging pattern
- `UMBFY.Umbraco.Shared` package registry contracts
- Architecture tests via NetArchTest
- Validation host project references for in-repo composition
- CI pack/validate steps in `.github/workflows/ci.yml`
- Clean-install local-feed pattern from Environment Manager (packs Shared into the feed)
- SK-00.1 isolated CMS hosts under `tests/StarterKit/CleanHost` + `artifacts/starter-kit/` (see CLEAN-VALIDATION.md)
- SK-01 Design System extends `DesignSystem/` + `CssVariableGenerator` in place (see DESIGN-SYSTEM.md)
- SK-04 Asset Pipeline extends `AssetPipeline/` with compile/publish/storage/CDN (see CSS-ASSET-PIPELINE.md); Theme Engine remains the authoritative publication boundary
- SK-05 Component Framework extends `Components/` with catalog, variants, Block Grid schema installer, typed rendering, Button Group/Link/tracking contracts (see COMPONENT-FRAMEWORK.md); single `ComponentRegistry` preserved

## Deviations from the proposed plan

- Corporate/Pro/Enterprise packages were **not** scaffolded as empty projects; only package id constants and contracts were added (avoids empty package noise).
- A minimal Client/backoffice entrypoint was required to satisfy repository packaging validation (umbraco-package.json + compiled JS), even though Design Studio UI is deferred.
- Built-in theme/component registration runs through `StarterKitBootstrapHostedService` after DI construction rather than registering concrete themes inside the composer method body.
- Clean-install hosts run under the OS temp directory (same as Environment Manager) so monorepo Directory.Build.* does not leak into consumers.
