# Branching

Permanent branches:

```text
main
develop
```

Rules:

- `main` = stable, validated, release-ready source.
- `develop` = integrated development/validation branch.
- Never normally develop directly on `main` or `develop`.
- All work uses a dedicated branch.
- Completed work merges into `develop`.
- Validate the full ecosystem from `develop`.
- Only validated releases move from `develop` to `main`.
- Public NuGet/Marketplace publishing only originates from `main` via package-scoped tags (`<Extension>/vX.Y.Z`), for example `MediaOrder/v0.1.0`. See [RELEASING.md](../publishing/RELEASING.md).

Conventions:

```text
feature/<scope>-<description>
package/<package>-<description>
fix/<scope>-<description>
chore/<scope>-<description>
release/<package>-<version>
```

Examples:

```text
package/media-order-initial
feature/shared-localization
fix/media-order-pagination
release/media-order-1.0.0
```

Pull requests target `develop` unless the change belongs to an owner-approved product integration branch (ADR-0006), or is a validated release promotion into `main`.

## Inqivo V1 integration

`feature/inqivo` is the main development/integration branch for Inqivo V1, not the repository default branch. Branch each Inqivo task from it; all Inqivo-specific feature and fix PRs target it. Use sibling branch names (for example `feature/inqivo-inq-00-foundation`); Git cannot simultaneously hold `feature/inqivo` and a branch below `feature/inqivo/`.

- No direct commits, force-pushes or automated merges to the integration branch.
- Keep the integration branch in sync with `develop` through reviewed synchronization PRs. Preserve existing Inqivo work; do not reset its history.
- Only when V1 is complete, verified on both Umbraco channels and approved by the owner, open a promotion PR from `feature/inqivo` into `develop`. The owner controls the merge; normal release rules still apply.
- Unrelated packages continue to follow their existing target-branch policies.
