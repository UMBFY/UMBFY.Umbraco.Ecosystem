# Validation evidence — M3.10.5 Unified AI Workspace

**Branch:** `feature/content-studio-m3-10-5-unified-ai-workspace-3f00`  
**Package:** 0.3.25 · **Schema:** 13  
**Host:** Pilot Umbraco 18 (`UMBFY_CI_BASE_URL`, fake AI by default)

## Commands run

| Check | Result |
| --- | --- |
| Client `npm run build` / `tsc` | Pass (pack path) |
| Client Vitest | Pass — 224 |
| `dotnet test` ContentStudio (Umbraco 18 / Release pack path) | Pass — 688 |
| `dotnet test` ContentStudio `-p:UmbracoChannel=17` | Pass — 688 |
| OpenAI adapter tests | Pass — 18 |
| Architecture tests | Pass — 71 |
| `dotnet pack` ContentStudio 0.3.25 | Pass (nupkg produced) |
| `Pack-Extension.ps1` + `Validate-Package.ps1` (0.3.25) | Pass (VALID) |
| Playwright `content-studio-m3105-unified-ai-workspace.spec.ts` | Focused matrix added (mandatory asserts); host run pending CI/pilot |

## Package dependency reconciliation

| Dependency | Expected (`scripts/common.ps1`) | Actual nuspec after pack rewrite | Verdict |
| --- | --- | --- | --- |
| `UMBFY.Umbraco.Hub` | `[1.0.0,2.0.0)` | `[1.0.0,2.0.0)` | Match |
| `UMBFY.Umbraco.Shared` | `[1.1.0,2.0.0)` | `[1.1.0,2.0.0)` | Match |
| Umbraco CMS packages | `[17.0.0,19.0.0)` | `[17.0.0, 19.0.0)` | Match |

`Pack-Extension.ps1` rewrites ProjectReference exact versions to the intended ranges via `rewrite-nupkg-shared-range.py`. `Validate-Package.ps1` confirms the rewritten ranges. Version remains **0.3.25**; schema remains **13**.

## Requirements → tests

| AC / correction | Coverage |
| --- | --- |
| Culture filter before pagination (content proposals) | `ProposalListCultureFilterTests` + proposals API `cultureScoped` |
| Culture filter before pagination (discovery) | `BusinessDiscoveryProposalListCultureFilterTests` + discovery API/store/controller `cultureScoped` |
| Culture filter before pagination (generation jobs / Activity) | `GenerationJobListCultureFilterTests` + jobs API `cultureScoped` + Activity workspace |
| Activity error states (empty/loading/unauthorized/failed/partial) | Activity section helpers Vitest + workspace gate-safe catch/finally; Playwright unauthorized probe |
| DestinationRequestGate on async mutations | Activity cancel/load; AI Workspace preflight/submit |
| Mutation identity before confirmation | AI Workspace captures immutable identity + gate/poll abort; submit validates live content version; executor fails closed on content/schema/mapping drift for all jobs; confirmationBound includes fences/model/objective |
| Multi-site consent isolation | `AiTransmissionConsentTests` revoke/conflict SiteA≠SiteB; wizard `canReplaceConsentForRequestedScope` |
| Consent destination fail-closed | Retained Vitest in `ai-connection-wizard.test.ts` |
| Focused Playwright matrix | `content-studio-m3105-unified-ai-workspace.spec.ts` (themes, blockers, website/culture switch, generation→proposal, apply/revert/conflict, isolation, activity, discovery scope, restricted editor) |

## Independent security / QA

Assign independent security-review and QA agents after this correction push. Do not mark the PR ready while mandatory acceptance criteria remain unverified on the pilot host.

## Remaining risks / limitations

- Playwright focused matrix requires the signed-in pilot host (multi-website + multi-culture + fake AI). CI/pilot evidence screenshots still need a host run.
- Schema remains 13; no migration in this milestone.
- PR remains **draft** until owner accepts residual host verification.
