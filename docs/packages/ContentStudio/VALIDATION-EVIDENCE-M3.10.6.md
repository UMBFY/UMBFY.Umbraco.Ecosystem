# Validation evidence — M3.10.6 Final UX, Setup Intelligence and Runtime Validation

**Branch:** `feature/content-studio-m3-10-6-final-ux-validation-3f00`  
**Package:** 0.3.26 · **Schema:** 13  
**Baseline:** `54d134a265a0f7ed637dc85856b742dda5c953f1` (PR #421 merge)

## Commands run

| Check | Result |
| --- | --- |
| Client `npm run build` | Pass |
| Client `npm run lint` | Pass (`--max-warnings=0`) |
| Client Vitest | Pass — **227** |
| `dotnet test` ContentStudio (Umbraco 18) | Pass — **729** (after ExplicitNone + reconcile language coverage) |
| `dotnet test` ContentStudio `-p:UmbracoChannel=17` | Pass — **729** |
| OpenAI adapter tests | Pass — **18** |
| Architecture tests (`FullyQualifiedName~ContentStudio`) | Pass — **8** |
| Pack + Validate-Package 0.3.26 | **VALID** — `UMBFY.Umbraco.ContentStudio.0.3.26.nupkg` (Hub/Shared ranges rewritten) |
| Playwright `content-studio-m3106-final-ux.spec.ts` | Pass — **4/4** on pilot host (`https://127.0.0.1:44372`, fake AI) |

## Requirements → tests

| AC | Coverage |
| --- | --- |
| AC-01 UX consistency / human labels | Vitest (lang, semantic-role-labels, settings tabs) + Playwright screenshots (theme overview frames weak until 0.3.26 host rebuild) |
| AC-02 Content Mapping terminology | `en.ts` / manifests / settings + Vitest |
| AC-03 Suggestion strength categories + alternatives | `ContentMappingSuggestionTests`, mappings API Vitest |
| AC-04 Bulk approve; no overwrite | `ContentMappingBulkPromoteTests` (Explicit + ExplicitNone skip) + mappings settings UI |
| AC-05 Composition not write-eligible | `ContentMappingSuggestionTests.CompositionInherited_IsNotWriteEligible` |
| AC-06 DP Setup Assistant | DP readiness element + lang strings; no auto-attest control |
| AC-07 Onboarding actionable links | Onboarding element + readiness Vitest |
| AC-08 AI Workspace clarity | AI workspace helpers + knowledge display-name rendering |
| AC-09 Language authorization | `LanguageAuthorizationCarryForwardTests` + `ProposalApplyRevertTests` (apply, idempotent replay, proposal get, revert, reconcile) |
| AC-10 U17/U18 + upgrade path | Dual-channel unit tests; schema remains 13 (no migration) |
| AC-11 Real OpenAI pilot | Docs only — not marked passed without owner-authorized run |
| AC-12 CI baseline investigation | See `CI-BASELINE-M3.10.6.md` |
| AC-13 Exclusions | Code review / architecture tests |

## Package upgrade

Schema version remains **13**. Upgrade from 0.3.25 → 0.3.26 is additive (API/UI/authorization). No package migration step. Composition-inherited write fence changes effective generation eligibility without rewriting stored mapping rows.

## Remaining release risks

1. Playwright host may still serve a pre-0.3.26 backend while App_Plugins are updated; strength-label / overview theme screenshots can lag until the host package is rebuilt.
2. Real OpenAI content-quality evaluation remains owner-authorized and is **not** claimed as passed.
3. Known CI baseline failures (Starter Kit CRLF asserts; Infrastructure SQLite backup file lock) remain outside Content Studio — tracked for separate PRs.
4. Discovery start/list language filtering beyond existing BI guards may still warrant a follow-up hardening pass for start-before-execute enqueue paths.
5. AI Workspace clarity is covered by helpers/Vitest more than signed-in Playwright journey asserts.

## Independent reviews

- Security review: **no verified medium+ findings** on language authorization, Content Mapping bulk promote / composition write fence, Data Protection Setup Assistant, or website isolation / credentials (fail-closed culture catalog; insert-only promote skips approved/None; DP UI never sets attestation).
- QA verdict: **PASS WITH RISKS** — AC-01 theme screenshots weak; AC-03 UI categories not Playwright-asserted; AC-08 thin E2E; AC-10/11 host upgrade and real OpenAI intentionally incomplete. AC-04 ExplicitNone and AC-09 reconcile language coverage added after the independent pass.
