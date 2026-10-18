# Theme Engine (SK-02)

Production Theme Engine for reusable, content-independent theme configuration.

> **0.69.0:** the theme store (database themes, revisions, draft/publish, site activations, import/export, the
> theme write API) was retired. Websites are designed with **Theme** nodes; the code-defined themes below are the
> read-only fallback a website picks under **Fallback Style** (`IBuiltInThemes`). Revision / Activation rows in
> the table below and the lifecycle capabilities describe the retired store.

**Theme Engine Refinement (THEME-R01+):** audit and target architecture live under
[theme-engine/](./theme-engine/README.md) — start with [theme-engine-audit.md](./theme-engine/theme-engine-audit.md).

## Domain model

| Concept | Meaning |
| --- | --- |
| Theme ID | Stable id (e.g. `umbfy.theme.neutral`) |
| Product version | Theme package version (`ThemeMetadata.Version`) |
| Configuration schema | `umbfy.starterkit.theme-configuration/1` |
| Portable package schema | `umbfy.starterkit.theme/1` |
| Revision | Immutable configuration snapshot + hash |
| Activation | Site-scope → published revision pointer |

Do not confuse product version with revision number.

## Capabilities

- Built-in + database-managed themes
- Parent-child inheritance with provenance
- Draft / publish / archive lifecycle
- Site-scoped activation
- Light / dark / system color-scheme policy
- Component appearance presets + button style presets
- Revision history + safe rollback
- JSON import/export with validation
- Effective-theme caching + invalidation

## Service API

Primary surface: `IThemeManagementService`.

Mutation methods require `IThemeMutationGate` (hosts should register a backoffice-aware gate; default is permissive for trusted CMS processes). No unauthenticated HTTP mutation endpoints are exposed in SK-02.

## Compatibility

- Neutral theme id `umbfy.theme.neutral` preserved
- SK-00/SK-01 token ids and CSS generator unchanged
- Additive optional fields on `ThemeMetadata` / `ThemeConfiguration`

## Out of scope

Design Studio UI, Button Group property editor, analytics dispatch, CSS CDN publishing (SK-03/SK-04).
