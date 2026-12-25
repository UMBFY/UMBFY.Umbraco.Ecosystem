# Content Studio — M3.10.4 validation evidence

> Captured **2026-12-06 10:35 IST (Asia/Calcutta)** on `feature/content-studio-m3-10-4-ai-connections-3f00`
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
| Vitest | **PASS** | **196** passed (consent conflict helpers + lifecycle) |
| ContentStudio.Tests U18 | **PASS** | **677** (prior on this PR) |
| ContentStudio.Tests U17 | **PASS** | **677** (prior on this PR) |
| OpenAI package tests | **PASS** | **18** (prior on this PR) |
| Architecture tests | **PASS** | **71** (prior on this PR) |
| NuGet pack + `Validate-Package.ps1` 0.3.24 | **PASS** | prior on this PR |
| SQL Server / multi-node / real OpenAI | **BLOCKED** / **NOT RUN** | outstanding infrastructure / owner opt-in |

### Consent conflict resolution (state-machine)

| Scenario | Result |
| --- | --- |
| Idempotent matching consent (exact scope + policy + destination + categories) | **PASS** |
| Website consent must not replace installation-wide | **PASS** |
| Unrelated HTTP 409 not treated as active-consent conflict | **PASS** |
| Existing same-scope consent with different terms → require explicit revoke (no auto revoke/grant) | **PASS** |
| Cancel / Studio website switch aborts consent mutation | **PASS** |
| Other websites' consent rows not selected for replacement | **PASS** |
| Accept existing requires loaded current policy version | **PASS** |

### Lifecycle helper regressions

| Scenario | Result |
| --- | --- |
| Create ownership + cancel/stale cleanup | **PASS** |
| Finish enablement intent: create / restore / preserve-disabled / explicit | **PASS** |
| Cancelled Finish: delete owned create only; re-disable only when `enabledByThisFinish` | **PASS** |
| `setupCompleted` skips cancellation reconciliation | **PASS** |

## B. Signed-in Playwright

Spec: `content-studio-m3104-ai-connections.spec.ts` — **12 passed** (~1.9m) on rebuilt pilot. Fake AI only.

Persisted-state assertions read the **authorized Management API list GET response body** after a hard Settings reload. Connections are targeted by exact `data-connection-id`. Consent ack / explicit-enable use real clicks (no forced checkbox evaluate). Create failures throw (do not silent-skip) when the provider is present.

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

- Finish/cancel lifecycle preservation (accepted): `setupCompleted` early return; `#enabledByThisFinish` only; owned-create cleanup separate
- **Consent conflict safety:** non-destructive resolution — exact authorized scope only; never auto-revoke installation-wide for website edits; only recognized active-consent 409 bodies; authoritative policy/destination/category checks; cancel/Studio guard before and after async consent work; loaded policy required before accepting existing consent
- Playwright persisted-state suite + real checkbox interaction; create failures fail the test when provider is present
- Package **0.3.24**, schema **13**

## D. Exclusions verified

No operational ChatGPT login, no new AI providers, no Umbraco.AI, no merge/deploy, no real OpenAI billed calls.
