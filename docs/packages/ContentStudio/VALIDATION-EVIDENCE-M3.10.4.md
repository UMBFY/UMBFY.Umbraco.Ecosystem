# Content Studio — M3.10.4 validation evidence

> Captured **2026-12-06 10:20 IST (Asia/Calcutta)** on `feature/content-studio-m3-10-4-ai-connections-3f00`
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
| Vitest | **PASS** | **193** passed (incl. reconcile + matchingActiveConsent) |
| ContentStudio.Tests U18 | **PASS** | **677** (prior on this PR) |
| ContentStudio.Tests U17 | **PASS** | **677** (prior on this PR) |
| OpenAI package tests | **PASS** | **18** (prior on this PR) |
| Architecture tests | **PASS** | **71** (prior on this PR) |
| NuGet pack + `Validate-Package.ps1` 0.3.24 | **PASS** | prior on this PR |
| SQL Server / multi-node / real OpenAI | **BLOCKED** / **NOT RUN** | outstanding infrastructure / owner opt-in |

### Lifecycle helper regressions (state-machine review)

| Scenario | Result |
| --- | --- |
| Create ownership + cancel/stale cleanup | **PASS** |
| Finish enablement intent: create / restore / preserve-disabled / explicit | **PASS** |
| Cancelled Finish: delete owned create only; re-disable only when `enabledByThisFinish` | **PASS** |
| `setupCompleted` skips cancellation reconciliation | **PASS** |
| Consent category change detection + matching active consent | **PASS** |
| Security-edit disable/restore gates | **PASS** |

## B. Signed-in Playwright

Spec: `content-studio-m3104-ai-connections.spec.ts` — **12 passed** (~1.8m) on rebuilt pilot. Fake AI only.

Persisted-state assertions read the **authorized Management API list GET response body** after a hard Settings reload (Bearer headers are redacted in this environment). Connections are targeted by exact `data-connection-id`, not the first Edit button.

| Scenario | Result | Assertion | Evidence |
| --- | --- | --- | --- |
| Settings AI dashboard + OAuth informational | **PASS** | UI | `01`–`03`, `02b` |
| DP readiness + themes + onboarding AI | **PASS** | UI | `04`–`06` |
| Fake complete create → verify → enable | **PASS** | UI | `10`–`11` |
| Failed verify + cancel incomplete create | **PASS** | UI | `12`–`13` |
| Back after create; website switch during verify | **PASS** | UI | `14`–`15` |
| Edit credential preserve; consent manage | **PASS** | UI | `16` |
| Delayed create cancel cleanup | **PASS** | UI | `21` |
| Scope change invalidates consent | **PASS** | UI | `22` |
| Security edit failed verify; cancel leaves disabled | **PASS** | disable API + list GET `enabled=false` | `19`–`20` |
| Create Finish stays enabled; cancel edit preserves; rename Finish preserves | **PASS** | list GET by id | `23`–`24` |
| Delayed enable cancel deletes owned unfinished only | **PASS** | list GET absent / baseline still enabled | `25` |
| Security-edit restore stays enabled after disconnect | **PASS** | disable API mid-wizard + list GET `enabled=true` | `26` |
| Disabled edit stays disabled; explicit enable persists | **PASS** | list GET `enabled=false` then `true` | `27`–`28` |

## C. Delivered corrections (PR #420)

- Finish enablement serialised with cancel/cleanup; late enables reconcile by revision
- **Existing enabled connections are never treated as `enabledByThisFinish`** — cancellation reconciliation returns immediately when `setupCompleted`; reverse enablement only when this Finish applied it; completed setups never disabled on `disconnectedCallback`
- Owned unfinished creation cleanup stays separate from enablement reconciliation
- Consent re-ack is idempotent when an active matching consent already exists; scope persist no longer false-invalidates when no consented baseline is known
- Intentionally disabled connections stay disabled unless explicit enable requested
- Playwright persisted-state suite verifies server JSON, not banners/modal closure alone
- Package **0.3.24**, schema **13**

## D. Exclusions verified

No operational ChatGPT login, no new AI providers, no Umbraco.AI, no merge/deploy, no real OpenAI billed calls.
