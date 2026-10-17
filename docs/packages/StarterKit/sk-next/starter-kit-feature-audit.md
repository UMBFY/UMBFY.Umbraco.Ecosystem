# UMBFY Starter Kit — Feature Audit (SK-NEXT)

**Branch audited:** `feature/starter-kit` @ `28c172c` (includes PR #209 theme heading/hover)  
**Package version:** 0.53.0  
**Umbraco targets:** 17 and 18  
**Date:** 2026-10-17  
**Scope:** Read-only architecture audit before SK-NEXT-01 implementation. Visual Editor work is excluded.

## Status legend

| Status | Meaning |
| --- | --- |
| Implemented and validated | Shipped, covered by tests and/or QA reports |
| Implemented but defective | Present but incorrect, stale, or incomplete vs intent |
| Partially implemented | Core exists; required UX/docs/coverage incomplete |
| Missing | Not present on this branch |
| Blocked | Cannot complete without external deps / evidence |

## Architecture snapshot

| Area | Location | Notes |
| --- | --- | --- |
| Package root | `src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/` | Razor class library + App_Plugins client |
| Design tokens | `DesignSystem/` | SK-00/SK-01 token ids, validators |
| Theme engine | `ThemeEngine/` + `ThemeEngine/Designer/` | Recipe → tokens → CSS |
| CSS pipeline | `AssetPipeline/` | Hash, minify, publish, cache, rollback |
| Components | `Components/` | Registry, catalog, marketing, foundation, demo library |
| Site builder | `SiteBuilder/` | Header/footer/page chrome, Block Grid mapping |
| Property editors | `PropertyEditors/` + `Client/src/property-editors/` | Lit UIs |
| Razor | `Views/Partials/Umbfy/` | Overrideable partials + shared heading/buttons |
| Tests | `tests/UMBFY.Umbraco.StarterKit.{Tests,ArchitectureTests,Umbraco17.Tests}/` | ~45 C# suites + Vitest |
| Docs | `docs/packages/StarterKit/` | Extensive package docs + QA reports |

## Dependency boundaries

| Package | Status |
| --- | --- |
| UMBFY Shared | **Implemented and validated** — sole project reference |
| UMBFY Hub | Soft registry only (`IUmbfyPackage`); no hard dependency |
| Content Guard | Unused (by design) |
| Visual Editor | **Missing** on this branch (paused; do not resume this cycle) |

## Feature inventory (SK-NEXT programme)

| ID | Feature | Status | Evidence / notes |
| --- | --- | --- | --- |
| SK-NEXT-01 | Component Catalog & Playground | **Partially implemented** | Server `IComponentCatalog`, FE library document, QA matrix 0.37. **Missing:** backoffice explorer dashboard, taxonomy for Forms/Commerce/Integrations, property docs surface, preview in BO |
| SK-NEXT-02 | Theme Designer 2.0 (10-group IA) | **Partially implemented** | Strong recipe engine + nav UI (0.52/0.53). Breakpoints / dedicated Containers / Backgrounds panels **Missing**. Doc accordion description stale |
| SK-NEXT-03 | Missing / advanced components | **Partially implemented** | 30 registered + utility blocks. Maps **Missing**. Custom embeds beyond Video Embed **Missing**. Forms (Contact/Newsletter) exist but unregistered |
| SK-NEXT-04 | Installation wizard & Help Center | **Partially implemented** | Starter Sites dashboard (create/clone/install/submissions). Full wizard + Help Center **Missing** |
| SK-NEXT-05 | Reusable sections & templates | **Partially implemented** | Theme/component/button presets exist. Save/reuse section library **Missing** |

## Cross-cutting

| Concern | Status |
| --- | --- |
| Theme CSS versioning / cache | Implemented and validated (`THEME-VERSIONING.md`, `THEME-CACHING.md`) |
| Razor override chain | Implemented and validated (`UmbfyBlockRenderer`) |
| Security of PE values / embeds | Implemented and validated (validators, video allow-list) |
| CleanHost Umbraco 17/18 install evidence | Partially implemented — QA reports for library; continuous 17/18 CleanHost not run this cycle |
| PropertyEditorCatalog.All completeness | Implemented but defective — manifests exceed `All` list |

## Immediate phase

**SK-NEXT-01 only.** Deliver audit docs + Component Catalog / Playground backoffice surface on a focused branch, reusing `IComponentCatalog` and `IComponentLibraryDocument` (no second Visual Editor).

## Recommended later phases (do not start yet)

1. Theme Designer 2.0 IA regroup (SK-NEXT-02)  
2. Maps + trusted embeds (SK-NEXT-03)  
3. Install wizard + Help Center (SK-NEXT-04)  
4. Section preset library (SK-NEXT-05)  
