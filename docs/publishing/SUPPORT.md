# Package support and feedback

## Public issue tracker

For **all** published UMBFY Umbraco packages (NuGet + Umbraco Marketplace):

**https://github.com/UMBFY/UMBFY-Packages/issues**

Use that tracker for bugs, compatibility reports, security reports (without secrets), and feature suggestions.

## What to put in each package

| Surface | Field / section | Value |
| --- | --- | --- |
| Umbraco Marketplace | `IssueTrackerUrl` in `umbraco-marketplace.json` | `https://github.com/UMBFY/UMBFY-Packages/issues` |
| nuget.org | Package README **Support / Feedback** | Link to the same issues URL |
| This monorepo | Source `RepositoryUrl` / `PackageProjectUrl` | Stay on **UMBFY.Umbraco.Ecosystem** (code + marketplace JSON host) |

Do **not** retarget `PackageProjectUrl` or `RepositoryUrl` to `UMBFY-Packages` — Marketplace loads owner JSON from `PackageProjectUrl`, and source remains this Ecosystem repo.

## Contributor vs consumer

| Audience | Tracker |
| --- | --- |
| Package consumers / marketplace users | [UMBFY-Packages issues](https://github.com/UMBFY/UMBFY-Packages/issues) |
| Monorepo contributors (PRs, CI, scaffolding) | Pull requests against [UMBFY.Umbraco.Ecosystem](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem) |

See also [packages/README.md](../packages/README.md).
