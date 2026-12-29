# Releasing packages

Public NuGet publishing is driven by **package-scoped Git tags**. Pushing a matching tag on `main` runs GitHub Actions, packs the extension, validates the nupkg, pushes to **nuget.org** via **Trusted Publishing** (OIDC — no long-lived API key), and creates a GitHub Release.

This is the **one generic release pipeline** for every UMBFY Umbraco extension (MediaOrder, Collaboration, ContentGuard, and future packages). No package-specific publish workflow is required.

> **Publishing for the first time?** Read [FIRST-PUBLICATION.md](FIRST-PUBLICATION.md) first. Every
> extension depends on Shared and Hub, so the launch has a fixed order (Shared → Hub → extensions)
> and publishing out of it burns a version number.

## Tag format (canonical)

```text
<ExtensionFolder>/v<MAJOR>.<MINOR>.<PATCH>
```

Optional SemVer pre-release suffix:

```text
<ExtensionFolder>/v<MAJOR>.<MINOR>.<PATCH>-<pre-release>
```

Examples:

```text
MediaOrder/v0.1.0
MediaOrder/v0.1.1
Collaboration/v1.0.0
Collaboration/v1.1.0-rc.1
ContentGuard/v1.0.0
```

Rules:

- `<ExtensionFolder>` must match `src/Extensions/<ExtensionFolder>` (case-sensitive on Linux CI).
- NuGet package id must be `UMBFY.Umbraco.<ExtensionFolder>` (verified from the extension `.csproj`).
- The **tag version is the release version** (passed to `Pack-Extension.ps1 -Version`).
- Malformed tags are rejected. Do **not** use legacy shapes such as `collaboration-v1.0.0`.

### Legacy Collaboration tag

A legacy annotated tag `collaboration-v1.0.0` may exist historically. It does **not** match the generic workflow filter (`*/v*.*.*`) and must **not** be broadened into the permanent convention.

To release Collaboration 1.0.0 through the generic pipeline, create the **canonical** tag (human-approved; do not auto-move/delete tags):

```bash
git switch main
git pull origin main

# Optional: remove the legacy tag only with explicit human approval
# git push origin :refs/tags/collaboration-v1.0.0
# git tag -d collaboration-v1.0.0

git tag -a Collaboration/v1.0.0 -m "UMBFY Collaboration v1.0.0"
git push origin Collaboration/v1.0.0
```

## Prerequisites

1. Changes are merged to `develop`, validated, then promoted to `main`.
2. Changelog entry exists for the version (`src/Extensions/<Name>/CHANGELOG.md`).
3. Prefer keeping in-source versions aligned before tagging (tag still overrides at pack time):
   - `UMBFY.Umbraco.<Name>.csproj` → `<Version>`
   - `Client/public/umbraco-package.json` → `version`
   - `Client/package.json` → `version` (workspace package)
4. Optional package-specific release notes:
   - `src/Extensions/<Name>/docs/RELEASE-NOTES-v<Version>.md`
   - If present, used as the GitHub Release body; otherwise GitHub-generated notes are used.
5. **NuGet Trusted Publishing** is configured (preferred — no `NUGET_API_KEY`):
   - On nuget.org → **Trusted Publishing**, create a policy owned by your **organization** (or user).
   - Repository owner: `UMBFY`
   - Repository: `UMBFY.Umbraco.Ecosystem`
   - Workflow file: `release-package.yml` (filename only)
   - Environment: leave empty unless the workflow uses a GitHub Environment
   - Workflow login user defaults to **`krishparmar`** (nuget.org profile username; not an API key). Override with repository variable `NUGET_USERNAME` if needed.
6. Optional: add a GitHub Environment named `nuget-publish` later if you want required reviewers before publish (then set the same Environment name on the Trusted Publishing policy and on the workflow job).

## Release steps

```bash
git switch main
git pull origin main

git tag -a <Extension>/vX.Y.Z -m "UMBFY <Extension> vX.Y.Z"
git push origin <Extension>/vX.Y.Z
```

Examples:

```bash
git tag -a MediaOrder/v0.1.2 -m "UMBFY MediaOrder v0.1.2"
git push origin MediaOrder/v0.1.2

git tag -a Collaboration/v1.0.0 -m "UMBFY Collaboration v1.0.0"
git push origin Collaboration/v1.0.0
```

GitHub Actions workflow: [`.github/workflows/release-package.yml`](../../.github/workflows/release-package.yml).

The workflow:

1. Parses `<Name>/v<Version>` from the tag (rejects malformed / legacy tags).
2. Resolves `src/Extensions/<Name>` and verifies the packable project, `PackageId`, and `IsPackable=true`.
   It also requires the project's `<Version>` at the tagged commit to equal the tag's version, and stops
   before packing if it doesn't. Bump `<Version>`, merge that to `main`, then tag the merged commit. A tag on an
   older `main` would otherwise ship old code under the new number, and nuget.org never lets a version be replaced.
   To fix a wrong tag: `git push origin :refs/tags/<Name>/v<Version>`, delete it locally, and tag again.
3. Cleans `artifacts/packages/<Name>`, then runs `Pack-Extension.ps1 -Name <Name> -Version <Version>`.
4. Runs `Validate-Package.ps1 -Name <Name> -Version <Version>`.
5. Selects the **exact** primary nupkg `UMBFY.Umbraco.<Name>.<Version>.nupkg` (fails if zero or multiple).
6. Exchanges a GitHub OIDC token for a temporary nuget.org key (`NuGet/login@v1`).
7. Pushes that exact nupkg to nuget.org (`--skip-duplicate`; matching `.snupkg` is included when present).
8. Creates a GitHub Release named `UMBFY.Umbraco.<Name> <Version>` (marked prerelease when the version has a SemVer pre-release suffix).

### Azure Pipelines (alternative)

[`azure-pipelines.yml`](../../azure-pipelines.yml) runs the same checks, adds an owner approval before the push, and
releases only tags on `main`. It authenticates with an API key from a variable group, not with Trusted Publishing.
For setup and use, see [AZURE-PIPELINES.md](AZURE-PIPELINES.md).

## Local pack / publish (optional)

```powershell
# Pack only
.\scripts\Pack-Extension.ps1 -Name MediaOrder -Version 0.1.0
.\scripts\Validate-Package.ps1 -Name MediaOrder -Version 0.1.0

# Pack + validate + push (local still needs a personal/temporary API key)
$env:NUGET_API_KEY = '<your-key>'
.\scripts\Publish-Extension.ps1 -Name MediaOrder -Version 0.1.0
```

Prefer CI for public releases so artifacts are reproducible and audited. Local publish cannot use Trusted Publishing OIDC.

## Rules

- Do **not** publish from feature branches or `develop`.
- Do **not** retag an already published SemVer unless you intend a new build of the same version (nuget.org rejects duplicate versions; CI uses `--skip-duplicate`).
- Do **not** invent package-specific release workflows — extend the generic pipeline if needed.
- Marketplace listings follow the same tag / `main` rule — see [MARKETPLACE.md](MARKETPLACE.md).
