# Validation evidence — M3.10.5 Unified AI Workspace

**Branch:** `feature/content-studio-m3-10-5-unified-ai-workspace-3f00`  
**Package:** 0.3.25 · **Schema:** 13  
**Host:** Pilot Umbraco 18 (`UMBFY_CI_BASE_URL`, fake AI by default)

## Commands run

| Check | Result |
| --- | --- |
| Client `npm run build` | Pass |
| Client Vitest | Pass — 213 tests |
| `dotnet test` ContentStudio (Umbraco 18) | Pass — 677 |
| `dotnet test` ContentStudio `-p:UmbracoChannel=17` | Pass — 677 |
| `dotnet test` ContentStudio.Umbraco17.Tests | Pass — 3 |
| OpenAI adapter tests | Pass — 18 |
| Architecture tests | Pass — 71 |
| `dotnet pack` ContentStudio 0.3.25 | Pass (nupkg produced) |
| `Validate-Package.ps1 -Name ContentStudio -Version 0.3.25` | Pass via `Pack-Extension.ps1` (rewrites Hub/Shared ranges) + `Validate-Package.ps1`.
| Playwright `content-studio-m3105-unified-ai-workspace.spec.ts` | Pass — 1 test (12.7s) |

## Requirements → tests

| AC | Coverage |
| --- | --- |
| AC-01 Guided AI Workspace | Playwright destinations + guided steps; Vitest helpers |
| AC-02 Supported ops only / roadmap unavailable | UI + `operationIsActionable` / roadmap helpers tests |
| AC-03 Proposals not auto-publish | Generation → proposal path; apply messaging when reached |
| AC-04 Unified proposals, separate contracts | Proposals workspace content vs discovery tabs |
| AC-05 Content names / scoped filters | Inventory name resolve + Studio culture filter helpers |
| AC-06 Proposal actions | Existing review modal reused |
| AC-07 Activity recorded usage only | `formatRecordedUsage` Vitest + Activity workspace |
| AC-08 Scope gate / clear | Website switch screenshot `07-website-switch-cleared` |
| AC-09 Consent destination fail-closed | Vitest in `ai-connection-wizard.test.ts` |
| AC-10 Exclusions | Code review / architecture |

## Screenshots (no secrets)

Under `docs/packages/ContentStudio/media/m3105/`:

- `01-ai-workspace-light.png` … `13-activity-final.png`
- Note: `10-proposal-applied-draft.png` may be absent when the culture-switch mid-job aborted the open-proposal path; jobs/proposals API status still asserted.

## Independent review

- Security review and QA review assigned to separate agents (not the implementation agent). Findings recorded in the PR when those passes complete.
- Do not treat this document as a claim of independent QA by the implementer alone.

## Remaining risks / limitations

- Full apply/revert/conflict matrix and restricted-editor personas need continued pilot coverage beyond the single consolidated Playwright scenario.
- NuGet `Validate-Package` Hub/Shared range expectation vs exact versions from pack.
- Schema remains 13; no migration in this milestone.
