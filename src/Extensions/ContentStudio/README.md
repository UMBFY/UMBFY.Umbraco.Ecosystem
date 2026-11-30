# Content Studio for Umbraco

Content Studio is the foundation of a schema-aware content intelligence workspace for Umbraco 17 and Umbraco 18.

**This release (0.1.0) is the package foundation only.** It installs the package, registers it with the UMBFY Hub and
adds a Content Studio dashboard that shows the package status. Content inventory, content health and SEO scoring
arrive in later releases. Content Studio does not read, change, publish or delete any content or media.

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

## What you get in 0.1.0

- **Content Studio dashboard** in the Content section: the installed version and an explanation of what comes next.
- **Hub registration**: Content Studio appears in the UMBFY Hub package list with public diagnostics (version, enabled
  features, and the fact that it makes no content writes).
- **Status endpoint**: `GET /umbraco/management/api/v1/umbfy/content-studio/status`, which returns the package id, name
  and version.

## Permissions

Everything is checked on the server, not only hidden in the UI:

- Anonymous requests to Content Studio endpoints return `401`.
- Backoffice users without access to the **Content** section get `403` and do not see the dashboard.
- Every Content Studio endpoint is read-only (`GET`). Other HTTP methods are rejected.

## What this release does not do

No content scanning, scoring, suggestions, AI providers, image generation, campaign automation, social connectors or
publishing workflows. No settings, API keys or credentials are read or stored.

## Support / Feedback

Bugs, suggestions, and compatibility reports:

- https://github.com/UMBFY/UMBFY-Packages/issues
