# Content Studio — M3.10.1 validation evidence

> Captured **2026-12-05 20:46 IST (Asia/Calcutta)** on `feature/content-studio-m3-10-1-unified-studio-3f00`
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
| Vitest | **PASS** | **115** passed across **22** files (see §E) |
| ContentStudio.Tests (Umbraco 18) | **PASS** | **669** → `/tmp/cs-m310-fix-tests/cs18-m310-fix.trx` (prior on this branch) |
| ContentStudio.Tests (`UmbracoChannel=17`) | **PASS** | **669** → `/tmp/cs-m310-fix-tests/cs17-m310-fix.trx` (prior on this branch) |
| Architecture tests | **PASS** | **71** → `/tmp/cs-m310-fix-tests/arch-m310-fix.trx` (prior on this branch) |
| NuGet pack + `Validate-Package.ps1` 0.3.21 | **PASS** | Hub/Shared ranges rewritten (prior on this branch) |
| SQL Server / multi-node / real OpenAI | **BLOCKED** / **NOT RUN** | unchanged |

## B. Signed-in Playwright (admin + restricted editor)

Specs: `content-studio-unified-studio.spec.ts` + `content-studio-unified-studio-corrections.spec.ts` — **7 passed** (re-run after lifecycle fix, ~56s).

| Scenario | Result | Evidence |
| --- | --- | --- |
| Section + grouped nav + overview | **PASS** | `01`–`09` |
| Multi-website human-readable labels | **PASS** | `20-multi-website-toolbar.png` |
| Unassigned / non-profile website when present | **PASS** | `21-unassigned-website-overview.png` (when matching root exists) |
| Rapid website/culture changes settle | **PASS** | `22-rapid-site-culture-settle.png` |
| Admin legacy dashboard → Studio redirect | **PASS** | `10`, `23` |
| Document AI Studio + Health after Studio nav | **PASS** | `11`–`12`, `24`–`25` |
| Editor **without** Studio section: direct route denied | **PASS** | `26-editor-unauthorized-studio-route.png` |
| Editor **without** Studio section: legacy dashboard compat | **PASS** | `27-editor-legacy-compat-dashboard.png` |
| Editor **granted** Studio section: Studio opens, scoped site | **PASS** | `28-editor-granted-studio-overview.png` |
| Fresh install without business profiles | **PASS** (unit + API) | Vitest merge/fresh-install cases; runtime DB is populated — empty-profile roots still selectable |

## C. Frontend test count explanation (97 → 94 → 108 → 115)

On the first M3.10.1 commit, `manifests.test.ts` consolidated several baseline assertions into fewer `it()` blocks (section/workspace/dashboard export and section-condition cases). That reduced Vitest from the prior **~97** assertions/tests shape to **94**.

Earlier correction work restored discrete coverage and added website discovery / merge tests (**108** / **21** files).

This lifecycle correction adds:

- Delayed-API bootstrap race coverage (culture change during website refresh; stale abort cannot overwrite)
- Failed vs empty flags for profiles / capabilities / AI connections
- Setup-recommendation tests that skip misleading tips when APIs fail
- Shared per-generation `StudioScopeRegistry` rotate/release coverage

Current Vitest: **115** passed across **22** files. No API contract or workspace permission test files were removed.

## D. Correction checklist

| Item | Status |
| --- | --- |
| Website discovery independent of BI | **Implemented** (`tree/document/root` + profile enrichment) |
| Permission-aware legacy bridge | **Implemented** (unchanged by this lifecycle pass) |
| Refresh vs scope cancellation | **Implemented** — refresh aborts only on newer `refresh()`; culture bumps rotate shared scope signal only |
| Culture-during-website-refresh race | **Fixed** — loading always clears; latest authorized site/culture wins; stale aborted refresh cannot apply |
| Failed vs empty profile / capabilities / AI | **Implemented** (`profilesFailed`, `capabilitiesFailed`, `aiConnectionsFailed` + honest setup UI) |
| Scoped cancellation simplification | **Implemented** — one shared `AbortSignal` per generation via `StudioScopeRegistry.rotate()` |
| Package version / schema | **0.3.21** / **13** unchanged |
