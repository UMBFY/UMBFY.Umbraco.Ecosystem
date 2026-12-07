# ContentStudio agent-ready issue backlog

**This is a proposed backlog, not an assertion that GitHub issues exist.** Create a separate development issue from each row once its design decisions and dependencies have been reviewed. Agents only pick tasks explicitly marked `Ready` by the owner/team. `M0` is the first release of implementation tasks; the documents themselves are the planning artifact.

## Current status

- **M0–M2 shipped** on the integration branch `feature/ai-content-automation` as package `0.3.0` (not yet published to NuGet): Hub-registered package, schema discovery, permission-scoped inventory, and read-only content health with **provisional** scoring (`content-health-v1-provisional`). Still open owner gates: ADR-0018 acceptance (CS-001) and scoring-policy approval and pilot sign-off (CS-022).
- **M3 is in readiness (documentation only).** The design is in [M3-ARCHITECTURE.md](M3-ARCHITECTURE.md) and its companion documents, the decisions are in [OWNER-DECISIONS.md](OWNER-DECISIONS.md), and the implementation-ready issue descriptions are in [M3-BACKLOG.md](M3-BACKLOG.md). **ADR-0018 is still Proposed, and no M3 row below is `Ready`.** Architecture-dependent M3 rows are `Needs decision`.
- Row status vocabulary is defined under "Issue contract" below. The M3 rows (CS-030 to CS-032 and M3.1 to M3.7) and MA-001 are all `Proposed` or `Needs decision`; none has a GitHub issue.

| ID | Stage | Deliverable | Depends on | Acceptance proof |
| --- | --- | --- | --- | --- |
| CS-001 | M0 | Decide product boundary, ADR-0018 status, roles, capability licensing, privacy and naming | None | Owner-approved decisions recorded; no unresolved interface/storage blockers |
| CS-002 | M0 | Scaffold independent ContentStudio package with Hub registration and client shell | CS-001 | Loads in 17 and 18 hosts, architecture rules pass, no sibling references |
| CS-003 | M0 | Establish package QA fixtures and auth policies | CS-002 | Deny-by-default APIs with tests, synthetic custom/Starter Kit fixtures |
| CS-010 | M1 | Content/document/schema capability reader | CS-003 | Alias/constraints captured, unsupported editors marked, both channels |
| CS-011 | M1 | Block Grid allowed-type and area introspector, read-only | CS-010 | Nested and restricted data type fixtures, unknown types skipped |
| CS-012 | M1 | Permission-scoped, paged site inventory and versioned snapshots | CS-010 | Restricted subtrees invisible, culture/site scope, cache invalidation |
| CS-020 | M2 | Versioned deterministic quality/SEO rule engine | CS-012 | Fixed fixtures yield reproducible scores and excluded denominators |
| CS-021 | M2 | All-pages dashboard and individual-page workspace | CS-020 | Drilldown evidence, filters, empty/error states, keyboard support |
| CS-022 | M2 | Starter Kit and custom-site pilot, tune rubric | CS-021 | Owner signs off explainability/coverage and calibration issues |
| CS-030 | M3 | Proposal entities, state machine, audit, retention and migrations | CS-022 | Idempotent DB tests, stale/revert safety, no writes on proposal create |
| CS-031 | M3 | BYOK configuration and provider-independent structured adapter | CS-030 | DP key-ring health, secrets never returned/logged, schema validation |
| CS-032 | M3 | Text/SEO proposal diff with individual acceptance and save draft | CS-031 | Auth+version double-check; denied/rejected/invalid never writes |
| M3.1 | M3 | **Needs decision.** Persistent semantic mapping configuration (site / type / culture / role, drift detection, export/import); refines the M2 in-memory mapping limitation | CS-022; OD-01, OD-06, OD-08, OD-09 | Explicit mappings persist and win; drifted mappings refused for writes; identical behaviour on SQLite and SQL Server |
| M3.2.1 | M3 | **Needs decision.** AI.Abstractions + dynamic provider registry (ADR-0020 / OD-14) | OD-01, OD-14 | Family boundaries; defective provider isolation; no Shared AI types |
| M3.2.2 | M3 | **Needs decision.** Secure connections/credentials in **core** (BYOK, consent, SSRF) | OD-04, OD-05, OD-08, M3.2.1 | Secrets never returned; providers own no credential DB |
| M3.2.3–M3.2.5 | M3 | **Needs decision.** OpenAI / Gemini / Ollama packages (separate PRs) | OD-03, M3.2.1 | Independent nupkgs; fake-server tests; no CI production keys |
| M3.2.6 | M3 | **Needs decision.** Dynamic Settings UI + task routing | M3.2.1–M3.2.2 | Discovered providers only; no silent failover |
| M3.2.7 | M3 | **Needs decision.** Packaging + installation QA matrix | M3.2.3–M3.2.6 | Ten-row matrix on 17/18; core nupkg has no providers |
| M3.3 | M3 | **Needs decision.** Durable generation jobs (refines CS-030): lease-based worker, idempotency, cancel, recovery, caps, retention | OD-01, OD-06, OD-07, OD-13 | Concurrency/crash tests; migrations idempotent on both providers; no provider call in a request |
| M3.4 | M3 | **Needs decision.** Structured generation and whole-output validation (part of CS-032) | M3.1, M3.2, M3.3; OD-09, OD-10 | Invalid output rejected whole; no proposal from invalid output; injection fixtures inert |
| M3.5 | M3 | **Needs decision.** Proposal review UI (part of CS-032) | M3.4; OD-08, OD-10, OD-11 | All states, keyboard access, no fake controls, no publish control |
| M3.6 | M3 | **Needs decision.** Authorised draft application and per-field revert (part of CS-032 and CS-030) | M3.4, M3.5; OD-07, OD-10 | Draft only; stale/denied/failed never writes; revert conflict-aware; audit complete |
| M3.7 | M3 | **Not Ready.** AI Studio integrated validation: release evidence on 17/18, SQLite/SQL Server, single and two-node | M3.1 to M3.6 | Every safety invariant has a referenced passing test; residual risks reported |
| MA-001 | Separate | **Needs decision / not Ready.** Marketing Automation foundation (UMBFY.Marketing); independent of M3; file-based brief handoff only | OD-12 and a Marketing ADR | No coupling to Content Studio; no credentials in briefs; no social connectors |
| CS-039 | M4.1 | Component Intelligence catalogue + Component Explorer (read-only) | CS-011 | Kit-agnostic catalogue, purpose/readiness, dual-channel tests; no AI/writes |
| CS-040 | M4 | Block Grid candidate selection and semantic mapping | CS-039, CS-032 | Only allowed aliases/areas, reasoned choice, unknown layout rejected |
| CS-041 | M4 | Block Grid nested preview/accept/write/revert | CS-040 | Unselected blocks preserved; 17/18 editor round trip and conflict tests |
| CS-050 | M5 | Existing media matching and alt-text proposal review | CS-032 | Permission checks, context-specific accessible alt, no silent writes |
| CS-051 | M5 | Optional asset generation/upload workflow | CS-050, CS-041 | Rights/consent, budget, size/MIME, review, provenance and rollback tests |
| CS-060 | M6 | Opt-in search analytics connector and aggregate snapshots | CS-021 | Consent, API quotas, no personal identity claim, refresh/lag states |
| CS-061 | M6 | Insights dashboard linking landing-page aggregates to findings | CS-060 | Clearly separate performance and readiness; unknown data labelled |
| CS-070 | M7 | Bounded bulk proposal jobs and reporting | CS-032, CS-041 | Preflight scope/cost, leases, cancel, idempotent per-page outcomes |
| CS-071 | M7 | Agent/CLI command contract and rollout gates | CS-070 | Same auth/review/audit gates; draft-only; explicit manual release owner |

