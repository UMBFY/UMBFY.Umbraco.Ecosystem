# Content health and editorial SEO (0.3.0)

A read-only assessment of how complete and consistent your content is, with SEO readiness checks based on **editorial
metadata**. It never writes, publishes or deletes anything. Scores use the provisional policy in
[SCORING-POLICY.md](SCORING-POLICY.md).

## Where it appears

- **Dashboard → Health & SEO** (Content section): site summary, filters (scope, category, severity, search), a paged
  table of pages with scores and findings, and expandable remediation per page.
- **Dashboard → Overview**: the same site summary (website score or "Insufficient evidence", coverage, assessed pages,
  pages needing improvement, high-priority findings, category averages, top actions).
- **Document workspace → Health & SEO**: the same assessment for the document being edited, with a draft/published
  toggle.
- **Management API** (Content section policy, `GET` only):
  - `GET /umbraco/management/api/v1/umbfy/content-studio/health/summary`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/health`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/health/{key}`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/overview` also returns an optional `health` summary.

Everything is permission-scoped: only content inside the user's start nodes with Browse permission is assessed, and
the single-item endpoint returns `404` for anything else.

## Rules

Each rule has a stable id and version, a category, a severity and a status (see the scoring policy). Every finding
carries an explanation and remediation text.

| Rule id | Category | Severity | What it checks |
| --- | --- | --- | --- |
| `content.mandatory-filled` | Content quality | critical | Supported mandatory properties have a value. Unsupported editors are skipped, never guessed. |
| `content.main-content-present` | Content quality | warning | The mapped main-content property is not empty. Not applicable on utility pages. |
| `content.thin-content-advisory` | Content quality | advisory | Word count of main content is at least 40. Only with an **explicit** main-content mapping; not applicable on utility pages. |
| `seo.title-present` | SEO readiness | warning | The mapped SEO title property has a value. |
| `seo.description-present` | SEO readiness | warning | The mapped meta description property has a value. |
| `seo.title-length-advisory` | SEO readiness | advisory | SEO title is 15–70 characters. Skipped when empty (presence rule covers it). |
| `seo.description-length-advisory` | SEO readiness | advisory | Meta description is 50–170 characters. Skipped when empty. |
| `seo.duplicate-title-in-scope` | SEO readiness | warning | The SEO title is unique among the assessed pages of the same request. Unknown when no sibling index exists. |
| `seo.canonical-url` | SEO readiness | advisory | A set canonical value is an absolute http(s) URL; empty is allowed. Not applicable when unmapped. |
| `a11y.image-alt-text` | Accessibility & media | warning | When a media picker has a selection and an alt-text property is mapped, the alt text is filled. Unknown when no alt property is mapped. |
| `a11y.link-labels` | Accessibility & media | warning | Multi URL Picker entries have a name and a destination. |
| `structure.block-required-content` | Structure & trust | warning | Block Grid / Block List JSON is recognisable (`contentData`), blocks carry a content type identity, and mandatory block editors are not empty. Bounded by a node limit. |

The rule set is in `Health/Rules/ContentHealthRules.cs`; `ContentHealthRuleCatalog` is the registry.

## Utility pages

Pages whose document type alias or name contains `contact`, `thankyou`, `thank-you`, `404`, `error`, `redirect`,
`search`, `sitemap` or `robots` are treated as utility pages. Main-content and thin-content checks are **not
applicable** to them, so short contact or thank-you pages are not penalised.

## Semantic mapping

Rules need to know which property plays which role. `SemanticPropertyResolver` resolves a role to a property alias with
a confidence that is shown in the finding evidence:

| Confidence | Meaning |
| --- | --- |
| `explicit` | Site guidance maps the role for that document type. Wins over everything. In 0.3.0 the mapping is in-memory only (no persisted configuration yet). |
| `suggested` | Heuristic: the alias contains a well-known name (for example `seoTitle`, `metaDescription`, `bodyText`, `canonicalUrl`, `ogImage`, `altText`) **and** the editor kind is plausible. Never presented as definitive. |
| `unmapped` | Nothing matched. Rules report `unknown` or `notApplicable` instead of failing. |

Roles: page heading, main content, SEO title, SEO description, canonical URL, robots, social image / title /
description, image alt text. Robots and the social roles are resolved but not yet assessed by a rule.

## Limitations

- **Metadata, not rendered output.** Rules read property values. Templates may ignore, override or append to them, so a
  pass does not prove the public HTML is right. No pages are fetched or crawled.
- **Not an accessibility audit.** Alt-text and link-label checks are editorial hygiene; they are not a WCAG conformance
  claim. Decorative images may legitimately have no alt text.
- **No search-engine claims.** Length ranges are guidance, not limits; scores do not predict rankings.
- **Draft vs published.** Both scopes read the content's current saved property values. The published scope only limits
  the assessment to pages that have a published version; for content without one the single-page result has no score
  and explains why. Unsaved editor changes are never included.
- **Duplicate titles** are compared within the authorized scan window of one request. The single-page workspace view
  has no sibling index, so that rule shows as not assessed there.
- **Property-level permissions** are not exposed by Umbraco's content API; pages are assessed once the user can browse
  them, and `permissionRestricted` is reserved for future property-level checks.
- **Scan limit.** At most 500 pages are scanned per request. When truncated, the website score is withheld and results
  say so.
- **Cultures.** A single culture can be requested; there is no per-culture scoring comparison yet.
- **Unsupported and unknown editors** (see the schema tab) are never guessed about; malformed Block / link JSON is
  reported as not assessed and left untouched.
- **Provisional scoring.** See the owner approval gate in [SCORING-POLICY.md](SCORING-POLICY.md).
- No persistence: results are computed on request and not stored or trended.

## Adding a rule

1. Implement `IContentHealthRule` in `Health/Rules/ContentHealthRules.cs` and add it to `ContentHealthRuleCatalog`.
2. Use `unknown` / `notApplicable` when the evidence is missing; only return `fail` when the rule truly evaluated.
3. Give it a stable id, a version, a category, a severity, an explanation and remediation. Keep evidence to aliases and
   short counts; avoid copying property values into findings.
4. Add tests to `ContentHealthRulesTests` and update this table and the scoring policy if weights change.
