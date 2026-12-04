# ContentStudio M3 architecture: reviewed text proposals

> **Status: Architecture decisions partially Accepted.** This remains readiness / design documentation (it is not the
> implementation). [ADR-0018](../../architecture/adr/0018-content-generation-schema-driven-byok.md) and
> [ADR-0019](../../architecture/adr/0019-content-studio-m3-architecture-amendments.md) are **Accepted** (2026-12-04,
> OD-01). **2026-12-04 owner M3 generation architecture approval** Accepted OD-06, OD-07, OD-08, OD-09, OD-10 and
> OD-13 at the scopes in [OWNER-DECISIONS.md](OWNER-DECISIONS.md). OD-02, OD-11 and OD-12 remain Proposed. Merging
> readiness docs (#387) alone did not accept any decision; owner sign-off is recorded in
> [ARCHITECTURE-APPROVAL.md](ARCHITECTURE-APPROVAL.md).

M3 is the milestone in [DELIVERY-PLAN.md](DELIVERY-PLAN.md) that turns the read-only M0–M2 package (schema
discovery, inventory, provisional health scoring) into a package that can **propose** text and SEO changes using the
customer's own model provider, let a permitted human review them, and save accepted changes as a **draft** with an
audit trail and a revert path.

This page is the end-to-end design. The detail lives in sibling documents:

| Document | Covers |
| --- | --- |
| [M3-SEMANTIC-MAPPING.md](M3-SEMANTIC-MAPPING.md) | Which property plays which role, per site / type / culture; persistence and drift detection |
| [M3-PROVIDERS-BYOK.md](M3-PROVIDERS-BYOK.md) | Provider contract, credential handling, SSRF/egress, transmission consent |
| [M3-AI-PROVIDERS.md](M3-AI-PROVIDERS.md) | Independently installable AI NuGets, Abstractions family contract, discovery, routing (ADR-0020 / OD-14) |
| [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md) | Job and proposal state machines, persistence, leases, retention, the 14-step workflow |
| [M3-UI.md](M3-UI.md) | Backoffice UX for Create & Improve, review, settings, history |
| [MARKETING-INTEGRATION.md](MARKETING-INTEGRATION.md) | The optional UMBFY.Marketing boundary |
| [OWNER-DECISIONS.md](OWNER-DECISIONS.md) | The decisions that gate implementation |
| [M3-BACKLOG.md](M3-BACKLOG.md) | Implementation-ready issue descriptions (none are `Ready`) |

## 1. Starting point

What exists today on the integration branch (package `0.3.0`, not published to NuGet):

| Capability | Where | Relevance to M3 |
| --- | --- | --- |
| Schema discovery, property editor capability classification, Block Grid/List introspection | `Discovery/` (`SchemaDiscoveryService`, `PropertyEditorCapabilityClassifier`, `BlockEditorIntrospector`) | Source of the per-property primitives and constraints a generation request is built from |
| Schema fingerprint | `Discovery/SchemaFingerprint.cs` (hash over content types, data types, cultures; sensitive to `UpdateDate`) | Coarse invalidation signal; M3 adds a narrower per-binding fingerprint (see the mapping doc) |
| Permission-scoped inventory and access scope | `Inventory/`, `Authorization/ContentAccessScope` | Every M3 read and write re-checks this scope server-side |
| Deterministic health rules, provisional scoring | `Health/` (`policy content-health-v1-provisional`) | Prioritises what to improve; scoring is **not** approved ([SCORING-POLICY.md](../../../src/Extensions/ContentStudio/docs/SCORING-POLICY.md)) |
| Semantic resolver with explicit / suggested / unmapped confidence | `Health/Semantics/SemanticPropertyResolver.cs` | Explicit mappings are **in-memory only** today; M3 persists them |
| Authorization | `ContentStudioAuthorizationPolicies.Read` only (Content section access) | M3 needs additional, narrower policies |
| Security tests | `ContentStudioSecurityTests`: every controller carries a policy, no `[AllowAnonymous]`, endpoints are `GET` only | M3 introduces the first writes, so this test must be changed deliberately and strengthened, not weakened |

There is no options class, persistence, background execution, credential handling or content write in the package.
M3 introduces all five, which is why it is the highest-risk milestone and why design precedes code.

## 2. Principles (inherited, restated as design constraints)

These come from ADR-0018, ADR-0015, ADR-0002 and the delivery plan. They are constraints on every section below.

1. **Schema first.** Capability is derived at runtime from the site's own content types. No Starter Kit (or any
   package) type is special-cased. Unknown editors are skipped and reported, never guessed at.
