# NuGet package READMEs

These files are the **canonical NuGet.org package README** source for published UMBFY Umbraco packages.

| NuGet package ID | README | Full documentation | Marketplace docs URL |
| --- | --- | --- | --- |
| `UMBFY.Umbraco.ContentGuard` | [UMBFY.Umbraco.ContentGuard/README.md](UMBFY.Umbraco.ContentGuard/README.md) | [docs.umbfy.com/content-guard](https://docs.umbfy.com/content-guard/) | same |
| `UMBFY.Umbraco.Collaboration` | [UMBFY.Umbraco.Collaboration/README.md](UMBFY.Umbraco.Collaboration/README.md) | [docs.umbfy.com/collaboration](https://docs.umbfy.com/collaboration/) | same |
| `UMBFY.Umbraco.MediaOrder` | [UMBFY.Umbraco.MediaOrder/README.md](UMBFY.Umbraco.MediaOrder/README.md) | [docs.umbfy.com/media-order](https://docs.umbfy.com/media-order/) | same |

## How they are used

1. **This repo (public)** — source of truth for consumer-facing package README text and for issues / feedback.
2. **UMBFY.Umbraco.Ecosystem** — copies each file to `src/Extensions/<Name>/README.md` and packs it via `PackageReadmeFile` into the nupkg (nuget.org details page).
3. **Umbraco Marketplace** — `DocumentationUrl` points at the matching docs.umbfy.com package landing page; `IssueTrackerUrl` points at [this repo’s issues](https://github.com/UMBFY/UMBFY-Packages/issues).

Deep guides and tutorials live under [`docs/`](../docs/) and are published to https://docs.umbfy.com.

## Support

Bugs, feature requests, and usage questions: https://github.com/UMBFY/UMBFY-Packages/issues
