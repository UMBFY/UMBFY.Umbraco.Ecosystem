# ContentStudio M3 backlog (proposed issue descriptions)

> **Status: Proposed. No GitHub issues have been created from this page.** Each entry below is written so it can be
> pasted into `.github/ISSUE_TEMPLATE/content-studio-task.md` **after** its blocking decisions are accepted. **None is
> `Ready`.** Architecture-dependent items are `Needs decision`. Agents must not pick any item up from this file; the
> owner marks an issue `Ready` (see [ISSUE-BACKLOG.md](ISSUE-BACKLOG.md), "Work picking and handoff").
> [ADR-0018](../../architecture/adr/0018-content-generation-schema-driven-byok.md) /
> [ADR-0019](../../architecture/adr/0019-content-studio-m3-architecture-amendments.md) remain **Proposed**. Use
> [ARCHITECTURE-APPROVAL.md](ARCHITECTURE-APPROVAL.md) for the minimum OD set before M3.1.

**Target branch for every item:** `feature/ai-content-automation` (owner decision 2026-11-30; see
[DELIVERY-PLAN.md](DELIVERY-PLAN.md)). Draft PRs only, reviewer `harikrishna43`; no merge, tag, publish or deploy.
Only an owner-approved, release-ready integration PR may target `develop`.

**Common to all items** (not repeated below): implementation follows ADR-0002, ADR-0003, ADR-0015 and ADR-0018;
compiles against Umbraco 17 with range `[17.0.0,19.0.0)`; tested on Umbraco 18 (default) and 17
(`-p:UmbracoChannel=17`); `scripts/verify.sh` run and summarised; docs and `CHANGELOG.md` updated; no secrets, customer
data or AI model names in code, fixtures, logs, docs or commit/PR text; existing authored content untouched until
explicit approval; the package references Shared and Umbraco only.

## Overview

| ID | Title | Relates to existing rows | Status | Blocking decisions |
| --- | --- | --- | --- | --- |
| M3.1 | Semantic mapping configuration | New (extracted from CS-040 "semantic mapping" and the M2 in-memory limitation) | **Needs decision** | OD-01, OD-06, OD-08, OD-09 |
| M3.2 | Provider adapters + BYOK settings | CS-031 | **Needs decision** | OD-01, OD-02, OD-03, OD-04, OD-05, OD-08 |
| M3.3 | Durable generation jobs | CS-030 (part) | **Needs decision** | OD-01, OD-06, OD-07, OD-13 |
| M3.4 | Structured generation + output validation | CS-032 (part) | **Needs decision** | OD-01, OD-09, OD-10 |
| M3.5 | Proposal review UI | CS-032 (part) | **Needs decision** | OD-01, OD-08, OD-10, OD-11 |
| M3.6 | Authorised draft application + revert | CS-032 (part), CS-030 (apply/revert/audit) | **Needs decision** | OD-01, OD-07, OD-08, OD-10 |
| M3.7 | AI Studio integrated validation | New (release evidence) | **Not Ready** (blocked by M3.1–M3.6) | All of the above |
| MA-001 | Marketing Automation foundation | New (separate product) | **Needs decision / not Ready** | OD-12 (and a separate Marketing ADR) |

Suggested order: M3.1 and M3.3 can proceed in parallel once decided (independent persistence), M3.2 next, then
M3.4 → M3.5 → M3.6, then M3.7. Splitting M3.3's migration into its own first PR is recommended so the schema gets a
design review before anything depends on it. MA-001 is independent of M3 and starts only on owner approval.

---

## M3.1 Semantic mapping configuration

- **Status:** Needs decision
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
- **Release blockers:** OD-09 accepted; migration reviewed for both providers; scoring-policy owner gate (OD-11)
  acknowledged because coverage and scores change; docs updated.
- **Target branch:** `feature/ai-content-automation`.

## M3.2 Provider adapters + BYOK settings

- **Status:** Needs decision
- **Objective:** An administrator can configure a customer-owned model provider with a securely stored credential, test
  it, and have the package use it only through a fail-closed, SSRF-safe egress gate with recorded transmission consent.
- **Scope**
  - Internal provider-independent contract (capabilities, health, model listing, structured generation, normalised
    errors, usage) and **two** adapters selected by OD-03 (proposed: OpenAI-compatible and Ollama).
  - Package-owned provider, credential, consent and setting persistence; Data Protection protection with per-credential
    sub-purpose; write-only credential API; masked status.
  - Key-ring health: canary round trip, configuration inspection, operator attestation; fail-closed.
  - Egress gate: deployment allowlist, HTTPS/private-address rules, connect-time resolved-IP validation, redirect
    refusal, size/time limits, single named `HttpClient`.
  - Consent model and pre-flight data (host, categories); exclusions.
  - Settings → Providers and Transmission views; manage-providers policy.
  - **Out of scope:** generation jobs, proposals, content writes, Shared contracts, automatic failover, UMBFY-hosted
    anything, vendor SDKs, deployment-supplied secret mode (later).
- **Dependencies:** OD-01, OD-02, OD-03, OD-04, OD-05, OD-08; M3.3's persistence conventions if shared.
- **Architecture refs:** [M3-PROVIDERS-BYOK.md](M3-PROVIDERS-BYOK.md), [M3-ARCHITECTURE.md](M3-ARCHITECTURE.md)
  sections 5 and 12, ADR-0018, ADR-0015, ADR-0009.
