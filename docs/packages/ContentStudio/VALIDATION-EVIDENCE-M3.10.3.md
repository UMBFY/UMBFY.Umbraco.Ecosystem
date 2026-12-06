# Content Studio — M3.10.3 validation evidence

> Captured **2026-12-06 06:01 IST (Asia/Calcutta)** on `feature/content-studio-m3-10-3-guided-onboarding-3f00`
> against disposable Umbraco **18** pilot host (`CONTENT_STUDIO_PILOT_FAKE_AI=1`). **No** calls to `api.openai.com`.
> Package **0.3.23** / schema **13**. Includes final readiness-correction regression evidence.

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
| Vitest | **PASS** | **167** passed |
| ContentStudio.Tests U18 | **PASS** | **671** (prior on this branch; client-only final corrections) |
| ContentStudio.Tests U17 | **PASS** | **671** |
| Architecture tests | **PASS** | **71** |
| NuGet pack + `Validate-Package.ps1` 0.3.23 | **PASS** | prior pack on this branch |
| SQL Server / multi-node / real OpenAI | **BLOCKED** / **NOT RUN** | outstanding infrastructure gate |

### Final readiness correction regressions (Vitest)

| Scenario | Result |
| --- | --- |
| Draft assigned profile ⇒ incomplete; `coreComplete=false` | **PASS** |
| Archived assigned profile ⇒ blocked | **PASS** |
| Relevant document types beyond `schema[0]` (bounded) | **PASS** |
| Multiple eligible AI connections; later consent wins | **PASS** |
| Operation-specific consent missing required categories | **PASS** |
| Configured-but-not-operational AI connection stays incomplete | **PASS** |
| Website switch without saved session resets to website-languages | **PASS** |
| Mandatory unavailable / mutation scope / scoped knowledge (prior) | **PASS** |

## B. Signed-in Playwright

Spec: `content-studio-m3103-onboarding.spec.ts` — **4** scenarios (prior run on this branch).

| Scenario | Result | Evidence |
| --- | --- | --- |
| Overview entry + guided setup + resume + site switch + themes | **PASS** | `01`–`07` |
| Review setup + Explorer compatibility | **PASS** | `08`–`09` |
| Permission-aware onboarding surface | **PASS** | `10` |
| Unconfigured / no-profile website stays incomplete (no fake 100%) | **PASS** | `11` |

## C. Delivered

- Deterministic readiness engine with Active-only business profile completion and explicit Draft activation
- Inventory-scoped semantic mapping evaluation (bounded; never `documentTypes[0]` alone)
- Multi-connection consent with required operation categories; configuration vs operational AI split
- Per-website session resume reset when no presentation state exists
- Package **0.3.23**, schema **13**; M8 Translation & Localization Studio remains roadmap-only

## D. Exclusions verified

No ChatGPT login, connection redesign (M3.10.4), new AI providers, Umbraco.AI, translation implementation, M4, auto generation/publish, merge/deploy.
