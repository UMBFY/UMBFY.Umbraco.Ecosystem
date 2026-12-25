# Content Studio — M3.10.2 validation evidence

> Captured **2026-12-05 21:50 IST (Asia/Calcutta)** on `feature/content-studio-m3-10-2-dashboard-consolidation-3f00`
> against disposable Umbraco **18** pilot host (`CONTENT_STUDIO_PILOT_FAKE_AI=1`). **No** calls to `api.openai.com`.
> Package **0.3.22** / schema **13**. Includes destination scope/lifecycle + knowledge race/pagination/culture fail-closed corrections for PR #418.

Statuses: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Host | `https://127.0.0.1:44372` |
| SQLite / keys | `/tmp/umbfy-cs-pilot-18.sqlite.db` + `/tmp/umbfy-cs-pilot-keys` (reused) |
| Packages | Content Studio **0.3.22** |
| Screenshots | [media/m3102/](media/m3102/) · `/opt/cursor/artifacts/content-studio-m3102/` |

## A. Automated suites

| Check | Result | Detail |
| --- | --- | --- |
| Client build + tsc | **PASS** | |
| Vitest | **PASS** | **136** passed |
| ContentStudio.Tests U18 | **PASS** | **670** passed (includes scoped inventory before pagination) |
| ContentStudio.Tests U17 | **PASS** | **670** passed |
| Architecture tests | **PASS** | **71** passed |
| NuGet pack + `Validate-Package.ps1` 0.3.22 | **PASS** | Hub/Shared ranges rewritten |
| SQL Server / multi-node / real OpenAI | **BLOCKED** / **NOT RUN** | unchanged |

## B. Signed-in Playwright

Specs: `content-studio-m3102-destinations.spec.ts` + `content-studio-unified-studio-corrections.spec.ts` — **5 passed**.

| Scenario | Result | Evidence |
| --- | --- | --- |
| Dedicated destinations | **PASS** | `01`–`09` |
| Website/culture switch + knowledge scope | **PASS** | `10`, `15`–`17` |
| Deep link + document workspace | **PASS** | `12`–`14` |
| Restricted editor legacy / Studio grant | **PASS** | `26`–`28` |

## C. Corrections covered (this pass)

- Knowledge sources/inventory race-safe commit (both completion orders)
- Optional inventory `siteRootKey` / `culture` / `cultureScoped` before pagination; accurate scoped totals; legacy unscoped when omitted
- Unresolved culture selection fails closed for knowledge + document workspace routing
- Scope changes clear jobs/details/forms; website-shared edits keep empty culture and original site
- Frontend Vitest **136**; Playwright destinations + restricted editor green

## D. Delivered (unchanged scope)

- Purpose-built Explorer, Health, Knowledge, Settings destinations
- Business & Brand focused sections; knowledge moved out
- Interim hosts for AI Workspace / Proposals / Activity (M3.10.5)
- Package **0.3.22**, schema **13**
- No onboarding wizard, AI connection redesign, translation implementation, M4, new AI providers, or Umbraco.AI