- **Acceptance**
  1. Credential can be created, replaced and deleted; each requires a successful health check (create/replace) and is
     audited.
  2. No API response, log, diagnostic snapshot, export, exception or problem-details body ever contains the credential
     or a derivative (asserted by tests that submit a known sentinel secret and search all outputs).
  3. With an empty deployment allowlist, no outbound call is made; with an allowlisted host it is.
  4. Endpoints that are loopback, link-local/metadata, private, IPv4-mapped IPv6, userinfo URLs, or hostnames resolving to
     those fail closed unless explicitly allowed as private; DNS-rebinding and redirect-to-internal cases fail closed.
  5. Without a durable key ring (canary failure or missing attestation) credential entry is refused and stored
     credentials are not used; the UI states why.
  6. Without recorded consent (or after endpoint/policy change) no call is made (`BlockedByPolicy`).
  7. Error normalisation covers the closed set in the design; provider messages are scrubbed and capped; each adapter
     passes the shared contract test suite against a fake server (success, 429 with `Retry-After`, auth failure, malformed
     envelope, oversized body, timeout, cancellation).
  8. A site with no provider configured renders and behaves exactly as before (render-path test).
- **Security:** this item is the primary security surface. Threat-model review (SSRF, credential exposure, log leakage,
  CSRF on write endpoints, mass-assignment of the secret field, authorisation of status vs manage); POST/PUT/DELETE only
  with manage-providers policy; antiforgery/bearer handling as Umbraco's management API requires; secrets never in
  query strings; dependency review (no new vendor SDKs); update `ContentStudioSecurityTests`.
- **QA:** adversarial suite CS-QA credential and SSRF scenarios ([QA-TEST-PLAN.md](QA-TEST-PLAN.md)), multi-node key-ring
  test (two hosts, shared vs unshared ring), restore-into-different-ring test, 17/18, UI accessibility, **no real key in
  CI**; manual owner-run smoke test with a customer-owned key.
- **Release blockers:** OD-03/04/05 accepted; legal-approved consent text (OD-05); runbook for key-ring configuration;
  security review sign-off; licence feature key chosen (OD-02).
- **Target branch:** `feature/ai-content-automation`.

## M3.3 Durable generation jobs

- **Status:** Needs decision
- **Objective:** Generation requests are persisted as jobs and run by a lease-based background worker that is correct on
  multi-node, cancellable, recoverable, bounded and auditable, with no provider-specific behaviour.
- **Scope**
  - Package-owned job, usage and audit tables and the migration plan (additive, idempotent, SQL Server + SQLite);
    retention sweep; purge action.
  - Job state machine (`Queued/Running/Completed/Failed/Cancelled`), idempotency keys, lease claim/heartbeat/recovery,
    cancel request, bounded attempts and deadline, graceful shutdown.
  - Usage ledger and server-side caps (job, user/day, site/day), estimate and confirmation binding.
  - Endpoints to create (pre-flight estimate then enqueue), get status, cancel; no provider call in any request.
  - Worker uses an injectable fake executor in this item; the real provider path is wired in M3.4.
  - **Out of scope:** proposals, validation, UI beyond a minimal status surface, bulk/multi-page (M7).
- **Dependencies:** OD-01, OD-06, OD-07, OD-13; independent of M3.2 in code (fake executor), required before M3.4.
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
- **Release blockers:** migration design review before the first migration merges; OD-06/07/13 accepted; backup/upgrade
  note in release docs.
- **Target branch:** `feature/ai-content-automation`.

## M3.4 Structured generation + output validation

- **Status:** Needs decision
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

- **Status:** Needs decision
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

- **Status:** Needs decision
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
- **Release blockers:** OD-10 accepted after the content-editing-API spike on 17 and 18; OD-07 accepted; security review
  sign-off; backup and rollback note.
- **Target branch:** `feature/ai-content-automation`.

## M3.7 AI Studio integrated validation

- **Status:** Not Ready (blocked by M3.1–M3.6 delivery). Not a build item; it produces **release evidence**.
- **Objective:** Prove, end to end and on disposable hosts, that the assembled M3 flow is safe and usable before the owner
  considers an M3 release, and record what did and did not run.
- **Scope**
  - Integrated scenario runs on Umbraco 17 and 18, SQLite and SQL Server, single node and two-node (shared database,
    shared key ring): configure provider with a fake provider endpoint, consent, mapping, generate, review, apply, revert.
  - Adversarial pack from [QA-TEST-PLAN.md](QA-TEST-PLAN.md) (CS-QA-01 to CS-QA-06 and the credential/SSRF/prompt-injection
    items), non-regression on a Starter Kit site and a site with no UMBFY packages, render-path unchanged test.
  - Owner-run manual pilot with a customer-owned key, **never** committed or logged, on a disposable site only.
  - A written validation report (commands, results, exclusions, residual risks, known CI billing blocks disclosed).
  - **Out of scope:** any production site, `v18.umbfy.com` content mutation, any release, tag, publish or deploy.
- **Dependencies:** M3.1–M3.6 merged to `feature/ai-content-automation`; owner decisions OD-01 to OD-11 accepted.
- **Architecture refs:** [QA-TEST-PLAN.md](QA-TEST-PLAN.md), [ENGINEERING-RUNBOOK.md](ENGINEERING-RUNBOOK.md),
  [M3-ARCHITECTURE.md](M3-ARCHITECTURE.md) section 14, `.claude/skills/content-studio-qa/SKILL.md`.
- **Acceptance:** every safety invariant in [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md) section 14 has a passing,
  referenced test; the report states residual risk and what was not exercised; owner review requested.
- **Security:** test credentials come from the environment and are never printed; screenshots and logs scrubbed;
  disposable data only.
- **QA:** as above; evidence stored under the agreed path with no secrets.
- **Release blockers:** this item **is** the evidence gate for an M3 release proposal; any failing invariant blocks.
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
