# Content Studio for Umbraco

Content Studio is a schema-aware content intelligence workspace for Umbraco 17 and Umbraco 18.

**This release (0.3.0) adds read-only content health and editorial SEO checks** on top of the site intelligence from
0.2.0: schema and property editor discovery, Block Grid / Block List configuration, a permission-scoped content
inventory, and a provisional health score with findings and remediation for each page. Content Studio does not change,
publish or delete any content or media. AI drafting arrives later.

> Health scores are **provisional** (policy `content-health-v1-provisional`). They assess configured content and
> editorial metadata, not rendered pages, and make no search-ranking or accessibility-compliance claims. See
> [docs/SCORING-POLICY.md](docs/SCORING-POLICY.md) and [docs/CONTENT-HEALTH.md](docs/CONTENT-HEALTH.md).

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

## What you get in 0.3.0

- **Content Studio dashboard** (Content section) with Overview, All content, Health & SEO and Schema tabs.
- **Document workspace view "Health & SEO"** showing scores, coverage, findings and remediation for the open page.
- **Hub registration** with public diagnostics (version, features, no content writes).
- **Management API** (Content section policy, GET only):
  - `GET /umbraco/management/api/v1/umbfy/content-studio/status`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/overview`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/schema`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/inventory`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/inventory/{key}`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/health/summary`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/health`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/health/{key}`

### Supported property editors (capability kinds)

Short text, long text, rich text, numeric, boolean, date/time, dropdown, checkbox list, content picker, media picker,
multi URL picker, Block Grid, Block List. Other built-in editors are **unsupported**; custom editors are **unknown**.
Content Studio never guesses serialization for unsupported editors.

### Health & SEO behaviour

Twelve rules cover content quality, SEO readiness, accessibility & media and structure & trust. A page gets an
overall score only when enough rules could be assessed; otherwise it shows **Insufficient evidence** (never a false 0
or 100). Rules that cannot be assessed (unmapped SEO properties, unsupported editors, malformed block JSON) are listed
as "Not assessed" and are not counted as failures. Utility pages such as contact or thank-you pages are exempt from
main-content checks. Assessment is limited to the same start-node and Browse scope as the inventory.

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

No AI providers, image generation, campaign automation, social connectors, publishing workflows, persistence of
health results, or credentials. Health findings are advisory: nothing is fixed or published automatically.

## Support / Feedback

Bugs, suggestions, and compatibility reports:

- https://github.com/UMBFY/UMBFY-Packages/issues
