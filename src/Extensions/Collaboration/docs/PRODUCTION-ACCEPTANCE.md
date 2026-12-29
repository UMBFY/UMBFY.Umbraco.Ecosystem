# COL-14 Production Acceptance

> Historical V1 acceptance record. Its PASS results do not certify Collaboration V2.
> See the [V2 release QA gates](#v2-release-qa-gates) below.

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
| RC path | `artifacts/packages/Collaboration/rc/UMBFY.Umbraco.Collaboration.1.0.0-rc.1.nupkg` |

Source commit SHA, SHA256, and gate results are recorded in [RELEASE-ARTIFACT.md](RELEASE-ARTIFACT.md).

## Gate matrix

| Gate | How validated | Result |
| --- | --- | --- |
| 14.1 Release baseline | Git + csproj + nupkg | **PASS** |
| 14.2 Final package review | `Validate-Package` + `Validate-Collaboration-PackageContent` | **PASS** |
| 14.3 U17 customer install | CleanInstall U17 + hub integration suite | **PASS** |
| 14.4 U18 customer install | CleanInstall U18 + hub integration suite | **PASS** |
| 14.5 Redis / multi-node smoke | DistributedPresence + RedisPresence + ProductionHardening | **PASS** |
| 14.6 Security | COL-09 security unit + hub auth + security scan | **PASS** |
| 14.7 Privacy / retention | Docs + privacy tests + TTL-only Redis | **PASS** |
| 14.8 Release configuration | Options defaults vs README / configuration / redis / multi-node | **PASS** |
| 14.9 Documentation | Required consumer docs + local link check | **PASS** |
| 14.10 Marketplace metadata | `umbraco-marketplace.json` + security scan | **PASS** |
| 14.11 Release notes | [RELEASE-NOTES-v1.0.0-rc.1.md](RELEASE-NOTES-v1.0.0-rc.1.md) | **PASS** |
| 14.12 Rollback plan | [rollback.md](rollback.md) + clean-install uninstall proof | **PASS** |
| 14.13 Support baseline | [support.md](support.md) + issue templates | **PASS** |
| 14.14 Final CI | Frontend + .NET pyramid + packs + ecosystem | **PASS** |
| 14.15 Release artifact | Final RC pack + SHA256 in RELEASE-ARTIFACT.md | **PASS** |
| 14.16 Human checklist | [HUMAN-RELEASE-CHECKLIST.md](HUMAN-RELEASE-CHECKLIST.md) | **PASS** (checklist ready) |

## Orchestrator

```powershell
pwsh ./scripts/Validate-Collaboration-ProductionAcceptance.ps1 -Version 1.0.0-rc.1
```

## Manual gaps (cloud agent)

Interactive Backoffice UI (Team Pulse open/close/keyboard, multi-user Content/Media editing in browser) was **not** exercised in this environment. Automated clean-install boot, hub/integration, hardening, and security suites cover server/client logic; remaining interactive UI is **MANUAL** before human publish.

## Exit criteria

**COL-14 RESULT: PASS** — READY_FOR_PACKAGE_TO_DEVELOP (do not merge to `develop` / publish without human approval).

## V2 release QA gates

No V1 acceptance result can be carried forward as a V2 pass. At release time, record source SHA,
Umbraco version/channel, package SHA256, workflow URL and artifacts for the exact candidate. A green
development PR is not evidence for a different candidate SHA.

| Gate | Required evidence |
| --- | --- |
| Functional journeys | Both Collaboration browser jobs: discussion/reply/edit/resolve/reopen, mentions and inbox, task assignment/status, field/block anchors, variant scope, conflict review, reservations, activity history, Hub settings and preferences |
| Transport and authorization | Both channel security/unit and integration tests, including every Collaboration controller/hub's explicit BackOfficeAccess policy and no anonymous overrides |
| Real HTTP authorization | Browser scenario **Collaboration V2 authorization protects real HTTP mutations and recipient data** on U17 and U18: anonymous/invalid bearer rejection, wrong resource and restricted saved-language reads/writes, recipient isolation, forbidden owner-only actions, unchanged persisted state, positive controls and stale-version replay |
| Privacy and retention | Source-host tests on both providers, including read/dismissed-only cleanup and optional activity metadata retention; no presence history or raw identifiers in public DTOs |
| Data and upgrade | [Published-package upgrade](upgrade.md) on U17/U18 and SQLite/SQL Server, exact artifact and restart evidence; V2 additive migration tests |
| Scale and failover | Packaged SQL/Redis two-process farm, durable load matrix and extended presence soak |
| Packaging and release | Distribution, security scan, ecosystem regression, clean install, package hashes, release notes, Marketplace metadata, backup/rollback and human sign-off |

The real HTTP test uses existing seeded, disposable English-only and Arabic-only editors plus the
authenticated administrator and a distinct anonymous API request context. It creates a known permitted
control and a restricted task, verifies the exact original response/reply/inbox selection before and
after denied writes, and then exercises a legitimate assignee transition and rejects a stale version.
It captures an actual authorized English workspace screenshot that contains the permitted control but
not the hidden task. Evidence is uploaded by the existing Collaboration browser workflow (no traces,
login screenshots, credentials or browser storage state). This is a regression gate, not an external
penetration test or an exhaustive permission-revocation audit.

**V2 acceptance status: pending** until the current candidate's complete evidence and manual
review are approved by the owner. Do not merge automatically, publish, deploy, or tag from this gate.
