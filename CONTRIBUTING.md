# Contributing

One repository for development and ecosystem validation; independently installable NuGet and Umbraco Marketplace packages for distribution.

## Licence and contribution scope

Read the [root licensing notice](LICENSE) before working with source from this
repository. Only the expressly designated packages are MIT-licensed; designated
commercial packages are governed by [LICENSE-COMMERCIAL.txt](LICENSE-COMMERCIAL.txt).
GitHub public-repository rights, third-party licences and prior valid grants are preserved.

The monorepo development workflow is for maintainers and contributors acting within
their applicable rights or written authorization. Public users can report issues and
submit suggestions; contact UMBFY before undertaking contributions to materials for
which you do not have the necessary rights. Submit only material you have the right to
contribute under the applicable terms, retain third-party notices, and do not assume
that the contribution process grants a broader licence to proprietary code.

A new package must have an explicit, owner-approved licence decision; do not assume MIT
by default. For a proprietary change, keep package metadata, notices, distribution
terms and Marketplace declarations aligned. See [the licence decision](docs/publishing/LICENCE-DECISION.md).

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
