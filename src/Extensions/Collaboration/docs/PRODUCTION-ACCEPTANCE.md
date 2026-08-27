# COL-14 Production Acceptance

Final V1 production gate for `UMBFY.Umbraco.Collaboration` before merge to `develop` and human-approved publish.

**Do not publish** to NuGet.org or Umbraco Marketplace from this milestone.

## Release baseline (COL-14.1)

| Field | Value |
| --- | --- |
| Base branch | `package/collaboration` |
| Feature branch | `feature/collaboration-col-14-production-acceptance` |
| PackageId | `UMBFY.Umbraco.Collaboration` |
| Package version | `1.0.0-rc.1` |
| Umbraco range | `[17.0.0,19.0.0)` |
| RC path | `artifacts/packages/Collaboration/UMBFY.Umbraco.Collaboration.1.0.0-rc.1.nupkg` |

Source commit SHA, SHA256, and gate results are recorded in [RELEASE-ARTIFACT.md](RELEASE-ARTIFACT.md).

## Gate matrix

| Gate | How validated | Result |
| --- | --- | --- |
| 14.1 Release baseline | Git + csproj + nupkg | pending |
| 14.2 Final package review | `Validate-Package` + `Validate-Collaboration-PackageContent` | pending |
| 14.3 U17 customer install | CleanInstall U17 + hub integration suite | pending |
| 14.4 U18 customer install | CleanInstall U18 + hub integration suite | pending |
| 14.5 Redis / multi-node smoke | DistributedPresence + RedisPresence + ProductionHardening | pending |
| 14.6 Security | COL-09 security unit + hub auth + security scan | pending |
| 14.7 Privacy / retention | Docs + privacy tests + TTL-only Redis | pending |
| 14.8 Release configuration | Options defaults vs README / configuration / redis / multi-node | pending |
| 14.9 Documentation | Required consumer docs + local link check | pending |
| 14.10 Marketplace metadata | `umbraco-marketplace.json` + security scan | pending |
| 14.11 Release notes | [RELEASE-NOTES-v1.0.0-rc.1.md](RELEASE-NOTES-v1.0.0-rc.1.md) | pending |
| 14.12 Rollback plan | [rollback.md](rollback.md) + clean-install uninstall proof | pending |
| 14.13 Support baseline | [support.md](support.md) + issue templates | pending |
| 14.14 Final CI | Frontend + .NET pyramid + packs + ecosystem | pending |
| 14.15 Release artifact | Final RC pack + SHA256 in RELEASE-ARTIFACT.md | pending |
| 14.16 Human checklist | [HUMAN-RELEASE-CHECKLIST.md](HUMAN-RELEASE-CHECKLIST.md) | pending |

## Orchestrator

```powershell
pwsh ./scripts/Validate-Collaboration-ProductionAcceptance.ps1 -Version 1.0.0-rc.1
```

## Exit criteria

**COL-14 RESULT:** pending — fill after acceptance. Publish requires human approval.
