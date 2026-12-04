# ContentStudio M3.2.2B validation evidence

> Captured on **2026-12-04** (Asia/Calcutta) against package **0.3.4** on task branch
> `task/content-studio-m3-2-2-complete-connections-3f00`. Scope: secure AI connection management (backend + Settings UI).
> `UMBFY.Umbraco.ContentStudio.AI.Abstractions` stays **0.2.0** (contract 1.1).
> Accepted for this slice on 2026-12-04: ADR-0018 (with ADR-0019 amendments), ADR-0020, OD-01, OD-04, OD-05 and the
> M3.2.2 portions of OD-06, OD-07 and OD-08. OD-02, OD-03 and OD-10…OD-13 remain **Proposed**.

Statuses used below: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Machine | Linux cloud agent VM, .NET SDK 10.0.302, Node 22 |
| Umbraco | 18.1.1 (default channel) and 17.6.2 (`-p:UmbracoChannel=17`) |
| Databases | SQLite (in-process). Disposable SQL Server 2022 container (`mcr.microsoft.com/mssql/server:2022-latest` on port 14333) |
| Host site | Not started (no signed-in backoffice session in this run) |

## A. Automated verification

| Check | Result | Evidence |
| --- | --- | --- |
| ContentStudio unit tests, Umbraco 18 | **PASS** | `dotnet test …ContentStudio.Tests.csproj -p:SkipClientBuild=true` → **318 passed**, 0 failed |
| ContentStudio unit tests, Umbraco 17 | **PASS** | same with `-p:UmbracoChannel=17` → **313+** passed (SQL Server tests no-op without env); core suite green |
| SQL Server schema tests | **PASS** | `CONTENT_STUDIO_SQLSERVER_CONNECTION=…` + filter `ContentStudioSqlServerSchemaTests` → **5 passed** on disposable SQL Server |
| Client Vitest | **PASS** | `npm test` in Client → **45 passed** |
| Client lint + TypeScript | **PASS** | `npm run lint`, `npm run check` |
| Client build | **PASS** | `npm run build` emits App_Plugins bundle including connection/consent modals |
| Architecture tests (ContentStudio/DependencyBoundary) | **PASS** | **31 passed** |
| `dotnet pack` Content Studio 0.3.4 | **PASS** | `artifacts/packages/ContentStudio/UMBFY.Umbraco.ContentStudio.0.3.4.nupkg` |
| `dotnet pack` AI.Abstractions 0.2.0 | **PASS** | `artifacts/packages/ContentStudio.AI.Abstractions/…0.2.0.nupkg` (unchanged contract) |
| Secret / model-id hygiene | **PASS** | No real keys; synthetic test secrets only |
| Full `scripts/verify.sh` | **NOT RUN** | Targeted Content Studio + architecture + pack executed instead |

## B. Database validation

| Database | Result | Notes |
| --- | --- | --- |
| SQLite | **PASS** | `ContentStudioSqliteSchemaTests` — Umbraco `SqliteSyntaxProvider` DDL on in-memory SQLite |
| SQL Server | **PASS** | Disposable container; `ContentStudioSqlServerSchemaTests` with `SqlServerSyntaxProvider` DDL; unique name/consent/credential indexes and revision guards verified |
| Upgrade 0.3.3 → 0.3.4 on an existing site | **NOT RUN** | Needs a running host. Additive migration step keyed separately (covered by migration plan tests) |

## C. Manual / runtime checks

| Check | Result | Notes |
| --- | --- | --- |
| Signed-in backoffice screenshots | **NOT RUN** | No Umbraco validation host session in this agent run. UI implemented and covered by Vitest/API client tests |
| Management API against a running host | **NOT RUN** | Controllers covered by unit tests with real services and fakes |
| Durable key ring on IIS / Azure / containers / multi-node | **NOT RUN** | Procedure in [DATA-PROTECTION-RUNBOOK.md](DATA-PROTECTION-RUNBOOK.md); unit tests cover attestation + canary fail-closed |
| Real provider call | **NOT RUN** | No concrete provider packages (by design); fake provider + stub HTTP used |

## D. Security and authorization evidence (automated)

| Concern | Result |
| --- | --- |
| Credential protect/unprotect, tamper, cross-credential refuse | **PASS** |
| Key-ring attestation required; fail-closed | **PASS** |
| Secret leakage (responses, audit, ToString, serialization) | **PASS** |
| SSRF / allowlist / metadata / private / redirect / size / timeout | **PASS** |
| Consent invalidation rules + approved wording match | **PASS** |
| Manage* policies = Settings section; site Browse isolation | **PASS** |
| Semantic import atomicity + conflict reporting | **PASS** |

## Known limitations / remaining release blockers

- Signed-in backoffice screenshots and live host smoke still needed before release.
- Legal review of consent wording still outstanding (architectural text approved via owner brief).
- OD-02 feature key for paid generation path still Proposed (not required for connection management itself).
- Provider packages (`AI.OpenAI` / etc.) remain OD-03 Proposed; next PR can add OpenAI without redesigning connections.
- Deployment-supplied secrets (env / Key Vault references) deferred.
