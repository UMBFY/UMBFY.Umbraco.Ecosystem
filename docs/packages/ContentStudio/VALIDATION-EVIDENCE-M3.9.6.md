# Content Studio — M3.9.6 validation evidence

> Captured **2026-12-05** on `feature/content-studio-m3-9-6-real-ai-pilot-3f00` against a disposable
> Umbraco **18** pilot host with Starter Kit Scenario A/B content and **`PilotFakeAiProvider`**
> (`CONTENT_STUDIO_PILOT_FAKE_AI=1`). **No** calls to `api.openai.com`. **No** secrets in git.
> Package **0.3.20** / schema **13**.

Statuses: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

Owner kit: [M3.9.6-REAL-AI-PILOT.md](M3.9.6-REAL-AI-PILOT.md) · Rubric: [EVALUATION-RUBRIC-M3.9.6.md](EVALUATION-RUBRIC-M3.9.6.md)

## Environment

| Item | Value |
| --- | --- |
| Host | `https://127.0.0.1:44372` (tmux `cs-pilot-host`) |
| SQLite / keys | `/tmp/umbfy-cs-pilot-18.sqlite.db` + `/tmp/umbfy-cs-pilot-keys` |
| Packages | Content Studio **0.3.20**; AI.OpenAI **0.1.0** (installed; unused for unpaid run) |
| Fake AI | `umbfy.contentstudio.ai.pilot-fake` / `TrustedLocalEndpoint` |
| Scenario A root | UMBFY Pilot `3c889696-ddab-44f8-a9e5-4e34facf665a` (agency kit) |
| Scenario B root | Harbour Hotel Pilot `e4ba29b9-8a0e-49e5-8911-f149168da0e9` (consultant kit) |
| Target doc | Development `c035745c-ca60-4507-9c8a-8a7e7fcb6268` (`umbfyPage`, culture `en-US`) |
| Orchestrators | `Run-ContentStudio-E2E.mjs`, `Run-ContentStudio-M396-BI-E2E.mjs`, `Run-ContentStudio-M396-Pilot.ps1` |

## A. Automated suites

| Check | Result | Counts / artifact |
| --- | --- | --- |
| ContentStudio.Tests (18, Release, `SkipClientBuild=true`) | **PASS** | **650** passed → `/tmp/cs-m396-tests/cs18-m396.trx` |
| ContentStudio.Tests (17 channel build) | **PASS** | **650** passed → `/tmp/cs-m396-tests/cs17-m396.trx` |
| AI.OpenAI.Tests | **PASS** | **18** passed → `/tmp/cs-m396-tests/openai-m396.trx` |
| Client vitest | **PASS** | **97** passed |
| Real OpenAI BYOK smoke | **NOT RUN** | Owner remaining ([OPENAI-OWNER-SMOKE-M3.7.md](OPENAI-OWNER-SMOKE-M3.7.md)) |

## B. Unpaid SEO E2E (fake AI)

| Step | Result |
| --- | --- |
| Login + bearer | **PASS** |
| Discover Pilot Fake AI | **PASS** |
| Create / reuse TrustedLocalEndpoint connection | **PASS** |
| Grant transmission consent | **PASS** |
| Promote + confirm `umbfyPage` SEO mappings | **PASS** |
| AI Studio readiness | **PASS** |
| Optimize SEO job → Completed | **PASS** |
| Accept → apply draft → native edit → revert conflict | **PASS** |

Machine log: `/opt/cursor/artifacts/content-studio-e2e/e2e-result.json`. Screenshots under [media/e2e/](media/e2e/).

## C. Unpaid BI / discovery / context E2E (fake AI)

| Step | Result | Notes |
| --- | --- | --- |
| Discover Scenario A/B sites | **PASS** | Dual Starter Kit imports |
| Light theme screenshot | **PASS** | |
| Dark theme screenshot | **NOT RUN** | Theme toggle not found in backoffice chrome |
| BI consent (`business-knowledge-text`) | **PASS** | Revoke + re-grant with expectedRevision |
| Scenario A profile + site assignment | **PASS** | |
| Culture override `en-US` | **PASS** | |
| Scenario B profile + assignment + manual knowledge | **PASS** | Hospitality isolation fixture |
| Knowledge register + extraction | **PASS** | ~3.2s |
| Knowledge inventory | **PASS** | |
| Discovery preflight + start + proposal review | **PASS** | 2 Inferred suggestions; ~4.1s |
| Context preflight generic / business-aware | **PASS** | ~116ms combined |
| Generation B (no BI) | **PASS** | |
| Generation C (business-aware) | **PASS** | |
| Cross-site profile isolation | **PASS** | by-site returns Scenario A only |
| Restricted editor runtime | **NOT RUN** | Owner kit |
| SQL Server runtime | **BLOCKED** | Docker permission denied on agent VM |
| Multi-node runtime | **NOT RUN** | Owner harness |
| Real OpenAI execution | **NOT RUN** | No `OPENAI_API_KEY` / owner consent |

