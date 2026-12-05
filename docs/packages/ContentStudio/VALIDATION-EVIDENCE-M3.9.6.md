# Content Studio — M3.9.6 validation evidence

> Captured **2026-12-05 20:00 IST (Asia/Calcutta)** on `feature/content-studio-m3-9-6-real-ai-pilot-3f00` against a disposable
> Umbraco **18** pilot host with Starter Kit Scenario A/B content and **`PilotFakeAiProvider`**
> (`CONTENT_STUDIO_PILOT_FAKE_AI=1`). **No** calls to `api.openai.com`. **No** secrets in git.
> Package **0.3.20** / schema **13**.

Statuses: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

Owner kit: [M3.9.6-REAL-AI-PILOT.md](M3.9.6-REAL-AI-PILOT.md) · Rubric: [EVALUATION-RUBRIC-M3.9.6.md](EVALUATION-RUBRIC-M3.9.6.md)

## Environment

| Item | Value |
| --- | --- |
| Host | `https://127.0.0.1:44372` (disposable loopback pilot) |
| SQLite / keys | `/tmp/umbfy-cs-pilot-18.sqlite.db` + `/tmp/umbfy-cs-pilot-keys` |
| Packages | Content Studio **0.3.20**; AI.OpenAI **0.1.0** (installed; unused for unpaid run) |
| Fake AI | `umbfy.contentstudio.ai.pilot-fake` / `TrustedLocalEndpoint` |
| Scenario A root | UMBFY Pilot `3c889696-ddab-44f8-a9e5-4e34facf665a` (agency kit) |
| Scenario B root | Harbour Hotel Pilot `e4ba29b9-8a0e-49e5-8911-f149168da0e9` (consultant kit) |
| Target doc | Development `c035745c-ca60-4507-9c8a-8a7e7fcb6268` (`umbfyPage`, **invariant** content culture) |
| BI culture | `en-US` (profile / discovery / culture override) |
| Restricted editor | `editor@local.test` / group `m396RestrictedEditors` (Content + site B start node; `en-US` only) |
| Orchestrators | `Run-ContentStudio-E2E.mjs`, `Run-ContentStudio-M396-BI-E2E.mjs`, `Run-ContentStudio-M396-Pilot.ps1` |

## A. Automated suites

| Check | Result | Counts / artifact |
| --- | --- | --- |
| ContentStudio.Tests (18, Release, `SkipClientBuild=true`) | **PASS** | **667** passed → `/tmp/cs-m396-tests/cs18-m396.trx` |
| ContentStudio.Tests (17 channel build) | **PASS** | **667** passed → `/tmp/cs-m396-tests/cs17-m396.trx` |
| AI.OpenAI.Tests | **PASS** | **18** passed → `/tmp/cs-m396-tests/openai-m396.trx` |
| NuGet pack ContentStudio 0.3.20 | **PASS** | `/tmp/cs-m396-nupkgs/UMBFY.Umbraco.ContentStudio.0.3.20.nupkg` |
| DraftWriter culture normalize + variance key normalize + merge unit tests | **PASS** | invariant docs with culture-coded patches; invariant props on culture-variant docs; dedupe; preservation |
| Block Grid culture/segment isolation unit tests | **PASS** | `PropertyCapability.Variations`-aware; culture-variant props skip invariant entries; invariant props ignore culture-coded entries |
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

## C. Unpaid BI full workflow E2E (fake AI) — exit **0**

Machine-readable assertions: [media/m396/m396-bi-e2e-result.json](media/m396/m396-bi-e2e-result.json)
(`exitCode=0`, **80** assertions, **0** FAIL).

**Validation mode:** workflow steps are **Management API–driven** (kind `api` / `assertion`). Native UI interaction is limited to login + optional theme screenshots (`kind: ui`). Do not treat this run as full native UI interaction coverage.

| Step | Result | Notes |
| --- | --- | --- |
| Seed populated Development page | **PASS** | SEO + Block Grid rich text with `[[M396:K:EXTRACTED]]` |
| 1. Knowledge extraction | **PASS** | Job Completed; content source `PartiallyExtracted` **`itemCount=3`** (metaTitle, metaDescription, `blocks/body` with block element provenance). Zero items would be FAIL |
| EXCLUDED About source | **PASS** | Extracted then excluded by request; `[[M396:K:EXCLUDED]]` never reaches provider |
| 2–7. Discovery review/edit/accept/reject/apply | **PASS** | Inferred suggestions; applied description marker; no Harbour leak |
| 8. Business-aware generation | **PASS** | `M396A` + `M396K` / `[[M396:K:EXTRACTED]]` prove website knowledge + Scenario A transmission; Scenario B + EXCLUDED absent |
| 9–11. Accept + draft apply + verify | **PASS** | `outcome=Successful`, draft-only; published fingerprint unchanged |
| 12a. Exact Successful revert | **PASS** | `outcome=Successful`; metaTitle + metaDescription restored **exactly**; unrelated nav/blocks/layout preserved; published unchanged |
| 12b. Intentional conflict PartialSuccess | **PASS** | Human edit retained; description restored; unrelated nav/blocks preserved; `outcome=PartialSuccess` expected |
| Unrelated property preservation | **PASS** | After apply, Successful revert, and PartialSuccess revert — navigationTitle + Block Grid (+ layout/header/footer/theme) unchanged |
| Restricted editor runtime | **PASS** | Signed-in denials on site A / culture / knowledge / business-aware job |
| SQL Server runtime | **BLOCKED** | Docker permission denied on agent VM |
| Multi-node runtime | **NOT RUN** | Owner harness |
| Real OpenAI execution | **NOT RUN** | No `OPENAI_API_KEY` / owner consent |

