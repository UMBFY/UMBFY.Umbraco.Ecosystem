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

Pull requests target `develop` unless the change is a validated release promotion into `main`.
