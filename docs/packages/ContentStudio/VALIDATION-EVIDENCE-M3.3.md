# ContentStudio M3.3 validation evidence

> Captured on **2026-12-04** against package **0.3.5** on task branch
> `feature/content-studio-m3-3-generation-jobs-3f00`. Scope: durable AI generation jobs (persistence, lease-based
> worker, fake executor, Management API, retention, OD-08 generation policies).
> `UMBFY.Umbraco.ContentStudio.AI.Abstractions` stays **0.2.0**; `UMBFY.Umbraco.ContentStudio.AI.OpenAI` stays **0.1.0**.
> Accepted for this slice on 2026-12-04: OD-06, OD-07, OD-08 (generation verbs), OD-09, OD-10, OD-13.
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
| Focused ContentStudio tests (Generation/Job/Migration/SqliteSchema/SqlServerSchema/Security/Secret), Umbraco 18 | **PASS** | `dotnet test …ContentStudio.Tests.csproj -c Release -p:SkipClientBuild=true --filter "FullyQualifiedName~Generation\|…\|Secret"` → **73 passed**, 0 failed |
| Composer + generation tests | **PASS** | Filter `Composer\|Generation\|Job` → **30 passed** |
| ContentStudio package build (`SkipClientBuild=true`) | **PASS** | `dotnet build …ContentStudio.csproj -c Release -p:SkipClientBuild=true` → 0 warnings, 0 errors |
| Umbraco 17 compatibility project | **PASS** | `dotnet test …Umbraco17.Tests.csproj -c Release -p:SkipClientBuild=true -p:UmbracoChannel=17` → **3 passed** |
| SQL Server schema tests (live) | **NOT RUN** | `CONTENT_STUDIO_SQLSERVER_CONNECTION` unset; tests no-op / skip when env missing. DDL types included in harness table list |
| Client Vitest / Lit generation activity UI | **NOT RUN** | Deferred for M3.3 — engine shipped without optional activity UI |
| Full `scripts/verify.sh` | **NOT RUN** | Targeted Content Studio build + focused tests executed instead |
| Real OpenAI / paid provider calls | **NOT RUN** | Fake/deterministic executor only; no authored-content transmission |

## B. Database validation

| Database | Result | Notes |
| --- | --- | --- |
| SQLite | **PASS** | `ContentStudioSqliteSchemaTests` — job / job-audit / usage tables + idempotency unique index + revision-guarded claim |
| SQL Server | **NOT RUN** | Env var unset this run; migration plan and DTO indexes covered by unit tests; harness extended with job DTOs |
| Upgrade 0.3.4 → 0.3.5 on an existing site | **NOT RUN** | Needs a running host. Additive step `content-studio-generation-jobs-v1` after `content-studio-ai-connections-v1` (migration plan tests **PASS**) |

## C. Manual / runtime checks

| Check | Result | Notes |
| --- | --- | --- |
| Signed-in backoffice job activity UI | **NOT RUN** | UI deferred; API + worker covered by automated tests |
| Multi-node SQL Server lease coordination on live hosts | **NOT RUN** | Concurrent claim / lease-loss covered in-process with shared in-memory store (8 threads) |
| Graceful worker shutdown on a running site | **NOT RUN** | Implementation present; not exercised against a live Umbraco host |
| Real provider path | **NOT RUN** | Deferred to M3.4 |

## D. Security and authorization evidence (automated)

| Concern | Result |
| --- | --- |
| Generation policies present (Generate/CreateJobs/CancelJobs/ViewJobs) on Content section | **PASS** |
| Jobs controller class + action policies | **PASS** |
| Secret-shaped property names on job response/request DTOs | **PASS** |
| Native Update required to create jobs; Browse for view | **PASS** (service tests) |
| No prompts/credentials/raw provider responses on job rows | **PASS** (by design + DTO shape) |

## E. Architecture decisions exercised

| Decision | Result |
| --- | --- |
| OD-06 package-owned job/audit/usage tables, SQL Server + SQLite, additive migration | **PASS** (code + SQLite schema + plan tests) |
| OD-07 terminal job retention 30 days; active protected; audit counts only | **PASS** (store retention test) |
| OD-08 generation verbs | **PASS** (security tests) |
| OD-13 lease-based hosted worker; atomic claim; no Redis/Hangfire/RabbitMQ | **PASS** (worker + store claim/lease tests) |
| Fake executor only; no content writes / no auto-publish | **PASS** |

## Remaining gaps

1. Live SQL Server schema run (env not configured this agent).
2. Hosted Umbraco 17/18 signed-in backoffice smoke for jobs API.
3. Optional generation activity Lit UI (explicitly deferred).
4. Real provider execution path (M3.4).
5. Full `scripts/verify.sh` / architecture suite not re-run for this slice alone.
