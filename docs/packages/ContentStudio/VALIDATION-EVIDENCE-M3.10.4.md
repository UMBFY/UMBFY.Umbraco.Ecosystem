# Content Studio — M3.10.4 validation evidence

> Captured **2026-12-06 09:30 IST (Asia/Calcutta)** on `feature/content-studio-m3-10-4-ai-connections-3f00`
> against disposable Umbraco **18** pilot host (`CONTENT_STUDIO_PILOT_FAKE_AI=1`). **No** calls to `api.openai.com`.
> Package **0.3.24** / schema **13**. Fake-provider / fake-AI paths only — **not** real OpenAI validation.

Statuses: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Host | `https://127.0.0.1:44372` |
| SQLite / keys | `/tmp/umbfy-cs-pilot-18.sqlite.db` + `/tmp/umbfy-cs-pilot-keys` (reused) |
| Packages | Content Studio **0.3.24** (+ OpenAI provider package + Pilot Fake AI on pilot) |
| Screenshots | [media/m3104/](media/m3104/) · `/opt/cursor/artifacts/content-studio-m3104/` |

## A. Automated suites

| Check | Result | Detail |
| --- | --- | --- |
| Client build + tsc | **PASS** | Vite App_Plugins rebuild |
| Vitest | **PASS** | **192** passed |
| ContentStudio.Tests U18 | **PASS** | **677** (prior on this PR) |
| ContentStudio.Tests U17 | **PASS** | **677** (prior on this PR) |
| OpenAI package tests | **PASS** | **18** (prior on this PR) |
| Architecture tests | **PASS** | **71** (prior on this PR) |
| NuGet pack + `Validate-Package.ps1` 0.3.24 | **PASS** | prior on this PR |
| SQL Server / multi-node / real OpenAI | **BLOCKED** / **NOT RUN** | outstanding infrastructure / owner opt-in |

### Lifecycle helper regressions

| Scenario | Result |
| --- | --- |
| Create ownership + cancel/stale cleanup | **PASS** |
| Finish enablement intent: create / restore / preserve-disabled / explicit | **PASS** |
| Cancelled Finish: delete owned create only; re-disable existing | **PASS** |
| Consent category change detection | **PASS** |
| Security-edit disable/restore gates | **PASS** |

## B. Signed-in Playwright

Spec: `content-studio-m3104-ai-connections.spec.ts` — **9 passed** (~45s) on rebuilt pilot. Fake AI only.

| Scenario | Result | Evidence |
| --- | --- | --- |
| Settings AI dashboard + OAuth informational | **PASS** | `01`–`03`, `02b` |
| DP readiness + themes + onboarding AI | **PASS** | `04`–`06` |
| Fake complete create → verify → enable | **PASS** | `10`–`11` |
| Failed verify + cancel incomplete create | **PASS** | `12`–`13` |
| Back after create; website switch during verify | **PASS** | `14`–`15` |
| Edit credential preserve; consent manage | **PASS** | `16` |
| Delayed create cancel cleanup | **PASS** | `21` |
| Scope change invalidates consent | **PASS** | `22` |
| Security edit failed verify; cancel leaves disabled | **PASS** | `19`–`20` |
| Delayed Finish enable cancel + disabled edit preserve | **PASS** | `23`–`24` |

## C. Delivered corrections (PR #420)

- Finish enablement serialised with cancel/cleanup; late enables reconcile by revision
- Cancelled wizard sessions cannot complete setup; owned unfinished creates cleaned up; existing connections never deleted
- Consent category changes call `invalidateConsentOnly()` and require re-acknowledgement
- Intentionally disabled connections stay disabled unless explicit enable requested
- Wizard/dashboard UX: clearer stepper, banners, readiness, connection status chips
- Package **0.3.24**, schema **13**

## D. Exclusions verified

No operational ChatGPT login, no new AI providers, no Umbraco.AI, no merge/deploy, no real OpenAI billed calls.
