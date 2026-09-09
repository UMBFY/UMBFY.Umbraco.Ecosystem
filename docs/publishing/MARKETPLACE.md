# Umbraco Marketplace

Each extension owns `umbraco-marketplace.json` beside its README.

Required listing identity for Media Order:

- Title: Media Order for Umbraco
- NuGet: `UMBFY.Umbraco.MediaOrder`
- NuGet tag: `umbraco-marketplace` (already on the package)
- Umbraco dependency: `[17.0.0,19.0.0)` on `Umbraco.Cms.*` (one package for 17 and 18)
- `VersionDependencyMode`: `SemVer` so Marketplace honours that range
- `IssueTrackerUrl`: `https://github.com/UMBFY/UMBFY-Packages/issues` (bugs, suggestions, compatibility for all packages)

## How listing works

1. Publish the nupkg to **nuget.org** (see [RELEASING.md](RELEASING.md)).
2. Marketplace finds packages tagged `umbraco-marketplace` that depend on `Umbraco.Cms.*`.
3. Extra metadata is loaded from `umbraco-marketplace.json` at the NuGet **PackageProjectUrl**.

Media Order sets `PackageProjectUrl` to:

```text
https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/tree/main/src/Extensions/MediaOrder
```

Marketplace then requests (in order):

1. `…/umbraco-marketplace-umbfy.umbraco.mediaorder.json` (package-specific)
2. `…/umbraco-marketplace.json` (fallback)

Both files live under `src/Extensions/MediaOrder/` on `main`.

### Public GitHub access is required

Umbraco Marketplace fetches those files with an **unauthenticated** HTTP GET to `raw.githubusercontent.com`. If the repository is **private**, GitHub returns **404** and validation fails with “package owner data file could not be retrieved” — even when the files exist on `main`.

**Fix:** make `UMBFY/UMBFY.Umbraco.Ecosystem` **public** (Settings → General → Danger Zone → Change visibility), then re-run [marketplace validate](https://marketplace.umbraco.com/validate). No NuGet republish is required for owner JSON once `PackageProjectUrl` already points at this folder.

Alternative: keep the code private and host the JSON on any **public** HTTPS URL, then set that URL as `PackageProjectUrl` in a new package version.

Do not publish from `develop` or feature branches. Marketplace releases follow the same `main` + package-scoped tag rule as NuGet (`MediaOrder/vX.Y.Z`).

## Sync timing

| Operation | Schedule |
| --- | --- |
| Scan NuGet for **new** tagged packages | Every 24 hours at 04:00 UTC |
| Refresh known packages | Every 2 hours |
| Download counts | Every 1 hour |

Force a single-package sync (after the package exists on nuget.org):

```http
POST https://functions.marketplace.umbraco.com/api/InitiateSinglePackageSyncFunction
Content-Type: application/json

{"PackageId":"UMBFY.Umbraco.MediaOrder"}
```

Throttled to one request per package ID per minute.

Validate before/after: [marketplace.umbraco.com/validate](https://marketplace.umbraco.com/validate).

## Resources the package owner must provide

Wire these before or right after the first NuGet release. Drop files into the repo (or send URLs) and we will update the listing metadata.

| Resource | Required? | Notes |
| --- | --- | --- |
| **Public GitHub repo** (or public Project URL) | Yes (for Marketplace JSON) | Private repos 404 on `raw.githubusercontent.com`. Make the repo public, or host marketplace JSON elsewhere publicly. |
| **Trusted Publishing policy** | Yes (for CI NuGet) | nuget.org → Trusted Publishing, owned by your **organization**. Repo `UMBFY` / `UMBFY.Umbraco.Ecosystem`, workflow `release-package.yml`. Login user: `krishparmar`. No long-lived API key. |
| **Package icon** | Done | `src/Extensions/MediaOrder/UMBFY.Umbraco.MediaOrder/icon.png` packed via `<PackageIcon>` (NuGet + Marketplace listing icon). Public copy: `docs/marketplace/package-icon.png`. |
| **Screenshots** | Strongly recommended | 2–4 images of Media Library sort (name / upload date / file size). Host in-repo under `src/Extensions/MediaOrder/docs/marketplace/` (or any public HTTPS URL) and list them in `umbraco-marketplace.json` → `Screenshots`. |
| **Author image** | Optional | UMBFY logo URL: `https://avatars.githubusercontent.com/u/300522069?s=200&v=4` in `AuthorDetails.ImageUrl`. |
| **Author website** | Optional | Already points at `https://github.com/UMBFY`; replace with company site if preferred. |
| **Documentation URL** | Required for release | Public docs on docs.umbfy.com — Content Guard `…/content-guard/`, Collaboration `…/collaboration/`, Media Order `…/media-order/`. Canonical NuGet README text lives in [UMBFY-Packages/packages](https://github.com/UMBFY/UMBFY-Packages/tree/main/packages). See [SUPPORT.md](SUPPORT.md). |
| **Issue tracker URL** | Required for support | Always `https://github.com/UMBFY/UMBFY-Packages/issues` in `IssueTrackerUrl`. See [SUPPORT.md](SUPPORT.md). |
| **Demo / video** | Optional | YouTube/Vimeo embed URL → `VideoUrl`. |
| **Release version** | Decide once | Ship first public as `0.1.0` (current) or bump to `1.0.0` before tagging. |

## Checklist

- [ ] Feature work merged `develop` → validated → `main`
- [ ] Versions aligned (csproj / `umbraco-package.json` / Client `package.json` / CHANGELOG)
- [ ] nuget.org Trusted Publishing policy (org-owned; workflow user `krishparmar`)
- [ ] Tag `MediaOrder/vX.Y.Z` on `main` and push
- [ ] Confirm nupkg on nuget.org
- [ ] GitHub repo is **public** (or PackageProjectUrl is another public host)
- [ ] Marketplace validate can fetch `umbraco-marketplace.json` (no 404)
- [ ] Icon + screenshots in package / marketplace JSON (when provided)
- [ ] Run Marketplace validate + optional force sync
