# ContentStudio M3: generation jobs and proposals

> **Status: Design Accepted for OD-06 / OD-07 / OD-08 / OD-10 / OD-13 (2026-12-04).** This document remains the design
> reference; tables, migrations, workers and endpoints are implemented in milestone PRs (M3.3+), not by this file.
> [ADR-0018](../../architecture/adr/0018-content-generation-schema-driven-byok.md) is **Accepted** with ADR-0026.
> Persistence, retention, permissions verbs, draft-only apply and lease-based workers are Accepted in
> [OWNER-DECISIONS.md](OWNER-DECISIONS.md). Part of the [M3 architecture](M3-ARCHITECTURE.md). Extends
> [ARCHITECTURE.md](ARCHITECTURE.md) sections 4 and 6.

## 1. Two state machines, never merged

A **job** is *work*: asking a provider for output. A **proposal** is *a reviewable result*: what a human decides
about. They have different lifetimes, owners and failure modes, and conflating them is how "it generated text" gets
mistaken for "it is done".

| | Job | Proposal |
| --- | --- | --- |
| Question it answers | Did the system obtain valid output? | What did a person decide to do with it? |
| Created by | A permitted user's request | A **successful** job (valid output only) |
| Terminal outcomes | `Completed`, `Failed`, `Cancelled` | `Rejected`, `Applied`, `Stale` |
| Touches the provider | Yes | Never |
| Touches content | Never | Only via the apply step, draft only |

## 2. Job state machine

```mermaid
stateDiagram-v2
  [*] --> Queued
  Queued --> Running: "lease claimed"
  Queued --> Cancelled: "cancel before start"
  Running --> Completed: "valid output, proposal created"
  Running --> Failed: "attempts exhausted / deadline / policy"
  Running --> Cancelled: "cancel observed"
  Running --> Queued: "lease expired, retry budget left"
  Completed --> [*]
  Failed --> [*]
  Cancelled --> [*]
```

| State | Meaning |
| --- | --- |
| `Queued` | Persisted, authorised, estimated and awaiting a worker. Nothing has been sent to a provider |
| `Running` | A worker holds a lease and may have a provider call in flight |
| `Completed` | Output validated; a proposal in `ReadyForReview` exists. **Completed does not mean applied or even reviewed** |
| `Failed` | No proposal was created. A normalised failure kind and scrubbed message are recorded |
| `Cancelled` | A user (or deployment shutdown policy) cancelled before a proposal was created |

Rules:

- **Cancel is a recorded request**, not an in-memory flag: `CancelRequestedUtc` plus principal. The running worker
  observes it between steps and via the cancellation token on the HTTP call. A job that has already produced a valid
  proposal is `Completed`; cancelling then affects only the proposal (reject it).
- A `Running` → `Queued` transition on lease expiry is the only backwards move, bounded by the attempt budget.
- Terminal states are final. Re-running creates a **new** job (new id, new idempotency key, linked to the old one for
  history).
- Failure kinds: normalised provider error kinds ([M3-PROVIDERS-BYOK.md](M3-PROVIDERS-BYOK.md)) plus `ValidationFailed`,
  `BlockedByPolicy`, `Expired`, `PermissionLost`, `SchemaChanged`, `CredentialRemoved`, `WorkerShutdown`.

## 3. Proposal state machine

```mermaid
stateDiagram-v2
  [*] --> Draft
  Draft --> ReadyForReview: "validation passed, persisted"
  ReadyForReview --> PartiallyAccepted: "some item decisions recorded"
  ReadyForReview --> Rejected: "reject all"
  ReadyForReview --> Applied: "accept and save draft"
  PartiallyAccepted --> Applied: "validate and save draft"
  PartiallyAccepted --> Rejected: "reject remainder, none accepted"
  ReadyForReview --> Stale: "content/schema/mapping changed"
  PartiallyAccepted --> Stale: "content/schema/mapping changed"
  Applied --> [*]
  Rejected --> [*]
  Stale --> [*]
```

| State | Meaning |
| --- | --- |
| `Draft` | Proposal is being assembled by the job; items exist but it is **not reviewable** and cannot be decided on. Never visible in the review queue |
| `ReadyForReview` | Immutable generated items, awaiting decisions |
| `PartiallyAccepted` | At least one item decision recorded; review in progress or a subset accepted and not yet applied. Actionable: further decisions or apply |
| `Rejected` | Every item rejected, or the proposal discarded. Terminal; no content touched |
| `Applied` | The accepted subset was saved as a **draft** successfully. Terminal for the proposal |
| `Stale` | Inputs no longer match: content version, a target property's current value, schema binding, mapping revision or permission basis. Cannot be applied |

