# Changelog

## 0.3.3

M3.2.2 architecture gate + authentication contract prep. Not yet published to NuGet.

- Depends on `UMBFY.Umbraco.ContentStudio.AI.Abstractions` **0.2.0** (typed credential materials; reserved OAuth/enterprise
  auth modes; discovery API advertises only implemented connection-configuration modes).
- **Does not** add credential storage, consent persistence, egress or connection Settings CRUD — blocked until OD-01,
  OD-04, OD-05 and OD-08 are Accepted (see `docs/packages/ContentStudio/M3-2-2-GATE.md`).
- Combined #390 + #391 regression: discovery, semantic mapping and health remain available with zero providers.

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

## 0.3.1

Modular AI provider discovery foundation (M3.2.1). Not yet published to NuGet.

- Depends on `UMBFY.Umbraco.ContentStudio.AI.Abstractions` for portable provider contracts (no vendor SDKs).
- DI registry discovers registered `IContentStudioAiProvider` implementations; defective/duplicate/incompatible
  providers are isolated so inventory and health keep working.
- Read-only Management API `GET …/ai/providers` and Settings dashboard listing installed providers (empty-state
  install hint). No credentials, connection tests or outbound AI calls.
- Correct package naming uses **Abstractions** (not the earlier misspelling Abstrations).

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
- Read-only Management API under the Content section policy (`…/status`, `…/overview`, `…/schema`, `…/inventory`).
- Backoffice dashboard (Overview / All content / Schema) and Hub registration / diagnostics.
- No content writes, AI, credentials or Shared contract changes.

## 0.1.0

M0 package foundation. Not yet published to NuGet.

- Hub registration, status dashboard and read-only status endpoint.