## Issue contract for human and coding agents

Copy the template in `.github/ISSUE_TEMPLATE/content-studio-task.md`, with:

- **Issue ID and status:** `Proposed`, `Needs decision`, `Ready`, `In progress`, `Blocked`, `In review`, `Done`.
- **One externally observable outcome** plus testable acceptance examples and non-goals.
- **Prerequisites:** resolved CS IDs, ADR decision, specific schema/API references, permissions and data risks.
- **Test plan:** dual-channel commands, negative cases, UX/QA as appropriate.
- **Review:** owner may reject or split tasks; agent produces only a draft PR and evidence.

## Work picking and handoff

1. Human/maintainer marks issue `Ready`, selects milestone and priority and approves any sensitive design decisions.
2. Delivery agent loads `.claude/skills/content-studio-delivery/SKILL.md` and project instructions, then picks **one** Ready issue without unresolved dependencies.
3. Implementer reads `.claude/skills/pkg-content-studio/SKILL.md`, writes tests before or alongside code and stays inside issue scope.
4. QA reviewer follows `.claude/skills/content-studio-qa/SKILL.md` and `REVIEW.md`, reports evidence and remaining risks.
5. Agent opens draft PR targeting `feature/ai-content-automation` (owner decision 2026-11-30; only an owner-approved, release-ready integration PR targets `develop`); owner reviews, resolves design decisions and controls merge/release. An automated runner, scheduling service and permissions are **not** installed by this backlog.

## Definition of blocked

Stop and request a human decision when an issue needs a new public contract, paid/licensing decision, storage/retention policy, external content-sharing permission, provider credentials not already authorised, customer-site writes, ADR exception, acceptance of a material risk or merge/deployment authority. Do not infer consent from a task description such as “make it automatic.”
