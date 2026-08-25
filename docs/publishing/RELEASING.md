# Releasing packages

Public NuGet publishing is driven by **package-scoped Git tags**. Pushing a matching tag on `main` runs GitHub Actions, packs the extension, validates the nupkg, pushes to **nuget.org** via **Trusted Publishing** (OIDC — no long-lived API key), and creates a GitHub Release.

## Tag format

```text
<ExtensionFolder>/v<MAJOR>.<MINOR>.<PATCH>
```

Examples:

```text
MediaOrder/v0.1.0
MediaOrder/v1.2.3
```

- `<ExtensionFolder>` must match `src/Extensions/<ExtensionFolder>`.
- Version is SemVer (optional pre-release suffix is allowed, for example `MediaOrder/v1.0.0-rc.1`).
- NuGet package id is always `UMBFY.Umbraco.<ExtensionFolder>`.

## Prerequisites

1. Changes are merged to `develop`, validated, then promoted to `main`.
2. Changelog entry exists for the version (`src/Extensions/<Name>/CHANGELOG.md`).
3. Keep in-source versions aligned before tagging:
   - `UMBFY.Umbraco.<Name>.csproj` → `<Version>`
   - `Client/public/umbraco-package.json` → `version`
   - `Client/package.json` → `version` (workspace package)
4. **NuGet Trusted Publishing** is configured (preferred — no `NUGET_API_KEY`):
   - On nuget.org → **Trusted Publishing**, create a policy owned by your **organization** (or user).
   - Repository owner: `UMBFY`
   - Repository: `UMBFY.Umbraco.Ecosystem`
   - Workflow file: `release-package.yml` (filename only)
   - Environment: leave empty unless the workflow uses a GitHub Environment
   - Repository secret **`NUGET_USER`**: nuget.org **profile username** (not email) for the account tied to that policy
5. Optional: add a GitHub Environment named `nuget-publish` later if you want required reviewers before publish (then set the same Environment name on the Trusted Publishing policy and on the workflow job).

## Release steps

```powershell
# 1. Ensure you are on an up-to-date main
git checkout main
git pull

# 2. Create and push the package tag (example: MediaOrder 0.1.0)
git tag MediaOrder/v0.1.0
git push origin MediaOrder/v0.1.0
```

GitHub Actions workflow: [`.github/workflows/release-package.yml`](../../.github/workflows/release-package.yml).

The workflow:

1. Parses `<Name>/v<Version>` from the tag.
2. Runs `Pack-Extension.ps1 -Name <Name> -Version <Version>`.
3. Runs `Validate-Package.ps1`.
4. Exchanges a GitHub OIDC token for a temporary nuget.org key (`NuGet/login@v1`).
5. Pushes the nupkg to nuget.org (`--skip-duplicate`).
6. Creates a GitHub Release with the nupkg attached.

## Local pack / publish (optional)

```powershell
# Pack only
.\scripts\Pack-Extension.ps1 -Name MediaOrder -Version 0.1.0
.\scripts\Validate-Package.ps1 -Name MediaOrder

# Pack + validate + push (local still needs a personal/temporary API key)
$env:NUGET_API_KEY = '<your-key>'
.\scripts\Publish-Extension.ps1 -Name MediaOrder -Version 0.1.0
```

Prefer CI for public releases so artifacts are reproducible and audited. Local publish cannot use Trusted Publishing OIDC.

## Rules

- Do **not** publish from feature branches or `develop`.
- Do **not** retag an already published SemVer unless you intend a new build of the same version (nuget.org rejects duplicate versions; CI uses `--skip-duplicate`).
- Marketplace listings follow the same tag / `main` rule — see [MARKETPLACE.md](MARKETPLACE.md).
