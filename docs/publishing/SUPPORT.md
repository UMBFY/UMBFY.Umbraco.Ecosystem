# Package support and feedback

## Public issue tracker and documentation

For **all** published UMBFY Umbraco packages (NuGet + Umbraco Marketplace):

| Concern | URL |
| --- | --- |
| Issues / bugs / suggestions | https://github.com/UMBFY/UMBFY-Packages/issues |
| Official documentation site | https://docs.umbfy.com |
| Canonical NuGet package READMEs | https://github.com/UMBFY/UMBFY-Packages/tree/main/packages |

Use the public [UMBFY-Packages](https://github.com/UMBFY/UMBFY-Packages) repository for consumer feedback. It is the public docs + issues home for every published package.

## What to put in each package

| Surface | Field / section | Value |
| --- | --- | --- |
| Umbraco Marketplace | `IssueTrackerUrl` in `umbraco-marketplace.json` | `https://github.com/UMBFY/UMBFY-Packages/issues` |
| Umbraco Marketplace | `DocumentationUrl` in `umbraco-marketplace.json` | Matching `https://docs.umbfy.com/<package>/` page |
| nuget.org | `PackageReadmeFile` (`src/Extensions/<Name>/README.md`) | Synced from `UMBFY-Packages/packages/UMBFY.Umbraco.<Name>/README.md` |
| This monorepo | Source `RepositoryUrl` / `PackageProjectUrl` | Stay on **UMBFY.Umbraco.Ecosystem** (code + marketplace JSON host) |

Do **not** retarget `PackageProjectUrl` or `RepositoryUrl` to `UMBFY-Packages` — Marketplace loads owner JSON from `PackageProjectUrl`, and source remains this Ecosystem repo.

### DocumentationUrl per package

| Package | DocumentationUrl |
| --- | --- |
| Content Guard | `https://docs.umbfy.com/content-guard/` |
| Collaboration | `https://docs.umbfy.com/collaboration/` |
| Media Order | `https://docs.umbfy.com/media-order/` |

### Syncing NuGet READMEs before release

1. Edit the README under https://github.com/UMBFY/UMBFY-Packages/tree/main/packages
2. Copy into this repo:

```powershell
Copy-Item ..\UMBFY-Packages\packages\UMBFY.Umbraco.ContentGuard\README.md src\Extensions\ContentGuard\README.md -Force
Copy-Item ..\UMBFY-Packages\packages\UMBFY.Umbraco.Collaboration\README.md src\Extensions\Collaboration\README.md -Force
Copy-Item ..\UMBFY-Packages\packages\UMBFY.Umbraco.MediaOrder\README.md src\Extensions\MediaOrder\README.md -Force
```

3. Commit both repos so nuget.org and Marketplace stay aligned.

## Contributor vs consumer

| Audience | Tracker |
| --- | --- |
| Package consumers / marketplace users | [UMBFY-Packages issues](https://github.com/UMBFY/UMBFY-Packages/issues) |
| Monorepo contributors (PRs, CI, scaffolding) | Pull requests against [UMBFY.Umbraco.Ecosystem](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem) |

See also [packages/README.md](../packages/README.md).
