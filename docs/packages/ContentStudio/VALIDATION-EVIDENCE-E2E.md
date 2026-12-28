# Content Studio — end-to-end validation evidence (pilot fake AI)

> Captured **2026-12-04** on branch `feature/content-studio-e2e-validation-3f00` against the disposable
> Umbraco **18** pilot host from [#405](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/pull/405) /
> [REAL-WEBSITE-PILOT.md](REAL-WEBSITE-PILOT.md). Unpaid production-path E2E uses
> **`PilotFakeAiProvider`** (Web host only, `CONTENT_STUDIO_PILOT_FAKE_AI=1`). **No** calls to
> `api.openai.com`. **No** secrets in git.

Statuses: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Host | `https://127.0.0.1:44372` (tmux `cs-pilot-host`) |
| SQLite / keys | `/tmp/umbfy-cs-pilot-18.sqlite.db` + `/tmp/umbfy-cs-pilot-keys` (`CONTENT_STUDIO_PILOT_REUSE_DB=1`) |
| Packages | Content Studio **0.3.11**; AI.OpenAI **0.1.0** (installed, unused for this unpaid run) |
| Fake AI | `umbfy.contentstudio.ai.pilot-fake` / `TrustedLocalEndpoint` / sentinel `http://127.0.0.1:9` |
| Site root | Homepage `723a2b20-8490-4294-9c9c-0e3176a31814` |
| Target doc | Umbraco Development `f2adc8f9-6765-4e02-b398-d6241e1b4d89` (`umbfyPage`) |
| Orchestrator | `scripts/content-studio-validation/Run-ContentStudio-E2E.mjs` |

## A. Automated suites (this agent)

| Check | Result | Counts / artifact |
| --- | --- | --- |
| ContentStudio.Tests (18, Release, `SkipClientBuild=true`) | **PASS** | **430** passed → `/tmp/cs-e2e-tests/cs18-after.trx` |
| AI.OpenAI.Tests | **PASS** | **18** passed → `/tmp/cs-e2e-tests/openai.trx` |
| Client vitest | **PASS** | **62** passed |
| Real OpenAI BYOK smoke | **NOT RUN** | Owner remaining ([OPENAI-OWNER-SMOKE-M3.7.md](OPENAI-OWNER-SMOKE-M3.7.md)) |

## B. Live E2E steps (fake AI)

| Step | Result | Notes (ids only; no secrets) |
| --- | --- | --- |
| Login + capture bearer | **PASS** | `admin@local.test` |
| Discover pilot-fake provider | **PASS** | Provider listed beside OpenAI |
| Create TrustedLocalEndpoint connection | **PASS** | `connectionId=ee401f3a-2797-4dd1-ab6d-7e5a132e2697` |
| Grant transmission consent (Homepage) | **PASS** | `consentId=5d2de117-167b-4433-bd67-45c62178f540` |
| Confirm `umbfyPage` SEO mappings | **PASS** | `seoTitle→metaTitle`, `seoDescription→metaDescription` Valid |
| AI Studio readiness (connection gap cleared) | **PASS** | `ready=true` |
| Submit Optimize SEO (`seoTitle`+`seoDescription`) | **PASS** | `jobId=59171a1c-78ec-4f65-b5cc-5a36425d4eec` |
| Poll job → Completed | **PASS** | `proposalId=32ecc941-a352-4e71-8378-00809b2b8dec` |
| Accept SEO proposal items | **PASS** | Both roles Accepted |
| Apply to draft | **PASS** | `applyId=b25f80e6-00d9-4136-8591-d273e29cd50d` outcome=Successful |
| Verify draft SEO values (draft-only) | **PASS** | Deterministic UMBFY SEO strings; no publish |
| Native-edit `metaTitle` | **PASS** | Conflict setup |
| Revert with conflict | **PASS** | `revertApplyId=456bb398-0e70-41c4-a547-2b338c874171` outcome=`PartialSuccess`; `metaTitle` RevertConflict; `metaDescription` restored |

Full machine-readable log: `/opt/cursor/artifacts/content-studio-e2e/e2e-result.json`.

## C. Screenshots

Under [media/e2e/](media/e2e/) and `/opt/cursor/artifacts/content-studio-e2e/`:

| File | Step |
| --- | --- |
| [01-login.png](media/e2e/01-login.png) | Signed-in backoffice |
| [01-ai-providers.png](media/e2e/01-ai-providers.png) | AI providers (includes Pilot Fake AI) |
| [04-mappings.png](media/e2e/04-mappings.png) | Mappings settings |
| [05-ai-studio-readiness.png](media/e2e/05-ai-studio-readiness.png) | AI Studio readiness green |
| [07-job-terminal.png](media/e2e/07-job-terminal.png) | After job completion |
| [08-proposal-accepted.png](media/e2e/08-proposal-accepted.png) | Proposal accept |
| [09-apply-draft.png](media/e2e/09-apply-draft.png) | Apply to draft |
| [11-native-edit.png](media/e2e/11-native-edit.png) | Native edit |
| [12-revert.png](media/e2e/12-revert.png) | Revert / conflict |

## D. Product fix found during E2E

| Change | Version | Why |
| --- | --- | --- |
| `UmbracoContentStudioDraftWriter` supplies required `Variants` name entry before `UpdateAsync` | **0.3.11** | Omitting Variants caused `ContentTypeCultureVarianceMismatch` on invariant Starter Kit pages (Umbraco 17.6+/18 ContentEditingService contract). |

## E. Real OpenAI

| Check | Result |
| --- | --- |
| Official OpenAI connection + paid Optimize SEO | **NOT RUN** (owner BYOK remaining) |

## F. Reproduce

```bash
CONTENT_STUDIO_PILOT_REUSE_DB=1 CONTENT_STUDIO_PILOT_FAKE_AI=1 \
  ./scripts/content-studio-validation/Start-ContentStudioPilotHost.sh --fake-ai
# wait for HTTPS 200 on :44372
QA_PASSWORD='…' node scripts/content-studio-validation/Run-ContentStudio-E2E.mjs
```
