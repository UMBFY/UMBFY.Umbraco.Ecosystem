# UMBFY Content Guard — release plan

Ship **UMBFY.Umbraco.ContentGuard** to nuget.org and the Umbraco Marketplace. Follow repo docs: [RELEASING.md](../../../docs/publishing/RELEASING.md) and [MARKETPLACE.md](../../../docs/publishing/MARKETPLACE.md).

## What already lands on NuGet / Marketplace

| Surface | Source |
| --- | --- |
| nuget.org package details README | `src/Extensions/ContentGuard/README.md` (packed via `PackageReadmeFile`; canonical text in [UMBFY-Packages/packages/UMBFY.Umbraco.ContentGuard](https://github.com/UMBFY/UMBFY-Packages/blob/main/packages/UMBFY.Umbraco.ContentGuard/README.md)) |
| NuGet title / description / tags | `UMBFY.Umbraco.ContentGuard.csproj` |
| Marketplace title / description / tags / category / docs / issues | `umbraco-marketplace.json` (`DocumentationUrl` → docs.umbfy.com/content-guard/, `IssueTrackerUrl` → UMBFY-Packages issues; fetched from `PackageProjectUrl` on `main`) |
| Package icon | `UMBFY.Umbraco.ContentGuard/icon.png` |
| GitHub Release body | `docs/RELEASE-NOTES-v{version}.md` when present |

Marketplace does **not** use the full README as the listing blurb — it uses `umbraco-marketplace.json` `Description` plus NuGet metadata. Keep those short; keep the long marketing copy in README for nuget.org.

## Recommended version

First public release: **`1.0.0`** (current in-source versions are still `0.1.0` / Unreleased).

Optional dry run: tag `ContentGuard/v1.0.0-rc.1` first (marks GitHub Release as prerelease).

## Phase 0 — Listing copy (this PR)

- [x] Rewrite package README for nuget.org
- [x] Align csproj `Title` / `Description` / `PackageTags`
- [x] Align `umbraco-marketplace.json` Title / Description / Tags
- [x] Draft `docs/RELEASE-NOTES-v1.0.0.md`
- [ ] Merge this PR into `package/umbfy-content-guard`

## Phase 1 — Pre-release product gate

- [ ] Feature work for CG-00…CG-09 (and agreed polish) merged on `package/umbfy-content-guard`
- [ ] CI green on the package branch
- [ ] Smoke: install on Umbraco **17** and **18** — Where Used, Safe Delete, Publish Guard, Content Health, Impact
- [ ] Confirm auth-aware behavior (restricted nodes affect policy without leaking names)
- [ ] Add **2–4 marketplace screenshots** under `docs/marketplace/` and list them in `umbraco-marketplace.json` → `Screenshots`
- [ ] Optional: package-specific owner file `umbraco-marketplace-umbfy.umbraco.contentguard.json` (same content as fallback) if you want Media Order–style dual lookup

## Phase 2 — Version lock

Bump these together to **`1.0.0`**:

1. `UMBFY.Umbraco.ContentGuard.csproj` → `<Version>`, `<AssemblyVersion>`, `<FileVersion>`
2. `Client/public/umbraco-package.json` → `version`
3. `Client/package.json` → `version`
4. `CHANGELOG.md` → promote `## [0.1.0] — Unreleased` to `## [1.0.0] — YYYY-MM-DD` (keep CG history; add any final Changed/Fixed notes)
5. Confirm `docs/RELEASE-NOTES-v1.0.0.md` matches

Do **not** tag until this version PR is merged into the branch that will become `main`.

## Phase 3 — Promote to `main`

Per ecosystem process (do not publish from feature or package-only branches):

1. Merge `package/umbfy-content-guard` → `develop` (or your agreed integration branch)
2. Validate on `develop`
3. Promote to **`main`**
4. Confirm on `main`:
   - `src/Extensions/ContentGuard/README.md`
   - `src/Extensions/ContentGuard/umbraco-marketplace.json`
   - `PackageProjectUrl` resolves to that folder on `main`

**Repo must be public** (or `PackageProjectUrl` must be another public HTTPS host), or Marketplace validation 404s on owner JSON.

## Phase 4 — Publish (tag)

On `main` only:

```bash
git switch main
git pull origin main

git tag -a ContentGuard/v1.0.0 -m "UMBFY Content Guard v1.0.0"
git push origin ContentGuard/v1.0.0
```

Workflow [`.github/workflows/release-package.yml`](../../../.github/workflows/release-package.yml) will:

1. Pack + validate `UMBFY.Umbraco.ContentGuard.1.0.0.nupkg`
2. Publish to nuget.org via Trusted Publishing (OIDC)
3. Create GitHub Release from `RELEASE-NOTES-v1.0.0.md`

Prerequisites:

- [ ] nuget.org Trusted Publishing policy for `UMBFY` / `UMBFY.Umbraco.Ecosystem` / `release-package.yml` (login user `krishparmar`)
- [ ] Explicit human approval to publish

## Phase 5 — NuGet + Marketplace verify

- [ ] Package page: https://www.nuget.org/packages/UMBFY.Umbraco.ContentGuard/1.0.0 shows the new README
- [ ] Validate: https://marketplace.umbraco.com/validate (PackageId `UMBFY.Umbraco.ContentGuard`)
- [ ] Optional force sync (after package exists on nuget.org):

```http
POST https://functions.marketplace.umbraco.com/api/InitiateSinglePackageSyncFunction
Content-Type: application/json

{"PackageId":"UMBFY.Umbraco.ContentGuard"}
```

Marketplace scan for **new** packages can take up to ~24h; known packages refresh ~every 2h.

- [ ] Listing shows Title **UMBFY Content Guard**, category **Editor Tools**, tags, icon, screenshots
- [ ] Install smoke from nuget.org into a clean U17/U18 site

## Out of scope for the listing PR

- Tagging / publishing (human-gated)
- Version bump to `1.0.0` (separate release PR after Phase 1)
- Screenshot assets (add when ready; listing works without them, but conversion suffers)
