# Content Studio — M3.10.3 validation evidence

> Captured **2026-12-06 00:30 IST (Asia/Calcutta)** on `feature/content-studio-m3-10-3-guided-onboarding-3f00`
> against disposable Umbraco **18** pilot host (`CONTENT_STUDIO_PILOT_FAKE_AI=1`). **No** calls to `api.openai.com`.
> Package **0.3.23** / schema **13**. Includes readiness-correction regression evidence.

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
| Vitest | **PASS** | **160** passed (readiness + AI eligibility + destination scope) |
| ContentStudio.Tests U18 | **PASS** | **671** (includes SQLite scoped inventory) |
| ContentStudio.Tests U17 | **PASS** | **671** |
| Architecture tests | **PASS** | **71** (prior baseline; client-only corrections) |
| NuGet pack + `Validate-Package.ps1` 0.3.23 | **PASS** | prior pack on this branch |
| SQL Server / multi-node / real OpenAI | **BLOCKED** / **NOT RUN** | outstanding infrastructure gate |

### Readiness correction regressions (Vitest)

| Scenario | Result |
| --- | --- |
| Mandatory checks unavailable ⇒ `coreComplete=false`, ratio `0` | **PASS** |
| Unverified AI connection / missing consent ⇒ incomplete | **PASS** |
| Consent belonging to another connection rejected | **PASS** |
| Website switch during delayed profile create rejected | **PASS** |
| Same website/generation refresh stays in scope | **PASS** |
| Write-eligible mappings counted; suggestions ignored | **PASS** |
| Shared-profile knowledge counted only for selected site | **PASS** |
| Restricted manage rights ⇒ unauthorized (not elevated) | **PASS** |

## B. Signed-in Playwright

Spec: `content-studio-m3103-onboarding.spec.ts` — **4** scenarios.

| Scenario | Result | Evidence |
| --- | --- | --- |
| Overview entry + guided setup + resume + site switch + themes | **PASS** | `01`–`07` |
| Review setup + Explorer compatibility | **PASS** | `08`–`09` |
| Permission-aware onboarding surface | **PASS** | `10` |
| Unconfigured / no-profile website stays incomplete (no fake 100%) | **PASS** | `11` |

Observed on pilot: configured site reports **8 / 8** required Ready (AI + consent operational); Global Configuration / Harbour scopes report incomplete progress (e.g. **4 / 8**) without claiming completion.

## C. Delivered

- Deterministic readiness engine (Ready / Incomplete / Optional / Blocked / Unauthorized / Unavailable / Loading)
- `coreComplete` only when every mandatory check is Ready; unresolved mandatory checks never yield 100%
- AI eligibility + consent reuse (`studio-ai-eligibility.ts`); scoped knowledge + write-eligible mappings; real consent/mappings permissions
- Mutation scope capture for profile create/assign; same-scope force refresh
- Guided Setup destination (7 steps), Overview Get Started / Resume / Review
- Session presentation only (site-scoped; no schema migration)
- PR #418 carry-forward: profile-shared culture preservation; SQLite scoped inventory proof
- M8 Translation & Localization Studio recorded as planned (not implemented)
- Package **0.3.23**, schema **13**

## D. Exclusions verified

No ChatGPT login, connection redesign (M3.10.4), new AI providers, Umbraco.AI, translation implementation, M4, auto generation/publish, merge/deploy.
