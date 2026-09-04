# UMBFY Content Guard 1.0.0

First public release of **UMBFY.Umbraco.ContentGuard** for Umbraco CMS **17.x** and **18.x**.

## Package

| Field | Value |
| --- | --- |
| Package | `UMBFY.Umbraco.ContentGuard` |
| Version | `1.0.0` |
| Supported Umbraco | 17.x, 18.x (`[17.0.0,19.0.0)`) |
| License | MIT |

## What's included

- **Where Used** — inbound references for content and media
- **Safe Delete** — policy-driven protection against deleting referenced items
- **Publish Guard** — pre-publish dependency validation
- **Content Health** — site-wide integrity dashboard
- **Multilingual Validation** — culture and language-fallback checks
- **Dependency Impact** — inbound/outbound impact with risk classification
- **Reference Coverage** — Content Picker, Multi URL Picker, RTE internal links, Block Grid nested references, media references, and nested supported editors
- Authorization-aware APIs and UI (restricted content affects policy without leaking identity)

## Install

```bash
dotnet add package UMBFY.Umbraco.ContentGuard --version 1.0.0
```

## Notes

See [CHANGELOG.md](../CHANGELOG.md) and the package [README.md](../README.md) for configuration and operations guidance.
