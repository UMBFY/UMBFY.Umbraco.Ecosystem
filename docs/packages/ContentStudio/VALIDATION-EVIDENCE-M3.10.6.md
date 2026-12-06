# Validation evidence — M3.10.6 Final UX, Setup Intelligence and Runtime Validation

**Branch:** `feature/content-studio-m3-10-6-final-ux-validation-3f00`  
**Package:** 0.3.26 · **Schema:** 13  
**Baseline:** `54d134a265a0f7ed637dc85856b742dda5c953f1` (PR #421 merge)  
**PR:** #422  
**HEAD validated:** `d290be2f6f85abed991b14d3d2a856437ee4cdcf` (+ acceptance Playwright hardening commits on this branch)

## Final acceptance matrix (this pass)

| Check | Result |
| --- | --- |
| Client Vitest | Pass — **227** (`Test Files 31 passed`) |
| `dotnet test` ContentStudio (Umbraco 18) | Pass — **747** |
| `dotnet test` ContentStudio `-p:UmbracoChannel=17` | Pass — **747** on exact HEAD (not the prior 746 revision) |
| OpenAI adapter tests | Pass — **18** |
| Architecture tests | Pass — **71** |
| DP / credential / secret-leakage filters | Pass — **35** |
| Pack + Validate-Package 0.3.26 | **VALID** — `artifacts/packages/ContentStudio/UMBFY.Umbraco.ContentStudio.0.3.26.nupkg` |
| Running host dual version assert | Pass — frontend `umbraco-package.json` **0.3.26** + status API backend **0.3.26**; assembly informational `0.3.26+d290be2f…` |
| Playwright `content-studio-m3106-final-ux.spec.ts` | **Pass — 11 passed, 0 skipped** (`/tmp/cs-playwright-m3106-acceptance.log`, `PW3106_EXIT:0`) |
| DP credential usability after restart | Pass — key-ring Healthy fingerprint `1ed738af224dfa91`, `credentialOperationsAllowed=true`, connection `/test` healthy before and after restart (`/tmp/cs-dp-restart-usability.json`) |
| Real OpenAI inference | **Not run** — owner-authorized staging gate only; not claimed |

### Source-host vs NuGet installation (distinguished)

| Path | Channel | Evidence |
| --- | --- | --- |
| **Source-host** clean install | Umbraco 18 (net10) | Fresh SQLite `/tmp/umbfy-cs-clean-0326b.sqlite.db`, keys `/tmp/umbfy-cs-clean-0326b-keys`, HTTPS `44382` — boot + `umbraco-package.json` **0.3.26** |
| **Source-host** upgrade / reused DB | Umbraco 18 | Pilot `/tmp/umbfy-cs-pilot-18.sqlite.db` reused across rebuilds (0.3.25→0.3.26 additive; schema **13**); status+frontend **0.3.26** |
| **NuGet** pack + Validate-Package | n/a (package graph) | `Validate-Package.ps1 -Name ContentStudio` → **VALID** |
| **NuGet** restore install | net10.0 (shared by U17/U18 package TFM) | Local feed `/tmp/cs-nuget-feed` restored `UMBFY.Umbraco.ContentStudio` **0.3.26** (+ AI.Abstractions 0.3.26, Hub 1.0.0, Shared 1.1.0) into disposable probe project (`/tmp/cs-nuget-install-u18`); DLL + App_Plugins static web assets present in nupkg/cache |

Source-host validation exercises the running Umbraco Web ProjectReference host. NuGet validation proves the shipped nupkg restores and materializes assemblies/static assets; it is **not** the same as booting a customer site from NuGet alone.

## Playwright M3.10.6 detail (11/11)

| Test | Result |
| --- | --- |
| Loaded package 0.3.26 (frontend + backend status) | Pass |
| Website selection + onboarding (+ two-site fixtures) | Pass |
| DP Setup Assistant (no auto-attest; no secrets) | Pass |
| Content Mapping review / bulk / AlreadyDecided (+ eligible/approved/None/ambiguous fixtures) | Pass |
| AI connections + consent endpoints | Pass |
| Fake AI generate → apply → revert with exact draft/published/unrelated property asserts | Pass |
| Website + culture switch clears selection (hard-fail two sites + multiple cultures) | Pass |
| Draft apply leaves published property values unchanged | Pass |
| Restricted-section editor (CS_M396 fixtures; no skip) | Pass |
| Restricted-language editor (en-GB denied; Studio revoke; document access retained) | Pass |
| Light/dark Studio destinations | Pass |

## Data Protection runtime

| Scenario | Result |
| --- | --- |
| NotAttested / CanaryUnreadable fail-closed | Prior disposable hosts + unit Facts |
| Healthy allows credentials | Pilot attested keys `/tmp/umbfy-cs-pilot-keys` |
| Restart preserves **usability** (not fingerprint alone) | `/tmp/cs-dp-restart-usability.json` — fingerprint match **and** `credentialOperationsAllowed=true` **and** connection test `healthy=true` after restart |
| Setup Assistant never enables attestation | Playwright DP test — `input[type=checkbox]` count **0** |

## Remaining release risks / unverified

1. Real OpenAI content-quality evaluation remains owner-authorized and is **not** claimed as passed.
2. Known CI baseline failures (Starter Kit CRLF asserts; Infrastructure SQLite backup file lock) remain outside Content Studio — see `CI-BASELINE-M3.10.6.md`.
3. Full customer-site NuGet install boot on a fresh Umbraco 17/18 template is not claimed beyond package restore + Validate-Package + source-host boots above.

## Independent reviews

- Security re-review (prior): Clear on M3.10.6 priority surfaces after Knowledge fix.
- QA: re-run requested after this acceptance pass (Playwright 11/11; U17 747 on HEAD).