Interpretations the owner should confirm (OD-10), because the ARCHITECTURE and BACKOFFICE-UX diagrams do not fully pin
them down:

- `Draft` is an internal construction state. A **reviewer-visible** proposal always starts at `ReadyForReview`.
- "Accept and save draft" in one gesture goes `ReadyForReview → Applied` with all items accepted. Per-item
  acceptance first moves to `PartiallyAccepted`.
- **Revert is not a proposal state.** It is recorded on the apply record (section 4.1) so the six-state model is
  unchanged. An `Applied` proposal that has been reverted stays `Applied`, with a linked revert record. If the owner
  prefers an explicit `Reverted` state, that is an additive change to this model.
- The UX diagram shows `Stale → ReadyForReview` via "Regenerate and review". This design makes regeneration create a
  **new** proposal that supersedes the stale one (linked), so a stale proposal's record and diff remain intact for
  audit. A *rebase* without calling the provider is permitted only when every targeted property's current value and
  binding are unchanged (for example only an unrelated field was edited). Even then a **renewed review** is required.

**Item states** (per `ProposalItem`): `Pending`, `Accepted`, `Rejected`, `Unsupported` (cannot be accepted: no
mapping, unsupported primitive, failed constraint), `Applied`, `Reverted`, `RevertConflict`.

## 4. Persistence

### 4.1 Package-owned tables

Recommended (OD-06): package-owned tables created by the package's own migration plan, accessed only through package
repositories. The rationale mirrors [M3-SEMANTIC-MAPPING.md](M3-SEMANTIC-MAPPING.md) section 6: separate permissions,
relational integrity, row-level concurrency, audit and one migration/retention story. Names are placeholders:

| Table | Purpose |
| --- | --- |
| `umbfyContentStudioJob` | One row per generation request |
| `umbfyContentStudioProposal` | One row per result of a successful job |
| `umbfyContentStudioProposalItem` | Per-property (later per-block) generated value, decision, constraints |
| `umbfyContentStudioApply` | One row per apply and per revert attempt: version identifiers, before/after hashes and values for accepted fields |
| `umbfyContentStudioAudit` | Append-only: who requested, generated, reviewed, applied, reverted; configuration changes |
| `umbfyContentStudioUsage` | Per-attempt token and estimated cost ledger, used for caps and reporting |
| `umbfyContentStudioProvider`, `...Credential`, `...Consent`, `...SemanticMapping`, `...SemanticGuidance`, `...Setting` | Configuration (see the providers and mapping docs) |

Jobs and proposals are separate tables with a one-to-many relation (M3 produces one proposal per job; bulk work in
M7 produces one job per page or a job with many items, a decision deferred to M7 but not blocked by this shape).

### 4.2 Illustrative job row

| Column | Notes |
| --- | --- |
| `Id`, `State`, `Revision` | `Revision` is the optimistic concurrency token |
| `SiteRootKey`, `ContentKey`, `Culture`, `Segment` | Scope, not names |
| `ScopeKind` | Create / Improve intent (see [M3-UI.md](M3-UI.md)) |
| `RequestedRoles`, `RequestedByPrincipalKey` | Principal **key**, plus permission snapshot hash |
| `ProviderId`, `ModelId`, `PromptTemplateVersion` | What was used, not the prompt text |
| `ContentVersionId`, `ContentUpdateUtc`, `SchemaFingerprint`, `MappingRevision` | The snapshot the job was built from |
| `IdempotencyKey` | Unique; section 5 |
| `AttemptCount`, `MaxAttempts`, `DeadlineUtc` | Bounded retries |
| `LeaseOwner`, `LeaseExpiresUtc`, `HeartbeatUtc` | Section 6 |
| `CancelRequestedUtc`, `CancelRequestedBy` | Section 6 |
| `FailureKind`, `FailureMessageScrubbed` | Capped length |
| `EstimatedTokens/Cost`, `ActualTokens/Cost`, `UsageEstimated` | Estimates labelled as such |
| `CorrelationId`, `CreatedUtc`, `StartedUtc`, `CompletedUtc`, `ExpiresUtc` | Timeline and retention anchor |

