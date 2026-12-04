# ContentStudio M3.7 validation evidence

> Captured on **2026-12-04** against package **0.3.9** on branch
> `feature/content-studio-m3-7-integrated-validation-3f00` (base `origin/feature/ai-content-automation` @ `17a85937` /
> #400). Nature of work: **integrated product validation + release hardening** — evidence, scripts, docs, and a narrow
> P1 BookkeepingIncomplete recovery fix. OpenAI is the only concrete provider. Gemini/Ollama/Block Grid gen/media
> gen/Marketing **not** implemented. AI.Abstractions **0.2.0**; AI.OpenAI **0.1.0**.

Statuses: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Machine | Linux cloud agent VM, .NET SDK **10.0.302**, Node **22.23.5**, npm **10.9.9** |
| Umbraco | 18 (default) and 17 (`-p:UmbracoChannel=17`) |
| Databases | SQLite in-process for unit/schema. `CONTENT_STUDIO_SQLSERVER_CONNECTION` **unset** |
| Docker | `/var/run/docker.sock` **permission denied** |
| Self-hosted workers | None connected |
| Host site | Probe attempted; **BLOCKED** (SQLite `unable to open database file` under `dotnet run` Web without prepared DB path / Docker) |

## A. Automated verification (this agent)

| Check | Result | Counts / artifact |
| --- | --- | --- |
| ContentStudio.Tests (18, Release, `SkipClientBuild=true`) | **PASS** | **428** passed, 0 failed → `artifacts/m3.7-validation/test-results/cs18.trx` |
| ContentStudio.Umbraco17.Tests | **PASS** | **3** passed → `cs17.trx` |
| AI.OpenAI.Tests | **PASS** | **18** passed → `openai.trx` |
| Architecture.Tests | **PASS** | **68** passed → `arch.trx` |
| Client `npm run check` | **PASS** | `tsc --noEmit` |
| Client `npm run test` | **PASS** | **61** passed |
| Client `npm run build` | **PASS** | Vite App_Plugins bundle |
| `dotnet pack` ContentStudio | **PASS** | `UMBFY.Umbraco.ContentStudio.0.3.9.nupkg` |
| `dotnet pack` AI.Abstractions | **PASS** | `…AI.Abstractions.0.2.0.nupkg` |
| `dotnet pack` AI.OpenAI | **PASS** | `…AI.OpenAI.0.1.0.nupkg` |
| Apply/revert BookkeepingIncomplete fault injection | **PASS** | New/extended tests in `ProposalApplyRevertTests` |
| SQL Server schema tests | **NOT RUN** | Requires `CONTENT_STUDIO_SQLSERVER_CONNECTION` |
| Playwright Content Studio specs | **NOT RUN** | Specs present; no disposable `UMBFY_CI_BASE_URL` host |
| Owner OpenAI BYOK smoke | **NOT RUN** | [OPENAI-OWNER-SMOKE-M3.7.md](OPENAI-OWNER-SMOKE-M3.7.md) |
| Live validation host 17/18 | **BLOCKED** | Docker sock denied; SQLite host probe failed |
| Multi-node / concurrency under load | **NOT RUN** | No second node / shared SQL |
| Performance numbers | **NOT RUN** | None fabricated |
| Full `scripts/verify.sh` | **NOT RUN** | Plan spans entire monorepo vs `origin/develop`; targeted CS + arch executed |

## B. Runtime change in this slice

| Change | Version | Why |
| --- | --- | --- |
| Revert BookkeepingIncomplete: best-effort source link + availability treats revert-scope claims as already-reverted; `UpdateOutcomeAsync` persists `linkedOperationId` | **0.3.9** | P1 recovery/safety gap found during M3.7 investigation |

See [APPLY-REVERT-RECOVERY-M3.7.md](APPLY-REVERT-RECOVERY-M3.7.md).

## C. Residual risks

1. Formal release still gated by **OD-02** and **OD-11** (**Proposed**).
2. Live SQL Server, browser, OpenAI, and multi-node evidence remain owner-run.
3. Apply BookkeepingIncomplete proposal reconcile was Accepted risk in M3.7; **Mitigated in M3.7B** via
   `ReconcileApplyBookkeeping` (draft-hash match only; no content rewrite). Residual: no shared txn with Umbraco.
4. Cloud agent M3.7 could not prove render-path or signed-in backoffice UX — see M3.7B follow-up.

## D. Formal release gate note

**Technical QA ≠ formal release readiness.** Matrix: [M3-7-QA-MATRIX.md](M3-7-QA-MATRIX.md). Checklist:
[RELEASE-READINESS-M3.7.md](RELEASE-READINESS-M3.7.md) → **NOT READY** until OD-02/OD-11 Accepted and live gaps closed.

## E. Related evidence

| Doc |
| --- |
| **[VALIDATION-EVIDENCE-M3.7B.md](VALIDATION-EVIDENCE-M3.7B.md)** (local runtime automation follow-up) |
| [M3-7-QA-MATRIX.md](M3-7-QA-MATRIX.md) |
| [M3-7-LOCAL-VALIDATION.md](M3-7-LOCAL-VALIDATION.md) |
| [APPLY-REVERT-RECOVERY-M3.7.md](APPLY-REVERT-RECOVERY-M3.7.md) |
| [OPENAI-OWNER-SMOKE-M3.7.md](OPENAI-OWNER-SMOKE-M3.7.md) |
| [CONTENT-QUALITY-M3.7.md](CONTENT-QUALITY-M3.7.md) |
| [DEFECT-REGISTER-M3.7.md](DEFECT-REGISTER-M3.7.md) |
| [RELEASE-READINESS-M3.7.md](RELEASE-READINESS-M3.7.md) |
| Prior: [VALIDATION-EVIDENCE-M3.6.md](VALIDATION-EVIDENCE-M3.6.md) … M3.2.2B |
