# Contributing

One repository for development and ecosystem validation; independently installable NuGet and Umbraco Marketplace packages for distribution.

## Branches

Permanent branches: `main` and `develop`.

- `main` is stable, validated, release-ready source.
- `develop` is the integrated development and validation branch.
- Do not develop directly on `main` or `develop`.
- All work uses a dedicated branch.
- Completed work merges into `develop`.
- Validate the full ecosystem from `develop`.
- Only validated releases move from `develop` to `main`.
- Public NuGet/Marketplace publishing originates from `main` via package-scoped tags (`MediaOrder/vX.Y.Z`). See `docs/publishing/RELEASING.md`.

Conventions:

```text
feature/<scope>-<description>
package/<package>-<description>
fix/<scope>-<description>
chore/<scope>-<description>
release/<package>-<version>
```

Examples: `package/media-order-initial`, `feature/shared-localization`, `fix/media-order-pagination`, `release/media-order-1.0.0`.

Details: `docs/development/BRANCHING.md`.

## Local workflow

1. Branch from `develop`.
2. Implement in the owning extension or shared project only.
3. Run `.\scripts\Build-Ecosystem.ps1` and `.\scripts\Test-Ecosystem.ps1`. Use `.\scripts\Run-ValidationHost.ps1` (add `-Channel 17` for Umbraco 17).
4. For package changes, run `.\scripts\Pack-Extension.ps1` and `.\scripts\Validate-Package.ps1`.
5. Open a pull request into `develop`.
6. After promotion to `main`, release with a tag such as `MediaOrder/vX.Y.Z` (CI publishes to nuget.org).

Documentation lives under `docs/` (ecosystem overview + per-package guides).

## Package issues and suggestions

Consumers should open bugs and feature suggestions on:

**https://github.com/UMBFY/UMBFY-Packages/issues**

Contributor PRs and monorepo work stay in this Ecosystem repository. See `docs/publishing/SUPPORT.md` and `docs/packages/README.md`.

## Dependency rules

Allowed: Web → Core, Shared, Extensions. Core → Shared. Extension → Shared only when required.

Forbidden: Extension → Web or Core. Extension → Extension. Shared → Web or Extension. Core → Web.

Architecture tests enforce these boundaries.

## Secrets

Never commit passwords, API keys, connection strings, production credentials, GitHub tokens, NuGet keys, or OAuth secrets. Use .NET user secrets, environment variables, and GitHub Actions secrets.
