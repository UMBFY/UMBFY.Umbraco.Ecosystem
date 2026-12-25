# ContentStudio M3.5 validation evidence

> Captured on **2026-12-04** against package **0.3.7** on task branch
> `feature/content-studio-m3-5-ai-studio-3f00`. Scope: AI Studio workspace UI, generation readiness + plan preview APIs,
> proposal decision endpoints (accept/reject/clear/accept-all/reject), stale detection, concurrency, four-eyes option,
> dashboard proposals/history, Vitest clients. **No apply/draft-save/revert/publish.** OD-11 remains **Proposed**
> (rule-level health notes only). `UMBFY.Umbraco.ContentStudio.AI.Abstractions` stays **0.2.0**;
> `UMBFY.Umbraco.ContentStudio.AI.OpenAI` stays **0.1.0**. Base: `origin/feature/ai-content-automation` @ `fd41928e` /
> #398. Architecture approvals: #396. Owner M3.5 brief authorises this work.

Statuses used below: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Machine | Linux cloud agent VM, .NET SDK 10 |
| Umbraco | 18 (default channel) and 17 (`-p:UmbracoChannel=17`) |
| Databases | SQLite (in-process). SQL Server live requires `CONTENT_STUDIO_SQLSERVER_CONNECTION` |
| Host site | Not started (no disposable signed-in backoffice session in this run) |

## A. Automated verification

| Check | Result | Evidence |
| --- | --- | --- |
| ContentStudio.Tests (Umbraco 18, Release, `SkipClientBuild=true`) | **PASS** | `401 passed`, 0 failed |
| Proposal decisions / concurrency / stale / permission / four-eyes | **PASS** | `ProposalDecisionTests` (8) |
| Security: `ReviewProposals` on decide POSTs; workspace plan GenerateContent; no AllowAnonymous | **PASS** | `ContentStudioSecurityTests` |
| Composer registers `IGenerationWorkspaceService`; `RequireFourEyes` default false | **PASS** | `ContentStudioComposerTests` |
| Umbraco 17 compatibility project | **PASS** | `3 passed` (`UmbracoChannel=17`) |
| OpenAI.Tests (fake HTTP) | **PASS** | `18 passed` |
| Client check (`tsc --noEmit`) | **PASS** | `@umbfy/umbraco-content-studio` 0.3.7 |
| Client Vitest | **PASS** | `57 passed` |
| Client build | **PASS** | Vite production bundle |
| NuGet pack 0.3.7 | **PASS** | `artifacts/packages/ContentStudio/UMBFY.Umbraco.ContentStudio.0.3.7.nupkg` |
| SQL Server schema tests (live disposable DB) | **NOT RUN** | `CONTENT_STUDIO_SQLSERVER_CONNECTION` unset |
| Live host screenshots / signed-in backoffice smoke (17/18) | **NOT RUN** | No disposable host session in this agent |
| Full `scripts/verify.sh` / architecture suite | **NOT RUN** | Targeted Content Studio validation executed instead |

## B. Database validation

| Database | Result | Notes |
| --- | --- | --- |
| SQLite | **PASS** | No new tables in 0.3.7; decision updates use existing proposal/item + job-audit tables (covered by prior schema tests + unit store) |
| SQL Server | **NOT RUN** | Env var unset |

## C. Product / security invariants for M3.5

| Invariant | Result |
| --- | --- |
| No Apply / draft-save / publish control in UI or API | **PASS** (code review + AI Studio manifest test asserts no Apply control) |
| OD-11: rule-level notes only; no numeric score deltas | **PASS** (`ProposalDecisionTests` + view models) |
| Stale proposals refuse accept | **PASS** (`ProposalDecisionTests`) |
| Optimistic concurrency → conflict | **PASS** (`ProposalDecisionTests`) |
| Four-eyes default off; blocks requester when enabled | **PASS** (`ProposalDecisionTests` / options default) |
| Decision endpoints not GET-only weak | **PASS** (`ContentStudioSecurityTests`) |

## Remaining gaps

1. Live SQL Server disposable-database schema run.
2. Hosted Umbraco 17/18 signed-in backoffice smoke + screenshots for AI Studio / proposal review.
3. M3.6 apply/revert.
4. Full `scripts/verify.sh` / architecture suite not re-run for this slice alone.
