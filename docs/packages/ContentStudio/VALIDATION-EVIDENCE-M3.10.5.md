# Validation evidence — M3.10.5 Unified AI Workspace

**Branch:** `feature/content-studio-m3-10-5-unified-ai-workspace-3f00`  
**Package:** 0.3.25 · **Schema:** 13  
**Host:** Pilot Umbraco 18 (`UMBFY_CI_BASE_URL`, `CONTENT_STUDIO_PILOT_FAKE_AI=1`, `CONTENT_STUDIO_PILOT_REUSE_DB=1`)

## Commands run

| Check | Result |
| --- | --- |
| Client Vitest | Pass — 224 |
| `dotnet test` ContentStudio (Umbraco 18) | Pass — **713** |
| `dotnet test` ContentStudio `-p:UmbracoChannel=17` | Pass — **713** |
| OpenAI adapter tests | Pass — 18 |
| Architecture tests | Pass — 71 |
| Pack + Validate-Package 0.3.25 | VALID (Hub/Shared ranges match) |
| Playwright `content-studio-m3105-unified-ai-workspace.spec.ts` | See matrix counts below |

## Playwright pilot matrix (fake AI)

Signed-in Chromium project `chromium-content-studio` against `https://127.0.0.1:44372`.

| Metric | Count |
| --- | --- |
| Total | 15 |
| Passed | **15** |
| Failed | **0** |
| Skipped | **0** |

Final log: `/tmp/m3105-playwright-matrix-final.log` (**15 passed / 0 failed / 0 skipped**, 1.9m on pilot host with fake AI). Screenshots under `docs/packages/ContentStudio/media/m3105/` and `/opt/cursor/artifacts/content-studio-m3105/screenshots/`.

Deterministic fixtures (no silent skips):

- Missing consent: revoke primary active consent; assert secondary `consentRecorded=false`; restore grants in `finally`.
- Missing mappings: delete write-eligible mappings, assert blocked, restore via `/mappings/promote`.
- Restricted editor: revoke `Umbfy.ContentStudio.Section` from `m396RestrictedEditors`, assert `umbfy-content-studio-section` count is 0 (no soft pass when Studio mounts).
- Business Discovery: fresh Fake AI discovery → decide (edit description marker) → apply against captured website/profile/culture → assert marker on culture overlay; website switch clears open review.
- Apply/revert: accept-all → confirm apply → assert proposal `Applied`; revert UI; conflict via single-field document PUT + revert API `PartialSuccess`.
- Management API assertions use `page.request` + cached bearer (never reload while a proposal modal is open).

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
| Effective mapping fingerprint (not Max revision) | `EffectiveMappingFingerprintTests` (lower-revision drift without Max change) + plan/submit/apply/decision harnesses |
| Mapping drift at submit/execute/apply | `GenerationPlanBuilder`, `GenerationWorkspaceService`, `SchemaDrivenGenerationJobExecutor`, `ProposalService`/`ProposalApplyService` |
| Culture filter before pagination | Proposal/Discovery/Job culture filter tests + Playwright isolation |
| Activity error states + DestinationRequestGate | Activity helpers Vitest + workspace catch/finally + Playwright unauthorized/failed UI |
| Generation mutation identity (roles, model, brief, exclusions, fingerprint, culture, scope) | AI Workspace `mutationStillValid` + busy-owner lifecycle |
| Business Discovery mutation scope | Proposals workspace immutable identity + gate + reconcile; Playwright decide/apply + website-switch clear |
| AI Workspace busy ownership | `#busyOwner` tokens on generate/cancel; superseded requests cannot clear newer busy |
| Multi-site consent isolation | `AiTransmissionConsentTests` + Playwright revoke/restore + secondary `consentRecorded=false` |
| Restricted editor (negative) | Playwright revoke Studio section → section count 0 (positive grant must not satisfy) |
| Apply draft / published unchanged / revert / conflict | Playwright persisted proposal state + published variant check + revert API PartialSuccess |
| Focused Playwright matrix | `content-studio-m3105-unified-ai-workspace.spec.ts` — 15/0/0 |
| Job idempotency authorization | `IdempotencyAuthorizationTests` (principal, revoke, cross-site/culture/op, provider/model/roles/brief/segment, concurrent) |
| Apply/revert idempotency authorization | `ProposalApplyRevertTests` (foreign key, revoke, authorized foreign scope conflict, **unauthorized foreign scope → NotFound**, identity mismatch, revert) |
| Reconcile auth consistency | Browse + BI `ValidateProposalReadAsync` + Update before reconcile mutation |
| Legacy Max(revision) mapping stamps | Fail closed vs live fingerprint; regenerate message (no silent reinterpret) |

## Independent security / QA

| Review | Verdict |
| --- | --- |
| Independent QA (acceptance corrections) | **PASS** — keep unmerged pending owner |
| Independent security (idempotency authorization corrections) | **PASS** — both High findings resolved (job Submit + apply/revert replay auth); no residual Medium/High on those paths |

Do not mark the PR ready / merge while owner review is pending.

## Remaining risks / limitations

- Effective `MappingRevision` values for newly created jobs/proposals are content-hash Int32 values; older Max(revision) rows are **not** reinterpreted as fingerprints — they fail closed on drift with refresh/regenerate (documented in `M3.10.5-UNIFIED-AI-WORKSPACE.md` and `EffectiveMappingFingerprint` remarks).
- Job create / proposal apply / revert idempotent replay now re-authorizes principal + scope identity + current permissions (`IdempotencyAuthorizationTests` + apply/revert security Facts).
- Revert with EligibleCount=0 (all applied fields manually changed) is forbidden by design; conflict fixture mutates a single field so PartialSuccess remains reachable.
- PR remains **unmerged** until owner accepts residual host verification + final security review.
- CI `c53d80b1` (run 47628453488): ContentStudio.Tests **713/0** in `ci`; job red from Infrastructure `ProductionOpsTests.Sqlite_backup` file-lock + the same 5 Starter Kit stylesheet/sitemap/licensing CRLF asserts (also fail `starter-kit-cms-validation`). No Content Studio regression.
