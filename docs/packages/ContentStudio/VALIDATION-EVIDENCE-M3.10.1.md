# Content Studio — M3.10.1 validation evidence

> Captured **2026-12-05 20:16 IST (Asia/Calcutta)** on `feature/content-studio-m3-10-1-unified-studio-3f00`
> against disposable Umbraco **18** pilot host (`CONTENT_STUDIO_PILOT_FAKE_AI=1`). **No** calls to `api.openai.com`.
> Package **0.3.21** / schema **13**. Baseline merge `0007cfb219dc8ffe314aac8a9d6f5c9297e49f7b`.

Statuses: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Host | `https://127.0.0.1:44372` |
| SQLite / keys | `/tmp/umbfy-cs-pilot-18.sqlite.db` + `/tmp/umbfy-cs-pilot-keys` (reused) |
| Packages | Content Studio **0.3.21**; AI.Abstractions **0.3.0**; AI.OpenAI **0.1.0** |
| Screenshots | [media/m3101/](media/m3101/) · `/opt/cursor/artifacts/content-studio-m3101/` |

## A. Automated suites

| Check | Result | Detail |
| --- | --- | --- |
| Client build (`@umbfy/umbraco-content-studio`) | **PASS** | tsc + vite |
| Vitest | **PASS** | **94** passed |
| ContentStudio.Tests (Umbraco 18) | **PASS** | **669** passed → `/tmp/cs-m310-tests/cs18-m310.trx` |
| ContentStudio.Tests (`UmbracoChannel=17`) | **PASS** | **669** passed → `/tmp/cs-m310-tests/cs17-m310-channel.trx` |
| ContentStudio.Umbraco17.Tests | **PASS** | **3** passed |
| Architecture tests | **PASS** | **71** passed → `/tmp/cs-m310-tests/arch-m310.trx` |
| NuGet pack ContentStudio 0.3.21 | **PASS** | `artifacts/packages/ContentStudio/…0.3.21.nupkg` |
| `Validate-Package.ps1 -Name ContentStudio -Version 0.3.21` | **PASS** | after Hub/Shared range rewrite |
| AI.OpenAI.Tests | **NOT RUN** | unchanged provider surface this PR |
| SQL Server runtime | **BLOCKED** | Docker permission denied on agent VM |
| Multi-node runtime | **NOT RUN** | owner harness |
| Real OpenAI | **NOT RUN** | out of scope / no key |

## B. Signed-in Playwright (admin)

Spec: `tests/ci/ui/specs/content-studio-unified-studio.spec.ts` — **3 passed**.

| Scenario | Result | Evidence |
| --- | --- | --- |
| Section visibility + grouped nav | **PASS** | `01-studio-overview-light.png` |
| Overview foundation (real APIs) | **PASS** | `02-studio-website-selected.png` |
| Website selection (human-readable names) | **PASS** | `02` / `03` (UMBFY Pilot / Harbour Hotel Pilot — not GUID stubs) |
| Culture selection | **PASS** | `03-studio-culture-selected.png` |
| Deep links | **PASS** | `04` AI Workspace, `07` Settings, `08` Business |
| Browser back / forward / refresh | **PASS** | `05` → back → forward → `06` |
| Light / dark theme | **PASS** | `01` light, `09` dark |
| Legacy Content dashboard → Studio redirect | **PASS** | `10-legacy-dashboard-redirect.png` |
| Document AI Studio workspace view | **PASS** | `11-document-ai-studio.png` |
| Document Health & SEO workspace view | **PASS** | `12-document-health-seo.png` |

## C. Restricted editor

| Scenario | Result | Evidence |
| --- | --- | --- |
| `editor@local.test` cannot open Studio section | **PASS** | Section absent (`sectionElement=0`); `13-restricted-editor-studio.png` |
| Capability elevation solely via section | **PASS** | Administrators auto-grant only; restricted group unchanged |

## D. Implemented vs deferred

| Item | Status |
| --- | --- |
| Dedicated Content Studio section + shell | **Implemented** |
| Grouped Workspace / Intelligence / Management nav | **Implemented** |
| Shared Studio context | **Implemented** |
| Overview foundation | **Implemented** |
| Legacy dashboard migration bridge | **Implemented** |
| Document contextual views retained | **Implemented** |
| Purpose-built destination screens | **Deferred** (view hosts reuse existing components) |
| Operational ChatGPT login / extra providers / M4 | **Excluded** |
