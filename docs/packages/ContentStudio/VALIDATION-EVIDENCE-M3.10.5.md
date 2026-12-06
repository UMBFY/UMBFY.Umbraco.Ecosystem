# Validation evidence — M3.10.5 Unified AI Workspace

**Branch:** `feature/content-studio-m3-10-5-unified-ai-workspace-3f00`  
**Package:** 0.3.25 · **Schema:** 13  
**Host:** Pilot Umbraco 18 (`UMBFY_CI_BASE_URL`, `CONTENT_STUDIO_PILOT_FAKE_AI=1`)

## Commands run

| Check | Result |
| --- | --- |
| Client Vitest | Pass — 224 |
| `dotnet test` ContentStudio (Umbraco 18) | Pass — 695 |
| `dotnet test` ContentStudio `-p:UmbracoChannel=17` | Pass — 695 |
| OpenAI adapter tests | Pass — 18 |
| Architecture tests | Pass — 71 |
| Playwright `content-studio-m3105-unified-ai-workspace.spec.ts` | Host matrix executed on pilot; see run log for passed/failed/skipped |

## Package dependency reconciliation

| Dependency | Expected (`scripts/common.ps1`) | Actual nuspec after pack rewrite | Verdict |
| --- | --- | --- | --- |
| `UMBFY.Umbraco.Hub` | `[1.0.0,2.0.0)` | `[1.0.0,2.0.0)` | Match |
| `UMBFY.Umbraco.Shared` | `[1.1.0,2.0.0)` | `[1.1.0,2.0.0)` | Match |
| Umbraco CMS packages | `[17.0.0,19.0.0)` | `[17.0.0, 19.0.0)` | Match |

Version remains **0.3.25**; schema remains **13**. No mapping-fingerprint persistence migration — effective fingerprint is packed into existing `MappingRevision` Int32 and `BindingFingerprint.ForMappingFence`.

## Requirements → tests

| AC / correction | Coverage |
| --- | --- |
| Effective mapping fingerprint (not Max revision) | `EffectiveMappingFingerprintTests` + plan/submit/apply/decision harnesses |
| Culture filter before pagination | Proposal/Discovery/Job culture filter tests + Playwright isolation |
| Activity error states + DestinationRequestGate | Activity helpers Vitest + workspace catch/finally + Playwright unauthorized/failed UI |
| Generation mutation identity (roles, model, brief, exclusions, fingerprint) | AI Workspace `mutationStillValid` + busy-owner lifecycle |
| Business Discovery mutation scope | Proposals workspace immutable identity + gate + reconcile |
| Multi-site consent isolation | `AiTransmissionConsentTests` + Playwright secondary-site consent revoke fixture |
| Focused Playwright matrix | `content-studio-m3105-unified-ai-workspace.spec.ts` |

## Independent security / QA

Assign independent security-review and QA agents after this correction push. Do not mark the PR ready while mandatory host acceptance criteria remain unverified.

## Remaining risks / limitations

- Effective `MappingRevision` values for newly created jobs/proposals are content-hash Int32 values; older Max(revision) rows fail closed on drift (safe).
- Missing-mapping negative Playwright requires at least one inventory item without write-eligible mappings on the pilot fixture.
- PR remains **unmerged** until owner accepts residual host verification.
