# Changelog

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
