# COL-14 Production Acceptance

Final production gate for `UMBFY.Umbraco.Collaboration` before merge to `develop` and human-approved publish.

**Do not publish** to NuGet.org or Umbraco Marketplace from this milestone.

## Release baseline (COL-14.1)

| Field | Value |
| --- | --- |
| Base branch | `package/collaboration` (after COL-13 / PR #26) |
| Feature branch | `feature/collaboration-col-14-production-acceptance` |
| PackageId | `UMBFY.Umbraco.Collaboration` |
| Package version | `0.1.0` |
| Umbraco range | `[17.0.0,19.0.0)` |
| RC path | `artifacts/packages/Collaboration/UMBFY.Umbraco.Collaboration.0.1.0.nupkg` |

Source commit SHA, SHA256, and gate results are recorded in [RELEASE-ARTIFACT.md](RELEASE-ARTIFACT.md) after the final pack.

## Gate matrix

| Gate | How validated | Result |
| --- | --- | --- |
| 14.1 Release baseline | Git + csproj + nupkg | _pending_ |
| 14.2 Final package review | `Validate-Collaboration-PackageContent.ps1` + `Validate-Package.ps1` | _pending_ |
| 14.3 U17 customer install | `Validate-Collaboration-CleanInstall.ps1 -UmbracoMajor 17` + hub/integration suite | _pending_ |
| 14.4 U18 customer install | `Validate-Collaboration-CleanInstall.ps1 -UmbracoMajor 18` + hub/integration suite | _pending_ |
| 14.5 Redis / multi-node smoke | Focused distributed + hardening Redis tests (not full COL-12 soak) | _pending_ |
| 14.6 Security | COL-09 security unit + hub auth integration + security scan | _pending_ |
| 14.7 Privacy / retention | Docs + security privacy tests + Redis TTL review | _pending_ |
| 14.8 Release configuration | Options defaults vs README / configuration / redis / multi-node | _pending_ |
| 14.9 Documentation | Required consumer docs + local link check | _pending_ |
| 14.10 Marketplace metadata | `umbraco-marketplace.json` + security scan | _pending_ |
| 14.11 Release notes | [RELEASE-NOTES-v0.1.0.md](RELEASE-NOTES-v0.1.0.md) | _pending_ |
| 14.12 Rollback plan | [rollback.md](rollback.md) + clean-install uninstall proof | _pending_ |
| 14.13 Support baseline | [support.md](support.md) + issue templates | _pending_ |
| 14.14 Final CI | `Validate-Collaboration-ProductionAcceptance.ps1` | _pending_ |
| 14.15 Release artifact | Final RC pack + SHA256 in RELEASE-ARTIFACT.md | _pending_ |
| 14.16 Human checklist | [HUMAN-RELEASE-CHECKLIST.md](HUMAN-RELEASE-CHECKLIST.md) | _pending_ |

## Orchestrator

```powershell
pwsh ./scripts/Validate-Collaboration-ProductionAcceptance.ps1
```

## Exit criteria

All gates PASS → `COL-14 RESULT: PASS` and **READY FOR HUMAN-APPROVED PUBLISH**.

Any blocker → `COL-14 RESULT: FAIL` and **NOT READY**.
