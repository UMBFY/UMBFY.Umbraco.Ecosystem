# Validation evidence — M3.10.6 Final UX, Setup Intelligence and Runtime Validation

**Branch:** `feature/content-studio-m3-10-6-final-ux-validation-3f00`  
**Package:** 0.3.26 · **Schema:** 13  
**Baseline:** `54d134a265a0f7ed637dc85856b742dda5c953f1` (PR #421 merge)  
**PR:** #422 (draft until mandatory validation completes)

## Commands run (PR #422 corrections)

| Check | Result |
| --- | --- |
| Client `npm run build` | Pass |
| Client `npm run lint` | Pass (`--max-warnings=0`) — `LINT_EXIT:0` |
| Client Vitest | Pass — **227** (`Test Files 31 passed`) |
| `dotnet test` ContentStudio (Umbraco 18) | Pass — **746** (includes knowledge culture Facts) |
| `dotnet test` ContentStudio `-p:UmbracoChannel=17` | Pass — **746** (includes knowledge culture Facts) |
| Knowledge culture authorization Facts (U17/U18) | Pass — Discover/Preflight/ListInventory/GetSourceDetail/omitted-sentinel |
| OpenAI adapter tests | Pass — **18** |
| Architecture tests (full suite, not ContentStudio-filtered) | Pass — **71** |
| DP / credential / secret-leakage filters | Pass — **35** (`AiKeyRingHealthTests`, `AiCredentialProtectionTests`, `SecretLeakageTests`) |
| Pack + Validate-Package 0.3.26 | **VALID** — `artifacts/packages/ContentStudio/UMBFY.Umbraco.ContentStudio.0.3.26.nupkg` |
| Host package assert before Playwright | Pass — `umbraco-package.json` **0.3.26** on pilot `https://127.0.0.1:44372` |
| Clean install host (fresh SQLite `/tmp/umbfy-cs-clean-0326.sqlite.db`, ports 44382/39839) | Pass — boot + package **0.3.26** (keys under `/tmp/umbfy-cs-clean-0326-keys`; pilot keys untouched) |
| Upgrade path | Pass — reused pilot SQLite `/tmp/umbfy-cs-pilot-18.sqlite.db` (0.3.25→0.3.26 additive; schema **13**) |
| Playwright `content-studio-m3106-final-ux.spec.ts` | **Pass — 9 passed, 1 skipped** (`/tmp/cs-playwright-m3106-solo.log`, `PW3106_EXIT:0`) |
| Playwright `content-studio-m3105-unified-ai-workspace.spec.ts` | **Pass — 15 passed** (`/tmp/cs-playwright-m3105-solo.log`, `PW3105_EXIT:0`) |
| Real OpenAI inference | **Not run** — owner-authorized only; not claimed |

### Playwright M3.10.6 detail

| Test | Result |
| --- | --- |
| Loaded package 0.3.26 gate | Pass |
| Website selection + onboarding | Pass |
| DP Setup Assistant (no auto-attest; no secrets) | Pass |
| Content Mapping review / bulk / AlreadyDecided | Pass |
| AI connections + consent endpoints | Pass |
| Fake AI generate → apply → successful revert | Pass (persisted proposal; published unchanged) |
| Website + culture switch clears selection | Pass |
| Draft apply leaves published unchanged | Pass |
| Restricted-section editor | **Skipped** — `UMBFY_CI_EDITOR_*` unset on this host |
| Light/dark Studio destinations | Pass |

M3.10.5 restricted-editor authorization test **passed** (15/15) using its own fixture path.

## PR #422 correction coverage

| Correction | Evidence |
| --- | --- |
| Workspace culture auth (`GetReadiness` / `PreviewPlan` / `ContextPreflight`) | `GenerationWorkspaceService` + `GenerationWorkspaceCultureAuthorizationTests` (U17/U18) |
| Omitted culture → all-cultures sentinel | Workspace + `ContextIntelligenceAssembler` + Business Discovery preflight |
| Knowledge extraction culture gates | `KnowledgeExtractionService` Discover/Preflight/Start/ListInventory/GetJob/Cancel/GetSourceDetail + quiet source filtering + Facts |
| Mapping installation-wide AlreadyDecided | `SemanticMappingService.GetSuggestionsAsync` always loads decisions; `ContentMappingScopeDecisionTests` |
| Bulk no-overwrite / ExpectedContentTypeKey / ambiguous | `PromoteSuggestionsBulkAsync` + bulk/scope tests + client `isBulkPromotableSuggestion` |
| Composition remains reviewable | Scope test + existing `ContentMappingSuggestionTests` |
| Installation-wide scope messaging | `mappingsScopeInstallationWide` / tagline in `en.ts` + settings UI |
| DP Setup Assistant never auto-attests | Playwright DP test + disposable NotAttested host UI (0 checkboxes) |
| Restricted-language editor | Unit carry-forward + workspace/knowledge culture Facts; Playwright restricted-section skipped without editor creds |

## Data Protection runtime (disposable hosts; pilot keys untouched)

| Scenario | Host | Result |
| --- | --- | --- |
| NotAttested blocks credentials | `https://127.0.0.1:44392` keys `/tmp/umbfy-cs-dp-notattested-keys`, `DurableKeyRingAttested=false` | UI **NotAttested**; credential ops **Blocked**; no attestation checkbox |
| Healthy allows credentials | Pilot `44372` attested durable keys `/tmp/umbfy-cs-pilot-keys` | API `state=Healthy`, `credentialOperationsAllowed=true`; UI Healthy; no checkbox |
| Application restart preserves credential accessibility | Pilot reused after rebuild/restart with same keys path | Healthy fingerprint retained (`1ed738af224dfa91`) |
| CanaryUnreadable fails closed | Disposable `44393` keys A → canary write → restart keys B, same SQLite | See `/tmp/cs-dp-canary-run.log` (pilot canary row not deleted) |
| Setup Assistant never enables attestation | Playwright + NotAttested/Healthy UI probes | `input[type=checkbox]` count **0** |
| No secrets in diagnostics | Playwright DP test asserts | No `sk-…`, api_key, or PEM material in readiness text |

Unit coverage remains authoritative for NotAttested/CanaryUnreadable fail-closed credential APIs (`AiKeyRingHealthTests`).

## Package upgrade

Schema version remains **13**. Upgrade from 0.3.25 → 0.3.26 is additive (API/UI/authorization). No package migration step. Clean install and reused-DB upgrade both loaded **0.3.26**.

## Remaining release risks / unverified

1. Restricted-section Playwright on M3.10.6 skipped without `UMBFY_CI_EDITOR_EMAIL` / `UMBFY_CI_EDITOR_PASSWORD` (covered by M3.10.5 suite on this host).
2. Real OpenAI content-quality evaluation remains owner-authorized and is **not** claimed as passed.
3. Known CI baseline failures (Starter Kit CRLF asserts; Infrastructure SQLite backup file lock) remain outside Content Studio — see `CI-BASELINE-M3.10.6.md`.
4. Independent security review reported residual Medium on Knowledge culture gates — **fixed in this branch** with Facts; re-review requested after push.

## Independent reviews

- Security review: https://cursor.com/agents/bc-76445a63-a1d9-578e-ba24-60921543a2dc — prior Medium on Knowledge culture; corrected; re-request after push.
- QA review: https://cursor.com/agents/bc-0ea9c2c9-04f0-5386-ae4a-f4de6a9cb528 — earlier incomplete Playwright; now 9/10 (+1 skip) and M3.10.5 15/15; re-request after push.
