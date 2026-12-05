# Content Studio — M3.10.2 validation evidence

> Captured **2026-12-05 21:35 IST (Asia/Calcutta)** on `feature/content-studio-m3-10-2-dashboard-consolidation-3f00`
> against disposable Umbraco **18** pilot host (`CONTENT_STUDIO_PILOT_FAKE_AI=1`). **No** calls to `api.openai.com`.
> Package **0.3.22** / schema **13**. Includes destination scope + lifecycle corrections for PR #418.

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
| Vitest | **PASS** | **132** passed (was 115) |
| ContentStudio.Tests U18 | **PASS** | **669** → `/tmp/cs-m3102-tests/cs18-m3102.trx` |
| ContentStudio.Tests U17 | **PASS** | **669** → `/tmp/cs-m3102-tests/cs17-m3102.trx` |
| Architecture tests | **PASS** | **71** → `/tmp/cs-m3102-tests/arch-m3102.trx` |
| NuGet pack + `Validate-Package.ps1` 0.3.22 | **PASS** | Hub/Shared ranges rewritten |
| SQL Server / multi-node / real OpenAI | **BLOCKED** / **NOT RUN** | unchanged |

## B. Signed-in Playwright

Specs: `content-studio-m3102-destinations.spec.ts` + `content-studio-unified-studio-corrections.spec.ts` — **5 passed**.

| Scenario | Result | Evidence |
| --- | --- | --- |
| Dedicated Content Explorer | **PASS** | `02-content-explorer.png` |
| Dedicated Health & SEO | **PASS** | `03-health-workspace.png` |
| Business & Brand (studio surface) | **PASS** | `04-business-brand.png` |
| Knowledge workspace | **PASS** | `05-knowledge.png` |
| Knowledge scoped to website + culture | **PASS** | `15-knowledge-scoped.png` |
| Knowledge after website switch (no stale prior site) | **PASS** | `16-knowledge-after-website-switch.png` |
| Knowledge after culture switch | **PASS** | `17-knowledge-after-culture-switch.png` |
| Consolidated Settings | **PASS** | `06-settings.png` |
| Interim AI / Proposals / Activity | **PASS** | `07`–`09` |
| Website/culture switch + dark theme | **PASS** | `10`–`11` |
| Deep link refresh + document workspace | **PASS** | `12`–`14` |
| Multi-website / rapid settle / legacy bridge | **PASS** | `20`–`25` |
| Editor without Studio (legacy compat) | **PASS** | `26`–`27` |
| Editor granted Studio | **PASS** | `28-editor-granted-studio-overview.png` |

## C. Corrections covered

- Clear scope-dependent results on website/culture change; fail closed on missing website discovery
- Destination request sequence ownership (`DestinationRequestGate`) + delayed-response Vitest
- Multilingual document Health / AI Studio hrefs (invariant / en-US / ar-SA / unauthorized)
- Knowledge scoped by website + culture for shared multi-site business profiles
- Health assessment sideload aligned to current inventory page; honest unavailable when missing
- Frontend Vitest **132**; Playwright destinations + restricted editor suites green

## D. Delivered (unchanged scope)

- Purpose-built Explorer, Health, Knowledge, Settings destinations
- Business & Brand focused sections; knowledge moved out
- Interim hosts documented for AI Workspace / Proposals / Activity (M3.10.5)
- Shared Studio context scoping + permission-aware legacy bridge preserved
- Package **0.3.22**, schema **13**
- No onboarding wizard, AI connection redesign, translation implementation, M4, new AI providers, or Umbraco.AI