Metrics (fake AI, ids only): `aiRequestCount=4`, `extractionDurationMs≈6050`, `discoveryDurationMs≈4065`, `contextPreflightMs≈109`, `generationCDurationMs≈4542`.

Screenshots under [media/m396/](media/m396/).

**Do not treat fake-AI completion as independent proof of factual accuracy or brand quality.**
**Do not report zero extracted knowledge items or unexpected PartialSuccess revert as a full pass.**

## D. Product fixes found during M3.9.6 validation

| Change | Package impact | Why |
| --- | --- | --- |
| `PilotFakeAiProvider` markers (`M396A`/`M396B`/`M396K` + EXCLUDED leak signal) | Web host only (not NuGet) | Deterministic unpaid transmission/isolation proof |
| Draft apply culture coerce + unit tests | ContentStudio core | Invariant Starter Kit pages vs website culture |
| Invariant `GetValue` fallback + Block Grid JSON formatting | ContentStudio core | Empty extraction on invariant pages / complex editors |
| Block Grid Umbraco 15+ `values` array + rich-text `{markup}` unwrap | ContentStudio core | Real nested Block Grid knowledge items |
| Partial revert re-asserts conflicted live values | ContentStudio core | Prevent PartialSuccess from clearing human edits |
| Draft writer complete-value merge before ContentEditingService update | ContentStudio core | Properties list is authoritative; preserve unrelated fields |
| Property variance key normalize + dedupe before merge/update | ContentStudio core | Culture-coded patches on invariant props/docs do not create duplicate authoritative rows |
| Block Grid `values[]` culture/segment isolation via `PropertyCapability.Variations` | ContentStudio core | No dual invariant+culture extract; no cross-language/segment leakage |
| BI E2E populate + mandatory `itemCount>0` / exact Successful revert / conflict PartialSuccess / preservation | Scripts | Honest evidence |
| Windows orchestrator auto-wires `seed-summary.json` GUIDs; refuses non-disposable seed | Scripts | Combined `-SeedKits -SeedRestrictedEditor` without manual GUID copy |

Package version remains **0.3.20** (validation defect fixes within the same package line).

## E. Content evaluation (A / B / C)

| Version | Status | Notes |
| --- | --- | --- |
| A Existing website | **PASS** (captured) | Populated Development page with synthetic EXTRACTED markers |
| B Generic AI (fake) | **PASS** | Deterministic SEO — transmission isolation proof only |
| C Business-aware AI (fake) | **PASS** | `M396A` + `M396K` / EXTRACTED prove approved + website knowledge transmission; not copy quality |
| Human rubric scoring | **NOT RUN** | Requires owner/human evaluator ([EVALUATION-RUBRIC-M3.9.6.md](EVALUATION-RUBRIC-M3.9.6.md)) |
| Real OpenAI A/B/C | **NOT RUN** | Owner BYOK remaining |

## F. Security matrix (summary)

| Scenario | Result |
| --- | --- |
| Unit: missing generation job / lease recovery / freshness / knowledge browse deny | **PASS** (suite) |
| Cross-site BI assignment isolation (runtime) | **PASS** |
| Restricted editor / unauthorized culture (runtime) | **PASS** (`editor@local.test` signed-in) |
| Consent revocation (runtime path exercised in BI E2E re-grant) | **PASS** (revoke+regrant) |
| EXCLUDED knowledge not transmitted | **PASS** |
| Prompt injection / stale context / concurrent apply (dedicated runtime) | **NOT RUN** (covered in unit suite where applicable) |

## G. Database / multi-node

| Surface | Result |
| --- | --- |
| SQLite pilot | **PASS** |
| SQL Server | **BLOCKED** |
| Multi-node | **NOT RUN** |

## H. Windows orchestrator notes

```powershell
./scripts/content-studio-validation/Run-ContentStudio-M396-Pilot.ps1 `
  -FakeAi -SkipRealOpenAi -SeedKits -SeedRestrictedEditor
```

After `-SeedKits`, the orchestrator reads `/tmp/cs-m396-seed/seed-summary.json` (or `CS_M396_SEED_DIR`) and sets
`CS_PILOT_SITE_ROOT` / `CS_PILOT_SITE_ROOT_B` automatically. Seeding requires Fake AI + loopback / `.local` / `.test`
and refuses production-looking hosts.

## I. Architecture constraints preserved

- ADR-0023 (no Umbraco.AI dependency)
- BYOAI / independent UMBFY AI providers
- No M3.10 / M4 work in this PR
- No automatic merge, publish, or deploy
