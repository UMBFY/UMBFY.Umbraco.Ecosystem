# Changelog

## 0.3.2

Persistent semantic mapping foundation (M3.1). Not yet published to NuGet.

- Package-owned persistence (SQL Server + SQLite via Umbraco `PackageMigrationPlan`) for website-scoped property
  mappings, composition/culture axes, ExplicitNone, optimistic concurrency, audit rows and versioned export/import
  with preview/validation.
- Deterministic resolution precedence wired into Content Health (`SemanticPropertyResolver` + binding fingerprints /
  drift detection / reconfirmation).
- Settings-section management policy and native Lit Settings UI for mapping CRUD, promote-suggestion, reconfirm,
  export and import preview/apply. Does not modify authored content. Scoring remains provisional.
- OD-08 / OD-09 remain Proposed; ManageMappings uses Settings section access as the interim wiring documented in code.

## 0.3.0

Content health and editorial SEO (M2). Not yet published to NuGet. Scoring is **provisional** (policy
`content-health-v1-provisional`) and needs owner approval before it is presented as a production capability; see
`docs/SCORING-POLICY.md`.

- Read-only health assessment engine: 12 rules across content quality, SEO readiness, accessibility & media and
  structure & trust, each with a stable id/version, severity, explanation and remediation (`docs/CONTENT-HEALTH.md`).
- Semantic property resolver with explicit / suggested / unmapped confidence; unmapped roles are reported as not
  assessed rather than failed. Utility pages (contact, thank-you, 404, …) are exempt from main-content rules.
- Scoring: weighted category scores, coverage-based insufficient-evidence handling (no score instead of a false 0 or
  100), priority and site summary.
- Management API (Content section policy, `GET` only): `…/health/summary`, `…/health`, `…/health/{key}`; the overview
  response now carries an optional `health` summary.
- Dashboard: new **Health & SEO** tab (scope, category and severity filters, findings and remediation, truncated and
  empty states); the Overview tab shows the site health summary.
- Document workspace view **Health & SEO** with a draft/published scope toggle.
- Still no content or media writes, AI providers, persistence or credentials. Assessments read configured metadata, not
  rendered pages, and make no search-ranking or accessibility-compliance claims.

## 0.2.0

Content intelligence (M1). Not yet published to NuGet.

- Schema discovery for document types, element types, compositions, property editors, cultures and Block Grid / Block List configuration.
- Property editor capability classification with explicit unsupported / unknown reasons (no serialization guessing).
- Permission-scoped, paginated content inventory (search, culture, document type and publication filters) with cancellation and scan limits.
- Management API: `GET …/overview`, `GET …/schema`, `GET …/inventory`, `GET …/inventory/{key}` — Content section policy, read-only.
- Content Studio dashboard tabs: Overview, All content, Schema (loading / empty / error / unauthorized states).
- Still no content or media writes, AI providers, scoring, persistence or credentials.

## 0.1.0

Package foundation (Content Studio M0). Not yet published to NuGet.

- Independent Umbraco 17/18 package with the UMBFY Hub as a NuGet dependency; registers with the Hub and adds public
  diagnostics through Shared contracts.
- Content Studio dashboard in the Content section showing the package status and what later releases add.
- Read-only status endpoint, `GET /umbraco/management/api/v1/umbfy/content-studio/status`, restricted to users with
  Content section access (anonymous `401`, other users `403`).
- No content reads or writes, no settings, no persistence, no third-party calls.
