# ContentStudio M3: owner decision record (proposed)

> **Status: Proposed. Every decision below is open.** Nothing here is approved. Recommendations are an architect's
> proposal for the owner (`harikrishna43`) to accept, amend or reject. Until a decision is recorded as **Accepted**
> (in an ADR or an owner-signed amendment to this table), the work it gates stays `Needs decision` in
> [M3-BACKLOG.md](M3-BACKLOG.md). [ADR-0018](../../architecture/adr/0018-content-generation-schema-driven-byok.md) and
> [ADR-0019](../../architecture/adr/0019-content-studio-m3-architecture-amendments.md) are still **Proposed**.
> Merging [#387](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/pull/387) (M3 readiness docs) did **not** accept
> any OD-* row.

How to use: record outcomes on the [ARCHITECTURE-APPROVAL.md](ARCHITECTURE-APPROVAL.md) checklist, then change a
decision's **Status** here (`Proposed` → `Accepted` / `Rejected` / `Deferred`), adding the date. Where the decision
touches an ADR, a public contract, licensing, permissions, stored schema or secrets handling, accept or amend the
ADR in the same PR (repo rule 10). Do not infer acceptance from silence or from an implementation PR.

## Summary

| ID | Decision | Recommended option | Gates | Status |
| --- | --- | --- | --- | --- |
| OD-01 | ADR-0018 acceptance | Accept **with** [ADR-0019](../../architecture/adr/0019-content-studio-m3-architecture-amendments.md) (section OD-01) | Everything in M3 | Proposed |
| OD-02 | Free vs paid boundary | Inventory, health, manual remediation free; provider-backed generation paid | Licence keys; M3.2+ release | Proposed |
| OD-03 | Initial providers | Two structurally different adapters: OpenAI-compatible + Ollama; Anthropic follows | M3.2 | Proposed |
| OD-04 | Credential storage | Data Protection-protected, package-owned table; deployment-supplied secret later | M3.2 | Proposed |
| OD-05 | Transmission consent | Per provider connection and site, explicit, versioned, revocable | M3.2, M3.3 | Proposed |
| OD-06 | Job/proposal persistence | Package-owned tables, SQL Server + SQLite, additive forward-only migrations | M3.3 | Proposed |
| OD-07 | Retention | Short, content-minimising defaults in `M3-JOBS-PROPOSALS.md` section 10 | M3.3, M3.6 | Proposed |
| OD-08 | Permissions | Layered: ContentStudio policies + native node permission + manage-only admin policies | M3.1–M3.6 | Proposed |
| OD-09 | Semantic mapping | Persist explicit mappings in package tables; generation requires explicit; Shared contract deferred | M3.1 | Proposed |
| OD-10 | Content application | Draft-only via Umbraco's content editing API; existing documents only; per-field revert | M3.4–M3.6 | Proposed |
| OD-11 | Scoring policy | Keep provisional; rule-level impact in review; no numeric delta until approved | M3.5, M3.7 release | Proposed |
| OD-12 | Marketing boundary | Separate product, file-based brief handoff, no Shared contract yet | MA-001 | Proposed |
| OD-13 | Background execution | Lease-based hosted worker on any enabled node | M3.3 | Proposed |

---

## OD-01 ADR-0018 acceptance

**Question.** Accept ADR-0018 (schema-driven, credential-free, proposal-based content generation) as the baseline for
M3?

**Recommended.** **Accept with amendments** recorded in
[ADR-0019](../../architecture/adr/0019-content-studio-m3-architecture-amendments.md) (not a quiet rewrite of ADR-0018):

1. *Shared contract timing.* Two-consumer rule stands; Content Studio + Starter Kit may satisfy it only in a Shared →
   Hub → packages release; until then Shared profile contract stays deferred (package-owned mappings).
2. *Data-processing wording.* Architectural claim only (no UMBFY-operated inference receiving customer content); no
   absolute legal “processor” claim.
3. *Provider errors.* Sanitized provider messages (scrub + length cap), not raw bodies or prompts.
4. *Gaps ADR-0018 was silent on:* package-owned persistence; granular permissions per verb; retention; durable key
   ring and fail-closed credentials; transmission consent/egress; human approval with draft-only reversible apply.

Owner checklist: [ARCHITECTURE-APPROVAL.md](ARCHITECTURE-APPROVAL.md).

**Alternatives.** (a) Accept as is, and absorb the gaps in implementation PRs (risk: design decisions made in code
review). (b) Reject or supersede with a different architecture (for example a UMBFY-hosted inference service; this
reverses the credential-free principle and the data-processing posture). (c) Defer M3 and ship only M0–M2.

**Consequences.** Acceptance unblocks M3.x planning; it does not by itself make any issue `Ready`. Amendments add one
ADR PR before implementation. Rejecting (b) would require re-deriving licensing, privacy and platform design.

**Risks.** Accepting as is leaves ambiguity about Shared; rushing acceptance to start code risks building on the
unresolved items below.

**Status: Proposed.**

## OD-02 Free vs paid boundary

**Question.** Which capabilities are free (offline, no key) and which require a licence feature key?

**Recommended.** Free core: inventory, schema discovery, health and SEO scoring, manual remediation checklist, semantic
mapping management (it improves read-only scoring too). Paid: provider-backed generation, proposal review/apply/revert,
and later Block Grid, media and bulk capabilities. Feature keys gate **capability, not consumption**, consistent with
ADR-0009 and ADR-0018; keys are append-only; verified offline. Content Studio stays useful with no licence.

**Alternatives.** (a) Everything free in M3, monetise later (risk: price anchoring, harder to introduce later). (b) Mapping
also paid (risk: weakens the free core and the pilot story). (c) Per-seat or consumption licensing (not expressible by
offline verification; rejected by ADR-0018).

**Consequences.** Server-side capability checks on every generation, apply and revert entry point; graceful degradation to
M2 on absence; a documented upgrade path. Need an owner choice of key names and tiers before M3.2 can be released.

**Risks.** Gating mapping makes the free tier less honest about scores; gating too little undermines the commercial case.
A licence bypass is a *capability* bypass only, because UMBFY holds no inference.

**Status: Proposed.**

## OD-03 Initial providers

**Question.** Which provider adapters ship first? (OpenAI-compatible, Anthropic and Ollama are the proposed targets.)

**Recommended.** Ship **two** structurally different adapters so the abstraction is proven: **OpenAI-compatible**
(broadest reach) and **Ollama** (self-hosted; serves the buyers ADR-0018 identifies who require content to stay in
their tenant). Anthropic follows once the contract has survived two implementations. No vendor SDKs; plain HTTP.

**Alternatives.** (a) One adapter only (fast, but the "interchangeable" claim is untested). (b) All three (more surface,
more fixtures, slower first release). (c) Hosted providers only (loses the self-hosted story).

**Consequences.** Adapter-specific error mapping and fixtures per target; structured-output differences handled by a
per-connection capability; "compatible" servers need defensive validation.

**Risks.** "OpenAI-compatible" servers diverge; an adapter marketed as supporting a provider the team cannot test in CI
without a real key. Mitigation: fake-server contract tests; manual owner-run smoke tests with customer-owned keys;
make no claim about any provider's model quality or data handling.

**Status: Proposed.**

## OD-04 Credential storage

**Question.** How are provider credentials stored?

**Recommended.** Data Protection-protected ciphertext in a package-owned table, separate from provider settings,
per-credential sub-purpose, write-only APIs, canary-based key-ring health, **fail-closed** without a durable shared key
ring and an operator attestation. Add **deployment-supplied secrets** (environment/secret-store reference) as a later
second mode for enterprise.

**Alternatives.** (a) Deployment-supplied secrets only (strongest; no in-product setup; worse for agencies and small
sites). (b) Store in Umbraco configuration or content (rejected: readable by editors/exports). (c) Reversible custom
encryption (rejected: do not roll our own).

**Consequences.** A production prerequisite on the customer's hosting (shared key ring, same application name on every
node); setup UX must explain it; restored databases in a different environment show providers as `Unavailable`.