Prompts and raw provider responses are **not stored by default**. What is stored is the validated, schema-conformant
output as proposal items (needed for review and revert), plus hashes. A "store prompt for diagnostics" option, if the
owner wants it, is opt-in, short-retention, and covered by retention and transmission text (OD-07).

### 4.3 Illustrative proposal and item rows

`Proposal`: `Id`, `JobId`, `State`, `Revision`, snapshot columns (as above), `SupersedesProposalId`,
`CreatedUtc`, `ExpiresUtc`.

`ProposalItem`: `Id`, `ProposalId`, `Role`, `PropertyTypeKey/Alias`, `Culture`, `BindingFingerprint`,
`BeforeValueHash`, `BeforeValue` (see retention), `ProposedValue`, `Constraints` snapshot, `Rationale`,
`Decision`, `DecidedBy`, `DecidedUtc`, `EditedByReviewer` (flag + final value if the owner permits reviewer edits),
`ItemState`.

### 4.4 Database providers: SQL Server and SQLite

Everything above must work identically on both. Design rules:

- **No provider-specific features** in correctness paths: no `rowversion`, no `OUTPUT`/`RETURNING`, no table hints or
  `UPDLOCK`, no database-side JSON operators, no SQL Server-only types. Integer revision columns and conditional
  `UPDATE ... WHERE` suffice.
- **Claim semantics via affected-row count.** A lease claim is `UPDATE ... SET LeaseOwner, LeaseExpiresUtc, State =
  Running WHERE Id = @id AND State = Queued AND Revision = @rev`. One affected row means "I own it". This works on
  both providers without row locks. (Choosing *which* queued job to attempt is a read followed by a conditional
  claim; contention is resolved by the claim, not the read.)
- **Sentinel values rather than `NULL`** in unique keys (SQLite treats `NULL`s as distinct in unique indexes).
- **Text/blob columns** for values and constraints use the portable large-text type the Umbraco migration framework
  supports on both providers; no reliance on length-limited `nvarchar` behaviour. Size caps are enforced in code
  (maximum proposed value length, maximum items per proposal).
- **UTC timestamps**, GUID keys, no reliance on server clock skew: lease expiry compares against the database time
  or a tolerance wider than expected node skew (decided in the implementation spike).
- **SQLite concurrency:** writes are serialised; the worker uses short transactions and a busy timeout. This is
  adequate for the single-node SQLite deployments it serves; SQLite is not a multi-node database and the docs say so.
- **Test both providers** in CI-capable fixtures, including second-start idempotency and concurrent claim.

### 4.5 Indexes (proposed, to be validated against real queries)

| Table | Index | Purpose |
| --- | --- | --- |
| Job | unique `IdempotencyKey` | Duplicate request collapse |
| Job | `(State, LeaseExpiresUtc)` | Worker scan for claimable/expired work |
| Job | `(SiteRootKey, ContentKey, CreatedUtc desc)` | Per-document history |
| Job | `(RequestedByPrincipalKey, CreatedUtc desc)` | "My jobs" and per-user caps |
| Job | `ExpiresUtc` | Retention sweep |
| Proposal | `(State, CreatedUtc)` and `(SiteRootKey, ContentKey)` | Review queue; staleness lookups on content change |
| ProposalItem | `ProposalId` | Load a proposal |
| Apply | `(ProposalId)` and `(ContentKey, CreatedUtc desc)` | Revert and document history |
| Audit | `(SubjectKey, CreatedUtc desc)` and `CreatedUtc` | History and retention |
| Usage | `(SiteRootKey, DayUtc)` and `(PrincipalKey, DayUtc)` | Cap enforcement |

Indexes are added for named queries only; each is justified in the migration PR, as write-heavy SQLite favours few
indexes.

## 5. Idempotency

Idempotency exists at three layers; each needs a key and a defined collision behaviour.

