# M3.7 QA matrix

> Consolidated from outstanding gaps in PRs **#393–#400** and the M3.7 integrated validation brief.
> Package under test: Content Studio **0.3.9** (recovery fix); AI.Abstractions **0.2.0**; AI.OpenAI **0.1.0**.
> Date: **2026-12-04**. Statuses: **PASS** / **FAIL** / **BLOCKED** / **NOT RUN**.

| ID | Area | Criterion | Method | Env | Status | Evidence link | Blocker |
| --- | --- | --- | --- | --- | --- | --- | --- |
| M37-01 | Install / pack | Pack ContentStudio 0.3.9 nupkg | `dotnet pack` SkipClientBuild | Cloud agent | **PASS** | `artifacts/packages/ContentStudio/UMBFY.Umbraco.ContentStudio.0.3.9.nupkg` | — |
| M37-02 | Install / pack | Pack AI.Abstractions 0.2.0 + AI.OpenAI 0.1.0 | `dotnet pack` | Cloud agent | **PASS** | `artifacts/packages/ContentStudio.AI.*` | — |
| M37-03 | Install / pack | Client bundle builds for App_Plugins | `npm run build --workspace @umbfy/umbraco-content-studio` | Cloud agent | **PASS** | client-build log | — |
| M37-04 | DB / SQLite | Package migrations + schema tests | ContentStudio.Tests (SQLite) | Cloud agent | **PASS** | 428 passed suite includes schema/migration tests | — |
| M37-05 | DB / SQL Server | Disposable SQL schema + unique indexes | `ContentStudioSqlServerSchemaTests` | Needs SQL | **See M3.7B** | [VALIDATION-EVIDENCE-M3.7B.md](VALIDATION-EVIDENCE-M3.7B.md); compose port 14333 | — |
| M37-06 | Unit 18 | Full ContentStudio.Tests Release | `dotnet test …ContentStudio.Tests` | Cloud agent | **PASS** | **428** passed, 0 failed | — |
| M37-07 | Unit 17 | Umbraco17.Tests channel 17 | `dotnet test …Umbraco17.Tests -p:UmbracoChannel=17` | Cloud agent | **PASS** | **3** passed | — |
| M37-08 | OpenAI fake | Fake-HTTP provider contract tests | `dotnet test …AI.OpenAI.Tests` | Cloud agent | **PASS** | **18** passed | — |
| M37-09 | Client | tsc check + Vitest + build | npm workspace scripts | Cloud agent | **PASS** | check OK; **61** vitest; vite build OK | — |
| M37-10 | Architecture | Ecosystem architecture tests | `dotnet test tests/UMBFY.Umbraco.Architecture.Tests` | Cloud agent | **PASS** | **68** passed | — |
| M37-11 | Fake E2E | Fake provider connection/lifecycle/generation path in-process | Existing unit + OpenAI fake suites | Cloud agent | **PASS** | AiConnection / OpenAI lifecycle / generation tests inside M37-06/08 | — |
| M37-12 | OpenAI owner smoke | BYOK generate → review → apply → revert | Owner checklist | Disposable host | **NOT RUN** | [OPENAI-OWNER-SMOKE-M3.7.md](OPENAI-OWNER-SMOKE-M3.7.md) | BYOK + host |
| M37-13 | Browser | Playwright dashboard/settings/AI Studio/review/E2E | `content-studio.spec.ts` + `content-studio-e2e.spec.ts` | Needs host | **See M3.7B** | [VALIDATION-EVIDENCE-M3.7B.md](VALIDATION-EVIDENCE-M3.7B.md) | Host creds |
| M37-14 | Live host 18 | Run-ValidationHost channel 18 | Script / `dotnet run` Web | Cloud agent | **See M3.7B** | Orchestrator + host probe | Host |
| M37-15 | Live host 17 | Run-ValidationHost channel 17 | Owner PowerShell | Owner | **NOT RUN** | [M3-7-LOCAL-VALIDATION.md](M3-7-LOCAL-VALIDATION.md) | Owner |
| M37-16 | Multi-node | Two nodes, shared DB + key ring, lease/idempotent apply | Harness script | Self-hosted | **See M3.7B** | `Run-ContentStudio-MultiNode.ps1` | Workers/SQL |
| M37-17 | Concurrency | Duplicate apply/revert idempotent; bookkeeping races | Unit fault-injection | Cloud agent | **PASS** | `ProposalApplyRevertTests` (+ 0.3.9 cases) | — |
| M37-18 | Security | No AllowAnonymous; Apply/Revert policies; no secret echo | ContentStudioSecurityTests + prior evidence | Cloud agent | **PASS** | Suite in M37-06; M3.6 security doc | — |
| M37-19 | Package compat | Core nupkg does not reference concrete OpenAI; Abstractions boundary | Architecture + pack | Cloud agent | **PASS** | Arch 68; ADR-0027 | — |
| M37-20 | Apply/revert recovery | BookkeepingIncomplete recoverable; no second revert after incomplete revert; reconcile when draft matches | Code + tests | Cloud agent | **PASS** (+ M3.7B reconcile) | [APPLY-REVERT-RECOVERY-M3.7.md](APPLY-REVERT-RECOVERY-M3.7.md) | — |
| M37-26 | M3.7B automation | Orchestrator + SQL helpers + evidence | `Run-ContentStudio-Validation.*` | Cloud agent | **See M3.7B** | [VALIDATION-EVIDENCE-M3.7B.md](VALIDATION-EVIDENCE-M3.7B.md) | — |
| M37-21 | Performance | Load / latency numbers on disposable host | Owner | — | **NOT RUN** | No fabricated numbers | Host |
| M37-22 | Content quality | Synthetic framework; real OpenAI samples | Docs + owner | — | **NOT RUN** (samples) | [CONTENT-QUALITY-M3.7.md](CONTENT-QUALITY-M3.7.md) | BYOK |
| M37-23 | Formal release | OD-02 + OD-11 Accepted + live gaps closed | Owner decisions | — | **NOT READY** | [RELEASE-READINESS-M3.7.md](RELEASE-READINESS-M3.7.md) | OD-02/OD-11 |
| M37-24 | verify.sh full | Full ecosystem verify vs develop | `scripts/verify.sh` | Cloud agent | **NOT RUN** | Plan spans all packages; targeted CS suites run instead | Scope/time |
| M37-25 | Prior PR gaps #393–#400 | SQL live, host smoke, OpenAI E2E still outstanding from prior evidence | Carry-forward | — | **NOT RUN** / **BLOCKED** | Prior VALIDATION-EVIDENCE-M3.* | Same blockers |

## Notes

- Gemini / Ollama / Block Grid generation / media generation / Marketing: **out of scope** (deferred / Proposed).
- Health scoring: provisional only; no numeric projected score improvements claimed.