**Risks.** Detection of "durable key ring" is heuristic, so the attestation carries real weight; misconfiguration
leads to unreadable credentials (availability, not confidentiality). A leaked database alone does not reveal keys unless
the key ring is stored beside it: advise separating them.

**Status: Proposed.**

## OD-05 Transmission consent

**Question.** How does the customer organisation consent to sending content to a provider, and who can record it?

**Recommended.** Explicit, recorded, **per provider connection and per site**: data categories, exclusion rules,
acknowledgement with who/when and a **policy text version**, invalidated on endpoint host/kind/policy change or credential
removal, and shown (host, categories, item count) in every pre-flight. Recorded by the administrator permission. Consent
copy is owner/legal-approved, not developer prose. No absolute legal claim about UMBFY's role.

**Alternatives.** (a) Installation-wide consent only (simpler; weak for multi-site agencies). (b) Implicit consent by
configuring a key (rejected: an API key is not an informed decision). (c) A separate "consent officer" permission (stronger
separation of duties; more setup).

**Consequences.** One more setup step; a consent record to audit; blocks generation until recorded.

**Risks.** Wording errors create false assurance; users may over-consent. Mitigation: legal review of the text; show the
actual destination every run.

**Status: Proposed.**

## OD-06 Job and proposal persistence

**Question.** Where do jobs, proposals, apply records and audit live?

