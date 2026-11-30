# Changelog

## 0.1.0

Package foundation (Content Studio M0). Not yet published to NuGet.

- Independent Umbraco 17/18 package with the UMBFY Hub as a NuGet dependency; registers with the Hub and adds public
  diagnostics through Shared contracts.
- Content Studio dashboard in the Content section showing the package status and what later releases add.
- Read-only status endpoint, `GET /umbraco/management/api/v1/umbfy/content-studio/status`, restricted to users with
  Content section access (anonymous `401`, other users `403`).
- No content reads or writes, no settings, no persistence, no third-party calls.