2. **Model output is untrusted.** It is schema-constrained, validated as a whole, sanitised, and rejected whole if
   any part is invalid. It is never partially applied.
3. **Generation proposes; a person applies.** Nothing is written until a permitted human accepts it. Application
   saves a **draft** only. Publishing remains a separate native Umbraco action.
4. **Credentials belong to the customer.** UMBFY ships the package and does not supply, resell or proxy model
   capacity. Credentials are protected on the customer's installation and never returned by any API.
5. **Providers sit behind an adapter.** No provider types leak into the engine.
6. **No render-path calls.** Generation is a backoffice action or a background job. A site with no credentials
   renders exactly as before.
7. **Package boundaries hold.** The package references Shared and Umbraco only. No sibling packages, no Hub types, no
   Web/Core.
8. **Degrade, don't break.** With no provider, no consent, no licence or an unhealthy key ring, M0–M2 behaviour
   (inventory, health, manual remediation) continues to work.

## 3. Component view

```mermaid
flowchart TB
  Editor["Authorised editor / reviewer"] --> UI["Lit/UUI backoffice (workspace views, modals, settings)"]
  UI --> API["Management API (policy per verb)"]
  API --> Authz["Authorisation: policy + native node/culture permission + licence capability"]
  API --> Profile["Profile builder: capability profile + semantic profile"]
  Profile --> Disc["Existing Discovery (M1)"]
  Profile --> Map["Semantic mapping store (package-owned)"]
  API --> Jobs["Job service + durable queue"]
  Jobs --> Worker["Background worker (lease-based)"]
  Worker --> Ctx["Context assembler (minimal, permitted, redacted)"]
  Worker --> Gate["Egress gate: consent + allowlist + SSRF guard"]
  Gate --> Adapter["Provider adapter (OpenAI-compatible / Anthropic / Ollama: proposed)"]
  Worker --> Validate["Output validator (JSON Schema + constraints + sanitiser)"]
  Validate --> Proposals["Proposal store"]
  API --> Review["Review service (per-item decisions)"]
  Review --> Apply["Apply service"]
  Apply --> Umb["Umbraco content services (draft save only)"]
  Apply --> Audit["Audit + apply record (revert data)"]
  Proposals --> Store[("Package-owned tables: SQL Server + SQLite")]
  Jobs --> Store
  Audit --> Store
```

Arrows are controlled calls, not independent access from the UI to persistence. The UI never talks to a provider,
never sees a credential, and never writes content directly.

### 3.1 Layer responsibilities

| Layer | Responsibilities | Must not |
| --- | --- | --- |
| Management API | Authenticate, authorise, validate, page, issue explicit commands (create job, cancel, decide item, apply, revert) | Call a provider inside a request; return credentials; accept a `siteRootKey` or content key without re-checking scope |
| Profile builder | Combine discovery output with persisted semantic mappings into a per-document-type generation plan | Guess unmapped roles; override a site-owner constraint |
| Job service / worker | Persist a job, claim it under a lease, run it, record usage, honour cancellation | Hold work only in memory; run on request threads |
| Context assembler | Select the minimum permitted property values for the task, apply exclusions, label content as untrusted data | Include editor identity, credentials, other users' restricted content or unmapped fields |
| Egress gate | Enforce consent, allowlist, SSRF rules, limits | Be bypassable by adapter code |
| Provider adapter | Translate a normalised request to one provider and normalise the response and errors | Read settings from storage, decrypt credentials itself, or log request/response bodies |
| Output validator | Validate against the derived JSON Schema and Umbraco constraints; sanitise rich text and URLs | Repair output silently; accept unknown fields |
| Review service | Record per-item decisions with the reviewer's identity | Decide on behalf of a user; auto-accept |
| Apply service | Re-authorise, check version and fingerprint, save a draft once, write audit and revert data | Publish; use raw content-table SQL; partially apply after a failed save |

### 3.2 Proposed code layout (illustrative)

Inside the single package project, parallel to the existing `Discovery/`, `Inventory/` and `Health/` folders. Names
are placeholders, not contracts.

