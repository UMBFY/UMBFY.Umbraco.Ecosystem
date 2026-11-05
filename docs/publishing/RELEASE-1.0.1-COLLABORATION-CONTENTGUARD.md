# Release runbook — Collaboration 1.0.1 + Content Guard 1.0.1

Ship **two** patch packages from `main`. **Do not publish Hub.**

| Package | Version | Tag |
| --- | --- | --- |
| `UMBFY.Umbraco.Shared` | `1.0.0` | `Shared/v1.0.0` |
| `UMBFY.Umbraco.Collaboration` | `1.0.1` | `Collaboration/v1.0.1` |
| `UMBFY.Umbraco.ContentGuard` | `1.0.1` | `ContentGuard/v1.0.1` |
| `UMBFY.Umbraco.Hub` | — | **Do not tag / do not publish** |

Shared is required first: both 1.0.1 packages declare `UMBFY.Umbraco.Shared` `[1.0.0,2.0.0)` and Shared is not yet on nuget.org.

## Preconditions

1. [#295](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/pull/295) Collaboration 1.0.1 merged to `develop` (done).
2. Content Guard 1.0.1 on `develop` (this release branch includes [#296](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/pull/296); merge one or the other, not both conflictingly).
3. Promote `develop` → `main` (same pattern as Content Guard 1.0.0 promotion).
4. Local pack gates (already run on release branch):
   - `pwsh ./scripts/Pack-Extension.ps1 -Name Shared -Version 1.0.0`
   - `pwsh ./scripts/Pack-Extension.ps1 -Name Collaboration -Version 1.0.1`
   - `pwsh ./scripts/Pack-Extension.ps1 -Name ContentGuard -Version 1.0.1`
   - `pwsh ./scripts/Validate-Package.ps1` for each
   - Nuspec must contain Shared range and **must not** contain `UMBFY.Umbraco.Hub`

## Publish sequence (on `main` only)

```bash
git switch main
git pull origin main

# 1) Shared first (dependency)
git tag -a Shared/v1.0.0 -m "UMBFY Shared v1.0.0"
git push origin Shared/v1.0.0
# Wait for Release Package workflow SUCCESS on nuget.org

# 2) Collaboration patch
git tag -a Collaboration/v1.0.1 -m "UMBFY Collaboration v1.0.1"
git push origin Collaboration/v1.0.1

# 3) Content Guard patch
git tag -a ContentGuard/v1.0.1 -m "UMBFY Content Guard v1.0.1"
git push origin ContentGuard/v1.0.1
```

Workflow: [`.github/workflows/release-package.yml`](../../.github/workflows/release-package.yml).

## Explicit non-goals

- Do **not** tag `Hub/v*`
- Do **not** publish Environment Manager in this pass
- Do **not** retag `*/v1.0.0`

## Verify after publish

1. https://www.nuget.org/packages/UMBFY.Umbraco.Shared/1.0.0
2. https://www.nuget.org/packages/UMBFY.Umbraco.Collaboration/1.0.1
3. https://www.nuget.org/packages/UMBFY.Umbraco.ContentGuard/1.0.1
4. Confirm no new Hub package version appeared
5. Soft-reload backoffice on a test site after upgrading both packages

## Notes

- Release notes: [Collaboration RELEASE-NOTES-v1.0.1](../../src/Extensions/Collaboration/docs/RELEASE-NOTES-v1.0.1.md), [Content Guard RELEASE-NOTES-v1.0.1](../../src/Extensions/ContentGuard/docs/RELEASE-NOTES-v1.0.1.md)
- Artifacts: [Collaboration RELEASE-ARTIFACT](../../src/Extensions/Collaboration/docs/RELEASE-ARTIFACT.md), [Content Guard RELEASE-ARTIFACT](../../src/Extensions/ContentGuard/docs/RELEASE-ARTIFACT.md)
