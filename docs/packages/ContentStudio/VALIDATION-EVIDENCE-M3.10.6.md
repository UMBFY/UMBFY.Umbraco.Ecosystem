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
| `dotnet test` ContentStudio (Umbraco 18) | Pass — **740** |
| `dotnet test` ContentStudio `-p:UmbracoChannel=17` | Pass — **740** |
| OpenAI adapter tests | Pass — **18** |
| Architecture tests (full suite, not ContentStudio-filtered) | Pass — **71** |
| DP / credential / secret-leakage filters | Pass — **35** (`AiKeyRingHealthTests`, `AiCredentialProtectionTests`, `SecretLeakageTests`) |
| Pack + Validate-Package 0.3.26 | **VALID** — `artifacts/packages/ContentStudio/UMBFY.Umbraco.ContentStudio.0.3.26.nupkg` |
| Host package assert before Playwright | Pass — `umbraco-package.json` **0.3.26** on pilot `https://127.0.0.1:44372` |
| Clean install host (fresh SQLite `/tmp/umbfy-cs-clean-0326.sqlite.db`, ports 44382/39839) | Pass — boot + package **0.3.26** (keys under `/tmp/umbfy-cs-clean-0326-keys`; pilot keys untouched) |
| Upgrade path | Pass — reused pilot SQLite `/tmp/umbfy-cs-pilot-18.sqlite.db` (0.3.25→0.3.26 additive; schema **13**) |
| Playwright `content-studio-m3106-final-ux.spec.ts` | **In progress / see latest log** — expanded journey with package-version gate (`/tmp/cs-playwright-m3106d.log`) |
| Playwright `content-studio-m3105-unified-ai-workspace.spec.ts` | **Pending rerun after m3106** (`/tmp/cs-playwright-m3105d.log`) |
| Real OpenAI inference | **Not run** — owner-authorized only; not claimed |

## PR #422 correction coverage

| Correction | Evidence |
| --- | --- |
| Workspace culture auth (`GetReadiness` / `PreviewPlan` / `ContextPreflight`) | `GenerationWorkspaceService` + `GenerationWorkspaceCultureAuthorizationTests` (U17/U18) |
| Omitted culture → all-cultures sentinel | Workspace + `ContextIntelligenceAssembler` + Business Discovery preflight |
| Mapping installation-wide AlreadyDecided | `SemanticMappingService.GetSuggestionsAsync` always loads decisions; `ContentMappingScopeDecisionTests` |
| Bulk no-overwrite / ExpectedContentTypeKey / ambiguous | `PromoteSuggestionsBulkAsync` + bulk/scope tests + client `isBulkPromotableSuggestion` |
| Composition remains reviewable | Scope test + existing `ContentMappingSuggestionTests` |
| Installation-wide scope messaging | `mappingsScopeInstallationWide` / tagline in `en.ts` + settings UI |
| DP Setup Assistant never auto-attests | Playwright DP test + unit key-ring suite; pilot sets attestation via env only |
| Restricted-language editor | Unit carry-forward + workspace culture tests; Playwright restricted-section covered when editor creds present |

## Package upgrade

Schema version remains **13**. Upgrade from 0.3.25 → 0.3.26 is additive (API/UI/authorization). No package migration step. Clean install and reused-DB upgrade both loaded **0.3.26**.

## Remaining release risks / unverified

1. Signed-in Playwright full journey + M3.10.5 matrix rerun must be recorded from the latest logs before marking ready (environmental: host + credentialed session; editor creds unset → restricted-editor test skips).
2. Real OpenAI content-quality evaluation remains owner-authorized and is **not** claimed as passed.
3. Known CI baseline failures (Starter Kit CRLF asserts; Infrastructure SQLite backup file lock) remain outside Content Studio — see `CI-BASELINE-M3.10.6.md`.
4. DP `NotAttested` / `CanaryUnreadable` fail-closed paths are covered by disposable unit tests; live pilot host is attested Healthy — do not delete production/pilot keys to force CanaryUnreadable on the shared host.

## Independent reviews

- Security review: re-requested after PR #422 corrections (language auth + mapping scope + DP).
- QA review: re-requested after PR #422 corrections; verdict pending latest Playwright completion.
