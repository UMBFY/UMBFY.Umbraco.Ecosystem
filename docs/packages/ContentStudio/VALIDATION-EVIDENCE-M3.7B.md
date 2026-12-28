# ContentStudio M3.7B validation evidence (local runtime automation)

> Captured on **2026-12-04** against package **0.3.10** on branch
> `feature/content-studio-local-validation-3f00` (base `origin/feature/ai-content-automation` @ `4ff281f8` / #401).
> Nature of work: **local runtime validation automation** — orchestrator scripts, disposable SQL helpers,
> Playwright E2E expansion, multi-node harness docs, and a narrow **ReconcileApplyBookkeeping** safety path for
> D-M37-02. No Gemini/Ollama/Block Grid gen/media gen/Marketing/M4. OD-02 / OD-11 remain **Proposed**.

Statuses: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Machine | Linux cloud agent VM, .NET SDK 10, Node 22 |
| Umbraco | 18 (default) and 17 (`-p:UmbracoChannel=17`) |
| SQL | Disposable container **`umbfy-cs-m37b-sql`** on host port **14333** (password via env only; reused) |
| Docker | **`sudo docker`** (user not in docker group) |
| `pwsh` | **Not installed** — PowerShell scripts authored for Windows; bash wrappers executed here |
| OpenAI real | Key **absent** — checklist only |

## A. Automated verification (this agent)

| Check | Result | Counts / artifact |
| --- | --- | --- |
| ContentStudio.Tests (18, Release, `SkipClientBuild=true`) | **PASS** | **430** passed, 0 failed → `artifacts/m3.7b-validation/run1/test-results/cs18.trx` |
| ContentStudio.Tests `-p:UmbracoChannel=17` | **PASS** | **430** passed → `cs-main-ch17.trx` |
| ContentStudio.Umbraco17.Tests | **PASS** | **3** passed → `cs17.trx` |
| AI.OpenAI.Tests (fake) | **PASS** | **18** passed → `openai.trx` |
| Architecture.Tests | **PASS** | **68** passed → `arch.trx` |
| Client `npm run check` | **PASS** | `tsc --noEmit` |
| Client `npm run test` | **PASS** | **62** passed |
| Client `npm run build` | **PASS** | Vite App_Plugins bundle |
| `dotnet pack` ContentStudio | **PASS** | `UMBFY.Umbraco.ContentStudio.0.3.10.nupkg` (repacked after version bump) |
| `dotnet pack` AI.Abstractions | **PASS** | `…AI.Abstractions.0.2.0.nupkg` |
| `dotnet pack` AI.OpenAI | **PASS** | `…AI.OpenAI.0.1.0.nupkg` |
| Reconcile BookkeepingIncomplete unit tests | **PASS** | `Reconcile_BookkeepingIncomplete_*` in `ProposalApplyRevertTests` |
| SQL Server `ContentStudioSqlServerSchemaTests` | **PASS** | **5** passed → `sqlserver.trx` (connection via env to 14333) |
| SQL start helper `--reuse` | **PASS** | Reused `umbfy-cs-m37b-sql` via `sudo docker` |
| Playwright Content Studio / E2E | **BLOCKED** | Host HTTP login hit OpenIddict **ID2083** `This server only accepts HTTPS requests.` (real failure screenshots under run1/playwright — not fabricated success) |
| Run-ValidationHost / unattended host | **PASS** (host boot) / **BLOCKED** (signed-in browser) | Host built + ran on `http://127.0.0.1:5108`; `/umbraco` returned **200**; backoffice auth requires HTTPS |
| Multi-node harness | **NOT RUN** | SQL available; two hosts not started (`CONTENT_STUDIO_VALIDATION_START_HOSTS` unset) |
| OpenAI real mode | **NOT RUN** | [OPENAI-OWNER-SMOKE-M3.7.md](OPENAI-OWNER-SMOKE-M3.7.md) |

## B. Runtime change in this slice

| Change | Version | Why |
| --- | --- | --- |
| `ReconcileApplyBookkeepingAsync` + Management API `POST …/ai/apply/{applyId}/reconcile-bookkeeping` | **0.3.10** | Mitigate D-M37-02: complete proposal/item state when draft hashes match recorded applied values; never rewrite content; mismatch → conflict |
| Validation orchestrator + SQL helpers + Playwright E2E + multi-node docs | scripts/docs | M3.7B local runtime automation |

## C. Residual risks

1. Formal release still gated by **OD-02** and **OD-11** (**Proposed**).
2. Signed-in Playwright needs an **HTTPS** disposable host (or OpenIddict HTTPS relaxation documented for lab only) — HTTP unattended host boots but cannot complete OIDC login.
3. Multi-node two-process lease/claim still owner/self-hosted.
4. No shared-transaction atomicity with Umbraco content (unchanged).

## D. Formal release gate note

**Technical QA ≠ formal release readiness.** Matrix: [M3-7-QA-MATRIX.md](M3-7-QA-MATRIX.md). Checklist:
[RELEASE-READINESS-M3.7.md](RELEASE-READINESS-M3.7.md) → **NOT READY** until OD-02/OD-11 Accepted and live HTTPS browser + owner OpenAI gaps closed.

## E. Related evidence

| Doc / path |
| --- |
| [APPLY-REVERT-RECOVERY-M3.7.md](APPLY-REVERT-RECOVERY-M3.7.md) |
| [VALIDATION-EVIDENCE-M3.7.md](VALIDATION-EVIDENCE-M3.7.md) |
| [M3-7-LOCAL-VALIDATION.md](M3-7-LOCAL-VALIDATION.md) |
| [DEFECT-REGISTER-M3.7.md](DEFECT-REGISTER-M3.7.md) |
| `scripts/Run-ContentStudio-Validation.ps1` / `.sh` |
| `scripts/content-studio-validation/` |
| `docker-compose.content-studio-validation.yml` |
| `tests/ci/ui/specs/content-studio.spec.ts`, `content-studio-e2e.spec.ts` |
