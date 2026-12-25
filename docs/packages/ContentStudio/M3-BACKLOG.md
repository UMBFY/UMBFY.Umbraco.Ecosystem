# ContentStudio M3 backlog (proposed issue descriptions)

> **Status: Proposed backlog entries (no GitHub issues created from this page).** Each entry below is written so it can
> be pasted into `.github/ISSUE_TEMPLATE/content-studio-task.md` **after** its blocking decisions are accepted.
> Architecture-dependent items remain `Needs decision` until the owner marks an issue `Ready` (see
> [ISSUE-BACKLOG.md](ISSUE-BACKLOG.md), "Work picking and handoff"). Agents must not invent Ready status from this file.
> [ADR-0018](../../architecture/adr/0018-content-generation-schema-driven-byok.md) /
> [ADR-0026](../../architecture/adr/0026-content-studio-m3-architecture-amendments.md) are **Accepted** (2026-12-04,
> OD-01 / M3.2.2B brief). [ADR-0027](../../architecture/adr/0027-content-studio-modular-ai-providers.md) is Accepted
> for distribution + credential/egress design; OD-03 Accepted with **OpenAI-first prioritization** (Gemini/Ollama
> deferred until the OpenAI E2E workflow is validated).
> **2026-12-04 owner M3 generation architecture approval:** OD-06, OD-07, OD-08, OD-09, OD-10 and OD-13 are
> **Accepted**. Remaining decision gates: OD-02, OD-11, OD-12. See
> [ARCHITECTURE-APPROVAL.md](ARCHITECTURE-APPROVAL.md) and [OWNER-DECISIONS.md](OWNER-DECISIONS.md).
> **2026-12-05 M3.8 SIWC:** Feasibility assessment in
> [M3.8-SIWC-FEASIBILITY.md](M3.8-SIWC-FEASIBILITY.md); ADR-0028 principles Accepted with OD-15/OD-16. Operational
> ChatGPT login still **Needs decision** (OpenAI commercial eligibility).
> **2026-12-05 M3.9 BI:** OD-17/OD-18 Accepted; ADR-0029 Accepted for foundations. See
> [M3.9-BUSINESS-INTELLIGENCE.md](M3.9-BUSINESS-INTELLIGENCE.md).

**Target branch for every item:** `feature/ai-content-automation` (owner decision 2026-11-30; see
[DELIVERY-PLAN.md](DELIVERY-PLAN.md)). Draft PRs only, reviewer `harikrishna43`; no merge, tag, publish or deploy.
Only an owner-approved, release-ready integration PR may target `develop`.

**Common to all items** (not repeated below): implementation follows ADR-0002, ADR-0003, ADR-0015 and ADR-0018;
compiles against Umbraco 17 with range `[17.0.0,19.0.0)`; tested on Umbraco 18 (default) and 17
(`-p:UmbracoChannel=17`); `scripts/verify.sh` run and summarised; docs and `CHANGELOG.md` updated; no secrets, customer
data or AI model names in code, fixtures, logs, docs or commit/PR text; existing authored content untouched until
explicit approval; core references Shared, Umbraco and (when authorised) `ContentStudio.AI.Abstractions` only — never
concrete provider packages ([ADR-0027](../../architecture/adr/0027-content-studio-modular-ai-providers.md)).

## Overview