```text
UMBFY.Umbraco.ContentStudio/
  Semantics/        persisted mappings, resolver chain, drift detection
  Providers/        provider-independent contracts, egress gate, adapters/ (one folder per provider)
  Credentials/      protected credential store, key-ring health, masked status
  Generation/       capability -> generation plan, JSON Schema derivation, context assembly, validation
  Jobs/             job entity, queue, lease, worker, usage ledger
  Proposals/        proposal and item entities, state machine, review, apply, revert
  Persistence/      migration plan, repositories (both providers)
  Api/              new controllers, one policy per verb
```

Provider adapters stay in the one package for M3. Separate adapter assemblies are a packaging optimisation to
reconsider only if a provider SDK dependency creates a real footprint or licensing problem; the default is raw
`HttpClient` against documented HTTP APIs with no vendor SDK dependency.

## 4. Schema-driven generation

### 4.1 From schema to a generation plan

For a target document, culture and set of requested roles or properties:

1. Load the document type's capability profile (M1) including compositions.
2. Resolve each requested semantic role to a property through the mapping chain
   ([M3-SEMANTIC-MAPPING.md](M3-SEMANTIC-MAPPING.md)). Only `explicit` mappings are eligible by default. `suggested`
   mappings can be shown as a prompt to an administrator to promote, but a suggested mapping alone does not authorise
   a **write-capable** generation run (recommended; decision OD-09).
3. Keep only properties whose editor kind is a supported **text primitive** in M3 (short text, long text, rich text).
   Image slot, link slot, enumeration, number, date and nested composition remain in the closed primitive set of
   ADR-0018 but are **out of M3 scope**; they are reported as "not supported in this release", not hidden.
   Block Grid content is M4.
4. Attach the constraints Umbraco declares (max length, mandatory, allowed values where relevant, culture
   variance). Site-owner guidance may only **tighten** a constraint, never loosen one declared by Umbraco.
5. Record the document's schema binding fingerprint and content version in the plan.

### 4.2 Constrained output

A JSON Schema is derived from the plan: one property per generated item, `additionalProperties: false`, string
length bounds from the constraints, and a bounded structure for rich text (see below). Providers that support native
structured output are asked to enforce it. **Provider enforcement is a convenience; package validation is
authoritative.** The result is validated again on the server regardless of what the provider claims, and any
violation rejects the whole result.

Rich text is the highest-risk primitive. The proposed output form for rich text is a restricted markup subset (for
example paragraphs, headings within an allowed level range, lists, emphasis, links) that is parsed and **re-serialised
by the package** into the property's stored format. Raw HTML from a model is never stored. Which subset, and whether
the target RTE configuration permits it, is part of the validator specification in M3.4.

### 4.3 Context and prompt assembly

- **Minimal context.** Only the properties needed for the task and permitted to the user, plus the brief. Unmapped
  properties, editor identity, other users' content and anything on the exclusion list are never sent.
- **Untrusted content boundary.** Existing page text, alt text, filenames and the brief itself are data. They are
  passed in clearly delimited, labelled segments; instructions embedded in them carry no authority. The model cannot
  grant permissions, widen scope or request an action: its only output channel is the schema-constrained result.
- **Brand voice.** A site-level instruction block authored by an administrator (see [M3-UI.md](M3-UI.md)). It is
  customer content, stored by the package, subject to the same transmission consent.
- **Prompt templates ship in the package** and are versioned. A template version is recorded on each job. Proprietary
  prompt text is not placed in logs, audit rows or exports by default.

## 5. BYOK and provider adapters (summary)

The provider contract, credential protection, key-ring multi-node behaviour, SSRF and egress controls and consent
rules are in [M3-PROVIDERS-BYOK.md](M3-PROVIDERS-BYOK.md). The architectural consequences for the rest of M3:

- Generation is **fail-closed**: no durable key ring, no allowlisted endpoint, no recorded transmission consent, or no
  licence capability means no provider call. The UI says which condition is unmet.
- The worker obtains a decrypted credential only inside the egress gate, in memory, for one call.
- Provider failover is **never automatic**. Sending the same content to a different third party is a new
  transmission needing its own consent.
- Provider errors are normalised for control flow but surfaced to permitted users with the provider's message
  (scrubbed of secrets and capped), as ADR-0018 requires.

## 6. Human approval