| Layer | Key | Behaviour on repeat |
| --- | --- | --- |
| **Create job** | Client-supplied `Idempotency-Key` header, or server-derived hash of (principal, content key, culture, roles, brief hash, content version) within a short window | Return the **existing** job, not a second one. Prevents double-click and retry-on-timeout duplicates, which would otherwise be double billing |
| **Provider call** | `jobId + attempt` as correlation id, forwarded where the provider supports idempotency headers | A recovered job reuses a stored result for the same attempt if the first completed but was not recorded; never assumed to dedupe at the provider |
| **Apply** | `proposalId + proposal Revision` recorded in the Apply row (unique) | A second apply of the same proposal revision is a no-op returning the first outcome; a different revision is a conflict |

Duplicate protection for the apply is also enforced by the proposal's conditional state transition, so two nodes or
two tabs cannot both apply.

## 6. Leases, multi-node and recovery

### 6.1 Worker model

Recommended (OD-13): a hosted background service on each node that **may** run the worker, polling for claimable
work, claiming under a lease, and renewing the lease with a heartbeat. The worker can be disabled by deployment
configuration per node (for example front-end-only nodes). Correctness does **not** depend on Umbraco's server role;
the lease is the only coordination.

### 6.2 Lease mechanics

- Claim as in 4.4. `LeaseExpiresUtc = now + leaseDuration` (proposed 2 minutes), renewed every third of that.
- Provider calls are bounded by the per-request timeout, which is **shorter** than the lease, so a slow call cannot
  silently outlive its owner.
- If a heartbeat fails to write, the worker abandons the job (it no longer knows it owns it), discards the result, and
  does not write a proposal.
- Writes of results use a conditional update on `LeaseOwner` and `Revision`, so a node that lost its lease cannot
  overwrite the successor's outcome.

### 6.3 Recovery

- A sweep (on any node) finds `Running` jobs with expired leases. If attempt budget remains: back to `Queued`
  (attempt incremented). Otherwise `Failed(WorkerShutdown/Expired)`.
- Because a provider call may have completed without being recorded, recovery may pay for the call twice. This is
  stated in the cost UI as an estimate and bounded by the attempt budget; it is not hidden.
- Graceful shutdown: the worker stops claiming, lets in-flight calls honour cancellation, and releases leases
  (set back to `Queued`) so another node picks up promptly.
- Proposals are never recovered by guessing: if the job did not durably produce a validated proposal, there is none.

### 6.4 Cancel

`POST cancel` records `CancelRequestedUtc` on the job (conditional on non-terminal state). A queued job becomes
`Cancelled` immediately; a running job becomes `Cancelled` when its worker observes the flag, and the in-flight HTTP
call is aborted. Cancelling twice is idempotent. Billing of a call already sent is the provider's matter, which the
UI states.

## 7. The workflow, steps 1–14

