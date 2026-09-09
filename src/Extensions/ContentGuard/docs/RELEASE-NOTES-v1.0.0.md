# UMBFY Content Guard 1.0.0

First public release of **UMBFY.Umbraco.ContentGuard** for Umbraco CMS **17.x** and **18.x**.

## Highlights

Protect Umbraco content relationships before they break — with Where Used, Safe Delete, Publish Guard, Content Health, multilingual validation, dependency impact, and automatic indexing of existing sites.

## Features

- Where Used
- Safe Delete (Warn / RequireConfirmation / Block)
- Publish Guard
- Content Health dashboard
- Multilingual dependency validation
- Dependency Impact analysis
- Existing-site automatic bootstrap/rebuild
- Authorization-aware visibility and enforcement
- Realtime UI invalidation (Where Used / Impact / Health / open guards)

## Supported reference types

- Content Picker
- Media references
- Multi URL Picker internal content links
- Rich Text Editor internal content links
- Block Grid nested Content Picker / Multi URL Picker / RTE (where storage exposes them)
- Nested supported editors (including Block List structures)

External URLs are not treated as internal dependencies. Third-party custom editors are not claimed without dedicated scanners.

## Existing-site installation

Install the package into a populated Umbraco site. On first startup Content Guard creates schema and rebuilds the dependency index automatically. Existing content does not need to be re-saved. While the index is initializing/rebuilding, Safe Delete / Publish Guard / Content Health fail closed (not Safe / not Healthy).

## Compatibility

- Umbraco CMS 17.x
- Umbraco CMS 18.x
- Package dependency range `[17.0.0, 19.0.0)`

## Installation

```bash
dotnet add package UMBFY.Umbraco.ContentGuard --version 1.0.0
```

## Known limitations

- Third-party custom property editors require dedicated scanner support
- Impact traversal is intentionally bounded
- Content Guard SignalR scale-out is not configured by the package (process-local by default)

## Support

- Issues / bugs / suggestions: https://github.com/UMBFY/UMBFY-Packages/issues
- Docs: https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/tree/main/src/Extensions/ContentGuard