Every generation produces a **proposal**, not a write. The proposal is immutable with respect to its inputs: it
records the content version, schema fingerprint, mapping revision and prompt template version it was built from.
Reviewers make per-item decisions (accept, reject, and, if the owner approves it, edit then accept). Details,
states and persistence are in [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md); the interaction design is in
[M3-UI.md](M3-UI.md).

Separation of duties is configurable by policy rather than assumed: a deployment may require that the person who
applies is not the person who requested (four-eyes). The default is that a user with generate **and** apply
permission on a node may do both. This is an owner decision (OD-08).

## 7. Draft-only application

Apply is a single controlled operation on one document and culture:

1. Re-authenticate the principal; check the ContentStudio apply policy **and** native permission to update that
   node, start-node scope, and the culture.
2. Reload the document. Compare content version, the per-property current values of every accepted item, the schema
   binding fingerprint and the mapping revision against the proposal snapshot. Any mismatch marks the proposal
   `Stale`; nothing is written.
3. Re-validate the accepted subset against current constraints (they may have changed).
4. Persist through Umbraco's supported content editing APIs, **never raw SQL**. Candidate: the content editing
   service, which validates property data and raises the standard notifications under the acting user. The final
   choice is confirmed by a spike on both channels (decision OD-10).
5. Save as a draft. A published page becomes "published with pending changes" exactly as a normal edit would. Nothing
   is published, scheduled or unpublished by this package.
6. Record the apply (who, when, proposal, items, resulting version, before/after values for the accepted fields) and
   emit audit. If the save fails, the proposal stays unapplied with the failure recorded; there is no
   partial application.

Other packages' guards (for example a publish guard) continue to act on the later, native publish step. Content Studio
does not reference them and does not try to detect them.

Content **creation** of new documents is not part of M3 (see OD-10): "Create" in M3 means filling empty mapped fields
of a document the editor has already created through Umbraco's own flow.

## 8. Reverse

Revert is a **new, authorised draft revision**, not deletion and not a blind restore:

- Allowed only to a user who currently has apply-level permission on the node.
- Per accepted field, revert only if the field still holds the exact value the apply wrote (compared by stored
  hash). If an editor has since changed it, that field is a **conflict** and is left alone and reported; the user
  decides in the native editor. Other fields in the same apply may still revert.
- A revert is itself recorded and is not revertible by the same mechanism (the editor's version history and native
  rollback remain the general tools).
- The pre-apply Umbraco version identifier is stored alongside the field values so a reviewer can also use native
  version rollback, which is whole-document and therefore not offered as the package's default.

Stored before/after values are customer content held in package tables. They fall under the retention policy in
[M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md) and are the main reason retention is an owner decision (OD-07).

## 9. No render-path calls

Nothing in M3 executes during front-end rendering. No view component, middleware, content finder, notification
handler on the publish path or delivery API call touches a provider or the proposal store. A package-level
architecture/regression test (ADR-0018 "Enforced by") renders a site with no credentials configured and asserts it is
unchanged, and a second asserts that no Content Studio type is referenced from any rendering path. Draft saves made
by Apply are ordinary Umbraco writes and invoke ordinary Umbraco notifications; the package adds no remote work to
them.

## 10. Multi-node behaviour

M3 must be correct on a load-balanced Umbraco deployment (backoffice and front-end nodes, shared database). The
rules, detailed in [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md):

- **All durable state is in the database.** No state required for correctness lives in process memory. In-memory
  caches (for example `SchemaSnapshotCache`) remain advisory and are validated by fingerprint.
- **Leases, not locks.** A worker claims a job with a conditional update that sets an owner and an expiry, renews it
  with a heartbeat, and a crashed node's job is recoverable after expiry. Processing is at-least-once and every
  externally visible effect is guarded by an idempotency key.
- **State transitions are conditional updates** on the expected current state and revision, so two nodes (or two
  browser tabs) cannot both apply a proposal.
- **Shared Data Protection key ring is a precondition** for credentials. Without it, a credential saved on one node is
  unreadable on another; the package detects and refuses rather than failing later.
- **Cancel is a request recorded in the database**, observed by whichever node runs the job.
- **No dependency on Umbraco server role** for correctness. A deployment may restrict the worker to backoffice nodes
  by configuration; that is an operational choice, not a correctness mechanism.

## 11. Licensing

