# Content Studio — M3.10.3 validation evidence

> Captured **2026-12-06 07:01 IST (Asia/Calcutta)** on `feature/content-studio-m3-10-3-guided-onboarding-3f00`
> against disposable Umbraco **18** pilot host (`CONTENT_STUDIO_PILOT_FAKE_AI=1`). **No** calls to `api.openai.com`.
> Package **0.3.23** / schema **13**. Includes activation-scope safety regression evidence.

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
| Client build + tsc | **PASS** | Vite App_Plugins rebuild before browser run |
| Vitest | **PASS** | **175** passed |
| ContentStudio.Tests U18 | **PASS** | **671** (prior on this branch; client-only activation safety) |
| ContentStudio.Tests U17 | **PASS** | **671** |
| Architecture tests | **PASS** | **71** |
| NuGet pack + `Validate-Package.ps1` 0.3.23 | **PASS** | prior pack on this branch |
| SQL Server / multi-node / real OpenAI | **BLOCKED** / **NOT RUN** | outstanding infrastructure gate |

### Activation / readiness safety regressions (Vitest)

| Scenario | Result |
| --- | --- |
| Activation rejected after website switch during confirmation | **PASS** |
| Activation rejected after culture switch during confirmation | **PASS** |
| Activation rejected after profile reassignment during confirmation | **PASS** |
| Activation rejected after revision change during confirmation | **PASS** |
| Activation allowed only when Draft + rights + scope/revision unchanged | **PASS** |
| Unknown/missing profile lifecycle status never defaults to Active | **PASS** |
| Partial vs complete mapping evaluation distinguished | **PASS** |
| Invalid saved step resets to website-languages (no inherited step) | **PASS** |

## B. Signed-in Playwright

Spec: `content-studio-m3103-onboarding.spec.ts` — **4** scenarios.

| Scenario | Result | Evidence |
| --- | --- | --- |
| Overview entry + guided setup + resume + site switch + themes | **PASS** | `01`–`07` |
| Review setup + Explorer compatibility | **PASS** | `08`–`09` |
| Permission-aware onboarding surface | **PASS** | `10` |
| Unconfigured / no-profile website stays incomplete | **PASS** | `11` |

Playwright: **4 passed** (16.7s) on rebuilt pilot host with activation-safety client bundle.

## C. Delivered

- Draft Activate captures website/culture/generation/profile/revision before confirm; refuses stale switches
- Unknown profile lifecycle status incomplete (never Active by default)
- Partial vs complete mapping evaluation body keys
- Invalid/missing saved wizard step resets to Website & languages
- Package **0.3.23**, schema **13**; M8 remains roadmap-only

## D. Exclusions verified

No ChatGPT login, connection redesign (M3.10.4), new AI providers, Umbraco.AI, translation implementation, M4, auto generation/publish, merge/deploy.
