# UMBFY Packages

Public documentation, guides, tutorials, support, and issue tracking for UMBFY Umbraco packages.

**Official documentation:** https://docs.umbfy.com

UMBFY packages are designed to improve editorial safety, collaboration, media workflows, and enterprise Umbraco operations.

## Packages

| Package | NuGet README (packed to nuget.org) | Documentation | Issues |
| --- | --- | --- | --- |
| UMBFY Content Guard | [packages/UMBFY.Umbraco.ContentGuard](packages/UMBFY.Umbraco.ContentGuard/README.md) | [docs.umbfy.com/content-guard](https://docs.umbfy.com/content-guard/) | [Issues](https://github.com/UMBFY/UMBFY-Packages/issues) |
| UMBFY Collaboration | [packages/UMBFY.Umbraco.Collaboration](packages/UMBFY.Umbraco.Collaboration/README.md) | [docs.umbfy.com/collaboration](https://docs.umbfy.com/collaboration/) | [Issues](https://github.com/UMBFY/UMBFY-Packages/issues) |
| UMBFY Media Order | [packages/UMBFY.Umbraco.MediaOrder](packages/UMBFY.Umbraco.MediaOrder/README.md) | [docs.umbfy.com/media-order](https://docs.umbfy.com/media-order/) | [Issues](https://github.com/UMBFY/UMBFY-Packages/issues) |

Canonical NuGet package README sources live under [`packages/`](packages/README.md). They are copied into each Ecosystem extension folder and attached to the nupkg (`PackageReadmeFile`). Umbraco Marketplace `DocumentationUrl` values point at the matching docs.umbfy.com package pages.

### UMBFY Content Guard

Protect Umbraco content relationships before they break.

Highlights:

- Where Used
- Safe Delete
- Publish Guard
- Content Health
- Multilingual Validation
- Dependency Impact
- existing-site dependency indexing
- Content, Media, RTE, Multi URL Picker, and supported nested Block Grid references

[Documentation](https://docs.umbfy.com/content-guard/) · [NuGet README](packages/UMBFY.Umbraco.ContentGuard/README.md)

### UMBFY Collaboration

Realtime editing awareness and collaboration features for Umbraco Backoffice teams.

[Documentation](https://docs.umbfy.com/collaboration/) · [NuGet README](packages/UMBFY.Umbraco.Collaboration/README.md)

### UMBFY Media Order

Improve media-library sorting, organization, metadata visibility, and upload workflows.

[Documentation](https://docs.umbfy.com/media-order/) · [NuGet README](packages/UMBFY.Umbraco.MediaOrder/README.md)

## Documentation

The Markdown files in this repository are the canonical documentation source. They are built and deployed automatically to **docs.umbfy.com**.

### Getting Started

- [Installation](https://docs.umbfy.com/getting-started/installation/)
- [Supported Umbraco Versions](https://docs.umbfy.com/getting-started/supported-umbraco-versions/)
- [General Troubleshooting](https://docs.umbfy.com/getting-started/troubleshooting/)

### Shared Guides

- [Reporting Issues](https://docs.umbfy.com/shared/reporting-issues/)
- [Diagnostics](https://docs.umbfy.com/shared/diagnostics/)
- [Versioning](https://docs.umbfy.com/shared/versioning/)
- [Compatibility](https://docs.umbfy.com/shared/compatibility/)

## Support and Feedback

Use this repository to:

- report reproducible bugs
- request features and improvements
- ask package usage/configuration questions
- improve package documentation

See [SUPPORT.md](SUPPORT.md) before opening an issue.

### Issue Forms

The repository provides forms for:

- Bug Report
- Feature Request
- Support / Question

Please include the affected package, exact package version, Umbraco version, environment/topology, reproduction steps, and sanitized logs/screenshots where applicable.

Never post passwords, connection strings, API keys, license keys, personal information, customer-sensitive URLs, or other secrets in public issues.

## Issue Organization

Issues are categorized with package labels such as:

- `package: content-guard`
- `package: collaboration`
- `package: media-order`
- `package: ecosystem`
- `package: other`

Umbraco compatibility labels include:

- `umbraco: 17`
- `umbraco: 18`

Issue type labels include:

- `type: bug`
- `type: feature`
- `type: support`

Package versions are captured as issue-form fields rather than creating a label for every release.

## Documentation Strategy

This repository is the canonical public documentation source for UMBFY packages.

The same documentation should be linked from:

- NuGet
- Umbraco Marketplace
- package Backoffice help actions
- the future UMBFY Hub

Package-specific documentation should follow a consistent structure: overview, installation, quick start, configuration, feature guides, troubleshooting, FAQ, and task-oriented tutorials.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md).

## Security

See [SECURITY.md](SECURITY.md) before reporting a security-sensitive issue publicly.

---

Built by **UMBFY** for the Umbraco ecosystem.