**Recommended.** **Package-owned tables** created by the package's own migration plan, supporting **SQL Server and
SQLite**, with additive, idempotent, forward-only migrations, conditional-update concurrency, sentinel values instead of
`NULL` in unique keys, and a disable switch as the rollback path. See [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md).

**Alternatives.** (a) Content nodes (permission and delivery-exposure problems; see the mapping doc). (b) In-memory/files
(not multi-node safe, lost on recycle). (c) An external queue/database (adds infrastructure customers do not have).

**Consequences.** The package becomes a stateful product with a migration lifecycle, retention duty and upgrade
tests on both providers.

**Risks.** First migrations are the hardest to change; SQLite and SQL Server behavioural differences (nulls in unique
indexes, concurrency); table residue after uninstall. Mitigation: design review of schema before the first migration,
both-provider fixtures, documented purge.

**Status: Proposed.**

## OD-07 Retention

**Question.** How long are jobs, proposals, before/after values, audit and usage kept?

**Recommended.** Defaults in [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md) section 10: terminal jobs 30 days; rejected/stale
proposals 30 days; applied proposal values 180 days then hashes only; audit metadata 12 months; usage 13 months
aggregated; prompts and raw provider output **not stored**; lease-coordinated sweeps; administrator purge.

**Alternatives.** (a) Keep everything until deleted (risk: unbounded customer content in package tables). (b) Store prompts
for diagnostics (opt-in, short retention only). (c) Longer audit windows for regulated customers (configurable).

**Consequences.** Revert is only available inside the retention window; support diagnosis lacks prompts by default.

**Risks.** Too short blocks legitimate revert and audit; too long accumulates sensitive text. Customer-specific legal
retention requirements may differ and are theirs to set within deployment maxima.

**Status: Proposed.**

## OD-08 Permissions

**Question.** How are the new capabilities authorised?

**Recommended.** **Layered**, default deny:

1. Content Studio policies per verb: **Read** (existing), **Generate**, **Review/Apply**, **Revert**, **Manage mappings**,
   **Manage providers/consent**, **View history**;
2. **plus** native Umbraco permission to update the target node, start-node scope and culture, evaluated server-side
   at request, run and apply time;
3. administrator-only for providers, consent and mappings. Mechanism for expressing 1 in Umbraco's user group
   permissions (custom granular permissions) is confirmed in an implementation spike on both channels; fallback is a
   policy over user group membership configured by the deployment.

Whether a requester may also apply their own proposal (four-eyes) is a configurable policy, default **allowed** for users
holding both permissions.

**Alternatives.** (a) Reuse only Content section access (too coarse; any editor could generate and apply). (b) A new
backoffice section (heavier, separate access model). (c) A package-owned role table (duplicates Umbraco user groups and
will drift).

**Consequences.** `ContentStudioSecurityTests` must be extended (policy per verb; POST/PUT/DELETE permitted only with
the right policy), not relaxed. A permission UI is Umbraco's user group editor, not ours.

**Risks.** A permission spike may show a difference between 17 and 18. A mismatch between ContentStudio permission and native
node permission is a privilege-escalation risk, hence both are required.

**Status: Proposed.**

## OD-09 Semantic mapping

**Question.** How are semantic roles mapped to properties, stored and governed? See [M3-SEMANTIC-MAPPING.md](M3-SEMANTIC-MAPPING.md).

**Recommended.** Persist **explicit** mappings in package-owned tables (scope: site, type, culture, role; `explicitNone`
supported; binding fingerprint with `Valid/NeedsReview/Broken/Ambiguous`). Generation requires `explicit` and `Valid`.
Suggestions can be promoted by an administrator. JSON export/import for promotion across environments. **Do not** add
`IUmbfyContentProfileProvider` to Shared until the "two consumers" question (OD-01) is settled and a consumer is being
released in the same change. No Starter Kit aliases in Content Studio.

