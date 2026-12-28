# ContentStudio M3.6 validation evidence

> Captured on **2026-12-04** against package **0.3.8** on task branch
> `feature/content-studio-m3-6-apply-revert-3f00`. Scope: authorised draft apply + conflict-aware revert,
> `IContentEditingService.UpdateAsync` spike on 17/18, apply/revert persistence, Management API, AI Studio Apply UI,
> safety tests. OD-11 remains **Proposed** (rule-level health refresh only). AI.Abstractions **0.2.0**; AI.OpenAI **0.1.0**.
> Base: `origin/feature/ai-content-automation` @ `668b23b7` / #399. Owner M3.6 brief authorises this work.

Statuses used below: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Machine | Linux cloud agent VM, .NET SDK 10 |
| Umbraco | 18 (default channel) and 17 (`-p:UmbracoChannel=17`) |
| Databases | SQLite (in-process). SQL Server live requires `CONTENT_STUDIO_SQLSERVER_CONNECTION` |
| Docker | `/var/run/docker.sock` permission denied |
| Host site | Not started (no disposable signed-in backoffice session in this run) |

## A. Automated verification

| Check | Result | Evidence |
| --- | --- | --- |
| ContentStudio.Tests (Umbraco 18, Release, `SkipClientBuild=true`) | **PASS** | `426 passed`, 0 failed |
| Apply/revert unit suite | **PASS** | `ProposalApplyRevertTests` |
| Draft-only / no content-table SQL / no OpenAI in core | **PASS** | `DraftOnlySafetyTests` |
| Migration plan + SQLite schema (apply tables) | **PASS** | `ContentStudioMigrationPlanTests`, `ContentStudioSqliteSchemaTests` |
| Security: ApplyProposals / RevertProposals; no AllowAnonymous | **PASS** | `ContentStudioSecurityTests` |
| Composer registers apply/revert/draft writer; retention default 180 | **PASS** | `ContentStudioComposerTests` |
| Umbraco 17 compatibility project | **PASS** | `3 passed` (`UmbracoChannel=17`) |
| OpenAI.Tests (fake HTTP) | **PASS** | `18 passed` |
| Client check (`tsc --noEmit`) | **PASS** | `@umbfy/umbraco-content-studio` 0.3.8 |
| Client Vitest | **PASS** | `61 passed` |
| Client build | **PASS** | Vite production bundle |
| NuGet pack 0.3.8 | **PASS** | `artifacts/packages/ContentStudio/UMBFY.Umbraco.ContentStudio.0.3.8.nupkg` |
| SQL Server schema tests (live disposable DB) | **NOT RUN** | `CONTENT_STUDIO_SQLSERVER_CONNECTION` unset |
| Live host screenshots / signed-in backoffice smoke (17/18) | **BLOCKED / NOT RUN** | Docker sock permission denied; no disposable host session |
| Full `scripts/verify.sh` / architecture suite | **NOT RUN** | Targeted Content Studio validation executed instead |

## B. Database validation

| Database | Result | Notes |
| --- | --- | --- |
| SQLite | **PASS** | Apply + apply-item tables created; unique idempotency + kind/scope indexes |
| SQL Server | **NOT RUN** | Env var unset |

## C. Product / security invariants for M3.6

| Invariant | Result |
| --- | --- |
| Draft-only via `IContentEditingService.UpdateAsync` (17.6.2 / 18.1.1) | **PASS** (spike doc + draft writer + safety tests) |
| No Publish / UpdateAndPublish / Schedule / Unpublish in apply path | **PASS** |
| No raw SQL against umbraco content tables | **PASS** |
| Accepted-only apply from persisted proposal | **PASS** |
| Permission / four-eyes / site isolation | **PASS** |
| Stale version / value / mapping refuse write | **PASS** |
| Duplicate + concurrent apply idempotency | **PASS** |
| Draft save failure leaves proposal unapplied | **PASS** |
| BookkeepingIncomplete after draft save | **PASS** |
| Revert success + conflict + expired retention + duplicate | **PASS** |
| Unrelated properties preserved | **PASS** |
| OD-11: rule-level health refresh only | **PASS** |

## D. Owner-run OpenAI smoke (procedure only — NOT RUN here)

1. Configure BYOK OpenAI connection + consent on a disposable Umbraco 17 and 18 host.
2. Map SEO/text roles; generate → accept → **Apply to draft**; confirm published version unchanged.
3. Edit one applied field in the native editor; **Revert** → that field conflicts, others restore.
4. Confirm audit rows and apply history; wait/force retention purge → revert unavailable (410).

## Remaining gaps

1. Live SQL Server disposable-database schema run.
2. Hosted Umbraco 17/18 signed-in backoffice smoke + screenshots (docker blocked).
3. Owner OpenAI smoke per section D.
4. Full `scripts/verify.sh` / architecture suite not re-run for this slice alone.
