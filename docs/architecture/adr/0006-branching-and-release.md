# ADR-0006: Branching, release by package-scoped tags, humans publish

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded)
- **Scope:** Repository

## Context

Packages release on their own schedules from one repo. Publishing to nuget.org is irreversible.

## Decision

- Permanent branches: `main` (release-ready) and `develop` (integration). Work happens on `feature/…`, `package/…`,
  `fix/…`, `chore/…`, `release/…` branches and merges into `develop` by PR.
- Long-running product streams may use an integration branch (for example `feature/starter-kit`); feature PRs for that
  stream target it, and it merges into `develop` when validated. Retarget a stacked PR before merging the one below.
- A release is a package-scoped tag on `main`: `<ExtensionFolder>/vX.Y.Z[-pre]` (for example `StarterKit/v1.0.0`).
  `release-package.yml` packs, validates and pushes to nuget.org with Trusted Publishing (OIDC).
- **Only a human** promotes to `main`, creates release tags, publishes, or deploys. Automation and AI assistants open
  draft PRs and never merge, tag, publish or deploy on their own.
- Every package keeps a `CHANGELOG.md`; user-visible changes get an entry under the version they ship in.

## Consequences

- A package version bump is a deliberate act. For the Starter Kit it also re-runs schema steps on upgrade (ADR-0011).
- History on shared branches is never rewritten (no force-push or amend on pushed commits).

## Enforced by

- [docs/development/BRANCHING.md](../../development/BRANCHING.md), [docs/publishing/RELEASING.md](../../publishing/RELEASING.md)
- `.github/workflows/release-package.yml`, `.github/workflows/package.yml`
