# ContentStudio M3.3 validation evidence

> Captured on **2026-12-04** against package **0.3.5** on task branch
> `feature/content-studio-m3-3-generation-jobs-3f00`. Scope: durable AI generation jobs (persistence, lease-based
> worker, deferred production executor, Management API, retention, OD-08 generation policies).
> `UMBFY.Umbraco.ContentStudio.AI.Abstractions` stays **0.2.0**; `UMBFY.Umbraco.ContentStudio.AI.OpenAI` stays **0.1.0**.
> Architecture approvals: merge commit `5cf300445f8bd90d9fe155beced7cc00d0510274` / PR **#396**.
> Accepted: OD-06, OD-07, OD-08 (generation verbs), OD-09, OD-10, OD-13.
> OD-02 / OD-11 / OD-12 remain **Proposed**.

Statuses used below: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Machine | Linux cloud agent VM, .NET SDK 10 |
| Umbraco | 18.1.1 (default channel) and 17.6.2 (`-p:UmbracoChannel=17`) |
| Databases | SQLite (in-process schema DDL). SQL Server schema tests require `CONTENT_STUDIO_SQLSERVER_CONNECTION` |
| Host site | Not started (no signed-in backoffice session in this run) |

## A. Automated verification

| Check | Result | Evidence |
| --- | --- | --- |
| Focused ContentStudio tests (Generation/Job/Migration/SqliteSchema/Security/Secret/Composer), Umbraco 18 | **PASS** | `79 passed`, 0 failed (Release, `SkipClientBuild=true`) |
| Composer registers `DeferredGenerationJobExecutor` (not Fake) | **PASS** | `ContentStudioComposerTests` |
| Complete without proposal id rejected | **PASS** | `GenerationJobStoreTests.Complete_WithoutProposalId_IsRejected` |
| ContentStudio package build (`SkipClientBuild=true`) | **PASS** | 0 warnings, 0 errors |
| NuGet pack 0.3.5 | **PASS** | `artifacts/packages/ContentStudio/UMBFY.Umbraco.ContentStudio.0.3.5.nupkg` |
| Umbraco 17 compatibility project | **PASS** | `3 passed` with `-p:UmbracoChannel=17` |
| SQL Server schema tests (live disposable DB) | **NOT RUN** | `CONTENT_STUDIO_SQLSERVER_CONNECTION` unset |
| Client Vitest / Lit generation activity UI | **NOT RUN** | Deferred — engine shipped without optional activity UI |
| Full `scripts/verify.sh` / architecture suite | **NOT RUN** | Targeted Content Studio build + focused tests executed instead |
| Real OpenAI / paid provider calls | **NOT RUN** | No authored-content transmission; deferred executor in production |

## B. Database validation

| Database | Result | Notes |
| --- | --- | --- |
| SQLite | **PASS** | `ContentStudioSqliteSchemaTests` — job / job-audit / usage tables + idempotency unique index + revision-guarded claim |
| SQL Server | **NOT RUN** | Env var unset; migration plan and DTO indexes covered by unit tests; harness includes job DTOs |
| Upgrade 0.3.4 → 0.3.5 on an existing site | **NOT RUN** | Needs a running host. Additive step `content-studio-generation-jobs-v1` (migration plan tests **PASS**) |

## C. Runtime / coordination

| Check | Result | Notes |
| --- | --- | --- |
| Concurrent job claiming | **PASS** | In-memory store, 8 contending workers — single winner |
| Lease loss cannot write result | **PASS** | Store test |
| Cancel queued/running | **PASS** | Store / service tests |
| Idempotent submit | **PASS** | Store + service tests |
| Retention protects active jobs | **PASS** | Store retention test |
| Multi-node SQL Server lease soak on live hosts | **NOT RUN** | In-process concurrency only |
| Signed-in backoffice smoke (17/18) | **NOT RUN** | No host session in this agent |
| Real provider path / proposal creation | **NOT RUN** | M3.4 |

## D. Security and authorization

| Concern | Result |
| --- | --- |
| Generation policies (Generate/CreateJobs/CancelJobs/ViewJobs) on Content section | **PASS** |
| Jobs controller class + action policies | **PASS** |
| Secret-shaped property names on job DTOs | **PASS** |
| Native Update required to create; Browse for view | **PASS** (service tests) |
| No prompts/credentials/raw provider responses on job rows | **PASS** (design + DTO shape) |
| Production does not register test Fake executor | **PASS** |

## E. Architecture decisions exercised

| Decision | Result |
| --- | --- |
| OD-06 package-owned job/audit/usage tables, SQL Server + SQLite, additive migration | **PASS** (code + SQLite schema + plan tests); live SQL Server **NOT RUN** |
| OD-07 terminal job retention 30 days; active protected; audit counts only | **PASS** (store retention test) |
| OD-08 generation verbs | **PASS** |
| OD-13 lease-based hosted worker; atomic claim; no Redis/Hangfire/RabbitMQ | **PASS** |
| Completed only with validated proposal id; deferred production executor | **PASS** |
| No content writes / no auto-publish / no authored-content transmission | **PASS** |

## Remaining gaps

1. Live SQL Server disposable-database schema run.
2. Hosted Umbraco 17/18 signed-in backoffice smoke for jobs API.
3. Optional generation activity Lit UI (explicitly deferred).
4. Real provider + proposal persistence (M3.4).
5. Full `scripts/verify.sh` / architecture suite not re-run for this slice alone.
