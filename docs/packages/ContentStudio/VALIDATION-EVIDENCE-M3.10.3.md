# Content Studio — M3.10.3 validation evidence

> Captured **2026-12-05 23:10 IST (Asia/Calcutta)** on `feature/content-studio-m3-10-3-guided-onboarding-3f00`
> against disposable Umbraco **18** pilot host (`CONTENT_STUDIO_PILOT_FAKE_AI=1`). **No** calls to `api.openai.com`.
> Package **0.3.23** / schema **13**.

Statuses: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Host | `https://127.0.0.1:44372` |
| SQLite / keys | `/tmp/umbfy-cs-pilot-18.sqlite.db` + `/tmp/umbfy-cs-pilot-keys` (reused) |
| Packages | Content Studio **0.3.23** |
| Screenshots | [media/m3103/](media/m3103/) · `/opt/cursor/artifacts/content-studio-m3103/` |

## A. Automated suites

| Check | Result | Detail |
| --- | --- | --- |
| Client build + tsc | **PASS** | |
| Vitest | **PASS** | **146** passed |
| ContentStudio.Tests U18 | **PASS** | **671** (includes SQLite scoped inventory) |
| ContentStudio.Tests U17 | **PASS** | **671** |
| Architecture tests | **PASS** | **71** |
| NuGet pack + `Validate-Package.ps1` 0.3.23 | **PASS** | Hub/Shared ranges rewritten |
| SQL Server / multi-node / real OpenAI | **BLOCKED** / **NOT RUN** | outstanding infrastructure gate |

## B. Signed-in Playwright

Spec: `content-studio-m3103-onboarding.spec.ts` — **3 passed**.

| Scenario | Result | Evidence |
| --- | --- | --- |
| Overview entry + guided setup + resume + site switch + themes | **PASS** | `01`–`07` |
| Review setup + Explorer compatibility | **PASS** | `08`–`09` |
| Permission-aware onboarding surface | **PASS** | `10` |

## C. Delivered

- Deterministic readiness engine (Ready / Incomplete / Optional / Blocked / Unauthorized / Unavailable / Loading)
- Guided Setup destination (7 steps), Overview Get Started / Resume / Review
- Session presentation only (no schema migration)
- PR #418 carry-forward: profile-shared culture preservation; SQLite scoped inventory proof
- M8 Translation & Localization Studio recorded as planned (not implemented)
- Package **0.3.23**, schema **13**

## D. Exclusions verified

No ChatGPT login, connection redesign, new AI providers, Umbraco.AI, translation implementation, M4, auto generation/publish, merge/deploy.