**Alternatives.** (a) Content-node storage (see doc). (b) Allow `suggested` for writes with per-run confirmation (faster
onboarding; higher wrong-field risk). (c) Ship the Shared contract with M3.1 (earlier Starter Kit uplift; speculative contract
risk).

**Consequences.** Explicit mapping work for each site before generation (a deliberate trust step); more pages become
assessable in health, which may shift scores.

**Risks.** Mapping fatigue (mitigated by one-click promote and export/import); drift after schema changes (mitigated by
fingerprints and refusal).

**Status: Proposed.**

## OD-10 Content application

**Question.** How are accepted proposals written, and what can M3 create?

**Recommended.** Apply **saves a draft only**, through Umbraco's supported content editing API (final choice confirmed
by a spike on both channels), one document and culture per operation, after fresh authorisation, version/value/schema/mapping
checks and re-validation. Revert is a new authorised revision, **per field**, only where the field still holds the applied
value. M3 works on **existing documents** (including blank drafts the author created natively); no automatic node
creation. Reviewer inline edit before accept: permitted if the edited value is revalidated and flagged (owner may
defer). Never publish; never partially apply.

**Alternatives.** (a) Native whole-version rollback as the only revert (simpler; destroys unrelated later edits). (b) Allow
node creation in M3 (needs Create permission modelling and parent/template/culture decisions; better in M4/M7). (c) Direct
database writes (rejected).

**Consequences.** A well-defined, auditable write path; revert is conflict-aware and partial by design; stored before/after
values (retention, OD-07).

**Risks.** Edge cases in variant and invariant content, and in other packages' handlers reacting to saves. A content-editing
API behaviour difference between 17 and 18. Mitigation: spike; dual-channel round-trip tests.

**Status: Proposed.**

## OD-11 Scoring policy

**Question.** Is `content-health-v1-provisional` approved, and may M3 present score impact?

**Recommended.** Keep it **provisional** until the owner approves a test set (existing owner gate). In M3 review, show
**rule-level** before/after impact, not a numeric delta. Approving or changing the policy follows the documented process
(new policy version, updated docs, changelog; superseding ADR if it contradicts ADR-0018).

**Alternatives.** (a) Approve now and show score deltas (faster, unvalidated claim). (b) Hide all scoring in review (loses
the feedback loop).

**Consequences.** M3 can ship without the scoring decision; the score impact feature is an additive later change.

**Risks.** Persisted mappings change coverage and scores: do not present them as a production capability without approval.

**Status: Proposed.**

## OD-12 Marketing boundary

**Question.** What is the boundary between Content Studio and the proposed UMBFY.Marketing? See
[MARKETING-INTEGRATION.md](MARKETING-INTEGRATION.md).

**Recommended.** Separate product; no direct coupling; no speculative Shared contract; brief handoff by **user-initiated
import/export of a documented JSON brief**; separate credential stores; separate state machines; Content Studio never
publishes; no live social connectors in readiness. MA-001 stays `Needs decision` until the owner approves the Marketing
product form (package, platform service or both).

**Alternatives.** (a) A shared provider-connection broker in Shared (avoids re-entering keys; needs two consumers and
weakens credential isolation). (b) Marketing as a feature inside Content Studio (couples two risk profiles, social
credentials in the CMS package). (c) Drop Marketing for now.

**Consequences.** Clean separation and independent releases; a customer using both configures two credential sets.

**Risks.** Duplicate configuration friction; temptation to couple later. A Marketing service holding social tokens has a
different threat model that needs its own ADR.

**Status: Proposed.**

## OD-13 Background execution model

**Question.** How does background generation run across nodes?

**Recommended.** A hosted background service on each node **that is enabled by deployment configuration**, claiming work
via database leases with heartbeat, idempotency keys, bounded retries, and graceful shutdown. Correctness does not depend
on Umbraco's server role.

**Alternatives.** (a) Run only on the scheduling-publisher node (simpler, single point and tied to Umbraco role semantics).
(b) Use Umbraco's own background job infrastructure (less control over leases and retries; confirm availability on both
channels). (c) Synchronous generation inside the request (rejected: timeouts, no cancel/recovery, unsafe on load-balanced
sites).

**Consequences.** Lease and clock-skew handling must be tested; SQLite deployments are single-node by nature.

**Risks.** Double provider calls after crash (bounded, disclosed); lease tuning.

**Status: Proposed.**

---

## Decisions this record deliberately does not make

Release timing; pricing; package naming changes; any merge, tag, publication or deployment; which customer pilots M3;
acceptance of any production risk. Those remain owner actions outside this documentation PR.