Metrics (fake AI, ids only): `aiRequestCount=3`, `extractionDurationMs=3189`, `discoveryDurationMs=4082`, `contextPreflightMs=116`.

Machine log: `/opt/cursor/artifacts/content-studio-m396/m396-bi-e2e-result.json`. Screenshots under [media/m396/](media/m396/).

## D. Product fixes found during M3.9.6 validation

| Change | Package impact | Why |
| --- | --- | --- |
| `PilotFakeAiProvider` returns array-typed schema properties (empty `evidenceItemIds`, discovery `suggestions`) | Web host only (not NuGet) | Business-aware generation and discovery failed validation when arrays were emitted as strings |
| Discovery suggestions use `Inferred` (not `SourceSupported`) | Web host only | SourceSupported requires real transmitted knowledge UUIDs unavailable to the deterministic stub |
| E2E auto-discovers site roots / promotes Suggested SEO mappings / culture on knowledge APIs | Scripts | Fresh pilot DBs no longer share legacy hard-coded keys |

Package version remains **0.3.20** (no NuGet product change required for pilot-host-only fixes).

## E. Content evaluation (A / B / C)

| Version | Status | Notes |
| --- | --- | --- |
| A Existing website | **PASS** (captured) | Starter Kit Development page baseline |
| B Generic AI (fake) | **PASS** (job completed) | Deterministic SEO strings — not human-quality proof |
| C Business-aware AI (fake) | **PASS** (job completed) | Same deterministic stub; proves context path, not copy quality |
| Human rubric scoring | **NOT RUN** | Requires owner/human evaluator ([EVALUATION-RUBRIC-M3.9.6.md](EVALUATION-RUBRIC-M3.9.6.md)) |
| Real OpenAI A/B/C | **NOT RUN** | Owner BYOK remaining |

**Do not treat fake-AI completion as independent proof of factual accuracy or brand quality.**

## F. Security matrix (summary)

| Scenario | Result |
| --- | --- |
| Unit: missing generation job / lease recovery / freshness / knowledge browse deny | **PASS** (suite) |
| Cross-site BI assignment isolation (runtime) | **PASS** |
| Restricted editor / permission revocation (runtime) | **NOT RUN** |
| Consent revocation (runtime path exercised in BI E2E re-grant) | **PASS** (revoke+regrant) |
| Prompt injection / stale context / concurrent apply (dedicated runtime) | **NOT RUN** (covered in unit suite where applicable) |

## G. Database / multi-node

| Surface | Result |
| --- | --- |
| SQLite pilot | **PASS** |
| Schema 13 on fresh install | **PASS** |
| Upgrade from prior packaged baseline | **NOT RUN** (owner) |
| SQL Server | **BLOCKED** |
| Multi-node | **NOT RUN** |

## H. Production readiness checklist

| Item | Status |
| --- | --- |
| Unpaid fake-AI SEO path | Ready for owner smoke |
| Unpaid BI → knowledge → discovery → business-aware path | Ready for owner smoke |
| Real OpenAI BYOK with budget | **Owner decision pending** |
| Human A/B/C evaluation | **Owner decision pending** |
| Restricted editor matrix on Windows | **Owner decision pending** |
| SQL Server + multi-node | **Owner decision pending** / infra |
| Publish / NuGet bump | **Not requested** (remain 0.3.20) |

## I. Reproduce

```powershell
./scripts/content-studio-validation/Start-ContentStudioPilotHost.ps1 -FakeAi
# Import kits (after host healthy):
# node tools/starterkit-qa/import.mjs agency "UMBFY Pilot" umbfy-pilot.test agency-a.json
# node tools/starterkit-qa/import.mjs consultant "Harbour Hotel Pilot" harbour-hotel-pilot.test agency-b.json
./scripts/content-studio-validation/Run-ContentStudio-M396-Pilot.ps1 -FakeAi -SkipRealOpenAi
```