> The step numbering below follows the product-brief workflow as summarised in
> [ARCHITECTURE.md](ARCHITECTURE.md) section 4 ("authorised brief → profile and scoped read-only context →
> provider-independent structured request → strict schema output → whole-proposal validation → reviewable diff →
> explicit accept/reject → fresh permission/version check → one controlled draft save → audit/revert token"),
> expanded to fourteen stable numbers for cross-referencing in [M3-BACKLOG.md](M3-BACKLOG.md). Reconcile numbering
> with the brief during owner review.

| # | Step | Actor | Enforced by |
| --- | --- | --- | --- |
| 1 | **Authorised brief and scope.** The user selects site, document, culture, intent (Create or Improve) and roles/fields, and writes a brief | Editor | UI, scope validation |
| 2 | **Request authorisation.** Policy, native update permission on the node, start-node and culture scope, licence capability, provider/consent/key-ring preconditions | API | Server-side; fail-closed |
| 3 | **Profile resolution.** Capability profile and **explicit** semantic mappings produce a generation plan; unsupported editors and unmapped roles are reported, not guessed. Content version, schema fingerprint, mapping revision recorded | API | Mapping status `Valid`, fingerprint |
| 4 | **Context assembly.** Minimum permitted property values plus brief and brand voice; exclusions applied; content labelled untrusted | API / worker | Context assembler, exclusion rules |
| 5 | **Pre-flight.** Show destination host, categories, item count, estimated tokens/cost/time; enforce caps; user confirms | Editor / API | Usage caps, confirmation token bound to the estimate |
| 6 | **Enqueue.** Persist `Queued` job under the idempotency key; return the job id. No provider call in this request | API | Idempotency, `GET`/`POST` split |
| 7 | **Claim and run.** A worker claims under a lease and **re-checks** that the principal still exists, is enabled and still has permission | Worker | Lease, permission recheck |
| 8 | **Provider call.** Via the egress gate and adapter: structured request, timeout, bounded retry, cancellation | Worker | Egress gate |
| 9 | **Whole-output validation.** Parse, validate against the derived JSON Schema and Umbraco constraints, sanitise. Any failure rejects the entire output (bounded regeneration, then `Failed`) | Worker | Validator; never partial |
| 10 | **Persist proposal.** Items, constraints, snapshot (content version, fingerprint, mapping revision, template version). Job `Completed`, proposal `ReadyForReview` | Worker | Conditional transition |
| 11 | **Human review.** Per-item diff with source labels; accept, reject (and, if approved, edit); unsupported items cannot be accepted | Reviewer | Server enforces decision rules |
| 12 | **Apply pre-flight.** Re-authenticate and re-authorise; reload the document; compare content version, current values of accepted fields, schema binding and mapping revision; re-validate the accepted subset. Mismatch means `Stale` and **nothing written** | API | Optimistic concurrency |
| 13 | **Draft save.** One controlled save through Umbraco's supported content API, **draft only**; write the apply record and audit; proposal `Applied`. On failure: nothing partial, failure recorded | API | Apply service |
| 14 | **Follow-up.** Offer revert (per-field, conflict-aware), refresh the health assessment, and leave publishing to the native Umbraco action | Editor | Revert service |

Invariants across all steps: **never auto-publish; never partially apply invalid output;** a provider response cannot
grant itself permissions; no content is written before step 13.

## 8. Optimistic concurrency

- **Entities:** every mutable row (job, proposal, mapping, provider settings) carries an integer `Revision`.
  Commands include the expected revision; the update is conditional and returns a conflict (HTTP 409) with the current
  state, never a silent last-write-wins.
- **Content:** apply compares what the proposal saw to what exists now. Signals, strongest to weakest: the current
  value of each targeted property (hash) is the **decisive** check; the document version identifier and update
  timestamp are the fast check. Comparing only the document version would block safe applies after unrelated edits;
  comparing only values would miss concurrent structural changes. Both are used.
- **Concurrent editors in the backoffice:** if the user has unsaved changes in the open document workspace, apply is
  refused with "save or discard your changes first"; after a successful apply the workspace must reload, otherwise the
  editor could overwrite the applied draft with stale in-memory state. See [M3-UI.md](M3-UI.md).
- **Decision races:** two reviewers deciding the same proposal: the second receives a conflict showing the first's
  decision.

## 9. Content version and schema fingerprint

A proposal binds to four snapshot facts, stored on both job and proposal:

1. **Content version identifier and update time** of the draft the output was generated from (and whether the source
   was draft or published values);
2. **Whole-schema fingerprint** (existing `SchemaFingerprint`), a cheap "anything changed";
3. **Binding fingerprints** of each targeted property (narrow, see the mapping doc);
4. **Mapping revision** of the site's mappings.

Any change in 3 or 4 for a targeted item makes that item (and so the proposal) `Stale`. A change only in 2 triggers a
re-check of 3 and 4 rather than automatic staleness, to avoid false positives from unrelated type edits.

## 10. Retention

**Accepted defaults** (2026-12-04, OD-07). Configurable by administrators within documented safe limits:

| Data | Accepted retention | Reason |
| --- | --- | --- |
| Terminal jobs (`Completed`/`Failed`/`Cancelled`) | 30 days | Operational history |
| `Rejected` and `Stale` proposals (including values) | 30 days | Short; contains customer content |
| `Applied` proposals and apply records | 180 days for values; metadata per audit policy | Revert window and accountability |
| Before/after **values** | Purged at the end of the revert window; hashes retained | Customer content minimisation |
| Audit rows (ids, actors, times, outcomes; no content) | 12 months | Accountability |
| Usage ledger | 13 months aggregated, per-attempt rows shorter | Cost reporting |
| Raw prompts / raw provider responses | **Not retained** | Minimisation |

Mechanics: an expiry timestamp on each row; a sweep job (also lease-coordinated) deletes in bounded batches; purge
writes its own audit entry (counts, not content); a manual "purge all content stored by Content Studio" administrator
action exists for offboarding. Retention applies to proposals still `ReadyForReview`: they expire to `Stale`/deleted
rather than lingering forever.

## 11. Audit

Append-only rows with: event type, actor principal key, subject (job, proposal, item, mapping, provider), time, outcome,
correlation id, and structured non-content details (aliases, counts, hashes). Events include: job requested, started,
completed, failed, cancelled; proposal created, decided per item, applied, stale, rejected; revert attempted and per
field outcome; provider created, replaced, deleted, consent recorded or revoked; mapping changed; retention purge;
permission-denied attempts on write endpoints. Audit **never** contains credentials, prompts, or property values.
Display names are resolved at read time from keys so audit does not retain personal data beyond the key.

## 12. Usage limits

Enforced server-side, **before** enqueue and again during the run, from the database ledger so multi-node counts agree:

- per **job**: maximum items, maximum estimated and actual tokens, attempt budget;
- per **user** per day and per **site** per day: maximum jobs, tokens and (if prices are entered) estimated cost;
- per **provider connection**: concurrency limit and rate limit (the latter approximate per node);
- an explicit **confirmation** is required above an owner-set threshold; the confirmation is bound to the estimate so
  a changed scope requires a new one.

Hitting a limit is a user-visible, specific message, not a generic failure. Limits are configured by administrators
within deployment-level maxima. Cost figures are estimates, not invoices.

## 13. Migration rollback strategy

Package migrations through Umbraco's package migration plan are **forward-only**: there is no down-migration, and the
plan's state is recorded by Umbraco so each step runs once. The strategy therefore avoids needing a rollback:

1. **Expand/contract, additive only.** Migrations add tables, columns and indexes; they never drop or repurpose in the
   same release. Destructive cleanup is a later, separate, owner-approved release.
2. **Idempotent steps** that check existence, safe on a second start and on both providers.
3. **Feature isolation.** Nothing in M0–M2 reads the new tables. A deployment can disable generation (configuration
   switch) and the new tables become inert, so a bad release is mitigated by disabling and shipping a forward fix, not
   by reverting schema.
4. **Backup before upgrade** is a stated operational requirement in the release notes; tested restore in a disposable
   environment before release.
5. **Version tolerance.** An older package version running against a newer schema must not crash (extra tables and
   nullable/defaulted columns only); a newer package against an older schema fails closed with a clear
   "migrations pending" status, not a partial feature.
6. **Uninstall.** Removing the package leaves tables in place (data safety); documentation provides an explicit,
   audited purge procedure. The package does not drop tables automatically.
7. **Both database providers are tested for upgrade paths**, from each previously released schema version.

## 14. Safety invariants (testable)

1. No write to content occurs without a proposal item in `Accepted` by a permitted user at apply time.
2. Apply saves a draft; no code path in the package calls a publish, schedule or unpublish operation.
3. Any validation failure of generated output creates **no proposal** and no content change.
4. A `Stale` proposal cannot be applied; renewed review is required after regeneration or rebase.
5. A failed draft save leaves the proposal unapplied and no field changed.
6. A second apply of the same proposal revision is a no-op; a concurrent apply from two nodes yields exactly one apply.
7. A worker that has lost its lease cannot write a result.
8. Credentials, prompts and property values appear in no audit row, log or diagnostic.
9. Revert never overwrites a field changed since the apply; it reports a conflict.

## 15. Explicitly not in scope

Implementing any table, migration, worker, endpoint or UI; bulk and multi-page jobs (M7); Block Grid proposals
(M4); media proposals (M5); creating new documents; publishing; scheduling.

## 16. Resolved by owner approval (2026-12-04) and remaining open questions

**Resolved**

1. Retention defaults Accepted (section 10); raw prompts and raw provider responses are **not** retained (OD-07).
2. Worker policy Accepted: lease-based hosted workers on deployment-enabled nodes; multi-node SQL Server; single-node
   SQLite; no Redis/Hangfire/RabbitMQ/mandatory cloud (OD-13).
3. Content application Accepted: draft-only on existing documents; conflict-aware per-property revert; never auto-
   publish (OD-10). Inline edit of proposed values before accept remains an implementation detail for M3.5 UX.
4. Four-eyes: configurable; self-approval only when the user holds both required permissions **and** the deployment
   policy permits it (OD-08).

**Still open (does not block M3.3)**

1. Confirm the interpretations in section 3 (internal `Draft`, revert as an apply record, regeneration supersedes).
2. Exact M3.5 UX for inline edit of a proposed value before accepting.