Per ADR-0009 and ADR-0018, licence feature keys gate **capability**, not consumption, and are verified offline.
M3 does not define keys; the free/paid boundary is OD-02. The recommended posture is that inventory, health and the
manual remediation checklist stay free and offline, and that provider-backed generation is a paid capability. The
design requirement here is only that every generation entry point checks the capability server-side and degrades to
M2 behaviour when it is absent. Feature keys, once chosen, are append-only.

## 12. Observability and diagnostics

- Structured logs carry job id, correlation id, provider kind, model id, outcome category, token counts and
  latency. They do not carry prompts, responses, property values or credentials.
- The Hub diagnostics contribution may report: provider configured (yes/no), key-ring status, queue depth, last
  failure category. It never includes secrets, endpoints with embedded credentials, or content.
- Usage and cost are recorded per job in a ledger (see the jobs doc) and surfaced as **estimates**.

## 13. Failure behaviour

| Failure | Behaviour |
| --- | --- |
| No provider, no consent, no allowlist entry, no durable key ring, no licence | No generation; reason shown; M2 features unaffected |
| Provider unavailable, rate limited or timed out | Bounded retry with backoff; then job `Failed` with normalised kind and scrubbed provider message |
| Output fails validation | Bounded regeneration; then job `Failed` with validation reasons; **no proposal is created from invalid output** |
| Content changed after proposal | `Stale`; no apply; diff preserved |
| Schema or mapping changed | `Stale` or mapping flagged for review; generation refuses broken mappings |
| User loses permission before apply | Apply denied; proposal retained |
| Node crashes mid-job | Lease expires; another node recovers or the job is failed with a clear reason; idempotency prevents a double apply |
| Draft save fails | Proposal stays unapplied; failure audited; nothing partial |
| Credential unreadable after key-ring change | Provider marked unavailable; admin re-enters key; no silent fallback |

## 14. Boundaries and enforcement

| Rule | Enforcement (existing or required) |
| --- | --- |
| Package references Shared and Umbraco only | `tests/UMBFY.Umbraco.Architecture.Tests` (existing) |
| Every controller carries a ContentStudio policy; none anonymous | `ContentStudioSecurityTests` (existing; to be extended per verb) |
| No write without an accepted proposal | New package tests (required by ADR-0018) |
| Credentials absent from responses, logs, diagnostics | New package tests (required by ADR-0018) |
| Invalid output rejected whole | New package tests (required by ADR-0018) |
| No-credential site renders unchanged | New render-path test (required by ADR-0018) |
| Shared contract only with a real consumer | Review (`REVIEW.md`) and the Shared rule in ADR-0018 |

## 15. Explicit non-goals for this readiness PR

This PR is documentation. It does **not**:

- change ADR-0018's status, or add or supersede any ADR;
- implement or stub any provider adapter, credential store, job, proposal, migration, endpoint, policy or UI;
- add a Shared contract (including `IUmbfyContentProfileProvider`) or touch Hub or Starter Kit;
- create GitHub issues, branches for later work, feature keys or licence changes;
- approve, tune or present the provisional scoring policy as production;
- configure any real provider, call any external service, or use any customer data or credentials;
- design or build Block Grid generation (M4), media or image generation (M5), analytics (M6) or bulk automation (M7);
- build any Marketing component or social connector;
- change how any site renders.

Non-goals of **M3 itself** (to avoid scope creep when it is approved): automatic publishing; creating new
documents; Block Grid and element-level generation; image and media generation; alt-text writes to media items;
multi-document bulk runs (M7); provider-side fine-tuning or retrieval over site content; streaming output in the UI;
and any server-side UMBFY inference service.

## 16. Decision status (2026-12-04)

**Accepted** (see [OWNER-DECISIONS.md](OWNER-DECISIONS.md) / [ARCHITECTURE-APPROVAL.md](ARCHITECTURE-APPROVAL.md)):
OD-01, OD-03 (OpenAI-first; Gemini/Ollama deferred), OD-04, OD-05, OD-06, OD-07, OD-08, OD-09, OD-10, OD-13, OD-14
(distribution). Authorises M3.3 durable jobs (fake executors; no authored-content transmission in that PR) and the
subsequent M3.4–M3.6 generation / proposal / apply path subject to incremental migrations and owner Ready issues.

**Still Proposed:** OD-02 (free vs paid / licence keys), OD-11 (scoring policy), OD-12 (Marketing boundary).
[M3-BACKLOG.md](M3-BACKLOG.md) tracks milestone readiness; agents must not invent `Ready` from this document.