| ID | Title | Relates to existing rows | Status | Blocking decisions |
| --- | --- | --- | --- | --- |
| M3.1 | Semantic mapping configuration | New (extracted from CS-040 "semantic mapping" and the M2 in-memory limitation) | **Decisions Accepted** — await owner Ready issue | OD-01, OD-06, OD-08, OD-09 (Accepted 2026-12-04) |
| M3.2.1 | AI Abstractions + dynamic provider registry | CS-031 / ADR-0027 | **Needs decision** | OD-01, OD-14; Abstractions contract review |
| M3.2.2 | Secure provider connection configuration (core) | CS-031 | **In review (backend)** — decisions Accepted 2026-12-04; Settings UI pending | — (OD-01, OD-04, OD-05, OD-08 M3.2.2 portion Accepted) |
| M3.2.3 | OpenAI provider package | CS-031 | **Shipped** `0.1.0` (#394); PR A validates fixtures + lifecycle | OD-03 Accepted |
| M3.2.4 | Gemini provider package | CS-031 | **Deferred** — after OpenAI E2E validated | OD-03 Accepted; owner prioritization deferral |
| M3.2.5 | Ollama provider package | CS-031 | **Deferred** — after OpenAI E2E validated | OD-03 Accepted; owner prioritization deferral |
| M3.2.6 | Dynamic configuration UI + task routing | CS-031 | **Partial** — Settings connection UI in 0.3.4; generation routing later | M3.2.1, M3.2.2; OD-08 generation verbs Accepted 2026-12-04 |
| M3.2.7 | Independent packaging + installation QA matrix | New | **In progress (PR A)** — fixtures + fake-HTTP lifecycle; live host owner smoke | M3.2.3 |
| M3.3 | Durable generation jobs | CS-030 (part) | **Implemented** on `feature/content-studio-m3-3-generation-jobs-3f00` (0.3.5) — draft PR pending | OD-01, OD-06, OD-07, OD-08, OD-13 (Accepted 2026-12-04) |
| M3.4 | Structured generation + output validation | CS-032 (part) | **Implemented** on `feature/content-studio-m3-4-content-generation-3f00` (0.3.6) — draft PR pending | OD-01, OD-08, OD-09, OD-10 Accepted; OpenAI provider; #397 |
| M3.5 | Proposal review UI | CS-032 (part) | **Implemented** on `feature/content-studio-m3-5-ai-studio-3f00` (0.3.7) | OD-01, OD-08, OD-10 Accepted; OD-11 Proposed (rule-level); #398 |
| M3.6 | Authorised draft application + revert | CS-032 (part), CS-030 (apply/revert/audit) | **Implemented** on `feature/content-studio-m3-6-apply-revert-3f00` (0.3.8) | OD-01, OD-07, OD-08, OD-10 Accepted; #399 |
| M3.7 | AI Studio integrated validation | New (release evidence) | **Technical QA in progress / evidence on branch** (0.3.9 recovery fix); formal release **NOT READY** (OD-02/OD-11 + live gaps) | M3.1–M3.6; #400 |
| M3.8 | Sign in with ChatGPT (official) | New (API key + ChatGPT plan usage) | OAuth foundation shipped; operational login **Needs decision** | OD-15, OD-16 Accepted; OpenAI commercial eligibility |
| M3.9 | Business & brand intelligence | New | **M3.9.1 in progress** — deterministic foundations | OD-17, OD-18 Accepted; ADR-0029 |
| MA-001 | Marketing Automation foundation | New (separate product) | **Needs decision / not Ready** | OD-12 (and a separate Marketing ADR) |

Suggested order (updated 2026-12-04): M3.2.3 OpenAI shipped → **PR A** validation/fixtures → **OD-06/07/08/09/10/13
Accepted** (owner M3 generation architecture approval) → M3.3 jobs (**PR B**) → M3.4 generation (**PR C**) → AI Studio
workspace (**PR D**) → M3.5/M3.6. **Defer M3.2.4 / M3.2.5** until OpenAI E2E is validated. **One provider adapter PR
per package** — not a single large provider integration. MA-001 independent (OD-12 still Proposed).

---

## M3.1 Semantic mapping configuration

- **Status:** Decisions Accepted (OD-06/08/09, 2026-12-04) — await owner Ready issue; mapping work may proceed
  independently of M3.3 when Ready.
- **Objective:** Site owners can persist, review and manage which property plays which semantic role per site,
  document/element type and culture, so health rules read explicit mappings and generation can rely on them.
- **Scope**
  - Package-owned persistence for mappings, guidance and mapping audit (both database providers), via the package's
    migration plan.
  - Resolver chain replacing the constructor-supplied dictionary in `SemanticPropertyResolver`; preserved
    `explicit/suggested/unmapped` vocabulary; new `explicitNone`; sources recorded.
  - New role ids (`supportingHeading`, `ctaText`, `ctaDestination`, `componentPurpose`), append-only.
  - Binding fingerprint and status (`Valid/NeedsReview/Broken/Ambiguous`), evaluated lazily on read and at generation.
  - Management API: list effective mappings; create/change/promote/delete; re-confirm; export/import (preview then
    apply). Settings → Mappings view (Lit/UUI).
  - Mappings management permission policy.
  - **Out of scope:** generation, Shared contract, Starter Kit aliases, auto-mapping that writes rows, Block Grid area
    mapping.
- **Dependencies:** OD-01, OD-06, OD-08, OD-09 accepted; M3.3's migration infrastructure if a shared migration plan is
  chosen (otherwise own plan; record in the PR). M2 (CS-020/021) shipped.
- **Architecture refs:** [M3-SEMANTIC-MAPPING.md](M3-SEMANTIC-MAPPING.md), [M3-ARCHITECTURE.md](M3-ARCHITECTURE.md)
  section 4.1, ADR-0018, ADR-0002, [CONTENT-HEALTH.md](../../../src/Extensions/ContentStudio/docs/CONTENT-HEALTH.md).
- **Acceptance**
  1. An administrator can map a role to an existing property for a site/type/culture; the mapping persists across
     restart and is visible to health findings as `explicit`.
  2. Precedence order (culture → all cultures → composition → installation default → suggestion → unmapped) is
     covered by tests including an ambiguous composition conflict.
  3. `explicitNone` makes a role `notApplicable`, not `unknown`, in health.
  4. Renaming/removing the mapped property or changing its editor moves the mapping to `NeedsReview` or `Broken` without
     a notification having fired; a `NeedsReview` mapping is excluded from write-capable use.
  5. Export contains no credentials or content values; import previews, validates, and never auto-confirms
     `NeedsReview`.
  6. Unique-key behaviour identical on SQLite and SQL Server (sentinel values).
  7. Unmapped roles continue to degrade to `unknown`/`notApplicable`, never `fail` (M2 behaviour preserved).
- **Security:** manage permission required for any write; read permission still scoped to the user's start nodes;
  property aliases and content type aliases only in responses, no content values; input validation on aliases and
  guidance length; guidance text treated as customer text that will later be sent to a provider (documented in UI);
  audit rows for every change.
- **QA:** unit (resolver chain, fingerprint, status), both-provider persistence including second start and concurrent
  edit (409 on stale `Revision`), 17/18 API checks, UI states (loading/empty/error/permission denied/drift), keyboard and
  screen-reader checks, export/import round trip, regression of existing M2 health tests.
- **Release blockers:** OD-09 Accepted 2026-12-04; migration reviewed for both providers; scoring-policy owner gate
  (OD-11 still Proposed) acknowledged because coverage and scores change; docs updated.
- **Target branch:** `feature/ai-content-automation`.

## M3.2.1 AI abstractions and dynamic provider registry

- **Status:** Needs decision
- **Objective:** Ship `UMBFY.Umbraco.ContentStudio.AI.Abstractions` and a core registry that discovers DI-registered
  providers safely without referencing concrete provider packages.
- **Scope:** Capability-specific contracts; provider metadata/descriptors; contract versioning; composer registration
  API; unique-id and compatibility validation; defective-provider isolation; architecture tests for family boundaries.
  **Out of scope:** credentials, HTTP adapters, Settings UI, empty future provider projects.
- **Dependencies:** OD-01, OD-14; ADR-0027 review. Parallel-safe with M3.1 (no shared tables).
- **Architecture refs:** [M3-AI-PROVIDERS.md](M3-AI-PROVIDERS.md), ADR-0027, ADR-0002.
- **Acceptance:** Core builds against Abstractions only; fake provider registers and appears in registry; duplicate id and
  incompatible version fail closed; throwing provider does not break status/inventory/health; no Shared AI types.
- **Security:** No secrets on Abstractions types; registration is compile-time DI only.
- **QA:** Unit + architecture boundary tests; 17/18 compile.
- **Release blockers:** ADR-0027 accepted for implementation; Abstractions public surface reviewed.
- **Target branch:** `feature/ai-content-automation`.

## M3.2.2 Secure provider connection configuration

- **Status:** **In review (backend)** — OD-01, OD-04, OD-05, the M3.2.2 portion of OD-08, the connection-table portion
  of OD-06 and connection-audit retention (OD-07) were Accepted on 2026-12-04 by the owner M3.2.2B task brief.
  M3.2.2A (Abstractions 0.2.0 contracts) landed on `task/content-studio-m3-2-2-ai-connections`; M3.2.2B (migrations,
  protected credentials, consent, egress, policies, Management APIs) is on
  `task/content-studio-m3-2-2-complete-connections-3f00` as Content Studio **0.3.4**. Remaining: Settings UI (Lit),
  SQL Server migration evidence. See [M3-2-2-GATE.md](M3-2-2-GATE.md) and
  [VALIDATION-EVIDENCE-M3.2.2B.md](VALIDATION-EVIDENCE-M3.2.2B.md).
- **Objective:** Core stores connections/credentials with Data Protection, consent and SSRF-safe egress; providers
  never own credential DBs.
- **Scope:** Core migrations for connections/credentials/consent; write-only APIs; key-ring canary; egress gate;
  manage-providers policy; audit. **Out of scope:** concrete vendor adapters, generation jobs, content writes.
- **Dependencies:** OD-01, OD-04, OD-05, OD-08, OD-14; M3.2.1; coordinate migrations with M3.1 (separate tables).
- **Architecture refs:** [M3-PROVIDERS-BYOK.md](M3-PROVIDERS-BYOK.md), M3-AI-PROVIDERS §6, ADR-0026 §7–8.
- **Acceptance:** Create/replace/delete credential; no secret in any response/log/export; allowlist/SSRF/fail-closed
  key ring/consent behaviours as previously specified for M3.2; uninstalled `ProviderId` connections show missing state.
- **Security:** Primary security surface; update `ContentStudioSecurityTests` without weakening GET inventory/health.
- **QA:** Adversarial credential/SSRF suite; multi-node key ring; **no real keys in CI**.
- **Release blockers:** ~~OD-04/05 accepted~~ (2026-12-04); ~~consent text~~ ([CONSENT-POLICY-v1.md](CONSENT-POLICY-v1.md));
  ~~key-ring runbook~~ ([DATA-PROTECTION-RUNBOOK.md](DATA-PROTECTION-RUNBOOK.md)); Settings UI; SQL Server migration
  run; OD-02 feature key for the paid generation path.
- **Target branch:** `feature/ai-content-automation`.

## M3.2.3 OpenAI provider package

- **Status:** In progress (implementation PR) — OD-03 Accepted 2026-12-04
- **Objective:** Independently installable `UMBFY.Umbraco.ContentStudio.AI.OpenAI` registering against Abstractions.
- **Scope:** Package project, registration, descriptor fields, structured/text (+ declared caps), fake-server contract
  tests, README/CHANGELOG. **Out of scope:** other vendors; credential UI (core); real CI API calls; OAuth/ChatGPT login.
- **Dependencies:** OD-03 (Accepted), M3.2.1, M3.2.2B (AiEgress + connection manager).
- **Acceptance:** Host with only this package discovers OpenAI; core nupkg has no OpenAI reference; contract tests pass.
- **Security:** Scrubbed errors; official `api.openai.com` only; secrets only via core-resolved `AiResolvedConnection`;
  outbound via named client `UMBFY.ContentStudio.AiEgress`.
- **QA:** 17/18 core + OpenAI fake HTTP; pack validation; owner smoke with customer key (manual).
- **Release blockers:** Draft PR review; owner smoke; no publish from agents.
- **Target branch:** `feature/ai-content-automation`. Separate PR from other providers.

## M3.2.4 Gemini provider package

- **Status:** **Deferred** (2026-12-04 OpenAI E2E owner brief) — OD-03 still Accepted; do not scaffold until OpenAI
  end-to-end generation is validated.
- **Objective:** Independently installable `UMBFY.Umbraco.ContentStudio.AI.Gemini`.
- **Scope / deps / security / QA / blockers:** Same shape as M3.2.3 for Gemini; separate PR.
- **Target branch:** `feature/ai-content-automation`.

## M3.2.5 Ollama provider package

- **Status:** **Deferred** (2026-12-04 OpenAI E2E owner brief) — OD-03 still Accepted; do not scaffold until OpenAI
  end-to-end generation is validated.
- **Objective:** Independently installable `UMBFY.Umbraco.ContentStudio.AI.Ollama` with private-endpoint rules.
- **Scope / deps / security / QA / blockers:** Same shape as M3.2.3 for Ollama; explicit private-host allow policy tests.
- **Target branch:** `feature/ai-content-automation`. Separate PR.

## M3.2.6 Dynamic configuration UI and task routing

- **Status:** Needs decision
- **Objective:** Settings UI lists only discovered providers; connections; test; capabilities; defaults; per-task
  routing; empty/missing/disabled states — native Lit/UUI; no arbitrary provider HTML/JS.
- **Dependencies:** M3.2.1, M3.2.2, OD-08; at least one provider package for positive UI evidence.
- **Acceptance:** Empty state without providers; multi-provider list; routing refuses incompatible/missing connections
  without silent failover; a11y states covered.
- **Out of scope:** Fake tabs for uninstalled reserved packages; generation job UI (M3.5).
- **Target branch:** `feature/ai-content-automation`.

## M3.2.7 Independent packaging and installation QA

- **Status:** Needs decision
- **Objective:** Prove the ten-row installation matrix in [M3-AI-PROVIDERS.md](M3-AI-PROVIDERS.md) §10 on Umbraco 17/18;
  nupkg graphs; upgrade/uninstall; docs for install/remove.
- **Dependencies:** M3.2.3–M3.2.6.
- **Acceptance:** Matrix evidence recorded; core nupkg has no concrete provider; architecture tests green.
- **Target branch:** `feature/ai-content-automation`.

## M3.3 Durable generation jobs

- **Status:** Implemented on `feature/content-studio-m3-3-generation-jobs-3f00` (0.3.5); see
  [VALIDATION-EVIDENCE-M3.3.md](VALIDATION-EVIDENCE-M3.3.md). Decisions Accepted (2026-12-04). Draft PR left to the
  coordinating agent.
- **Objective:** Generation requests are persisted as jobs and run by a lease-based background worker that is correct on
  multi-node, cancellable, recoverable, bounded and auditable, with no provider-specific behaviour.
- **Scope**
  - Package-owned job, usage and audit tables and the migration plan (additive, idempotent, SQL Server + SQLite);
    retention sweep; purge action.
  - Job state machine (`Queued/Running/Completed/Failed/Cancelled`), idempotency keys, lease claim/heartbeat/recovery,
    cancel request, bounded attempts and deadline, graceful shutdown.
  - Usage ledger and server-side caps (job, user/day, site/day), estimate and confirmation binding.
  - Endpoints to create (pre-flight estimate then enqueue), get status, cancel; no provider call in any request.
  - Production deferred executor (no test fake in DI); `Completed` only with a validated proposal id (M3.4).
  - **Out of scope:** proposals, validation, UI beyond a minimal status surface, bulk/multi-page (M7).
- **Dependencies:** OD-01, OD-06, OD-07, OD-13; independent of M3.2 in code (deferred executor), required before M3.4.
- **Architecture refs:** [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md) sections 2, 4–6, 10–13, ADR-0018.
- **Acceptance**
  1. Duplicate create requests with the same idempotency key return one job.
  2. Two workers (two hosts or two threads with a shared database) never run the same job at the same time; a worker
     that lost its lease cannot write a result.
  3. A killed worker's job is recovered or failed after lease expiry within the attempt budget.
  4. Cancel works for queued and running jobs and is idempotent.
  5. Caps and confirmation are enforced server-side from the ledger across nodes.
  6. Retention sweep deletes in bounded batches and audits counts only; migrations run twice with no change on both
     providers; an older package against the newer schema does not crash; a newer package against an older schema reports
     "migrations pending" and disables generation.
  7. Disabling generation by configuration makes the new tables inert without breaking M0–M2.
- **Security:** job rows hold principal keys and no prompts/credentials/property values; permission recheck at run time for
  the requesting principal; create/cancel endpoints authorised per verb and scoped to the user's content; job queries
  scoped (no leakage of other users'/restricted subtrees); no secrets in logs.
- **QA:** concurrency and fault-injection tests (crash mid-run, heartbeat failure, clock skew tolerance), both-provider
  migration and upgrade tests, load of many queued jobs, 17/18, shutdown behaviour.
- **Release blockers:** migration design review before the first migration merges; OD-06/07/08/13 Accepted 2026-12-04
  (#396); backup/upgrade note in release docs. No authored-content transmission in M3.3.
- **Target branch:** `feature/ai-content-automation`.

## M3.4 Structured generation + output validation

- **Status:** **Implemented** on `feature/content-studio-m3-4-content-generation-3f00` (package 0.3.6; draft PR pending). OpenAI-first.
- **Objective:** The worker turns a mapped, permitted selection of text/SEO fields into a schema-constrained provider
  request and accepts only a **fully valid** result as a persisted proposal.
- **Scope**
  - Capability profile → generation plan (text primitives only), JSON Schema derivation (`additionalProperties: false`,
    length bounds), context assembly (minimal, permitted, exclusions, untrusted labelling), versioned prompt templates.
  - Output validator: parse, schema validation, Umbraco constraint checks (max length, mandatory, culture), rich-text
    restricted-markup subset parsed and re-serialised by the package, URL scheme validation, sanitisation.
  - Bounded regeneration on validation failure; proposal and item persistence (with content version, fingerprint,
    mapping revision snapshot); unknown/unsupported editors reported.
  - Wires M3.2 adapters into M3.3 worker.
  - **Out of scope:** applying content, review UI, Block Grid, media, links/CTA destinations/canonical/robots writes.
- **Dependencies:** M3.1, M3.2, M3.3 complete; OD-01, OD-09, OD-10.
- **Architecture refs:** [M3-ARCHITECTURE.md](M3-ARCHITECTURE.md) section 4, [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md)
  sections 3 and 7 (steps 3–10), ADR-0018.
- **Acceptance**
  1. A provider response with an extra field, wrong type, over-length value, invalid enum or malformed JSON is **rejected
     whole**: no proposal row, job `Failed(ValidationFailed)` after the retry budget, and no content change.
  2. Only explicit, `Valid` mappings and supported text primitives become items; others are listed as unsupported with
     reasons.
  3. Rich text output containing script, event handlers, unsupported tags or `javascript:` URLs is rejected or normalised
     by the documented rule, never stored raw.
  4. Prompt-injection fixtures (in page text, alt text, filename, brief, and in the model's own output) cannot widen
     scope, request writes, or change which properties are targeted (CS-QA-05).
  5. Context sent to the provider contains only mapped, permitted, non-excluded values; a fixture with a restricted
     subtree and an excluded document type proves nothing from them is sent.
  6. Proposal snapshot columns are populated (content version, schema fingerprint, mapping revision, template version).
- **Security:** model output treated as untrusted at every step; content never logged; consent and allowlist re-verified
  at call time; no proprietary prompt text in logs/audit/exports; failure messages scrubbed.
- **QA:** golden/contract fixtures for the schema derivation and validator (including property-based tests on length and
  structure); adversarial output suite; sanitiser tests; 17/18 round-trip of stored values; usage ledger correctness
  against fake-provider usage.
- **Release blockers:** validator specification (rich-text subset) approved; OD-09/10 accepted; threat-model review of
  prompt assembly.
- **Target branch:** `feature/ai-content-automation`.

## M3.5 Proposal review UI

- **Status:** **Implemented** on `feature/content-studio-m3-5-ai-studio-3f00` (package 0.3.7). OD-11 still Proposed —
  rule-level health impact only; no numeric score deltas. No inline edit of proposed values in this milestone.
- **Objective:** A permitted reviewer can inspect a proposal, see precisely what would change, and accept or reject items,
  with every control real and every blocking condition explained.
- **Scope**
  - Document workspace view and proposal review workspace view; pre-flight and confirmation modals; job progress with
    real cancel; Create & Improve entry (existing documents only); readiness panel; history tab (per document) and
    list (site-wide).
  - Before/after diff (plain text and sanitised rich text), constraint/character counters, rationale and source labels,
    Accept/Reject decisions (and inline edit if OD-10 approves it), rule-level impact (no numeric score delta unless OD-11
    approves).
  - Decision endpoints with optimistic concurrency; permission-aware states.
  - **Out of scope:** the apply action itself (M3.6; the button is **not shown** until M3.6 ships rather than rendered
    inert), settings views (delivered with M3.1/M3.2), Block Grid/media review.
- **Dependencies:** M3.4 (proposals exist); OD-01, OD-08, OD-10, OD-11; UX details in [M3-UI.md](M3-UI.md).
- **Architecture refs:** [M3-UI.md](M3-UI.md), [BACKOFFICE-UX.md](BACKOFFICE-UX.md) screen C,
  [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md) sections 3 and 8.
- **Acceptance**
  1. Reviewer can accept/reject each supported item; unsupported items cannot be accepted and say why.
  2. Two reviewers deciding the same item: the second sees a conflict with the first decision.
  3. All states render: loading, empty, error with correlation id, stale, permission denied, provider unavailable.
  4. No control exists that publishes, no unlabelled estimate, no percentage without backend data, no disabled button
     without a stated reason.
  5. Keyboard-only operation of the whole flow; focus management in modals; `aria-live` job status; decisions not
     conveyed by colour alone.
  6. A user without the relevant policy cannot see the surface and receives 403 from the API.
- **Security:** client never receives credentials or provider endpoints beyond host display; rendered rich text comes only
  from server-sanitised output; decision endpoints authorised and scoped; CSRF/bearer handling as per the management API;
  no content values in client telemetry.
- **QA:** component tests for each state, accessibility checks, browser test against a real host on 17 and 18 including
  small viewport; localization of strings; adversarial proposal content (HTML/script in values) renders inert.
- **Release blockers:** UX review by owner; accessibility pass; OD-11 resolved for how impact is shown.
- **Target branch:** `feature/ai-content-automation`.

## M3.6 Authorised draft application + revert

- **Status:** **Implemented** on `feature/content-studio-m3-6-apply-revert-3f00` (0.3.8). Content-editing API spike
  documented in `CONTENT-EDITING-API-M3.6.md` (IContentEditingService.UpdateAsync on 17.6.2 / 18.1.1).
- **Objective:** Accepted items are saved as a **draft** exactly once, under fresh authorisation and concurrency checks,
  with a complete audit trail and a conflict-aware per-field revert.
- **Scope**
  - Apply service: reauthorise, reload, compare version and per-property values, schema binding and mapping revision,
    revalidate, one controlled save through Umbraco's supported content editing API, apply record, audit, proposal
    `Applied`.
  - Revert service: new authorised revision, per-field conflict detection by value hash, apply-record linkage, audit.
  - Staleness detection and the `Stale` transition; supersede-on-regenerate; rebase-with-renewed-review rule if approved.
  - Unsaved-workspace guard and workspace reload after apply; apply/revert UI actions with final confirmation.
  - Retention hooks for stored before/after values (purge at end of revert window).
  - **Out of scope:** publishing/scheduling in any form, node creation, bulk apply, Block Grid, media.
- **Dependencies:** M3.4, M3.5; OD-01, OD-07, OD-08, OD-10.
- **Architecture refs:** [M3-ARCHITECTURE.md](M3-ARCHITECTURE.md) sections 6–8, [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md)
  sections 3, 5, 7 (steps 12–14), 8, 14, ADR-0018.
- **Acceptance**
  1. Applying saves a draft; the published version of a published page is unchanged; no publish/schedule/unpublish call
     exists in the package (asserted by a code-level test).
  2. Content edited after the proposal (property value or version) → proposal `Stale`, no write, diff preserved (CS-QA-06).
  3. A user who lost update permission, culture or start-node access after review cannot apply (CS-QA-02/03).
  4. A failed save leaves nothing changed and the proposal unapplied; no partial application.
  5. Applying twice (same revision) is a no-op returning the first result; concurrent apply from two nodes yields exactly
     one apply.
  6. Revert restores only fields still holding the applied value; changed fields are reported as conflicts and left
     untouched.
  7. A proposal with a stale mapping/binding cannot be applied until regenerated and re-reviewed.
  8. Audit rows exist for apply and revert with actor, time, outcome, ids, hashes, and no content or credentials.
  9. Applied values round-trip correctly on both Umbraco channels for invariant and culture-variant properties.
- **Security:** this item is the only content-write path; double authorisation (policy plus native); no raw SQL against
  content tables; draft only; forged approval requests rejected (decision/apply bound to the authenticated principal and
  proposal revision); other packages' publish guards remain untouched and act on the native publish step.
- **QA:** dual-channel integration tests on a real host (draft save, variant, start-node, culture permissions), fault
  injection around save, concurrent editors, revert conflict matrix, retention purge effect on revert availability.
- **Release blockers:** OD-10 Accepted 2026-12-04 (still require content-editing-API spike evidence on 17 and 18);
  OD-07 Accepted; security review
  sign-off; backup and rollback note.
- **Target branch:** `feature/ai-content-automation`.

## M3.7 AI Studio integrated validation

- **Status:** **Technical validation executed** on `feature/content-studio-m3-7-integrated-validation-3f00` (2026-12-04;
  base #400 / `17a85937`). Automated Content Studio 18/17 + OpenAI + client + architecture + packs **PASS**. Narrow P1
  BookkeepingIncomplete recovery fix shipped as **0.3.9**. **M3.7B local runtime automation** follows on
  `feature/content-studio-local-validation-3f00` (base #401 / `4ff281f8`): orchestrator scripts, disposable SQL helpers,
  Playwright E2E expansion, multi-node harness docs, and `ReconcileApplyBookkeeping` (D-M37-02 Mitigated). See
  [VALIDATION-EVIDENCE-M3.7B.md](VALIDATION-EVIDENCE-M3.7B.md). Live host / OpenAI BYOK / multi-node hosts may still be
  **BLOCKED** or **NOT RUN**. **Formal M3 release: NOT READY** while OD-02 and OD-11 stay **Proposed**. Distinguish
  technical QA from formal release readiness.
- **Objective:** Prove, end to end and on disposable hosts, that the assembled M3 flow is safe and usable before the owner
  considers an M3 release, and record what did and did not run.
- **Scope**
  - Integrated scenario runs on Umbraco 17 and 18, SQLite and SQL Server, single node and two-node (shared database,
    shared key ring): configure provider with a fake provider endpoint, consent, mapping, generate, review, apply, revert.
  - Adversarial pack from [QA-TEST-PLAN.md](QA-TEST-PLAN.md) (CS-QA-01 to CS-QA-06 and the credential/SSRF/prompt-injection
    items), non-regression on a Starter Kit site and a site with no UMBFY packages, render-path unchanged test.
  - Owner-run manual pilot with a customer-owned key, **never** committed or logged, on a disposable site only.
  - A written validation report (commands, results, exclusions, residual risks, known CI billing blocks disclosed).
  - **Out of scope:** any production site, `v18.umbfy.com` content mutation, any release, tag, publish or deploy;
    Gemini/Ollama/Block Grid gen/media gen/Marketing feature work.
- **Evidence (2026-12-04):** [VALIDATION-EVIDENCE-M3.7.md](VALIDATION-EVIDENCE-M3.7.md),
  **[VALIDATION-EVIDENCE-M3.7B.md](VALIDATION-EVIDENCE-M3.7B.md)** (M3.7B local runtime automation),
  [M3-7-QA-MATRIX.md](M3-7-QA-MATRIX.md), [APPLY-REVERT-RECOVERY-M3.7.md](APPLY-REVERT-RECOVERY-M3.7.md),
  [OPENAI-OWNER-SMOKE-M3.7.md](OPENAI-OWNER-SMOKE-M3.7.md), [CONTENT-QUALITY-M3.7.md](CONTENT-QUALITY-M3.7.md),
  [DEFECT-REGISTER-M3.7.md](DEFECT-REGISTER-M3.7.md), [RELEASE-READINESS-M3.7.md](RELEASE-READINESS-M3.7.md),
  [M3-7-LOCAL-VALIDATION.md](M3-7-LOCAL-VALIDATION.md), Playwright `content-studio.spec.ts` /
  `content-studio-e2e.spec.ts`, `scripts/Run-ContentStudio-Validation.ps1` / `.sh`,
  `scripts/Run-ContentStudio-M37-Validation.sh`.
- **Dependencies:** M3.1–M3.6 merged to `feature/ai-content-automation`; formal release still needs OD-02 and OD-11
  Accepted (OD-01…OD-10/OD-13 already Accepted for generation path).
- **Architecture refs:** [QA-TEST-PLAN.md](QA-TEST-PLAN.md), [ENGINEERING-RUNBOOK.md](ENGINEERING-RUNBOOK.md),
  [M3-ARCHITECTURE.md](M3-ARCHITECTURE.md) section 14, `.claude/skills/content-studio-qa/SKILL.md`.
- **Acceptance:** every safety invariant in [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md) section 14 has a passing,
  referenced test; the report states residual risk and what was not exercised; owner review requested.
- **Security:** test credentials come from the environment and are never printed; screenshots and logs scrubbed;
  disposable data only.
- **QA:** as above; evidence stored under the agreed path with no secrets. Health scoring remains provisional — no
  numeric projected score improvements.
- **Release blockers:** OD-02, OD-11, live host/OpenAI/browser/multi-node evidence; this item **is** the evidence
  gate for an M3 release proposal; any failing invariant blocks.
- **Target branch:** `feature/ai-content-automation` (M3.7 work
  `feature/content-studio-m3-7-integrated-validation-3f00`; M3.7B
  `feature/content-studio-local-validation-3f00`).

## M3.8 Sign in with ChatGPT (official commercial path / BYOAI)

- **Status:** **Needs decision** — PR A feasibility docs only. Not Ready for OAuth implementation.
- **Objective:** **Bring Your Own AI** — eligible customers connect **their own** ChatGPT account (identity + separate
  plan-usage authorization) or keep using a **customer-owned** API key, and generate validated Content Studio proposals.
  UMBFY never funds or shares AI subscriptions; prefer direct install↔OpenAI auth; optional callback broker only if
  OpenAI requires it.
- **PR split**
  - **A (this):** [M3.8-SIWC-FEASIBILITY.md](M3.8-SIWC-FEASIBILITY.md), OD-15/OD-16 stubs, draft ADR-0028.
  - **B (in progress on `feature/content-studio-oauth-foundation-3f00`):** Provider-independent OAuth foundation
    (PKCE transactions, DP credential material, services/tests; Settings OAuth advertising still off).
  - **C:** Official ChatGPT auth integration once OpenAI commercial client exists.
  - **D:** Authorized inference + Settings UI status machine.
  - **E:** Owner E2E with eligible ChatGPT account (never CI credentials).
- **Out of scope until gates clear:** Continue with ChatGPT UI; OSS dynamic SIWC registration; shared client secrets in
  NuGet; browser/Codex credential harvesting; silent API-key ↔ plan-usage fallback; mandatory UMBFY cloud for API-key
  customers.
- **Dependencies:** OD-15, OD-16 Accepted; OpenAI commercial eligibility + registered `oaiapp_` client; ADR-0028
  Accepted when a distribution path is chosen. Builds on OD-03/04/05/08/13/14 and existing OpenAI package.
- **Architecture refs:** [M3.8-SIWC-FEASIBILITY.md](M3.8-SIWC-FEASIBILITY.md),
  [ADR-0028](../../architecture/adr/0028-content-studio-siwc-distribution.md), [OPENAI-PROVIDER.md](OPENAI-PROVIDER.md),
  [DATA-PROTECTION-RUNBOOK.md](DATA-PROTECTION-RUNBOOK.md), [CONSENT-POLICY-v1.md](CONSENT-POLICY-v1.md).
- **Acceptance (later PRs):** Eligible account connects; plan usage authorized separately; supported capabilities
  discovered; proposals validate; credentials DP-protected; ownership enforced; API-key path regresses green;
  Umbraco 17/18 + SQL Server/SQLite covered with fake OAuth/inference servers.
- **Target branch:** `feature/ai-content-automation` (work branch
  `feature/content-studio-chatgpt-authentication-3f00`).

## M3.9 Business & brand intelligence

- **Status:** **M3.9.5 shipped** (`0.3.20`); **M3.9.6 in progress** on
  `feature/content-studio-m3-9-6-real-ai-pilot-3f00` (unpaid fake-AI pilot + owner kit; Real OpenAI owner-gated).
  OD-17/OD-18 Accepted; OD-19 Proposed.
- **Objective:** Persist structured business/brand profiles, assign them to website roots, track knowledge provenance,
  and later feed approved context into generation — without Starter Kit coupling, mandatory cloud, or ChatGPT login.
- **PR split**
  - **A / M3.9.1:** Domain contracts, schema 9, permissions, CRUD/assignment/culture/knowledge-registration APIs.
  - **B / M3.9.2:** Native BI workspace UI + onboarding.
  - **C / M3.9.3:** Deterministic website knowledge extraction.
  - **D / M3.9.4:** AI-assisted discovery + human review.
  - **E / M3.9.5:** Approved context builder + generation integration (**shipped** `0.3.20`).
  - **F / M3.9.6:** Live OpenAI pilot evidence (fake-AI path executable; Real OpenAI NOT RUN until owner BYOK).
- **Out of scope (all M3.9):** Operational ChatGPT login; new AI providers; vector DB; unapproved crawling; autonomous
  publish; full Block Grid generation; Shared promotion until a second consumer exists.
- **Dependencies:** OD-17, OD-18; ADR-0029; existing OpenAI API-key path; schema 8 baseline.
- **Architecture refs:** [M3.9-BUSINESS-INTELLIGENCE.md](M3.9-BUSINESS-INTELLIGENCE.md),
  [ADR-0029](../../architecture/adr/0029-content-studio-business-brand-intelligence.md).
- **Target branch:** `feature/ai-content-automation`.

## MA-001 Marketing Automation foundation

- **Status:** Needs decision / not Ready. A **separate product**; independent of M3 delivery.
- **Objective:** Establish the foundation of an optional UMBFY.Marketing product (brand profiles, campaigns, calendar,
  approval model) that interoperates with Content Studio only through a documented, file-based brief handoff.
- **Scope (if approved)**
  - A product decision record: form (Umbraco package, platform service or both), hosting, licensing, and threat model for
    social credentials (a **new ADR** is expected; this item does not substitute for it).
  - Foundation only: project scaffold per `new-package` or platform conventions, brand profile and campaign entities,
    approval state model, campaign-brief export format (schema-versioned JSON, no credentials) and its documentation.
  - **Out of scope:** any live LinkedIn/Instagram connector, OAuth, token storage, scheduled publishing, graphics
    generation, analytics, any Shared contract, any Content Studio code change, any package-to-package reference.
- **Dependencies:** OD-12 accepted; a Marketing ADR; independent of M3.1–M3.7.
- **Architecture refs:** [MARKETING-INTEGRATION.md](MARKETING-INTEGRATION.md), ADR-0002, ADR-0009, ADR-0018 (for the
  non-coupling principles), `.claude/skills/new-package/SKILL.md` or `ecosystem-platform` depending on the decision.
- **Acceptance (illustrative, to be finalised with the ADR)**
  1. Content Studio builds, tests and runs with the Marketing product absent; architecture tests prove no reference in
     either direction.
  2. A campaign brief can be exported and is accepted by Content Studio's import as untrusted, schema-validated text
     (the import side is a Content Studio change in a **separate**, owner-approved item).
  3. The brief contains no credentials, tokens, endpoints or account identifiers (asserted by test).
  4. No social connector, token store or scheduler exists in the foundation.
- **Security:** none of Content Studio's credentials are accessible to Marketing and vice versa; any future social
  credential handling requires its own threat model and ADR before code.
- **QA:** unit and schema tests for the brief; boundary tests; no external calls in tests.
- **Release blockers:** owner approval of the product boundary; Marketing ADR accepted; separate release process; licence
  feature key decision.
- **Target branch:** `feature/ai-content-automation` **per this brief**; the owner may direct otherwise for a separate
  product (confirm before the first branch is created).
