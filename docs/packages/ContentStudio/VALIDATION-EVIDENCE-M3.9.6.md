# Content Studio — M3.9.6 validation evidence

> Captured **2026-12-05** (Asia/Calcutta) on `feature/content-studio-m3-9-6-real-ai-pilot-3f00` against a disposable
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
| Target doc | Development `c035745c-ca60-4507-9c8a-8a7e7fcb6268` (`umbfyPage`, **invariant** content culture) |
| BI culture | `en-US` (profile / discovery / culture override) |
| Restricted editor | `editor@local.test` / group `m396RestrictedEditors` (Content + site B start node; `en-US` only) |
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

## C. Unpaid BI full workflow E2E (fake AI) — exit **0**

Machine-readable assertions: [media/m396/m396-bi-e2e-result.json](media/m396/m396-bi-e2e-result.json) (`exitCode=0`, **52** assertions, **0** mandatory FAIL).

| Step | Result | Notes |
| --- | --- | --- |
| 1. Knowledge extraction | **PASS** | Job Completed; content source `PartiallyExtracted` `itemCount=0` (empty Block Grid OK); Manual A registered (not a false pass on profile id alone) |
| 2. AI-assisted Business Discovery | **PASS** | Job Completed ~4.0s |
| 3. Retrieve discovery proposals | **PASS** | 2 Inferred suggestions (description + tagline) |
| 4. Review and edit selected suggestions | **PASS** | Description edited with `[[M396:A:APPLIED-DESC]]` |
| 5. Accept and reject individual suggestions | **PASS** | Description Edited; tagline Rejected |
| 6. Apply accepted suggestions | **PASS** | Proposal state `Applied` (culture `en-US`) |
| 7. Verify persisted Business / Brand | **PASS** | Applied description marker present; rejected tagline not applied; no Harbour Hotel leak |
| 8. Generate business-aware content | **PASS** | Scenario A tag `M396A` + marker; Scenario B excluded |
| 9. Review and accept generated proposal | **PASS** | seoTitle + seoDescription Accepted |
| 10. Apply to Umbraco draft (no publish) | **PASS** | `outcome=Successful`, `kind=Apply`, draft-only |
| 11. Verify persisted property values | **PASS** | Draft `metaTitle` / `metaDescription` match proposal |
| 12. Revert and verify restoration | **PASS** | Title restored; description no business marker |
| Context preflight generic vs business | **PASS** | Manual A excluded-by-request; Manual B absent from transmitted; generic has no business categories |
| Fake-provider markers A vs B | **PASS** | Generic: no `M396A`/`M396B`; business-aware: `M396A` only |
| Cross-site profile isolation | **PASS** | by-site returns Scenario A only |
| Restricted editor runtime | **PASS** | Signed-in denials: site A profile/doc, profile create, knowledge on A, plan/job on A, culture `en-GB` → 403 |
| SQL Server runtime | **BLOCKED** | Docker permission denied on agent VM |
| Multi-node runtime | **NOT RUN** | Owner harness |
| Real OpenAI execution | **NOT RUN** | No `OPENAI_API_KEY` / owner consent |

Metrics (fake AI, ids only): `aiRequestCount=3`, `extractionDurationMs=4532`, `discoveryDurationMs=4036`, `contextPreflightMs=60`, `generationCDurationMs=4541`.

Screenshots under [media/m396/](media/m396/) (API-driven steps vs UI login/theme shots separated in result `kind`).

**Do not treat fake-AI completion as independent proof of factual accuracy or brand quality.**

## D. Product fixes found during M3.9.6 validation

| Change | Package impact | Why |
| --- | --- | --- |
| `PilotFakeAiProvider` returns array-typed schema properties + `Inferred` discovery + context markers | Web host only (not NuGet) | Deterministic unpaid pilot path for discovery / business-aware SEO |
| Draft apply culture coerce for invariant document types | ContentStudio core (`UmbracoContentStudioDraftWriter`) | Jobs with website culture `en-US` against invariant Starter Kit pages caused `ContentTypeCultureVarianceMismatch` |
| BI E2E resolves invariant **content** culture separately from BI `en-US` | Scripts | Matches live document variants; avoids false culture writes |
| Pilot host daily job caps raised (100/200) for reused DB E2E | Scripts | Product defaults remain 50/200; prior pilot `10` exhausted during validation re-runs |
| Seed scripts refuse non-loopback / production-looking hosts | Scripts | Safety for Windows owner kit |

Package version remains **0.3.20** (draft-writer coerce is a validation defect fix within the same package line).

## E. Content evaluation (A / B / C)

| Version | Status | Notes |
| --- | --- | --- |
| A Existing website | **PASS** (captured) | Starter Kit Development page baseline |
| B Generic AI (fake) | **PASS** | Deterministic SEO without business markers — transmission isolation proof only |
| C Business-aware AI (fake) | **PASS** | `M396A` / `[[M396:A:UMBFY-TECH]]` prove approved context transmission; not copy quality |
| Human rubric scoring | **NOT RUN** | Requires owner/human evaluator ([EVALUATION-RUBRIC-M3.9.6.md](EVALUATION-RUBRIC-M3.9.6.md)) |
| Real OpenAI A/B/C | **NOT RUN** | Owner BYOK remaining |

## F. Security matrix (summary)

| Scenario | Result |
| --- | --- |
| Unit: missing generation job / lease recovery / freshness / knowledge browse deny | **PASS** (suite) |
| Cross-site BI assignment isolation (runtime) | **PASS** |
| Restricted editor / unauthorized culture (runtime) | **PASS** (`editor@local.test` signed-in) |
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
| Unpaid BI → knowledge → discovery → edit/accept/reject → apply → business-aware generate → draft apply → revert | **PASS** (this run) |
| Real OpenAI BYOK with budget | **Owner decision pending** (`CONTENT_STUDIO_OPENAI_BUDGET_USD` = script gate, not live provider hard-cap) |
| Human A/B/C evaluation | **Owner decision pending** |
| Restricted editor matrix | **PASS** on pilot host; Windows owner re-run optional |
| SQL Server + multi-node | **Owner decision pending** / infra |
| Publish / NuGet bump | **Not requested** (remain 0.3.20) |
| Auto-merge | **Not performed** |

## I. Reproduce (Windows)

```powershell
# Fresh host
./scripts/content-studio-validation/Start-ContentStudioPilotHost.ps1 -FakeAi
# Reuse DB
./scripts/content-studio-validation/Start-ContentStudioPilotHost.ps1 -FakeAi -ReuseDatabase

# Seed Scenario A/B + restricted editor (loopback only; SecureString password prompt if env unset)
./scripts/content-studio-validation/Run-ContentStudio-M396-Pilot.ps1 `
  -FakeAi -SkipRealOpenAi -SeedKits -SeedRestrictedEditor

# Unpaid tests only (reuse seeded host)
./scripts/content-studio-validation/Run-ContentStudio-M396-Pilot.ps1 -FakeAi -SkipRealOpenAi

# Evidence: docs/packages/ContentStudio/media/m396 + this file
# Real OpenAI: owner-only after OPENAI_API_KEY + CONTENT_STUDIO_OPENAI_BUDGET_USD (script gate)
```
