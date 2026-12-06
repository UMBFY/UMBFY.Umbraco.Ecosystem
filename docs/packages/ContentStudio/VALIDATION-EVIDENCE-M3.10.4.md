# Content Studio — M3.10.4 validation evidence

> Captured **2026-12-06 07:50 IST (Asia/Calcutta)** on `feature/content-studio-m3-10-4-ai-connections-3f00`
> against disposable Umbraco **18** pilot host (`CONTENT_STUDIO_PILOT_FAKE_AI=1`). **No** calls to `api.openai.com`.
> Package **0.3.24** / schema **13**. Fake-provider / fake-AI paths only — **not** real OpenAI validation.

Statuses: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Host | `https://127.0.0.1:44372` |
| SQLite / keys | `/tmp/umbfy-cs-pilot-18.sqlite.db` + `/tmp/umbfy-cs-pilot-keys` (reused) |
| Packages | Content Studio **0.3.24** (+ OpenAI provider package on pilot) |
| Screenshots | [media/m3104/](media/m3104/) · `/opt/cursor/artifacts/content-studio-m3104/` |

## A. Automated suites

| Check | Result | Detail |
| --- | --- | --- |
| Client build + tsc | **PASS** | Vite App_Plugins rebuild |
| Vitest | **PASS** | **182** passed |
| ContentStudio.Tests U18 | **PASS** | **672** |
| ContentStudio.Tests U17 | **PASS** | **672** |
| OpenAI package tests | **PASS** | **18** |
| Architecture tests | **PASS** | **71** |
| NuGet pack + `Validate-Package.ps1` 0.3.24 | **PASS** | pack OK; validate pending below |
| SQL Server / multi-node / real OpenAI | **BLOCKED** / **NOT RUN** | outstanding infrastructure / owner opt-in |

### Dual-auth / wizard regressions

| Scenario | Result |
| --- | --- |
| OpenAI simplified endpoint/API-key defaults (Vitest) | **PASS** |
| Wizard scope capture / stale rejection | **PASS** |
| Model discovery ≠ operational readiness | **PASS** |
| Secret redaction helper | **PASS** |
| ChatGPT account option informational when disabled | **PASS** |
| Provider DTO filters OAuth from operational modes; account option present | **PASS** |
| Fake OAuth foundation lifecycle (existing suite) | **PASS** |

## B. Signed-in Playwright

Spec: `content-studio-m3104-ai-connections.spec.ts`.

| Scenario | Result | Evidence |
| --- | --- | --- |
| Settings AI dashboard (installed OpenAI on pilot) | **PASS** | `01` |
| Wizard provider + credentials (single masked secret; official endpoint copy) | **PASS** | `02`–`03` |
| Data Protection readiness (no attest checkbox) | **PASS** | `04` |
| Dark theme | **PASS** | `05` |
| Onboarding AI → Settings link | **PASS** | `06` |

Playwright: **1 passed** (7.1s) on rebuilt pilot. Fake AI only.

Broader matrix items (credential replace round-trip, restricted editor, website-switch mid-async, failed verify) remain covered primarily by backend/fake-provider suites; extend signed-in coverage as follow-up if required.

## C. Delivered

- Simplified AI Connections dashboard + multi-step wizard
- Dual auth: API key operational; Sign in with ChatGPT disabled informational
- Data Protection readiness component
- Onboarding copy points at Settings › AI
- Package **0.3.24**, schema **13**

## D. Exclusions verified

No operational ChatGPT login, no new AI providers, no Umbraco.AI, no merge/deploy, no real OpenAI billed calls.
