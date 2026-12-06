# Validation evidence — M3.10.5 Unified AI Workspace

**Branch:** `feature/content-studio-m3-10-5-unified-ai-workspace-3f00`  
**Package:** 0.3.25 · **Schema:** 13  
**Host:** Pilot Umbraco 18 (`UMBFY_CI_BASE_URL`, fake AI by default)

## Commands run

| Check | Result |
| --- | --- |
| Client `npm run build` / `tsc` | Pass |
| Client Vitest | Pass — 215 tests |
| `dotnet test` ContentStudio (Umbraco 18) | Pass — 680 |
| `dotnet test` ContentStudio `-p:UmbracoChannel=17` | Pass — 680 |
| `dotnet test` ContentStudio.Umbraco17.Tests | Pass — 3 |
| OpenAI adapter tests | Pass — 18 |
| Architecture tests | Pass — 71 |
| `dotnet pack` ContentStudio 0.3.25 | Pass (nupkg produced) |
| `Pack-Extension.ps1` + `Validate-Package.ps1` (0.3.25) | Pass (VALID) |
| Playwright `content-studio-m3105-unified-ai-workspace.spec.ts` | Pass — 1 test (12.7s) |

## Requirements → tests

| AC | Coverage |
| --- | --- |
| AC-01 Guided AI Workspace | Playwright destinations + guided steps; Vitest helpers |
| AC-02 Supported ops only / roadmap unavailable | UI + `operationIsActionable` / roadmap helpers tests |
| AC-03 Proposals not auto-publish | Generation → proposal path; apply messaging when reached |
| AC-04 Unified proposals, separate contracts | Proposals workspace content vs discovery tabs |
| AC-05 Content names / scoped filters | Inventory name resolve; **server-side** proposal `cultureScoped` before pagination; discovery `siteRootKey` before pagination; Vitest + `ProposalListCultureFilterTests` |
| AC-06 Proposal actions | Existing review modal reused |
| AC-07 Activity recorded usage only | `formatRecordedUsage` Vitest + Activity workspace |
| AC-08 Scope gate / clear | Website switch screenshot `07-website-switch-cleared` |
| AC-09 Consent destination fail-closed | Vitest in `ai-connection-wizard.test.ts` |
| AC-10 Exclusions | Code review / architecture |

## Screenshots (no secrets)

Under `docs/packages/ContentStudio/media/m3105/`:

- `01-ai-workspace-light.png` … `13-activity-final.png`
- Note: `10-proposal-applied-draft.png` may be absent when the culture-switch mid-job aborted the open-proposal path; jobs/proposals API status still asserted.

## Independent security review

Assigned to a separate agent (not the implementer). Findings addressed before this evidence update:

| Severity | Finding | Resolution |
| --- | --- | --- |
| Medium | Invariant Studio culture sent `culture=""` which `withQuery` dropped → backend treated culture as unscoped | Added `cultureScoped` (mirrors knowledge inventory). Empty culture + `cultureScoped=true` ⇒ invariant-only before pagination. Vitest + backend store tests. |
| Medium | Discovery proposal list was profile-wide; Activity rendered cross-site rows | Optional `siteRootKey` on discovery list API/store; Activity + Proposals pass site scope; service also skips non-browsable sites. |

Consent fail-closed, DestinationRequestGate, and backend proposal auth were assessed as correct.

## Independent QA review

Assigned to a separate agent (not the implementer). Verdict was **NEEDS FIX** on AC-05 culture-before-pagination (now fixed as above). Remaining known gaps (not claimed as pass):

- Broader Playwright matrix (restricted editor, revert conflict, discovery apply) beyond the consolidated m3105 scenario.
- Discovery culture still client-filtered after site-scoped pagination (site isolation is server-side; culture API gap remains documented).
- Soft asserts in Playwright culture/website mid-flight paths.

Do not treat implementer self-review as a substitute for the independent QA pass above.

## Remaining risks / limitations

- Full apply/revert/conflict matrix and restricted-editor personas need continued pilot coverage beyond the single consolidated Playwright scenario.
- Discovery proposal culture filter is still client-side after site-scoped fetch (site isolation is authoritative server-side).
- NuGet `Validate-Package` Hub/Shared range expectation vs exact versions from pack.
- Schema remains 13; no migration in this milestone.
- PR remains **draft** until owner accepts residual QA coverage gaps.
