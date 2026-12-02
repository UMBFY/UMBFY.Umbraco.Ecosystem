# Content Studio for Umbraco

Content Studio is a schema-aware content intelligence workspace for Umbraco 17 and Umbraco 18.

**This release (0.2.0) adds read-only site intelligence.** It discovers document and element types, property editor
capabilities, Block Grid / Block List configuration, and a permission-scoped content inventory. Content Studio does
not change, publish or delete any content or media. Health scoring and AI drafting arrive later.

- NuGet: `UMBFY.Umbraco.ContentStudio`
- Supports: Umbraco 17 and Umbraco 18 (`[17.0.0, 19.0.0)`)
- Installs: `UMBFY.Umbraco.Hub` and `UMBFY.Umbraco.Shared` as NuGet dependencies
- Alias prefix: `Umbfy.ContentStudio`
- Static assets: `/App_Plugins/UMBFY.ContentStudio/`
- Documentation: https://docs.umbfy.com/

## Install

```bash
dotnet add package UMBFY.Umbraco.ContentStudio
```

Build and run the site. No configuration, database tables or migrations are needed.

## What you get in 0.2.0

- **Content Studio dashboard** (Content section) with Overview, All content and Schema tabs.
- **Hub registration** with public diagnostics (version, features, no content writes).
- **Management API** (Content section policy, GET only):
  - `GET /umbraco/management/api/v1/umbfy/content-studio/status`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/overview`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/schema`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/inventory`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/inventory/{key}`

### Supported property editors (capability kinds)

Short text, long text, rich text, numeric, boolean, date/time, dropdown, checkbox list, content picker, media picker,
multi URL picker, Block Grid, Block List. Other built-in editors are **unsupported**; custom editors are **unknown**.
Content Studio never guesses serialization for unsupported editors.

### Inventory behaviour

Results are limited to the caller's content start nodes and Browse permission. Lists are paged (max 100 per page) with
a hard scan limit. Property values are never returned.

## Permissions

Everything is checked on the server, not only hidden in the UI:

- Anonymous requests return `401`.
- Backoffice users without the **Content** section get `403`.
- Inventory items outside the user's start nodes are omitted (and detail lookups return `404`).
- Every Content Studio endpoint is read-only (`GET`).

## What this release does not do

No SEO scoring, AI providers, image generation, campaign automation, social connectors, publishing workflows,
persistence or credentials.

## Support / Feedback

Bugs, suggestions, and compatibility reports:

- https://github.com/UMBFY/UMBFY-Packages/issues
